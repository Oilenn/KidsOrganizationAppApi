using System.ComponentModel.DataAnnotations;
using KidsOrganizationApp.Domain;

namespace KidsOrganizationApp.Service.DTO;

public sealed record AccountDTO(Guid Id, string Login, string Role, bool IsEnabled)
{
    public static AccountDTO From(UserAccount user) => new(user.Id, user.Login, user.Role, user.IsEnabled);
}

public sealed record SessionDTO(string AccessToken, DateTime ExpiresUtc, AccountDTO User);

public class LoginRequest
{
    [Required, RegularExpression(@"[a-zA-Z0-9._-]{3,64}")]
    public required string Login { get; init; }

    [Required, MaxLength(128)]
    public required string Password { get; init; }
}

public sealed class CreateAccountRequest : LoginRequest
{
    [Required, AllowedValues(Roles.Admin, Roles.Editor, Roles.Viewer)]
    public required string Role { get; init; }
}

public sealed class UpdateAccountRequest
{
    [Required, AllowedValues(Roles.Admin, Roles.Editor, Roles.Viewer)]
    public required string Role { get; init; }

    [Required]
    public required bool IsEnabled { get; init; }
}

public class ResetPasswordRequest
{
    [Required, StringLength(128, MinimumLength = 15)]
    public required string NewPassword { get; init; }
}

public sealed class ChangePasswordRequest : ResetPasswordRequest
{
    [Required, MaxLength(128)]
    public required string CurrentPassword { get; init; }
}
