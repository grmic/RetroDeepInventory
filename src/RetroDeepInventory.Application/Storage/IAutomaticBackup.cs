namespace RetroDeepInventory.Application.Storage;

public enum BackupFrequency
{
    Startup,
    Hourly,
    Daily,
    Weekly,
    Monthly,
}

/// <summary>Sauvegardes régulières de la collection ouverte. L'import d'une base sait les relire.</summary>
public interface IAutomaticBackup
{
    /// <summary>Date de la dernière sauvegarde de cette collection encore présente.</summary>
    DateTime? FindLast();

    /// <summary>Sauvegarde si le délai choisi est passé et si la base a changé depuis.</summary>
    /// <param name="isStartup">L'application vient de s'ouvrir.</param>
    /// <param name="cancellationToken">Annulation.</param>
    Task<bool> RunIfDueAsync(bool isStartup, CancellationToken cancellationToken = default);

    /// <summary>Sauvegarde tout de suite, puis supprime les versions en trop.</summary>
    Task RunAsync(CancellationToken cancellationToken = default);
}
