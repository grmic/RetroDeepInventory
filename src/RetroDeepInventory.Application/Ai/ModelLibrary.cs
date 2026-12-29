using RetroDeepInventory.Application.Storage;

namespace RetroDeepInventory.Application.Ai;

/// <summary>Modèle proposé au téléchargement. Son empreinte garantit que le fichier reçu est celui qui a été essayé.</summary>
/// <param name="Name">Nom affiché.</param>
/// <param name="FileName">Nom du fichier, aussi utilisé comme nom du modèle.</param>
/// <param name="Address">Fichier à une version précise.</param>
/// <param name="Page">Page de présentation, avec la licence.</param>
/// <param name="Size">Taille en octets.</param>
/// <param name="Sha256">Empreinte en hexadécimal.</param>
/// <param name="MinMemory">Mémoire à partir de laquelle ce modèle est conseillé, en gibioctets.</param>
public sealed record CatalogModel(string Name, string FileName, Uri Address, Uri Page, long Size, string Sha256, int MinMemory);

/// <summary>Où un modèle de l'IA intégrée a été chargé.</summary>
/// <param name="Model">Nom du modèle.</param>
/// <param name="Card">Carte graphique utilisée, ou <see langword="null"/> si le processeur fait tout.</param>
/// <param name="Layers">Couches confiées à la carte.</param>
/// <param name="AllLayers">Couches du modèle.</param>
public sealed record ModelPlacement(string Model, string? Card, int Layers, int AllLayers);

public enum ModelProblem
{
    InternetClosed,
    FolderUnusable,
    NotEnoughSpace,
    Corrupted,
}

public sealed class ModelException(ModelProblem problem, Exception? inner = null) : Exception(problem.ToString(), inner)
{
    public ModelProblem Problem => problem;
}

/// <summary>Fichiers de modèles sur le disque. Implémenté par le module des fichiers.</summary>
public interface IModelFiles
{
    string DefaultFolder { get; }

    /// <returns>
    /// Modèles GGUF lisibles du dossier et de ses sous-dossiers, dans l'ordre alphabétique, comme « éditeur/modèle.gguf ».
    /// Vide si le dossier est absent.
    /// </returns>
    IReadOnlyList<string> List(string folder);

    /// <returns>Chemin du modèle, ou <see langword="null"/> s'il est absent.</returns>
    string? Find(string folder, string name);

    /// <summary>Télécharge ou reprend un modèle. Il n'apparaît dans la liste qu'une fois son empreinte vérifiée.</summary>
    Task SaveAsync(
        string folder, CatalogModel model, IModelSource source, IProgress<double>? progress, CancellationToken cancellationToken = default);
}

/// <summary>Téléchargement d'un modèle. Implémenté par le module réseau.</summary>
public interface IModelSource
{
    /// <param name="model">Modèle à télécharger.</param>
    /// <param name="offset">Octets déjà reçus.</param>
    /// <param name="cancellationToken">Arrête la demande.</param>
    /// <returns>Suite du fichier, à partir de cette position.</returns>
    Task<Stream> OpenAsync(CatalogModel model, long offset, CancellationToken cancellationToken = default);
}

/// <summary>Modèles de l'IA intégrée : dossier, conseil et téléchargement.</summary>
public sealed class ModelLibrary(IModelFiles files, IModelSource source, AppSettings settings)
{
    /// <summary>Seuls les modèles essayés avec l'application y figurent, du plus petit au plus grand.</summary>
    public static IReadOnlyList<CatalogModel> Catalog { get; } =
    [
        Create("Qwen3.5 4B", "unsloth/Qwen3.5-4B-GGUF", "e87f176479d0855a907a41277aca2f8ee7a09523", "Qwen3.5-4B-Q4_K_M.gguf",
            2_740_937_888, "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4", 8),
        Create("Qwen3.5 9B", "unsloth/Qwen3.5-9B-GGUF", "3885219b6810b007914f3a7950a8d1b469d598a5", "Qwen3.5-9B-Q4_K_M.gguf",
            5_680_522_464, "03b74727a860a56338e042c4420bb3f04b2fec5734175f4cb9fa853daf52b7e8", 16),
    ];

    /// <summary>Mémoire de cet ordinateur, en gibioctets.</summary>
    public static int Memory { get; } = (int)Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (double)(1L << 30));

    /// <summary>Dernier chargement depuis le lancement, ou <see langword="null"/> avant la première question.</summary>
    public ModelPlacement? LastPlacement { get; set; }

    public string Folder => settings.ModelFolder ?? files.DefaultFolder;

    /// <returns>Modèle conseillé, ou <see langword="null"/> si la mémoire est trop petite.</returns>
    public static CatalogModel? Recommend(int memory) =>

        // Un ordinateur de 16 Go en annonce souvent un peu moins.
        Catalog.LastOrDefault(model => memory + 1 >= model.MinMemory);

    public IReadOnlyList<string> List() => files.List(Folder);

    public string? Find(string name) => files.Find(Folder, name);

    public void MoveTo(string folder) => settings.ModelFolder = folder;

    public Task DownloadAsync(CatalogModel model, IProgress<double>? progress, CancellationToken cancellationToken = default) =>
        settings.AllowsInternet
            ? files.SaveAsync(Folder, model, source, progress, cancellationToken)
            : throw new ModelException(ModelProblem.InternetClosed);

    private static CatalogModel Create(string name, string repository, string revision, string file, long size, string sha256, int minMemory) => new(
        name,
        file,
        new Uri($"https://huggingface.co/{repository}/resolve/{revision}/{file}"),
        new Uri($"https://huggingface.co/{repository}"),
        size,
        sha256,
        minMemory);
}
