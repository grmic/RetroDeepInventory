using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>Utilisé seulement par l'outil dotnet-ef pour créer les migrations.</summary>
internal sealed class DesignTimeContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlite("Data Source=:memory:").Options);
}
