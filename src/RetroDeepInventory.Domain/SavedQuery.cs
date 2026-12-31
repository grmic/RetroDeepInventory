using System.Diagnostics.CodeAnalysis;

namespace RetroDeepInventory.Domain;

/// <summary>Requête gardée par l'utilisateur sous un nom. Elle peut citer une personne, un lieu ou un prix.</summary>
[PersonalData(PersonalData.FreeTexts)]
public sealed class SavedQuery : ReferenceEntry
{
    public const int MaxQueryLength = 1000;

    public SavedQuery(string name, string query)
        : base(name) => Change(query);

    /// <summary>Forme commune à toutes les langues, sans « ? » : « machine:MSX and not estimate ».</summary>
    public string Query { get; private set; }

    [MemberNotNull(nameof(Query))]
    public void Change(string query)
    {
        if (!IsValidQuery(query))
        {
            throw new ArgumentException("La requête est vide, trop longue ou contient des caractères de contrôle.", nameof(query));
        }

        Query = query;
    }

    public static bool IsValidQuery([NotNullWhen(true)] string? query) =>
        !string.IsNullOrWhiteSpace(query) && query.Length <= MaxQueryLength && !query.Any(char.IsControl);
}
