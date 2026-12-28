using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service.Mapper;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Service;

public sealed class FamilyService(AppDbContext db, ChildMapper children, ParentMapper parents)
{
    public async Task<ChildDTO> CreateAsync(ChildDTO child, List<ParentDTO> newParents, CancellationToken token)
    {
        if (child.ParentIds.Count != 0)
            throw new ValidationException("Для новой семьи передайте данные родителей, оставив parentIds пустым.");

        var entity = children.ToNewDomain(child);
        entity.AddParents(newParents.Select(parents.ToNewDomain).ToList());
        db.Children.Add(entity);
        await db.SaveChangesAsync(token);
        return children.ToDTO(entity);
    }

    public async Task<List<ParentDTO>> GetParentsAsync(Guid id, CancellationToken token)
    {
        var child = await db.Children.AsNoTracking()
            .Include(c => c.Parents).ThenInclude(p => p.Documents)
            .SingleOrDefaultAsync(c => c.Id == id, token) ?? throw new KeyNotFoundException();

        return parents.ToDTO([.. child.Parents.OrderBy(p => p.Id)]);
    }

    public async Task<List<ChildDTO>> GetChildrenAsync(Guid id, PageQuery query, CancellationToken token)
    {
        if (!await db.Parents.AnyAsync(p => p.Id == id, token))
            throw new KeyNotFoundException();

        var list = await db.Children.AsNoTracking().AsSplitQuery()
            .Where(c => c.Parents.Any(p => p.Id == id))
            .Include(c => c.Parents)
            .Include(c => c.Documents)
            .OrderBy(c => c.DateBirth).ThenBy(c => c.Id)
            .Skip(query.Offset).Take(query.Limit)
            .ToListAsync(token);

        return children.ToDTO(list);
    }

    public async Task LinkAsync(Guid id, Guid parentId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var child = await LoadChildAsync(id, token);
        if (child.Parents.Any(p => p.Id == parentId))
            return;

        var parent = await db.Parents.FindAsync([parentId], token) ?? throw new KeyNotFoundException();
        child.AddParent(parent);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task UnlinkAsync(Guid id, Guid parentId, CancellationToken token)
    {
        var child = await LoadChildAsync(id, token);
        var parent = child.Parents.SingleOrDefault(p => p.Id == parentId) ?? throw new KeyNotFoundException();
        child.RemoveParent(parent);
        await db.SaveChangesAsync(token);
    }

    public async Task DeleteAsync(Guid childId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var child = await LoadChildAsync(childId, token);
        var ids = child.Parents.Select(p => p.Id).ToArray();
        var exclusive = await db.Parents.Where(p => ids.Contains(p.Id)
            && !db.Children.Any(c => c.Id != childId && c.Parents.Any(parent => parent.Id == p.Id)))
            .ToListAsync(token);

        db.Children.Remove(child);
        db.Parents.RemoveRange(exclusive);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private async Task<Child> LoadChildAsync(Guid id, CancellationToken token) =>
        await db.Children.Include(c => c.Parents).SingleOrDefaultAsync(c => c.Id == id, token)
            ?? throw new KeyNotFoundException();
}
