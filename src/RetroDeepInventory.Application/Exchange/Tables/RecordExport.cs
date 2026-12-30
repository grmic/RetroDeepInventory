using System.Globalization;
using System.Text;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange.Tables;

/// <summary>Titres des listes d'une fiche, en plus de ceux des colonnes.</summary>
public enum RecordText
{
    Faults,
    FaultDate,
    FaultProblem,
    FaultAttempts,
    FaultSolution,
    FaultResolved,
    Upkeeps,
    UpkeepTask,
    PlannedOn,
    DoneOn,
    Storages,
    StorageType,
    StorageInterface,
    StorageCapacity,
    Accessories,
    AccessoryName,
    Quantity,
    Present,
    Condition,
    Function,
    Characteristics,
    UsedWith,
    Note,
    Loans,
    Borrower,
    Purpose,
    Place,
    Contact,
    LentOn,
    DueOn,
    ReturnedOn,
    ConditionBefore,
    ConditionAfter,
    Estimates,
    Date,
    Low,
    High,
    Currency,
    Country,
    Source,
    Photos,
    Documents,
    SaleContact,
    SaleNote,
}

public sealed record RecordRequest(
    Guid Id, TableFormat Format, bool WithoutPersonalData, TableTexts Texts, IReadOnlyDictionary<RecordText, string> RecordTexts);

/// <summary>Écrit une fiche complète, avec ses listes et ses photos, en page HTML, en PDF ou en texte.</summary>
internal static class RecordExport
{
    /// <summary>Au-delà, un navigateur ouvre mal la page : les photos suivantes sont seulement nommées.</summary>
    private const long MaxPhotosSize = 100 * 1024 * 1024;

    /// <summary>Colonnes remplacées par une liste complète.</summary>
    private static readonly TableColumn[] Detailed =
    [
        TableColumn.Storage, TableColumn.Accessories, TableColumn.Upkeep, TableColumn.LentTo, TableColumn.EstimateDate, TableColumn.EstimateLow, TableColumn.EstimateHigh,
        TableColumn.EstimateCurrency,
    ];

    private sealed record Section(string Title, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows);

    public static byte[] Write(HardwareDraft draft, RecordRequest request, CellContext context, IReadOnlyList<RecordPhoto> photos, IRecordPdf pdf)
    {
        var (title, fields, sections) = Collect(draft, request, context);
        return request.Format == TableFormat.Pdf
            ? pdf.Write(Describe(draft, request, context, photos))
            : TableWriter.Encode(request.Format == TableFormat.Html
                ? WriteHtml(title, request, fields, sections, photos)
                : WriteText(title, fields, sections));
    }

    public static RecordDocument Describe(HardwareDraft draft, RecordRequest request, CellContext context, IReadOnlyList<RecordPhoto> photos)
    {
        var (title, fields, sections) = Collect(draft, request, context);
        return new RecordDocument(
            title,
            [.. fields.Select(field => new RecordField(field.Label, TableWriter.Shown(field.Value)!))],
            [.. sections.Select(section => new RecordList(section.Title, [.. section.Rows.Select(row => ToFields(section.Headers, row))]))],
            request.RecordTexts[RecordText.Photos],
            photos);
    }

    private static (string Title, List<(string Label, object? Value)> Fields, List<Section> Sections) Collect(
        HardwareDraft draft, RecordRequest request, CellContext context)
    {
        var fields = TableColumns.For(draft.Kind)
            .Where(column => !Detailed.Contains(column) && (!request.WithoutPersonalData || TableColumns.GroupOf(column) is null))
            .Select(column => (Label: request.Texts.Columns[column], Value: TableColumns.Read(column, draft, context)))
            .ToList();
        if (!request.WithoutPersonalData)
        {
            fields.Add((request.RecordTexts[RecordText.SaleContact], draft.Sale?.Contact));
            fields.Add((request.RecordTexts[RecordText.SaleNote], draft.Sale?.Note));
        }

        fields.RemoveAll(field => field.Value is null);
        var sections = Sections(draft, request, context).Where(section => section.Rows.Count > 0).ToList();
        return (draft.Name ?? string.Empty, fields, sections);
    }

    private static IReadOnlyList<RecordField> ToFields(IReadOnlyList<string> headers, IReadOnlyList<object?> row) =>
        [.. headers.Zip(row).Where(cell => cell.Second is not null).Select(cell => new RecordField(cell.First, TableWriter.Shown(cell.Second)!))];

