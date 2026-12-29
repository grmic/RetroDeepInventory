using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Accounts;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;
using RetroDeepInventory.Data.Sqlite.Accounts;

namespace RetroDeepInventory.Data.Sqlite;

public static class SqliteDataModule
{
    /// <summary>La base est celle de <see cref="ICollectionLocation"/>, fourni par le module Fichiers.</summary>
    public static IServiceCollection AddSqliteDataModule(this IServiceCollection services)
    {
        services.AddSingleton<IDbContextFactory<InventoryDbContext>, CurrentContextFactory>();
        services.AddSingleton(typeof(IReferenceListStore<>), typeof(SqliteReferenceListStore<>));
        services.AddSingleton<IHardwareStore, SqliteHardwareStore>();
        services.AddSingleton<IConversationStore, SqliteConversationStore>();
        services.AddSingleton<IAccountStore, SqliteAccountStore>();
        services.AddSingleton<SqliteBackup>();
        services.AddSingleton<ICollectionWatcher, SqliteCollectionWatcher>();
        services.AddSingleton<IDatabaseImport, SqliteImport>();
        services.AddSingleton<IDatabaseSnapshot, SqliteSnapshot>();
        services.AddSingleton<IStorageInitializer, SqliteStorageInitializer>();
        return services;
    }
}
