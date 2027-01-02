using System.Globalization;
using System.Text;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Web;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Exchange.Tables;

internal sealed class TableExchange(
    IHardwareStore store,
    IHardwareService hardware,
    IReferenceListStore<Condition> conditions,
    IDatabaseImport database,
    IAttachmentStore files,
    IRecordPdf pdf,
    IPhotoResizer resizer,
    IAuditLog audit) : ITableExchange
{
    private const int MaxFileSize = 20 * 1024 * 1024;
    private const int MaxRows = 10_000;
    private const int MaxIssues = 100;

    /// <summary>Plus grand que l'affichage, pour rester net à l'impression.</summary>
    private const int PhotoSide = 480;

    /// <summary>Une photo de téléphone ouverte occupe près de 50 Mo : pas trop à la fois.</summary>
    private const int PhotosAtOnce = 4;

    // Titres de la colonne « Machine » dans les fichiers écrits par les premières versions.
    private static readonly string[] OldMachineTitles = ["Famille", "Family"];

    public async Task<int> WriteAsync(Stream destination, TableRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(request);
        var (table, leftOut) = await CreateTableAsync(request, cancellationToken);
        await destination.WriteAsync(await Task.Run(() => TableWriter.Write(table, request.Format), cancellationToken), cancellationToken);
        audit.Write(AuditAction.TableExported, request.Texts.Title, request.Format.ToString());
        return leftOut;
    }

    public async Task<int> WriteAllAsync(Stream destination, string title, IReadOnlyList<TableRequest> requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(requests);
        if (requests.Count == 0 || requests.Any(request => request.Format != requests[0].Format) || !TableWriter.CanCombine(requests[0].Format))
        {
            throw new ArgumentException("Ces tableaux ne tiennent pas dans un seul fichier.", nameof(requests));
        }

        var format = requests[0].Format;
        var tables = new List<Table>();
        var total = 0;
        foreach (var request in requests)
        {
            var (table, leftOut) = await CreateTableAsync(request, cancellationToken);
            tables.Add(table);
            total += leftOut;
        }

        await destination.WriteAsync(await Task.Run(() => TableWriter.WriteAll(title, tables, format), cancellationToken), cancellationToken);
        audit.Write(AuditAction.TableExported, title, format.ToString());
        return total;
    }

    private async Task<(Table Table, int LeftOut)> CreateTableAsync(TableRequest request, CancellationToken cancellationToken)
    {
        var context = await CreateContextAsync(request.Texts, cancellationToken);
        var items = (await store.ListAsync(request.Kind, cancellationToken)).Where(item => request.IncludesSold || item.Sale is null).ToList();
        var rows = items
            .Where(item => request.IncludesPersonal || !item.IsPersonal)
            .Select(item => (Draft: HardwareMapper.ToDraft(item), Photo: MainPhotoOf(item)?.StoredName))
            .OrderBy(row => row.Draft.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => row.Draft.Id)
            .ToList();
        var table = await CreateTableAsync(
            request.Texts, request.Columns,
            [.. rows.Select(row => (IReadOnlyList<object?>)[.. request.Columns.Select(column => TableColumns.Read(column, row.Draft, context))])],
            request.WithPhotos ? [.. rows.Select(row => row.Photo)] : [], request.Format, cancellationToken);
        return (table, items.Count - rows.Count);
    }

    public async Task WriteRowsAsync(
        Stream destination, IReadOnlyList<TableRow> rows, IReadOnlyList<TableColumn> columns, TableFormat format, TableTexts texts, bool withPhotos,
        CancellationToken cancellationToken)
    {
        await WriteAsync(
            destination, texts, columns, [.. rows.Select(row => (IReadOnlyList<object?>)[.. columns.Select(column => row.Cells[column])])],
            withPhotos ? [.. rows.Select(row => row.MainPhoto)] : [], format, cancellationToken);
        audit.Write(AuditAction.TableExported, texts.Title, format.ToString());
    }

    public async Task<IReadOnlyList<TableRow>> ListAsync(
        HardwareKind kind, HardwareFilter filter, bool includesSold, TableTexts texts, CancellationToken cancellationToken)
    {
        var context = await CreateContextAsync(texts, cancellationToken);
        return RowsOf(
            kind, await store.ListAsync(kind, cancellationToken), await hardware.FindAsync(kind, filter, cancellationToken), includesSold, context);
    }

    internal static IReadOnlyList<TableRow> RowsOf(
        HardwareKind kind, IEnumerable<HardwareItem> items, IReadOnlyList<HardwareSummary> chosen, bool includesSold, CellContext context)
    {
        var drafts = items.ToDictionary(item => item.Id, item => (Draft: HardwareMapper.ToDraft(item), Photo: MainPhotoOf(item)));
        var columns = TableColumns.For(kind);
        return [.. chosen
            .Where(found => (includesSold || !found.IsSold) && drafts.ContainsKey(found.Id))
            .Select(found => new TableRow(
                found.Id, columns.ToDictionary(column => column, column => TableColumns.Read(column, drafts[found.Id].Draft, context)),
                drafts[found.Id].Photo?.StoredName, drafts[found.Id].Photo?.Id, found.IsPersonal))];
    }

    private static Attachment? MainPhotoOf(HardwareItem item) => item.Attachments
        .Where(file => file.Kind == AttachmentKind.Photo).OrderByDescending(file => file.IsMain).ThenBy(file => file.Order).FirstOrDefault();

    public Task<byte[]?> ReadPhotoAsync(TableRow row, int maxSide, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.MainPhoto is { } photo && files.FindPath(photo) is { } path
            ? Task.Run(() => resizer.ToJpeg(path, maxSide)?.Content, cancellationToken)
            : Task.FromResult<byte[]?>(null);
    }

    public async Task WriteRecordAsync(Stream destination, RecordRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(request);
        var context = await CreateContextAsync(request.Texts, cancellationToken);
        var item = await store.FindAsync(request.Id, cancellationToken) ?? throw new InvalidOperationException("Cette fiche n'existe plus.");
        if (item.IsPersonal && request.WithoutPersonalData)
        {
            throw new InvalidOperationException("Toute cette fiche est personnelle.");
        }

        var draft = HardwareMapper.ToDraft(item);
        if (request.Format is TableFormat.Html or TableFormat.Pdf or TableFormat.Text)
        {
            var photos = request.WithoutPersonalData || request.Format == TableFormat.Text
                ? []
                : item.Attachments.Where(file => file.Kind == AttachmentKind.Photo).OrderByDescending(file => file.IsMain).ThenBy(file => file.Order)
                    .Select(file => (Path: files.FindPath(file.StoredName), file.Caption))
                    .Where(photo => photo.Path is not null)
                    .Select(photo => new RecordPhoto(photo.Path!, photo.Caption))
                    .ToList();
            var content = await Task.Run(() => RecordExport.Write(draft, request, context, photos, pdf), cancellationToken);
            await destination.WriteAsync(content, cancellationToken);
            audit.Write(AuditAction.RecordExported, draft.Name, request.Format.ToString());
            return;
        }

        var columns = TableColumns.For(draft.Kind)
            .Where(column => !request.WithoutPersonalData || TableColumns.GroupOf(column) is null).ToList();
        await WriteAsync(
            destination, request.Texts, columns, [[.. columns.Select(column => TableColumns.Read(column, draft, context))]],
            request.WithoutPersonalData ? [] : [MainPhotoOf(item)?.StoredName], request.Format, cancellationToken);
        audit.Write(AuditAction.RecordExported, draft.Name, request.Format.ToString());
    }

    public Task WriteTemplateAsync(
        Stream destination, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken) =>
        WriteAsync(
            destination, texts, [.. TableColumns.For(kind).Where(TableColumns.CanImport)], [], [], TableFormat.Csv, cancellationToken);

    public async Task<TableContent> ReadAsync(
        Stream source, HardwareKind kind, TableTexts texts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(texts);
        var lines = CsvFormat.Read(await ReadTextAsync(source, cancellationToken), MaxRows + 1);
        if (lines.Count < 2)
        {
            throw new TableRejectedException(TableFileProblem.NoRows);
        }

        var known = TableColumns.For(kind).Where(TableColumns.CanImport)
            .ToDictionary(column => ReferenceEntry.Normalize(texts.Columns[column]));
        foreach (var title in known.ContainsValue(TableColumn.Family) ? OldMachineTitles : [])
        {
            known.TryAdd(ReferenceEntry.Normalize(title), TableColumn.Family);
        }

        var headers = lines[0].Cells;
        var columns = headers
            .Select(header => known.TryGetValue(ReferenceEntry.Normalize(header), out var column) ? column : (TableColumn?)null)
            .ToList();
        if (!columns.Contains(TableColumn.Name))
        {
            throw new TableRejectedException(TableFileProblem.NoNameColumn);
        }

        if (columns.OfType<TableColumn>().GroupBy(column => column).Any(group => group.Count() > 1))
        {
            throw new TableRejectedException(TableFileProblem.RepeatedColumn);
        }

        var context = await CreateContextAsync(texts, cancellationToken);
        var models = (await hardware.GetKnownModelsAsync(kind, cancellationToken))
            .DistinctBy(model => model.Template.ModelKey)
            .ToDictionary(model => model.Template.ModelKey, model => model.Template);
        var rows = new List<HardwareDraft>();
        var issues = new List<TableIssue>();
        foreach (var (line, cells) in lines.Skip(1).TakeWhile(_ => issues.Count < MaxIssues))
        {
            var draft = ReadRow(kind, line, columns, cells, context, issues);
            var key = draft.ModelKey;
            draft = models[key] = KeepKnownSheet(draft, models.GetValueOrDefault(key));
            issues.AddRange(HardwareValidator.Validate(draft).Select(problem => new TableIssue(line, null, null, problem)));
            if (draft.Sale is { } sale && sale.SoldOn == default)
            {
                issues.Add(new TableIssue(line, TableColumn.SoldOn, null, DraftProblem.InvalidSale));
            }

            rows.Add(draft);
        }

        return new TableContent(
            rows, issues, [.. headers.Where((header, index) => columns[index] is null && !string.IsNullOrWhiteSpace(header))]);
    }

    public async Task ImportAsync(TableContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Issues.Count > 0)
        {
            throw new InvalidOperationException("Le tableau contient des erreurs.");
        }

        await database.BackUpAsync(cancellationToken);
        var created = new List<Guid>();
        try
        {
            foreach (var draft in content.Rows)
            {
                var result = await hardware.SaveAsync(draft, createMissingEntries: true, cancellationToken);
                created.Add(result.Id ?? throw new InvalidOperationException("Une ligne vérifiée est refusée."));
            }

            audit.Write(AuditAction.TableImported, null, created.Count.ToString(CultureInfo.InvariantCulture));
        }
        catch
        {
            foreach (var id in created)
            {
                await hardware.DeleteAsync(id, CancellationToken.None);
            }

            throw;
        }
    }

    private static HardwareDraft ReadRow(
        HardwareKind kind, int line, List<TableColumn?> columns, List<string> cells, CellContext context, List<TableIssue> issues)
    {
        var draft = new HardwareDraft { Kind = kind };
        for (var index = 0; index < Math.Min(columns.Count, cells.Count); index++)
        {
            var text = cells[index].Trim();
            if (columns[index] is not { } column || text.Length == 0)
            {
                continue;
            }

            try
            {
                draft = TableColumns.Apply(column, draft, text, context);
            }
            catch (FormatException)
            {
                issues.Add(new TableIssue(line, column, text, null));
            }
        }

        return TableColumns.Complete(draft);
    }

    /// <summary>La fiche technique est partagée : une cellule vide ne doit pas effacer ce que la collection sait déjà.</summary>
    private static HardwareDraft KeepKnownSheet(HardwareDraft draft, HardwareDraft? known) => known is null ? draft : draft with
    {
        Year = draft.Year ?? known.Year,
        Family = draft.Family ?? known.Family,
        Category = draft.Category ?? known.Category,
        PeripheralType = draft.PeripheralType ?? known.PeripheralType,
        SoftwareType = draft.SoftwareType ?? known.SoftwareType,
        SoftwareGenre = draft.SoftwareGenre ?? known.SoftwareGenre,
        Authors = draft.Authors ?? known.Authors,
        PageCount = draft.PageCount ?? known.PageCount,
        Dimensions = draft.Dimensions ?? known.Dimensions,
        Connector = draft.Connector ?? known.Connector,
        Processor = draft.Processor ?? known.Processor,
        Memory = draft.Memory ?? known.Memory,
        Display = draft.Display ?? known.Display,
        Sound = draft.Sound ?? known.Sound,
        Ports = draft.Ports ?? known.Ports,
        BuiltInLanguage = draft.BuiltInLanguage ?? known.BuiltInLanguage,
        Specs = draft.Specs.Count > 0 ? draft.Specs : known.Specs,
        Compatibilities = draft.Compatibilities.Count > 0 ? draft.Compatibilities : known.Compatibilities,
    };

    /// <param name="destination">Fichier.</param>
    /// <param name="texts">Textes du fichier.</param>
    /// <param name="columns">Colonnes.</param>
    /// <param name="rows">Lignes.</param>
    /// <param name="photos">Photo de chaque ligne, ou une liste vide.</param>
    /// <param name="format">Format.</param>
    /// <param name="cancellationToken">Annulation.</param>
    private async Task WriteAsync(
        Stream destination,
        TableTexts texts,
        IReadOnlyList<TableColumn> columns,
        IReadOnlyList<IReadOnlyList<object?>> rows,
        IReadOnlyList<string?> photos,
        TableFormat format,
        CancellationToken cancellationToken)
    {
        var table = await CreateTableAsync(texts, columns, rows, photos, format, cancellationToken);
        await destination.WriteAsync(await Task.Run(() => TableWriter.Write(table, format), cancellationToken), cancellationToken);
    }

    private async Task<Table> CreateTableAsync(
        TableTexts texts,
        IReadOnlyList<TableColumn> columns,
        IReadOnlyList<IReadOnlyList<object?>> rows,
        IReadOnlyList<string?> photos,
        TableFormat format,
        CancellationToken cancellationToken)
    {
        var table = new Table(texts.Title, texts.Language, [.. columns.Select(column => texts.Columns[column])], rows);
        if (format is TableFormat.Excel or TableFormat.OpenDocument or TableFormat.Html && photos.Any(photo => photo is not null))
        {
            var pictures = await ResizeAsync(photos, cancellationToken);
            table = table with
            {
                Headers = [texts.Photo, .. table.Headers],
                Rows = [.. rows.Select((row, index) => (IReadOnlyList<object?>)[pictures[index], .. row])],
            };
        }

        return table;
    }

    /// <summary>Redessine chaque photo : le lieu de prise de vue caché dans le fichier d'origine n'est pas exporté.</summary>
    private async Task<ResizedPhoto?[]> ResizeAsync(IReadOnlyList<string?> photos, CancellationToken cancellationToken)
    {
        var resized = new ResizedPhoto?[photos.Count];
        var options = new ParallelOptions { MaxDegreeOfParallelism = PhotosAtOnce, CancellationToken = cancellationToken };
        await Parallel.ForAsync(0, photos.Count, options, (index, _) =>
        {
            resized[index] = photos[index] is { } name && files.FindPath(name) is { } path ? resizer.ToJpeg(path, PhotoSide) : null;
            return ValueTask.CompletedTask;
        });
        return resized;
    }

    private async Task<CellContext> CreateContextAsync(TableTexts texts, CancellationToken cancellationToken) =>
        CellContext.Create(texts, await conditions.ListAsync(cancellationToken));

    private static async Task<string> ReadTextAsync(Stream source, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        var buffer = new byte[81_920];
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (content.Length + read > MaxFileSize)
            {
                throw new TableRejectedException(TableFileProblem.TooLarge);
            }

            content.Write(buffer, 0, read);
        }

        var bytes = content.ToArray();
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            // Un ancien Excel enregistre les accents dans l'alphabet de l'Europe de l'Ouest.
            return Encoding.Latin1.GetString(bytes);
        }
    }
}
