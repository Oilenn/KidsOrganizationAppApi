using KidsOrganizationApp.Service;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp.Configuration;

public static class DatabaseSetup
{
    public static async Task InitializeAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var token = app.Lifetime.ApplicationStopping;
        var created = await db.Database.EnsureCreatedAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (!created)
        {
            // EnsureCreated не дополняет существующую схему SQLite.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "DocumentContents" (
                    "DocumentId" TEXT PRIMARY KEY REFERENCES "Documents" ("Id") ON DELETE CASCADE,
                    "Data" BLOB NOT NULL,
                    "ContentType" TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS "Users" (
                    "Id" TEXT NOT NULL PRIMARY KEY,
                    "Login" TEXT NOT NULL,
                    "Role" TEXT NOT NULL,
                    "IsEnabled" INTEGER NOT NULL,
                    "PasswordHash" TEXT NOT NULL,
                    "SessionHash" TEXT,
                    "ExpiresUtc" TEXT,
                    "Version" TEXT NOT NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Login" ON "Users" ("Login");
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_SessionHash" ON "Users" ("SessionHash");
                """, token);
        }

        // Два параллельных запроса могут прочитать один и тот же неполный список.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER IF NOT EXISTS "LimitParents"
            BEFORE INSERT ON "ParentChildren"
            WHEN (SELECT count(*) FROM "ParentChildren" WHERE "ChildId" = NEW."ChildId") >= 2
            BEGIN
                SELECT RAISE(ABORT, 'parent_limit');
            END;
            """, token);

        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        await accounts.BootstrapAsync(app.Configuration["Bootstrap:Password"], token);
        await transaction.CommitAsync(token);
    }
}
