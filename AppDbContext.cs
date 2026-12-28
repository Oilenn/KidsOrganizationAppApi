using KidsOrganizationApp.Domain;
using Microsoft.EntityFrameworkCore;

namespace KidsOrganizationApp
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        private readonly SemaphoreSlim _operationLock = new(1, 1);

        public DbSet<Parent> Parents => Set<Parent>();
        public DbSet<Child> Children => Set<Child>();
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentContent> DocumentContents => Set<DocumentContent>();
        public DbSet<Event> Events => Set<Event>();
        public DbSet<UserAccount> Users => Set<UserAccount>();

        internal async Task<IDisposable> EnterOperationAsync(CancellationToken cancellationToken)
        {
            // Все репозитории используют один контекст, поэтому запросы выполняются последовательно.
            await _operationLock.WaitAsync(cancellationToken);
            return new OperationScope(_operationLock);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var user = modelBuilder.Entity<UserAccount>();
            user.HasIndex(u => u.Login).IsUnique();
            user.HasIndex(u => u.SessionHash).IsUnique();
            user.Property(u => u.SessionHash).IsConcurrencyToken();
            user.Property(u => u.Version).IsConcurrencyToken();

            var content = modelBuilder.Entity<DocumentContent>();
            content.HasKey(file => file.DocumentId);
            content.HasOne<Document>().WithOne()
                .HasForeignKey<DocumentContent>(file => file.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }

        private sealed class OperationScope(SemaphoreSlim operationLock) : IDisposable
        {
            public void Dispose() => operationLock.Release();
        }
    }
}
