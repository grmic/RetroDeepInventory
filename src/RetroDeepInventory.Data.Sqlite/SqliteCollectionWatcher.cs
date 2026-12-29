using Microsoft.Data.Sqlite;
using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Data.Sqlite;

/// <summary>
/// Compare « data_version », que SQLite augmente quand une autre connexion a écrit, même dans un autre programme.
/// Cette valeur n'a de sens que pour une connexion gardée ouverte. Voir https://www.sqlite.org/pragma.html#pragma_data_version.
/// </summary>
internal sealed class SqliteCollectionWatcher(ICollectionLocation location) : ICollectionWatcher, IDisposable
{
    private readonly SemaphoreSlim _single = new(1);
    private SqliteConnection? _connection;
    private string? _path;
    private long _version;

    public void Dispose()
    {
        _connection?.Dispose();
        _single.Dispose();
    }

    public async Task<bool> HasChangedAsync(CancellationToken cancellationToken)
    {
        await _single.WaitAsync(cancellationToken);
        try
        {
            // SQLite travaille sans rendre la main : l'écran ne doit pas l'attendre.
            return await Task.Run(Compare, cancellationToken);
        }
        catch
        {
            Close();
            throw;
        }
        finally
        {
            _single.Release();
        }
    }

    private bool Compare()
    {
        var path = location.Current.Database;
        var isFirst = _connection is null || path != _path;
        if (isFirst)
        {
            Close();
            _connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
            _connection.Open();
            _path = path;
        }

        using var command = _connection!.CreateCommand();
        command.CommandText = "PRAGMA data_version";
        var version = (long)command.ExecuteScalar()!;
        var hasChanged = !isFirst && version != _version;
        _version = version;
        return hasChanged;
    }

    private void Close()
    {
        _connection?.Dispose();
        _connection = null;
    }
}
