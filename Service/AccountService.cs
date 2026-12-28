using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using KidsOrganizationApp.Domain;
using KidsOrganizationApp.Service.DTO;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Service;

public sealed class ConflictException(string message) : Exception(message);

public sealed class AccountService(AppDbContext db, IPasswordHasher<UserAccount> hasher)
{
    public async Task BootstrapAsync(string? password, CancellationToken token)
    {
        if (await db.Users.AnyAsync(token))
            return;

        if (string.IsNullOrWhiteSpace(password) || password.Length is < 15 or > 128)
            throw new InvalidOperationException("Для первого запуска задайте Bootstrap__Password (15–128 символов).");

        await CreateAsync(new CreateAccountRequest { Login = "admin", Password = password, Role = Roles.Admin }, token);
    }

    public async Task<SessionDTO?> LoginAsync(LoginRequest request, CancellationToken token)
    {
        var login = request.Login.ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Login == login, token);
        if (user is null)
        {
            // Отсутствующий логин также требует вычисления хеша.
            hasher.HashPassword(new UserAccount { Login = login, Role = Roles.Viewer }, request.Password);
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed || !user.IsEnabled)
            return null;

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, request.Password);

        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expires = DateTime.UtcNow.AddHours(1);
        user.StartSession(HashToken(secret), expires);
        await db.SaveChangesAsync(token);
        return new SessionDTO(secret, expires, AccountDTO.From(user));
    }

    public Task<UserAccount?> AuthenticateAsync(string secret, CancellationToken token)
    {
        var hash = HashToken(secret);
        var now = DateTime.UtcNow;
        return db.Users.SingleOrDefaultAsync(u => u.SessionHash == hash && u.IsEnabled && u.ExpiresUtc > now, token);
    }

    public async Task LogoutAsync(Guid id, CancellationToken token)
    {
        var user = await FindAsync(id, token);
        user.RevokeSession();
        await db.SaveChangesAsync(token);
    }

    public async Task<AccountDTO> GetAsync(Guid id, CancellationToken token) =>
        AccountDTO.From(await FindAsync(id, token));

    public Task<List<AccountDTO>> ListAsync(int offset, int limit, CancellationToken token) =>
        db.Users.AsNoTracking().OrderBy(u => u.Login).Skip(offset).Take(limit)
            .Select(u => new AccountDTO(u.Id, u.Login, u.Role, u.IsEnabled)).ToListAsync(token);

    public async Task<AccountDTO> CreateAsync(CreateAccountRequest request, CancellationToken token)
    {
        var user = new UserAccount { Login = request.Login.ToLowerInvariant(), Role = request.Role };
        SetPassword(user, request.Password);
        db.Users.Add(user);
        await db.SaveChangesAsync(token);
        return AccountDTO.From(user);
    }

    public async Task UpdateAsync(Guid id, Guid actor, UpdateAccountRequest request, CancellationToken token)
    {
        if (actor == id)
            throw new ConflictException("Нельзя менять собственную роль или состояние учётной записи.");

        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var user = await FindAsync(id, token);
        if (user.Role == Roles.Admin && user.IsEnabled && (request.Role != Roles.Admin || !request.IsEnabled)
            && !await db.Users.AnyAsync(u => u.Id != id && u.Role == Roles.Admin && u.IsEnabled, token))
            throw new ConflictException("Должен остаться хотя бы один активный администратор.");

        user.Role = request.Role;
        user.IsEnabled = request.IsEnabled;
        user.RevokeSession();
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task ChangePasswordAsync(Guid id, ChangePasswordRequest request, CancellationToken token)
    {
        var user = await FindAsync(id, token);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            throw new ValidationException("Неверный текущий пароль.");
        SetPassword(user, request.NewPassword);
        await db.SaveChangesAsync(token);
    }

    public async Task ResetPasswordAsync(Guid id, Guid actor, string password, CancellationToken token)
    {
        if (actor == id)
            throw new ConflictException("Для смены собственного пароля укажите текущий пароль.");

        SetPassword(await FindAsync(id, token), password);
        await db.SaveChangesAsync(token);
    }

    private void SetPassword(UserAccount user, string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length is < 15 or > 128)
            throw new ValidationException("Длина пароля от 15 до 128 символов.");

        user.PasswordHash = hasher.HashPassword(user, password);
        user.RevokeSession();
    }

    private async Task<UserAccount> FindAsync(Guid id, CancellationToken token) =>
        await db.Users.FindAsync([id], token) ?? throw new KeyNotFoundException();

    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
