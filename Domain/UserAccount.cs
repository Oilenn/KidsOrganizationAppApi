namespace KidsOrganizationApp.Domain;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Editor = "Editor";
    public const string Viewer = "Viewer";
    public const string Writers = Admin + "," + Editor;
}

public sealed class UserAccount
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Login { get; init; }
    public required string Role { get; set; }
    public bool IsEnabled { get; set; } = true;
    public string PasswordHash { get; set; } = string.Empty;
    public string? SessionHash { get; private set; }
    public DateTime? ExpiresUtc { get; private set; }
    public Guid Version { get; private set; } = Guid.NewGuid();

    public void StartSession(string hash, DateTime expiresUtc)
    {
        SessionHash = hash;
        ExpiresUtc = expiresUtc;
        Version = Guid.NewGuid();
    }

    public void RevokeSession()
    {
        SessionHash = null;
        ExpiresUtc = null;
        Version = Guid.NewGuid();
    }
}
