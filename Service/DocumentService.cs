using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using Microsoft.EntityFrameworkCore;
using DocumentType = KidsOrganizationApp.Domain.Document.DocumentType;

namespace KidsOrganizationApp.Service;

public enum DocumentOwnerType { Child, Parent, Event }

public sealed record DocumentInfo(Guid Id, DocumentType Type);

public sealed class DocumentService(AppDbContext db)
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public static string Extension(string contentType) => contentType switch
    {
        "application/pdf" => "pdf",
        "image/png" => "png",
        "image/jpeg" => "jpg",
        _ => throw new InvalidDataException("Неизвестный формат содержимого документа.")
    };

    public Task<List<DocumentInfo>> GetPageAsync(DocumentQuery query, CancellationToken token)
    {
        var documents = db.Documents.AsNoTracking();
        if (query.Type != null)
            documents = documents.Where(d => d.Type == query.Type);
        if (query.Ids is { Length: > 0 })
            documents = documents.Where(d => query.Ids.Contains(d.Id));

        return PageAsync(documents, query, token);
    }

    public async Task<List<DocumentInfo>> ListAsync(
        DocumentOwnerType owner, Guid id, PageQuery query, CancellationToken token)
    {
        await EnsureOwnerAsync(owner, id, token);
        var documents = db.Documents.AsNoTracking()
            .Where(d => EF.Property<Guid?>(d, OwnerKey(owner)) == id);
        return await PageAsync(documents, query, token);
    }

    private static Task<List<DocumentInfo>> PageAsync(IQueryable<Document> documents, PageQuery query, CancellationToken token) =>
        documents.OrderBy(d => d.Id).Skip(query.Offset).Take(query.Limit)
            .Select(d => new DocumentInfo(d.Id, d.Type)).ToListAsync(token);

    public async Task<DocumentInfo> UploadAsync(
        DocumentOwnerType owner, Guid id, DocumentType type, Stream stream, long length, CancellationToken token)
    {
        await EnsureOwnerAsync(owner, id, token);
        var document = new Document(type, $"db/{Guid.NewGuid():N}");
        var content = await ReadContentAsync(document.Id, stream, length, token);
        db.Documents.Add(document).Property<Guid?>(OwnerKey(owner)).CurrentValue = id;
        db.DocumentContents.Add(content);

        await db.SaveChangesAsync(token);
        return new DocumentInfo(document.Id, document.Type);
    }

    public async Task ReplaceContentAsync(Guid id, Stream stream, long length, CancellationToken token)
    {
        var document = await FindAsync(id, token);
        var content = await ReadContentAsync(id, stream, length, token);
        var exists = await db.DocumentContents.AnyAsync(file => file.DocumentId == id, token);
        db.Entry(content).State = exists ? EntityState.Modified : EntityState.Added;
        if (!exists)
            document.ChangePath($"db/{id:N}");
        await db.SaveChangesAsync(token);
    }

    private static async Task<DocumentContent> ReadContentAsync(Guid id, Stream stream, long length, CancellationToken token)
    {
        if (length is <= 0 or > MaxBytes)
            throw new ValidationException("Размер файла должен быть от 1 байта до 10 МиБ.");

        var data = new byte[(int)length];
        await stream.ReadExactlyAsync(data, token);
        return new DocumentContent { DocumentId = id, ContentType = DetectType(data), Data = data };
    }

    public async Task<DocumentInfo> GetAsync(Guid id, CancellationToken token)
    {
        var document = await FindAsync(id, token);
        return new DocumentInfo(document.Id, document.Type);
    }

    public async Task<DocumentContent> DownloadAsync(Guid id, CancellationToken token) =>
        await db.DocumentContents.AsNoTracking().SingleOrDefaultAsync(d => d.DocumentId == id, token)
            ?? throw new KeyNotFoundException();

    public async Task UpdateAsync(Guid id, DocumentType type, CancellationToken token)
    {
        var document = await FindAsync(id, token);
        document.ChangeType(type);
        await db.SaveChangesAsync(token);
    }

    public async Task DeleteAsync(Guid id, CancellationToken token)
    {
        db.Documents.Remove(await FindAsync(id, token));
        await db.SaveChangesAsync(token);
    }

    private async Task<Document> FindAsync(Guid id, CancellationToken token) =>
        await db.Documents.FindAsync([id], token) ?? throw new KeyNotFoundException();

    private static string OwnerKey(DocumentOwnerType owner) => owner switch
    {
        DocumentOwnerType.Child => "ChildId",
        DocumentOwnerType.Parent => "ParentId",
        DocumentOwnerType.Event => "EventId",
        _ => throw new ArgumentOutOfRangeException(nameof(owner))
    };

    private async Task EnsureOwnerAsync(DocumentOwnerType owner, Guid id, CancellationToken token)
    {
        var exists = owner switch
        {
            DocumentOwnerType.Child => await db.Children.AnyAsync(c => c.Id == id, token),
            DocumentOwnerType.Parent => await db.Parents.AnyAsync(p => p.Id == id, token),
            DocumentOwnerType.Event => await db.Events.AnyAsync(e => e.Id == id, token),
            _ => throw new ArgumentOutOfRangeException(nameof(owner))
        };

        if (!exists)
            throw new KeyNotFoundException();
    }

    private static string DetectType(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith("%PDF-"u8))
            return "application/pdf";
        if (data.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";
        if (data.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
            return "image/jpeg";

        throw new ValidationException("Допустимы только PDF, PNG и JPEG.");
    }
}
