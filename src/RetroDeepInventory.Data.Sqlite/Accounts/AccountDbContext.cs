using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetroDeepInventory.Application.Accounts;

namespace RetroDeepInventory.Data.Sqlite.Accounts;

/// <summary>Base des comptes, séparée de la collection : partager une collection ne donne jamais les comptes.</summary>
internal sealed class AccountDbContext(DbContextOptions<AccountDbContext> options) : DbContext(options)
{
    public const string NormalizedName = "NormalizedName";
    public const string RoleId = "RoleId";

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<AccountRole> Roles => Set<AccountRole>();

    public static AccountDbContext Open(string path)
    {
        var connection = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
        return new(new DbContextOptionsBuilder<AccountDbContext>().UseSqlite(connection.ToString()).Options);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountRole>(role =>
        {
            role.ToTable("Roles").Property(row => row.Id).ValueGeneratedNever();
            role.Ignore(row => row.IsAdministration);
            role.Ignore(row => row.Label);
            role.Ignore(row => row.Key);
        });
        modelBuilder.Entity<Account>(Configure);
    }

    private static void Configure(EntityTypeBuilder<Account> account)
    {
        account.ToTable("Accounts");
        account.Property(row => row.Id).ValueGeneratedNever();
        account.Property<string>(NormalizedName).IsRequired();
        account.HasIndex(NormalizedName).IsUnique();
        account.Ignore(row => row.IsAdministrator);
        account.Ignore(row => row.Role);
        account.Property<Guid>(RoleId);
        account.HasOne<AccountRole>().WithMany().HasForeignKey(RoleId).OnDelete(DeleteBehavior.Restrict);
        account.Ignore(row => row.SeesPersonalData);

        // SQLite oublie le fuseau : sans cette précision, une attente en temps universel serait relue comme une heure locale.
        account.Property(row => row.BlockedUntil).HasConversion(
            value => value, value => value == null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc));
    }
}

/// <summary>Utilisé seulement par l'outil dotnet-ef pour créer les migrations.</summary>
internal sealed class DesignTimeAccountContextFactory : IDesignTimeDbContextFactory<AccountDbContext>
{
    public AccountDbContext CreateDbContext(string[] args) => AccountDbContext.Open(":memory:");
}
