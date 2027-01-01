using RetroDeepInventory.Application.Chat;
using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Presentation;

/// <summary>Textes des recherches sur Internet et des demandes à l'IA.</summary>
public static class LookupLabels
{
    public static string LabelOf(FactField field, HardwareKind kind) => Texts.Get(field switch
    {
        FactField.Manufacturer => kind == HardwareKind.Software ? "Software_Publisher" : "Hardware_Manufacturer",
        FactField.Year => "Hardware_Year",
        FactField.Family => "Hardware_Family",
        FactField.Category => "Hardware_Category",
        FactField.PeripheralType or FactField.SoftwareType => "Table_Type",
        FactField.SoftwareGenre => "Software_Genre",
        FactField.Connector => "Hardware_Connector",
        FactField.Processor => "Hardware_Processor",
        FactField.Memory => "Hardware_Memory",
        FactField.Display => "Hardware_Display",
        FactField.Sound => "Hardware_Sound",
        FactField.BuiltInLanguage => "Hardware_Language",
        FactField.Ports => "Hardware_Ports",
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    });

    /// <summary>Page où créer une clé gratuite.</summary>
    public static Uri SearchSite { get; } = new("https://app.tavily.com");

    public static string SearchStatus(bool hasKey) => Texts.Get(hasKey ? "WebSearch_HasKey" : "WebSearch_NoKey");

    public static string Describe(SearchCredits credits) => credits is { Used: { } used, Limit: { } limit }
        ? Texts.Format("WebSearch_Credits", used, limit)
        : Texts.Get("WebSearch_Accepted");

    /// <summary>Panne de la recherche sur Internet, ou de la vérification de sa clé.</summary>
    public static string DescribeSearch(LookupProblem? problem) => Texts.Get(problem switch
    {
        LookupProblem.RefusedKey => "WebSearch_RefusedKey",
        LookupProblem.NoCredit => "WebSearch_NoCredit",
        LookupProblem.InternetClosed => "WebSearch_InternetClosed",
        LookupProblem.TooManyRequests => "WebSearch_TooManyRequests",
        _ => "WebSearch_Failed",
    });

    /// <summary>Dit après une réponse si une recherche est partie, et avec quels mots.</summary>
    public static string? Describe(SearchReport? search) => search switch
    {
        null => null,
        { Problem: { } problem } => DescribeSearch(problem),
        { Words: null } => Texts.Get("WebSearch_NotNeeded"),
        { PageCount: 0 } => Texts.Format("WebSearch_NoPage", search.Words),
        _ => Texts.Format("WebSearch_Done", search.Words),
    };

    /// <summary>Dit d'où viennent les valeurs proposées par l'IA.</summary>
    public static string DescribeAi(FactFinding found)
    {
        ArgumentNullException.ThrowIfNull(found);
        var origin = Texts.Get(found.Sheet is { IsUnknown: true } ? "Fill_Unknown"
            : found.Sheet is { IsOnlyFromPhoto: true } ? "Fill_FromPhoto"
            : found.Page is not null ? "Fill_FromArticle"
            : found.Sources.Count > 0 ? "Fill_FromPages"
            : found.Sheet is { IsUncertain: true } ? "Fill_Uncertain"
            : "Fill_FromMemory");
        var photo = found.Photo switch
        {
            PhotoReading.NotSent => null,
            PhotoReading.Read => Texts.Get("Fill_PhotoRead"),
            PhotoReading.Empty => Texts.Get("Fill_PhotoEmpty"),
            PhotoReading.Unsupported => Texts.Get("Fill_PhotoUnsupported"),
            _ => Texts.Get("Fill_PhotoFailed"),
        };
        return string.Join(' ', new[] { found.SearchProblem is { } problem ? DescribeSearch(problem) : null, photo, origin }.Where(text => text is not null));
    }

    /// <summary>Nom d'une photo dans une liste.</summary>
    public static string PhotoName(string? caption, string fileName) => string.IsNullOrWhiteSpace(caption) ? fileName : caption;

    /// <summary>Texte de l'étape en cours d'une question à l'IA.</summary>
    public static string KeyOf(ChatStep step) => step switch
    {
        ChatStep.CheckingTopic => "Chat_Checking",
        ChatStep.ReadingArticle => "Chat_ReadingArticle",
        ChatStep.CheckingArticle => "Chat_CheckingArticle",
        ChatStep.SearchingWeb => "Chat_SearchingWeb",
        _ => "Chat_Answering",
    };

    public static string Describe(LookupProblem? problem, bool isAi) => Texts.Get(problem switch
    {
        LookupProblem.TooManyRequests => "Fill_TooManyRequests",
        LookupProblem.UnusableModel => "Ai_UnusableModel",
        LookupProblem.Unreachable => isAi ? "Ai_Unreachable" : "Fill_Unreachable",
        _ => isAi ? "Ai_BadAnswer" : "Fill_BadAnswer",
    });
}
