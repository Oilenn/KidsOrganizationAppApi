using System.IO.Compression;
using System.Text;
using KidsOrganizationApp.Domain;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Service;

public sealed class ExportService(AppDbContext db)
{
    public async Task<Stream> CreateArchiveAsync(CancellationToken token)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.Asynchronous | FileOptions.DeleteOnClose
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        var file = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), options);
        try
        {
            // Один снимок данных. Закрываем транзакцию до передачи архива клиенту.
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            await using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                await WritePeopleAsync(zip, token);
                await WriteEventsAsync(zip, token);
                await WriteDocumentsAsync(zip, token);
            }
            await transaction.CommitAsync(token);
            file.Position = 0;
            return file;
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    private async Task WritePeopleAsync(ZipArchive zip, CancellationToken token)
    {
        await using var output = CreateCsv(zip, "participants.csv");
        await output.WriteLineAsync("ID;Роль;Фамилия;Имя;Отчество;Дата рождения;Телефон;Адрес;Email;Статус;ID родителей");
        var children = db.Children.AsNoTracking().Include(c => c.Parents).OrderBy(c => c.Id);
        await foreach (var child in children.AsAsyncEnumerable().WithCancellation(token))
        {
            var parents = string.Join(",", child.Parents.Select(p => p.Id).Order());
            await output.WriteLineAsync(PersonRow(child.Id, "Ребёнок", child.FullName, child.DateBirth,
                child.Contact, child.MembershipStatus, parents));
        }

        var parentsQuery = db.Parents.AsNoTracking().OrderBy(p => p.Id);
        await foreach (var parent in parentsQuery.AsAsyncEnumerable().WithCancellation(token))
            await output.WriteLineAsync(PersonRow(parent.Id, "Родитель", parent.FullName, parent.DateBirth,
                parent.Contact, parent.MembershipStatus, ""));
    }

    private async Task WriteEventsAsync(ZipArchive zip, CancellationToken token)
    {
        await using var output = CreateCsv(zip, "events.csv");
        await output.WriteLineAsync("ID;Название;Дата UTC");
        var events = db.Events.AsNoTracking().OrderBy(e => e.Date).ThenBy(e => e.Id);
        await foreach (var item in events.AsAsyncEnumerable().WithCancellation(token))
            await output.WriteLineAsync($"{item.Id};{Cell(item.Name)};{item.Date:O}");
    }

    private async Task WriteDocumentsAsync(ZipArchive zip, CancellationToken token)
    {
        var documents = db.Documents.AsNoTracking().OrderBy(d => d.Id).Select(d => new
        {
            d.Id,
            d.Type,
            ChildId = EF.Property<Guid?>(d, "ChildId"),
            ParentId = EF.Property<Guid?>(d, "ParentId"),
            EventId = EF.Property<Guid?>(d, "EventId"),
            ContentType = db.DocumentContents.Where(f => f.DocumentId == d.Id).Select(f => f.ContentType).SingleOrDefault()
        });

        await using (var output = CreateCsv(zip, "documents.csv"))
        {
            await output.WriteLineAsync("ID;Тип;ID ребёнка;ID родителя;ID мероприятия;Файл");
            await foreach (var doc in documents.AsAsyncEnumerable().WithCancellation(token))
            {
                var name = doc.ContentType == null ? "" : FileName(doc.Id, doc.ContentType);
                await output.WriteLineAsync($"{doc.Id};{(int)doc.Type};{doc.ChildId};{doc.ParentId};{doc.EventId};{name}");
            }
        }

        var contents = db.DocumentContents.AsNoTracking().OrderBy(f => f.DocumentId);
        await foreach (var content in contents.AsAsyncEnumerable().WithCancellation(token))
        {
            var entry = zip.CreateEntry(FileName(content.DocumentId, content.ContentType), CompressionLevel.NoCompression);
            await using var stream = await entry.OpenAsync(token);
            await stream.WriteAsync(content.Data, token);
        }
    }

    private static string FileName(Guid id, string type) => $"documents/{id}.{DocumentService.Extension(type)}";

    private static StreamWriter CreateCsv(ZipArchive zip, string name) =>
        new(zip.CreateEntry(name).Open(), new UTF8Encoding(true));

    private static string PersonRow(Guid id, string role, FullName name, DateTime birth, Contact contact,
        MembershipStatus status, string parents) =>
        $"{id};{role};{Cell(name.Surname)};{Cell(name.Name)};{Cell(name.Patronymic)};{birth:yyyy-MM-dd};" +
        $"{Cell(contact.MobileNumber)};{Cell(contact.LivingPlace)};{Cell(contact.Email)};{(int)status};{parents}";

    private static string Cell(string? value)
    {
        var text = value?.Trim() ?? "";
        if (text.Length > 0 && "=+-@".Contains(text[0]))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