    private static IEnumerable<Section> Sections(HardwareDraft draft, RecordRequest request, CellContext context)
    {
        var texts = request.RecordTexts;
        string? State(Guid? id) => id is { } known ? context.ConditionNames.GetValueOrDefault(known) : null;
        string Answer(bool value) => value ? context.Texts.Yes : context.Texts.No;
        Section Create(RecordText title, RecordText[] headers, IEnumerable<object?[]> rows) =>
            new(texts[title], [.. headers.Select(header => texts[header])], [.. rows]);

        yield return Create(
            RecordText.Storages,
            [RecordText.StorageType, RecordText.StorageInterface, RecordText.StorageCapacity],
            draft.Storages.Select(row => new object?[] { row.Type, row.Interface, row.Capacity }));
        var accessories = draft.Accessories.Select(row => new object?[]
        {
            row.Name, row.Quantity, Answer(row.IsPresent), State(row.ConditionId), row.Function, row.Characteristics, row.UsedWith, row.Note,
        });
        RecordText[] accessoryHeaders =
        [
            RecordText.AccessoryName, RecordText.Quantity, RecordText.Present, RecordText.Condition, RecordText.Function,
            RecordText.Characteristics, RecordText.UsedWith, RecordText.Note,
        ];
        if (request.WithoutPersonalData)
        {
            yield return Create(RecordText.Accessories, accessoryHeaders[..^1], accessories.Select(row => row[..^1]));
            yield break;
        }

        yield return Create(RecordText.Accessories, accessoryHeaders, accessories);
        yield return Create(
            RecordText.Faults,
            [RecordText.FaultDate, RecordText.FaultProblem, RecordText.FaultAttempts, RecordText.FaultSolution, RecordText.FaultResolved],
            draft.Faults.Select(row => new object?[] { row.Date, row.Problem, row.Attempts, row.Solution, Answer(row.IsResolved) }));
        yield return Create(
            RecordText.Upkeeps,
            [RecordText.UpkeepTask, RecordText.PlannedOn, RecordText.DoneOn, RecordText.Note],
            draft.Upkeeps.Select(row => new object?[] { row.Task, row.PlannedOn, row.DoneOn, row.Note }));
        yield return Create(
            RecordText.Loans,
            [
                RecordText.Borrower, RecordText.Purpose, RecordText.Place, RecordText.Contact, RecordText.LentOn, RecordText.DueOn,
                RecordText.ReturnedOn, RecordText.ConditionBefore, RecordText.ConditionAfter, RecordText.Note,
            ],
            draft.Loans.Select(row => new object?[]
            {
                row.Borrower, row.Purpose, row.Place, row.Contact, row.LentOn, row.DueOn, row.ReturnedOn, State(row.ConditionBeforeId),
                State(row.ConditionAfterId), row.Note,
            }));
        yield return Create(
            RecordText.Estimates,
            [RecordText.Date, RecordText.Low, RecordText.High, RecordText.Currency, RecordText.Country, RecordText.Source, RecordText.Note],
            draft.Estimates.Select(row => new object?[] { row.Date, row.Low, row.High, row.Currency, row.Country, row.Source, row.Note }));
        foreach (var (title, kind) in new[] { (RecordText.Photos, AttachmentKind.Photo), (RecordText.Documents, AttachmentKind.Document) })
        {
            // Dans la page HTML et le PDF, les photos sont montrées, pas nommées.
            if (kind == AttachmentKind.Document || request.Format == TableFormat.Text)
            {
                yield return new Section(
                    texts[title],
                    [texts[title], texts[RecordText.Note]],
                    [.. draft.Attachments.Where(file => file.Kind == kind).Select(file => new object?[] { file.FileName, file.Caption })]);
            }
        }
    }

    private static string WriteText(string title, List<(string Label, object? Value)> fields, List<Section> sections)
    {
        var output = new StringBuilder().AppendLine(title).AppendLine(new string('=', title.Length)).AppendLine();
        void WriteField(string label, object? value) =>
            output.Append(label).Append(" : ").AppendLine(TableWriter.Plain(value)!.ReplaceLineEndings("\n    "));

        foreach (var (label, value) in fields)
        {
            WriteField(label, value);
        }

        foreach (var section in sections)
        {
            output.AppendLine().AppendLine(section.Title).AppendLine(new string('-', section.Title.Length));
            foreach (var row in section.Rows)
            {
                foreach (var (header, value) in section.Headers.Zip(row).Where(cell => cell.Second is not null))
                {
                    WriteField(header, value);
                }

                output.AppendLine();
            }
        }

        return output.ToString();
    }

    private static string WriteHtml(
        string title, RecordRequest request, List<(string Label, object? Value)> fields, List<Section> sections, IReadOnlyList<RecordPhoto> photos)
    {
        var body = new StringBuilder("<table><tbody>\n");
        foreach (var (label, value) in fields)
        {
            body.Append(CultureInfo.InvariantCulture, $"<tr><th scope=\"row\">{TableWriter.Html(label)}</th><td>{TableWriter.Html(TableWriter.Shown(value))}</td></tr>\n");
        }

        body.Append("</tbody></table>\n");
        foreach (var section in sections)
        {
            body.Append(CultureInfo.InvariantCulture, $"<h2>{TableWriter.Html(section.Title)}</h2>\n");
            TableWriter.AppendHtmlTable(body, section.Headers, section.Rows);
        }

        if (photos.Count > 0)
        {
            body.Append(CultureInfo.InvariantCulture, $"<h2>{TableWriter.Html(request.RecordTexts[RecordText.Photos])}</h2>\n");
        }

        long total = 0;
        foreach (var photo in photos)
        {
            total += new FileInfo(photo.Path).Length;
            if (total > MaxPhotosSize)
            {
                break;
            }

            var type = Path.GetExtension(photo.Path) switch
            {
                ".png" => "png",
                ".webp" => "webp",
                _ => "jpeg",
            };
            body.Append(CultureInfo.InvariantCulture, $"<figure><img alt=\"{TableWriter.Html(photo.Caption)}\" src=\"data:image/{type};base64,")
                .Append(Convert.ToBase64String(File.ReadAllBytes(photo.Path)))
                .Append(CultureInfo.InvariantCulture, $"\"><figcaption>{TableWriter.Html(photo.Caption)}</figcaption></figure>\n");
        }

        return TableWriter.HtmlPage(title, request.Texts.Language, body);
    }
}
