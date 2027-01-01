using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Sqlite;

internal sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<Manufacturer> Manufacturers => Set<Manufacturer>();

    public DbSet<Family> Families => Set<Family>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<PeripheralType> PeripheralTypes => Set<PeripheralType>();

    public DbSet<SoftwareType> SoftwareTypes => Set<SoftwareType>();

    public DbSet<SoftwareGenre> SoftwareGenres => Set<SoftwareGenre>();

    public DbSet<Platform> Platforms => Set<Platform>();

    public DbSet<WorkType> WorkTypes => Set<WorkType>();

    public DbSet<SoftwareMedium> SoftwareMedia => Set<SoftwareMedium>();

    public DbSet<OperatingSystemName> OperatingSystems => Set<OperatingSystemName>();

    public DbSet<Condition> Conditions => Set<Condition>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<HardwareModel> HardwareModels => Set<HardwareModel>();

    public DbSet<HardwareItem> HardwareItems => Set<HardwareItem>();

    public DbSet<SavedQuery> SavedQueries => Set<SavedQuery>();

    public DbSet<Setting> Settings => Set<Setting>();

    /// <summary>Exemplaires avec toutes leurs données liées.</summary>
    public IQueryable<HardwareItem> CompleteItems() => HardwareItems.AsNoTracking().AsSplitQuery()
            .Include(item => item.Model!.Manufacturer)
            .Include(item => item.Model!.Family)
            .Include(item => item.Model!.Category)
            .Include(item => item.Model!.PeripheralType)
            .Include(item => item.Model!.SoftwareType)
            .Include(item => item.Model!.SoftwareGenre)
            .Include(item => item.Model!.Platform)
            .Include(item => item.Model!.WorkType)
            .Include(item => item.Medium)
            .Include(item => item.OperatingSystem)
            .Include(item => item.Model!.Compatibilities).ThenInclude(row => row.Family)
            .Include(item => item.Model!.Compatibilities).ThenInclude(row => row.OperatingSystem)
            .Include(item => item.Model!.Specs)
            .Include(item => item.Location)
            .Include(item => item.Storages)
            .Include(item => item.Accessories)
            .Include(item => item.Faults)
            .Include(item => item.Upkeeps)
            .Include(item => item.Loans)
            .Include(item => item.Sale)
            .Include(item => item.Estimates)
            .Include(item => item.Attachments);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureReferenceList<Manufacturer>(modelBuilder, "Manufacturers");
        ConfigureReferenceList<Family>(modelBuilder, "Families");
        ConfigureReferenceList<Category>(modelBuilder, "Categories");
        ConfigureReferenceList<PeripheralType>(modelBuilder, "PeripheralTypes");
        ConfigureReferenceList<SoftwareType>(modelBuilder, "SoftwareTypes");
        ConfigureReferenceList<SoftwareGenre>(modelBuilder, "SoftwareGenres");
        ConfigureReferenceList<Platform>(modelBuilder, "Platforms");
        ConfigureReferenceList<WorkType>(modelBuilder, "WorkTypes");
        ConfigureReferenceList<SoftwareMedium>(modelBuilder, "SoftwareMedia");
        ConfigureReferenceList<OperatingSystemName>(modelBuilder, "OperatingSystems");
        ConfigureReferenceList<Condition>(modelBuilder, "Conditions");
        ConfigureReferenceList<Location>(modelBuilder, "Locations");
        ConfigureReferenceList<SavedQuery>(modelBuilder, "SavedQueries");
        modelBuilder.Entity<SavedQuery>().Property(entry => entry.Query).HasMaxLength(SavedQuery.MaxQueryLength);
        modelBuilder.Entity<Setting>().HasKey(setting => setting.Key);
        modelBuilder.Entity<HardwareModel>(ConfigureModel);
        modelBuilder.Entity<HardwareItem>(ConfigureItem);
        modelBuilder.Entity<Accessory>(accessory =>
        {
            accessory.ToTable("Accessories").Property(row => row.Id).ValueGeneratedNever();
            accessory.HasOne(row => row.Condition).WithMany()
                .HasForeignKey(row => row.ConditionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StorageDevice>().ToTable("StorageDevices").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<ModelSpec>().ToTable("ModelSpecs").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<Compatibility>(compatibility =>
        {
            compatibility.ToTable("Compatibilities").Property(row => row.Id).ValueGeneratedNever();
            compatibility.HasIndex(row => row.NormalizedMachineName);
            compatibility.HasOne(row => row.Family).WithMany()
                .HasForeignKey(row => row.FamilyId).OnDelete(DeleteBehavior.Restrict);
            compatibility.HasOne(row => row.OperatingSystem).WithMany()
                .HasForeignKey(row => row.OperatingSystemId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Loan>(loan =>
        {
            loan.ToTable("Loans").Property(row => row.Id).ValueGeneratedNever();
            loan.HasOne(row => row.ConditionBefore).WithMany()
                .HasForeignKey(row => row.ConditionBeforeId).OnDelete(DeleteBehavior.Restrict);
            loan.HasOne(row => row.ConditionAfter).WithMany()
                .HasForeignKey(row => row.ConditionAfterId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Sale>().ToTable("Sales").HasKey(row => row.ItemId);
        modelBuilder.Entity<Sale>().Property(row => row.ItemId).ValueGeneratedNever();
        modelBuilder.Entity<Fault>().ToTable("Faults").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<Upkeep>().ToTable("Upkeeps").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<Estimate>().ToTable("Estimates").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<Attachment>().ToTable("Attachments").Property(row => row.Id).ValueGeneratedNever();
        modelBuilder.Entity<Conversation>(conversation =>
        {
            conversation.ToTable("Conversations").Property(row => row.Id).ValueGeneratedNever();
            conversation.HasOne<HardwareItem>().WithMany().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
            conversation.HasMany(row => row.Messages).WithOne().HasForeignKey(row => row.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ConversationMessage>().ToTable("ConversationMessages").Property(row => row.Id).ValueGeneratedNever();
    }

    // Une valeur de liste encore utilisée ne peut pas être supprimée : Restrict.
    private static void ConfigureModel(EntityTypeBuilder<HardwareModel> model)
    {
        model.Property(row => row.Id).ValueGeneratedNever();
        model.HasIndex(row => new { row.Kind, row.NormalizedKey, row.ManufacturerId }).IsUnique()
            .HasFilter($"\"Kind\" NOT IN ({(int)HardwareKind.Software}, {(int)HardwareKind.Work})");
        model.HasIndex(row => new { row.Kind, row.NormalizedKey, row.ManufacturerId, row.PlatformId }).IsUnique()
            .HasFilter($"\"Kind\" = {(int)HardwareKind.Software}");
        model.HasIndex(row => new { row.Kind, row.NormalizedKey, row.ManufacturerId, row.WorkTypeId }).IsUnique()
            .HasFilter($"\"Kind\" = {(int)HardwareKind.Work}");
        model.HasOne(row => row.Manufacturer).WithMany().HasForeignKey(row => row.ManufacturerId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.Family).WithMany().HasForeignKey(row => row.FamilyId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.Category).WithMany().HasForeignKey(row => row.CategoryId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.PeripheralType).WithMany().HasForeignKey(row => row.PeripheralTypeId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.SoftwareType).WithMany().HasForeignKey(row => row.SoftwareTypeId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.SoftwareGenre).WithMany().HasForeignKey(row => row.SoftwareGenreId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.Platform).WithMany().HasForeignKey(row => row.PlatformId).OnDelete(DeleteBehavior.Restrict);
        model.HasOne(row => row.WorkType).WithMany().HasForeignKey(row => row.WorkTypeId).OnDelete(DeleteBehavior.Restrict);
        model.HasMany(row => row.Compatibilities).WithOne().HasForeignKey(row => row.ModelId).OnDelete(DeleteBehavior.Cascade);
        model.HasMany(row => row.Specs).WithOne().HasForeignKey(row => row.ModelId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureItem(EntityTypeBuilder<HardwareItem> item)
    {
        item.Property(row => row.Id).ValueGeneratedNever();
        item.HasOne(row => row.Model).WithMany().HasForeignKey(row => row.ModelId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.Condition).WithMany().HasForeignKey(row => row.ConditionId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.BoxCondition).WithMany().HasForeignKey(row => row.BoxConditionId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.ManualCondition).WithMany().HasForeignKey(row => row.ManualConditionId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.Medium).WithMany().HasForeignKey(row => row.MediumId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.OperatingSystem).WithMany().HasForeignKey(row => row.OperatingSystemId).OnDelete(DeleteBehavior.Restrict);
        item.HasOne(row => row.Location).WithMany().HasForeignKey(row => row.LocationId).OnDelete(DeleteBehavior.Restrict);
        item.HasMany(row => row.Loans).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasOne(row => row.Sale).WithOne().HasForeignKey<Sale>(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Upkeeps).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Faults).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Storages).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Accessories).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Estimates).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
        item.HasMany(row => row.Attachments).WithOne().HasForeignKey(row => row.ItemId).OnDelete(DeleteBehavior.Cascade);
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
