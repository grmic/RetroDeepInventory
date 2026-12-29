using RetroDeepInventory.Application.Lookup;
using RetroDeepInventory.Web.Editing;

namespace RetroDeepInventory.Web.Ai;

/// <summary>
/// Demande longue faite par un compte. Une page sans script ne peut pas attendre une minute : la demande continue
/// sur le serveur, et une page d'attente se recharge jusqu'à sa fin.
/// </summary>
/// <param name="accountId">Seul ce compte voit la demande.</param>
/// <param name="returnAddress">Page d'où vient la demande.</param>
internal sealed class AiRequest(Guid accountId, string returnAddress)
{
    public const string Key = "demande";
    private volatile string _step = "Fill_Thinking";
    private volatile string _answer = string.Empty;

    public Guid Id { get; } = Guid.NewGuid();

    public Guid AccountId => accountId;

    public CancellationTokenSource Stop { get; } = new();

    public Task Work { get; set; } = Task.CompletedTask;

    public long StartedAt { get; } = Environment.TickCount64;

    public DateTime? EndedAt { get; set; }

    /// <summary>Clé du texte qui dit où en est la demande.</summary>
    public string Step { get => _step; set => _step = value; }

    /// <summary>Début de la réponse, pendant qu'elle arrive.</summary>
    public string Answer { get => _answer; set => _answer = value; }

    /// <summary>Phrase ou question de la personne.</summary>
    public string? Question { get; init; }

    /// <summary>Fiche pas encore enregistrée, rendue telle quelle à la fin.</summary>
    public FormValues? Values { get; init; }

    public FactFinding? Finding { get; set; }

    /// <summary>La question a sa réponse : elle ne revient pas dans la zone de saisie.</summary>
    public bool IsAnswered { get; set; }

    /// <summary>Message à montrer sur la page suivante.</summary>
    public string? Message { get; set; }

    /// <summary>Page à ouvrir à la fin.</summary>
    public string Next { get; set; } = string.Empty;

    /// <summary>Ramène à la page d'origine, qui relit cette demande pour ne rien perdre de la saisie.</summary>
    public void GoBack(string? message)
    {
        Message = message;
        Next = $"{returnAddress}{(returnAddress.Contains('?', StringComparison.Ordinal) ? '&' : '?')}{Key}={Id}";
    }
}
