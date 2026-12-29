using System.Globalization;
using System.Runtime.InteropServices;
using LLama;
using LLama.Common;
using LLama.Native;

namespace RetroDeepInventory.EmbeddedAi;

/// <summary>Part d'un modèle confiée à la carte graphique, avec Vulkan. Sur un Mac Silicon, Metal reçoit tout le modèle.</summary>
internal static partial class GraphicsCard
{
    /// <summary>Plus de couches qu'aucun modèle n'en a : tout va sur la carte.</summary>
    public const int AllLayers = 999;

    // Les calculs et l'écran ont aussi besoin de la mémoire de la carte.
    private const long Reserve = 1L << 30;

    // Valeur de ggml pour une carte qui a sa propre mémoire. Une puce intégrée au processeur ne va pas plus vite que lui.
    private const int Dedicated = 1;
    private const int Integrated = 2;

    /// <returns>Mémoire libre des cartes graphiques, en octets. Zéro sans carte ou sans pilote Vulkan.</returns>
    public static long FreeMemory()
    {
        long total = 0;
        for (nuint index = 0; index < NativeApi.ggml_backend_dev_count(); index++)
        {
            var device = NativeApi.ggml_backend_dev_get(index);
            if (ReadKind(device) == Dedicated)
            {
                ReadMemory(device, out var free, out _);
                total += (long)free;
            }
        }

        return total;
    }

    /// <returns>Nom des cartes que llama.cpp utilise : une puce intégrée ne sert que sans autre carte.</returns>
    public static string Name()
    {
        var found = new List<(int Kind, string? Name)>();
        for (nuint index = 0; index < NativeApi.ggml_backend_dev_count(); index++)
        {
            var device = NativeApi.ggml_backend_dev_get(index);
            if (ReadKind(device) is var kind and (Dedicated or Integrated))
            {
                found.Add((kind, Marshal.PtrToStringUTF8(ReadDescription(device))));
            }
        }

        return string.Join(" + ", found.Where(device => device.Kind == found.Min(other => other.Kind)).Select(device => device.Name));
    }

    /// <summary>
    /// Une carte trop remplie devient plus lente que le processeur : seules les couches qui y tiennent y vont.
    /// </summary>
    /// <param name="free">Mémoire libre de la carte, en octets.</param>
    /// <param name="fileSize">Taille du modèle, en octets.</param>
    /// <param name="layers">Nombre de couches du modèle.</param>
    /// <param name="memoryPerLayer">Mémoire de la conversation pour une couche, en octets.</param>
    public static int CountLayers(long free, long fileSize, int layers, long memoryPerLayer)
    {
        // La sortie du modèle compte comme une couche de plus.
        var total = Math.Max(layers, 1) + 1;
        var fitting = Math.Max(free - Reserve, 0) / ((fileSize / total) + memoryPerLayer);
        return fitting >= total ? AllLayers : (int)fitting;
    }

    public static int CountLayers(string path, uint contextSize)
    {
        var free = FreeMemory();
        if (free <= Reserve)
        {
            return 0;
        }

        // Lit seulement l'en-tête du fichier.
        using var header = LLamaWeights.LoadFromFile(new ModelParams(path) { VocabOnly = true, GpuLayerCount = 0 });
        var name = header.Metadata.GetValueOrDefault("general.architecture");
        long Read(string key, long otherwise) =>
            long.TryParse(header.Metadata.GetValueOrDefault($"{name}.{key}"), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
                ? value
                : otherwise;

        var heads = Read("attention.head_count", 32);
        var width = Read("attention.key_length", Read("embedding_length", 4096) / heads);

        // Une clé et une valeur par position, sur deux octets chacune.
        var memoryPerLayer = 2 * 2 * contextSize * width * Read("attention.head_count_kv", Math.Max(heads / 4, 1));
        return CountLayers(free, new FileInfo(path).Length, (int)Read("block_count", 32), memoryPerLayer);
    }

    [LibraryImport("ggml-base", EntryPoint = "ggml_backend_dev_memory")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial void ReadMemory(nint device, out nuint free, out nuint total);

    [LibraryImport("ggml-base", EntryPoint = "ggml_backend_dev_description")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial nint ReadDescription(nint device);

    [LibraryImport("ggml-base", EntryPoint = "ggml_backend_dev_type")]
    [UnmanagedCallConv(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static partial int ReadKind(nint device);
}
