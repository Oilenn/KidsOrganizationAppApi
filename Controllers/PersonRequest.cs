using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Service.DTO;

namespace KidsOrganizationApp.Controllers;

public abstract class PersonRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Required, MaxLength(100)]
    public required string Surname { get; init; }

    [MaxLength(100)]
    public string? Patronymic { get; init; }

    [Required, RegularExpression("^[0-9]{11}$")]
    public required string MobileNumber { get; init; }

    [Required, MaxLength(200)]
    public required string LivingPlace { get; init; }

    [MaxLength(150), EmailAddress]
    public string? Email { get; init; }

    [Required]
    public required DateOnly DateBirth { get; init; }

    [EnumDataType(typeof(MembershipStatus))]
    public MembershipStatus MembershipStatus { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ParentRequest : PersonRequest
{
    public ParentDTO ToDto(Guid id = default) =>
        new(id, Name, Surname, Patronymic, MobileNumber, LivingPlace, DateBirth.ToDateTime(TimeOnly.MinValue), Email)
        {
            MembershipStatus = (int)MembershipStatus
        };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ChildRequest : PersonRequest
{
    [Required, MaxLength(Child.MaxParents)]
    public required List<Guid> ParentIds { get; init; }

    public ChildDTO ToDto(Guid id = default) =>
        new(id, Name, Surname, Patronymic ?? string.Empty, MobileNumber, LivingPlace, DateBirth.ToDateTime(TimeOnly.MinValue), ParentIds, Email)
        {
            MembershipStatus = (int)MembershipStatus
        };
}
