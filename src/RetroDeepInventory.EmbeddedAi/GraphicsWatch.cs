namespace RetroDeepInventory.EmbeddedAi;

/// <summary>
/// Un pilote graphique défaillant peut fermer tout le logiciel. Un fichier reste ouvert pendant chaque calcul sur la carte :
/// s'il existe encore au lancement suivant, sans programme qui le tient, le calcul a mal fini.
/// </summary>
internal sealed class GraphicsWatch(string folder)
{
    private readonly string _path = Path.Combine(folder, "carte-graphique.essai");

    /// <returns><see langword="true"/> si le dernier calcul a fermé le logiciel. L'avertissement n'est donné qu'une fois.</returns>
    public bool TakeFailure()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return false;
            }

            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                // Personne ne le tient : son programme s'est fermé pendant le calcul.
            }

            File.Delete(_path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Le serveur web, dans un autre programme, calcule en ce moment.
            return false;
        }
    }

    /// <returns>À fermer à la fin du calcul, ou <see langword="null"/> si un autre programme calcule déjà.</returns>
    public IDisposable? Start()
    {
        try
        {
            Directory.CreateDirectory(folder);
            return new Mark(_path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed class Mark(string path) : IDisposable
    {
        private readonly FileStream _file = new(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        public void Dispose()
        {
            _file.Dispose();
            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Au pire, la carte est mise de côté une fois sans raison.
            }
        }
    }
}
