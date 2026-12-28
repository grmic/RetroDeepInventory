using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Data.Sqlite;

public static class SqliteDataModule
{
    /// <param name="services">Services de l'application.</param>
    /// <param name="databasePath">Chemin complet du fichier de la base.</param>
    public static IServiceCollection AddSqliteDataModule(this IServiceCollection services, string databasePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
        }.ToString();

        services.AddDbContextFactory<InventoryDbContext>(options => options.UseSqlite(connectionString));
        services.AddSingleton(typeof(IReferenceListStore<>), typeof(SqliteReferenceListStore<>));
        services.AddSingleton<IHardwareStore, SqliteHardwareStore>();
        services.AddSingleton(new SqliteBackup(databasePath));
        services.AddSingleton<IDatabaseImport, SqliteImport>();
        services.AddSingleton<IDatabaseSnapshot, SqliteSnapshot>();
        services.AddSingleton<IStorageInitializer>(provider => new SqliteStorageInitializer(
            provider.GetRequiredService<IDbContextFactory<InventoryDbContext>>(), provider.GetRequiredService<SqliteBackup>(), databasePath));
        return services;
    }
}
