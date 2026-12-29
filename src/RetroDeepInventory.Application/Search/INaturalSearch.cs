using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Search;

/// <summary>Traduit une phrase en filtres. L'IA propose, l'application vérifie et cherche elle-même dans la base.</summary>
public interface INaturalSearch
{
    /// <param name="kind">Partie de la collection.</param>
    /// <param name="sentence">Phrase de la personne.</param>
    /// <param name="server">Serveur et modèle choisis.</param>
    /// <param name="usesPersonalData">Sans cela, la phrase n'est pas comparée aux emplacements ni aux prêts, qui sont des données personnelles.</param>
    /// <param name="cancellationToken">Arrête la demande.</param>
    /// <returns>Filtres compris, ou <see cref="HardwareFilter.Empty"/> si aucun n'est sûr.</returns>
    Task<HardwareFilter> UnderstandAsync(
        HardwareKind kind, string sentence, AiServer server, bool usesPersonalData = true, CancellationToken cancellationToken = default);
}
