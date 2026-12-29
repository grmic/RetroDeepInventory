using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace RetroDeepInventory.Web.Editing;

/// <summary>Valeurs d'un formulaire, telles que le navigateur les écrit. Une saisie refusée est ainsi affichée de nouveau sans perte.</summary>
internal sealed class FormValues
{
    public const string Checked = "oui";

    /// <summary>Choix d'une liste déroulante qui renvoie au champ de texte placé dessous.</summary>
    public const string Other = "-autre-";
    private readonly Dictionary<string, string> _values = [];

    /// <summary>Un nombre, une date ou un choix lu jusqu'ici n'a pas de sens.</summary>
    public bool HasInvalid { get; private set; }

    public string? this[string key] => _values.GetValueOrDefault(key);

    public static string Key(string list, int row, string name) => $"{list}.{row.ToString(CultureInfo.InvariantCulture)}.{name}";

    public static string OtherKey(string key) => $"{key}-autre";

    public static FormValues From(IFormCollection form)
    {
        var values = new FormValues();
        foreach (var (key, value) in form)
        {
            var text = value == Other ? form[OtherKey(key)] : value;
            values._values[key] = text.ToString().ReplaceLineEndings("\n");
        }

        return values;
    }

    public static string Write(object? value) => value switch
    {
        null or false => string.Empty,
        true => Checked,
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    public void Set(string key, object? value) => _values[key] = Write(value);

    public void SetRows<T>(string list, IReadOnlyList<T> rows, Func<T, IEnumerable<(string Name, object? Value)>> describe)
    {
        for (var row = 0; row < rows.Count; row++)
        {
            foreach (var (name, value) in describe(rows[row]))
            {
                Set(Key(list, row, name), value);
            }
        }
    }

    /// <returns>Dernier numéro de ligne de cette liste, ou -1.</returns>
    public int LastRow(string list) => _values.Keys
        .Select(key => key.Split('.'))
        .Where(parts => parts.Length == 3 && parts[0] == list)
        .Select(parts => int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var row) && row < MaxRow ? row : -1)
        .DefaultIfEmpty(-1).Max();

    public string? Text(string key) => _values.GetValueOrDefault(key)?.Trim() is { Length: > 0 } text ? text : null;

    public bool IsChecked(string key) => Text(key) == Checked;

    public int? Whole(string key) => Read(key, text =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : (int?)null);

    /// <summary>Accepte la virgule : certains claviers de téléphone n'ont pas le point.</summary>
    public decimal? Amount(string key) => Read(key, text =>
        decimal.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number : (decimal?)null);

    public DateOnly? Date(string key) => Read(key, text =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : (DateOnly?)null);

    public Guid? Id(string key) => Read(key, text => Guid.TryParse(text, out var id) ? id : (Guid?)null);

    /// <summary>Au-delà du maximum accepté par une fiche, pour que le contrôle habituel refuse le surplus.</summary>
    private const int MaxRow = 1000;

    private T? Read<T>(string key, Func<string, T?> parse)
        where T : struct
    {
        if (Text(key) is not { } text)
        {
            return null;
        }

        var value = parse(text);
        HasInvalid |= value is null;
        return value;
    }
}
