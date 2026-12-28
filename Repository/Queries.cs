using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;

namespace KidsOrganizationApp.Repository;

public class PageQuery
{
    [Range(0, int.MaxValue)]
    public int Offset { get; init; }

    [Range(1, 100)]
    public int Limit { get; init; } = 25;
}

public sealed class PersonQuery : PageQuery
{
    [MaxLength(100)]
    public string? Name { get; init; }

    [MaxLength(100)]
    public string? Surname { get; init; }

    [MaxLength(100)]
    public string? Patronymic { get; init; }

    [EnumDataType(typeof(MembershipStatus))]
    public MembershipStatus? MembershipStatus { get; init; }
}

public sealed class EventQuery : PageQuery
{
    [MaxLength(100)]
    public string? Name { get; init; }

    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
}

public sealed class DocumentQuery : PageQuery
{
    [Range(1, 5)]
    public Document.DocumentType? Type { get; init; }

    [MaxLength(100)]
    public Guid[]? Ids { get; init; }
}
