using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Repository.Interface;
using KidsOrganizationApp.Repository;
using KidsOrganizationApp.Service.DTO;
using KidsOrganizationApp.Service.Mapper;

namespace KidsOrganizationApp.Service;

public interface IChildService
{
    Task<List<ChildDTO>> GetPageAsync(PersonQuery query, CancellationToken cancellationToken);
    Task<ChildDTO> AddChildAsync(ChildDTO dto, CancellationToken cancellationToken = default);
    Task<ChildDTO> GetChildByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteChildAsync(Guid id, CancellationToken cancellationToken = default);
    Task UpdateChildAsync(ChildDTO dto, CancellationToken cancellationToken = default);
    Task<List<ChildDTO>> GetAllChildrenAsync(CancellationToken cancellationToken = default);
    Task<List<ChildDTO>> GetChildrenByNameAsync(string name, CancellationToken cancellationToken = default);
    Task<List<ChildDTO>> GetChildrenBySurnameAsync(string surname, CancellationToken cancellationToken = default);
    Task<List<ChildDTO>> GetChildrenByPatronymicAsync(string patronymic, CancellationToken cancellationToken = default);
}

public class ChildService : IChildService
{
    private readonly AppDbContext _db;
    private readonly IChildRepository _children;
    private readonly IParentRepository _parents;
    private readonly IMapper<ChildDTO, Child> _mapper;

    public ChildService(
        AppDbContext db,
        IChildRepository children,
        IParentRepository parents,
        ChildMapper mapper)
    {
        _db = db;
        _children = children;
        _parents = parents;
        _mapper = mapper;
    }

    public async Task<List<ChildDTO>> GetPageAsync(PersonQuery query, CancellationToken cancellationToken)
    {
        var page = await _children.GetPageAsync(query, cancellationToken);
        return _mapper.ToDTO(page);
    }

    public async Task<ChildDTO> AddChildAsync(ChildDTO dto, CancellationToken cancellationToken = default)
    {
        var child = _mapper.ToNewDomain(dto);
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        child.UpdateParents(await LoadParentsAsync(dto.ParentIds, cancellationToken));
        await _children.AddAsync(child, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return _mapper.ToDTO(child);
    }

    public async Task<ChildDTO> GetChildByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var child = await _children.GetByIdAsync(id, cancellationToken) ?? throw new KeyNotFoundException();
        return _mapper.ToDTO(child);
    }

    public async Task<List<ChildDTO>> GetAllChildrenAsync(CancellationToken cancellationToken = default)
    {
        var children = await _children.GetAllAsync(cancellationToken);
        return _mapper.ToDTO(children);
    }

    public async Task<List<ChildDTO>> GetChildrenByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var children = await _children.GetByNameAsync(name, cancellationToken);
        return _mapper.ToDTO(children);
    }

    public async Task<List<ChildDTO>> GetChildrenBySurnameAsync(string surname, CancellationToken cancellationToken = default)
    {
        var children = await _children.GetBySurnameAsync(surname, cancellationToken);
        return _mapper.ToDTO(children);
    }

    public async Task<List<ChildDTO>> GetChildrenByPatronymicAsync(
        string patronymic,
        CancellationToken cancellationToken = default)
    {
        var children = await _children.GetByPatronymicAsync(patronymic, cancellationToken);
        return _mapper.ToDTO(children);
    }

    public Task DeleteChildAsync(Guid id, CancellationToken cancellationToken = default) =>
        _children.RemoveAsync(id, cancellationToken);

    public async Task UpdateChildAsync(ChildDTO dto, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var child = await _children.GetByIdAsync(dto.Id, cancellationToken) ?? throw new KeyNotFoundException();
        child.UpdateFamily(dto.DateBirth, await LoadParentsAsync(dto.ParentIds, cancellationToken));
        _mapper.UpdateDomain(child, dto);
        await _children.UpdateAsync(child, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<List<Parent>> LoadParentsAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count > Child.MaxParents)
            throw new ValidationException("У ребёнка может быть не более двух родителей.");
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Count)
            throw new ValidationException("Укажите разные непустые идентификаторы родителей.");

        var parents = new List<Parent>();
        foreach (var id in ids)
        {
            var parent = await _parents.GetByIdAsync(id, cancellationToken);
            parents.Add(parent ?? throw new KeyNotFoundException());
        }

        return parents;
    }
}
