using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search;

/// <summary>Traduit une phrase en filtres. L'IA propose, l'application vérifie et cherche elle-même dans la base.</summary>
public interface INaturalSearch
{
    /// <returns>Filtres compris, ou <see cref="HardwareFilter.Empty"/> si aucun n'est sûr.</returns>
    Task<HardwareFilter> UnderstandAsync(
        HardwareKind kind, string sentence, AiServer server, CancellationToken cancellationToken = default);
}
