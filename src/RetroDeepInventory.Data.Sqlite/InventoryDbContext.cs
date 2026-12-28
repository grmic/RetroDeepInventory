using Microsoft.EntityFrameworkCore;
using RetroDeepInventory.Domain;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<Family> Families => Set<Family>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureReferenceList<Family>(modelBuilder, "Families");
        ConfigureReferenceList<Category>(modelBuilder, "Categories");
        modelBuilder.Entity<Setting>().HasKey(setting => setting.Key);
    }

    private static void ConfigureReferenceList<T>(ModelBuilder modelBuilder, string table)
        where T : ReferenceEntry
    {
        var entity = modelBuilder.Entity<T>();
        entity.ToTable(table);
        entity.Property(entry => entry.Id).ValueGeneratedNever();
        entity.Property(entry => entry.Name).HasMaxLength(ReferenceEntry.MaxNameLength);
        entity.Property(entry => entry.NormalizedName).HasMaxLength(ReferenceEntry.MaxNameLength);
        entity.HasIndex(entry => entry.NormalizedName).IsUnique();
    }
}
