using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace RetroDeepInventory.Domain;

/// <summary>Entrée nommée d'une liste modifiable par l'utilisateur : famille, catégorie, etc.</summary>
public abstract class ReferenceEntry
{
    public const int MaxNameLength = 100;

    protected ReferenceEntry(string name)
    {
        Id = Guid.CreateVersion7();
        Rename(name);
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    /// <summary>Forme comparable du nom, unique dans sa liste. SQLite ignore la casse des lettres accentuées.</summary>
    public string NormalizedName { get; private set; }

    [MemberNotNull(nameof(Name), nameof(NormalizedName))]
    public void Rename(string name)
    {
        if (!IsValidName(name))
        {
            throw new ArgumentException("Le nom est vide, trop long ou contient des caractères de contrôle.", nameof(name));
        }

        Name = name.Trim();
        NormalizedName = Normalize(name);
    }

    public static bool IsValidName([NotNullWhen(true)] string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.Trim().Length <= MaxNameLength
        && !name.Trim().Any(char.IsControl);

    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
