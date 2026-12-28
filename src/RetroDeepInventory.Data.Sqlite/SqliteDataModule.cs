using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Exchange;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Storage;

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
        services.AddSingleton<SqliteBackup>();
        services.AddSingleton<IDatabaseImport, SqliteImport>();
        services.AddSingleton<IDatabaseSnapshot, SqliteSnapshot>();
        services.AddSingleton<IStorageInitializer, SqliteStorageInitializer>();
        return services;
    }
}
