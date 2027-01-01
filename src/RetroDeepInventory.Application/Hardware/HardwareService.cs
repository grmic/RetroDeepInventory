using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Journals;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Application.Search;
using RetroDeepInventory.Application.Search.Queries;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

internal sealed class HardwareService(
    IHardwareStore store,
    IReferenceListStore<Manufacturer> manufacturers,
    IReferenceListStore<Family> families,
    IReferenceListStore<Category> categories,
    IReferenceListStore<PeripheralType> peripheralTypes,
    IReferenceListStore<SoftwareType> softwareTypes,
    IReferenceListStore<SoftwareGenre> softwareGenres,
    IReferenceListStore<Platform> platforms,
    IReferenceListStore<SoftwareMedium> media,
    IReferenceListStore<WorkType> workTypes,
    IReferenceListStore<OperatingSystemName> operatingSystems,
    IReferenceListStore<Location> locations,
    IReferenceListStore<Condition> conditions,
    IAttachmentStore files,
    IAuditLog audit,
    TimeProvider clock) : IHardwareService, IDisposable
{
    /// <summary>Un long texte, comme une note, n'est pas une valeur à proposer.</summary>
    private const int MaxValueLength = 60;

    // Le logiciel et le serveur web enregistrent dans la même base.
    private readonly SemaphoreSlim _saving = new(1);

    public void Dispose() => _saving.Dispose();

    public Task<IReadOnlyList<HardwareSummary>> SearchAsync(HardwareKind kind, string? text, CancellationToken cancellationToken) =>
        FindAsync(kind, new HardwareFilter { Words = text }, cancellationToken);

    public async Task<IReadOnlyList<HardwareSummary>> FindAsync(
        HardwareKind kind, HardwareFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return Select(await store.ListAsync(kind, cancellationToken), filter, await conditions.ListAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<string>> ListValuesAsync(HardwareKind kind, QueryField field, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(field);
        var items = await store.ListAsync(kind, cancellationToken);
        var context = QueryField.CreateContext(await conditions.ListAsync(cancellationToken));
        return [.. items.SelectMany(item => field.Read(HardwareMapper.ToDraft(item), context)).OfType<string>()
            .Select(text => text.ReplaceLineEndings(" ")).Where(text => text.Length <= MaxValueLength)
            .Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    internal static IReadOnlyList<HardwareSummary> Select(
        IEnumerable<HardwareItem> items, HardwareFilter filter, IReadOnlyList<Condition> conditions)
    {
        var found = items.Where(item => filter.Matches(item) && SearchText.Matches(filter.Words, SearchableTexts(item)));
        if (filter.Query is not { } query)
        {
            return [.. ByName(found.Select(Summarize))];
        }

        var context = QueryField.CreateContext(conditions);
        var drafts = found.Select(item => (Item: item, Draft: HardwareMapper.ToDraft(item)))
            .Where(row => query.Matches(row.Draft, context)).ToDictionary(row => row.Item.Id);
        var summaries = ByName(drafts.Values.Select(row => Summarize(row.Item)));
        return [.. query.Arrange(summaries, summary => drafts[summary.Id].Draft, context)];
    }

    private static IOrderedEnumerable<HardwareSummary> ByName(IEnumerable<HardwareSummary> found) => found
        .OrderBy(summary => summary.Name, StringComparer.CurrentCultureIgnoreCase)
        .ThenBy(summary => summary.Manufacturer, StringComparer.CurrentCultureIgnoreCase)
        .ThenBy(summary => summary.Id);

    public async Task<HardwareDraft?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await store.FindAsync(id, cancellationToken);
        return item is null ? null : WithVersion(HardwareMapper.ToDraft(item));
    }

    public async Task<SaveResult> SaveAsync(
        HardwareDraft draft, bool createMissingEntries, CancellationToken cancellationToken)
    {
        await _saving.WaitAsync(cancellationToken);
        try
        {
            return await SaveAloneAsync(draft, createMissingEntries, cancellationToken);
        }
        finally
        {
            _saving.Release();
        }
    }

    private async Task<SaveResult> SaveAloneAsync(HardwareDraft draft, bool createMissingEntries, CancellationToken cancellationToken)
    {
        var problems = HardwareValidator.Validate(draft);
        if (problems.Count > 0)
        {
            return new SaveResult { Problems = problems };
        }

        var existing = draft.Id is { } id ? await store.FindAsync(id, cancellationToken) : null;
        if (draft.Id is not null && existing is null)
        {
            return new SaveResult { IsMissing = true };
        }

        if (draft.Version is { } version && existing is not null && version != WithVersion(HardwareMapper.ToDraft(existing)).Version)
        {
            return new SaveResult { IsOutdated = true };
        }

        var before = existing is null ? null : HardwareMapper.ToDraft(existing);
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var choosesUpdate = draft.UpdatedOn is not null && draft.UpdatedOn != before?.UpdatedOn;
        draft = draft with { EnteredOn = draft.EnteredOn ?? before?.EnteredOn ?? today, UpdatedOn = choosesUpdate ? draft.UpdatedOn : today };
        var categoryName = draft.Kind == HardwareKind.Machine ? draft.Category : null;
        var typeName = draft.Kind == HardwareKind.Peripheral ? draft.PeripheralType : null;
        var softwareTypeName = draft.Kind == HardwareKind.Software ? draft.SoftwareType : null;
        var genreName = draft.Kind == HardwareKind.Software ? draft.SoftwareGenre : null;
        var platformName = draft.Kind == HardwareKind.Software ? draft.Platform : null;
        var workTypeName = draft.Kind == HardwareKind.Work ? draft.WorkType : null;
        var mediumName = draft.Kind == HardwareKind.Software ? draft.Medium : null;
        var knownFamilies = (await families.ListAsync(cancellationToken)).ToDictionary(entry => entry.NormalizedName);
        var newFamilies = FamilyNames(draft)
            .Where(name => !knownFamilies.ContainsKey(ReferenceEntry.Normalize(name)))
            .DistinctBy(ReferenceEntry.Normalize)
            .ToList();
        var knownSystems = (await operatingSystems.ListAsync(cancellationToken)).ToDictionary(entry => entry.NormalizedName);
        var newSystems = SystemNames(draft)
            .Where(name => !knownSystems.ContainsKey(ReferenceEntry.Normalize(name)))
            .DistinctBy(ReferenceEntry.Normalize)
            .ToList();
        var manufacturer = await FindAsync(manufacturers, draft.Manufacturer, cancellationToken);
        var category = await FindAsync(categories, categoryName, cancellationToken);
        var peripheralType = await FindAsync(peripheralTypes, typeName, cancellationToken);
        var softwareType = await FindAsync(softwareTypes, softwareTypeName, cancellationToken);
        var softwareGenre = await FindAsync(softwareGenres, genreName, cancellationToken);
        var platform = await FindAsync(platforms, platformName, cancellationToken);
        var workType = await FindAsync(workTypes, workTypeName, cancellationToken);
        var medium = await FindAsync(media, mediumName, cancellationToken);
        if (!createMissingEntries)
        {
            var toConfirm = newFamilies.Select(name => new NewEntry(NewEntryList.Family, name)).ToList();
            if (manufacturer is null && !string.IsNullOrWhiteSpace(draft.Manufacturer))
            {
                toConfirm.Add(new NewEntry(NewEntryList.Manufacturer, draft.Manufacturer.Trim()));
            }

            if (category is null && !string.IsNullOrWhiteSpace(categoryName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.Category, categoryName.Trim()));
            }

            if (peripheralType is null && !string.IsNullOrWhiteSpace(typeName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.PeripheralType, typeName.Trim()));
            }

            if (softwareType is null && !string.IsNullOrWhiteSpace(softwareTypeName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.SoftwareType, softwareTypeName.Trim()));
            }

            if (softwareGenre is null && !string.IsNullOrWhiteSpace(genreName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.SoftwareGenre, genreName.Trim()));
            }

            if (platform is null && !string.IsNullOrWhiteSpace(platformName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.Platform, platformName.Trim()));
            }

            if (workType is null && !string.IsNullOrWhiteSpace(workTypeName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.WorkType, workTypeName.Trim()));
            }

            if (medium is null && !string.IsNullOrWhiteSpace(mediumName))
            {
                toConfirm.Add(new NewEntry(NewEntryList.Medium, mediumName.Trim()));
            }

            toConfirm.AddRange(newSystems.Select(name => new NewEntry(NewEntryList.OperatingSystem, name)));
            if (toConfirm.Count > 0)
            {
                return new SaveResult { ToConfirm = toConfirm };
            }
        }

        var newFiles = new Dictionary<Guid, StoredFile>();
        try
        {
            foreach (var attachment in draft.Attachments)
            {
                if (attachment.NewFile is { } source)
                {
                    newFiles.Add(attachment.Id, await files.StoreAsync(source, attachment.Kind, cancellationToken));
                }
            }

            foreach (var name in newFamilies)
            {
                var family = await CreateAsync(families, name, text => new Family(text), cancellationToken);
                knownFamilies.Add(family!.NormalizedName, family);
            }

            foreach (var name in newSystems)
            {
                var system = await CreateAsync(operatingSystems, name, text => new OperatingSystemName(text), cancellationToken);
                knownSystems.Add(system!.NormalizedName, system);
            }

            Guid? FindSystem(string? name) => string.IsNullOrWhiteSpace(name) ? null : knownSystems[ReferenceEntry.Normalize(name)].Id;
            manufacturer ??= await CreateAsync(manufacturers, draft.Manufacturer, name => new Manufacturer(name), cancellationToken);
            category ??= await CreateAsync(categories, categoryName, name => new Category(name), cancellationToken);
            peripheralType ??= await CreateAsync(peripheralTypes, typeName, name => new PeripheralType(name), cancellationToken);
            softwareType ??= await CreateAsync(softwareTypes, softwareTypeName, name => new SoftwareType(name), cancellationToken);
            softwareGenre ??= await CreateAsync(softwareGenres, genreName, name => new SoftwareGenre(name), cancellationToken);
            platform ??= await CreateAsync(platforms, platformName, name => new Platform(name), cancellationToken);
            workType ??= await CreateAsync(workTypes, workTypeName, name => new WorkType(name), cancellationToken);
            medium ??= await CreateAsync(media, mediumName, name => new SoftwareMedium(name), cancellationToken);
            var location = await FindAsync(locations, draft.Location, cancellationToken)
                ?? await CreateAsync(locations, draft.Location, name => new Location(name), cancellationToken);

            var model = await ResolveModelAsync(draft, manufacturer?.Id, platform?.Id, workType?.Id, existing, cancellationToken);
            HardwareMapper.Apply(
                draft,
                model,
                manufacturer?.Id,
                name => string.IsNullOrWhiteSpace(name) ? null : knownFamilies[ReferenceEntry.Normalize(name)].Id,
                FindSystem,
                category?.Id,
                peripheralType?.Id,
                softwareType?.Id,
                softwareGenre?.Id,
                platform?.Id,
                workType?.Id);
            var item = HardwareMapper.ToItem(
                draft, model.Id, location?.Id, medium?.Id, draft.Kind == HardwareKind.Machine ? FindSystem(draft.OperatingSystem) : null, existing, newFiles);
            await store.SaveAsync(model, item, cancellationToken);

            // La fiche est enregistrée : même si le navigateur coupe maintenant, ses nouveaux fichiers doivent rester.
            newFiles.Clear();
            foreach (var removed in (existing?.Attachments ?? []).ExceptBy(item.Attachments.Select(kept => kept.Id), old => old.Id))
            {
                DeleteFile(removed.StoredName);
            }

            if (before is null)
            {
                audit.Write(AuditAction.RecordCreated, model.Name);
            }
            else if (await store.FindAsync(item.Id, CancellationToken.None) is { } saved && ChangedFields(
                choosesUpdate ? before : before with { UpdatedOn = saved.UpdatedOn }, HardwareMapper.ToDraft(saved)) is { Length: > 0 } fields)
            {
                audit.Write(AuditAction.RecordChanged, model.Name, fields);
            }

            return new SaveResult { Id = item.Id };
        }
        catch (Exception exception)
        {
            foreach (var file in newFiles.Values)
            {
                DeleteFile(file.StoredName);
            }

            if (exception is AttachmentRejectedException rejected)
            {
                return new SaveResult { RejectedFile = rejected };
            }

            throw;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await store.FindAsync(id, cancellationToken);
        if (item is null || !await store.DeleteAsync(id, cancellationToken))
        {
            return false;
        }

        foreach (var attachment in item.Attachments)
        {
            DeleteFile(attachment.StoredName);
        }

        audit.Write(AuditAction.RecordDeleted, item.Model!.Name);
        return true;
    }

    /// <summary>Un fichier encore ouvert ailleurs reste sur le disque : la fiche, elle, est déjà à jour.</summary>
    private void DeleteFile(string storedName)
    {
        try
        {
            files.Delete(storedName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Rien d'autre à faire : ce fichier n'est plus lié à aucune fiche.
        }
    }

    /// <summary>Noms des champs changés, jamais leurs valeurs : certaines sont personnelles.</summary>
    private static string ChangedFields(HardwareDraft before, HardwareDraft after)
    {
        var (old, current) = (JsonSerializer.SerializeToNode(before)!.AsObject(), JsonSerializer.SerializeToNode(after)!.AsObject());
        return string.Join(',', current.Where(field => field.Key != nameof(HardwareDraft.ModelKey) && !JsonNode.DeepEquals(field.Value, old[field.Key])).Select(field => field.Key));
    }

    public Task<HardwareSuggestions> GetSuggestionsAsync(CancellationToken cancellationToken) =>
        store.GetSuggestionsAsync(cancellationToken);

    public async Task<IReadOnlyList<KnownModel>> GetKnownModelsAsync(HardwareKind kind, CancellationToken cancellationToken)
    {
        var models = await store.ListModelsAsync(kind, cancellationToken);
        return [.. models
            .OrderBy(model => model.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(model => new KnownModel(model.Name, model.Manufacturer?.Name, HardwareMapper.ToTemplate(model)))];
    }

    public async Task<IReadOnlyList<HardwareSummary>> FindCompatibleAsync(
        Guid machineId, HardwareKind kind, CancellationToken cancellationToken)
    {
        if (await store.FindAsync(machineId, cancellationToken) is not { Model: { } machine })
        {
            return [];
        }

        var candidates = await store.ListAsync(kind, cancellationToken);
        return [.. candidates
            .Where(item => item.Sale is null && item.Model!.WorksWith(machine))
            .Select(Summarize)
            .OrderBy(summary => summary.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public Task<Stream> OpenNewFileAsync(AttachmentSource file, CancellationToken cancellationToken) => files.OpenAsync(file, cancellationToken);

    public async Task<string?> FindAttachmentPathAsync(Guid itemId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var item = await store.FindAsync(itemId, cancellationToken);
        var attachment = item?.Attachments.Find(candidate => candidate.Id == attachmentId);
        return attachment is null ? null : files.FindPath(attachment.StoredName);
    }

    /// <summary>
    /// Trouve le modèle saisi. Si le nom est nouveau, corrige le modèle actuel lorsqu'il ne sert qu'à cette fiche,
    /// sinon en crée un autre pour ne pas renommer les autres exemplaires.
    /// </summary>
    private async Task<HardwareModel> ResolveModelAsync(
        HardwareDraft draft, Guid? manufacturerId, Guid? platformId, Guid? workTypeId, HardwareItem? existing, CancellationToken cancellationToken)
    {
        var key = HardwareModel.KeyOf(draft.Kind, draft.Name!, draft.Edition);
        var models = await store.ListModelsAsync(draft.Kind, cancellationToken);
        if (models.FirstOrDefault(model => model.NormalizedKey == key && model.ManufacturerId == manufacturerId
                && model.PlatformId == platformId && model.WorkTypeId == workTypeId) is { } known)
        {
            return known;
        }

        if (existing?.Model is { } current && await store.CountItemsAsync(current.Id, cancellationToken) == 1)
        {
            return models.First(model => model.Id == current.Id);
        }

        return new HardwareModel { Kind = draft.Kind, Name = draft.Name!.Trim(), NormalizedKey = key };
    }

    private static HardwareDraft WithVersion(HardwareDraft draft) =>
        draft with { Version = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(draft))) };

    private static IEnumerable<string> FamilyNames(HardwareDraft draft) =>
        new[] { draft.Family }
            .Concat(draft.Kind != HardwareKind.Machine ? draft.Compatibilities.Select(row => row.Family) : [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim());

    /// <summary>Système installé sur une machine, ou systèmes demandés par un logiciel.</summary>
    private static IEnumerable<string> SystemNames(HardwareDraft draft) =>
        (draft.Kind switch
        {
            HardwareKind.Machine => [draft.OperatingSystem],
            HardwareKind.Software => draft.Compatibilities.Select(row => row.OperatingSystem),
            _ => [],
        })
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim());

    private static async Task<T?> FindAsync<T>(
        IReferenceListStore<T> list, string? name, CancellationToken cancellationToken)
        where T : ReferenceEntry
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        // Le clavier donne « Shoot'em up », une liste peut écrire « Shoot’em up » : c'est la même entrée.
        static string Simple(string normalized) => normalized.Replace('’', '\'');
        var normalized = ReferenceEntry.Normalize(name);
        var entries = await list.ListAsync(cancellationToken);
        return entries.FirstOrDefault(entry => entry.NormalizedName == normalized)
            ?? entries.FirstOrDefault(entry => Simple(entry.NormalizedName) == Simple(normalized));
    }

    private async Task<T?> CreateAsync<T>(
        IReferenceListStore<T> list, string? name, Func<string, T> create, CancellationToken cancellationToken)
        where T : ReferenceEntry
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var entry = create(name);
        if (!await list.TryAddAsync(entry, cancellationToken))
        {
            throw new InvalidOperationException("La liste a changé pendant l'enregistrement.");
        }

        audit.Write(AuditAction.EntryAdded, entry.Name, typeof(T).Name);
        return entry;
    }

    private static HardwareSummary Summarize(HardwareItem item) => new(
        item.Id,
        item.Model!.Name,
        item.Model.Manufacturer?.Name,
        item.Model.Family?.Name,
        item.Model.Category?.Name ?? item.Model.PeripheralType?.Name ?? item.Model.SoftwareType?.Name ?? item.Model.WorkType?.Name,
        item.Condition?.Name,
        item.Working,
        item.Loans.Where(loan => loan.ReturnedOn is null).MaxBy(loan => loan.LentOn)?.Borrower,
        item.Sale is not null,
        item.MediumCount > 1 && item.Medium is not null ? $"{item.MediumCount} x {item.Medium.Name}" : item.Medium?.Name,
        item.Model.Kind is HardwareKind.Software or HardwareKind.Work
            ? string.Join(", ", item.Model.Compatibilities.OrderBy(row => row.Order).Select(row => row.MachineName ?? row.Family?.Name ?? row.OperatingSystem?.Name)
                .Prepend(item.Model.Platform?.Name).OfType<string>().Distinct(StringComparer.CurrentCultureIgnoreCase))
            : null,
        item.Sale is null
            ? item.Upkeeps.Where(row => row.IsDue(DateOnly.FromDateTime(DateTime.Today))).OrderBy(row => row.PlannedOn).ThenBy(row => row.Order).FirstOrDefault()?.Task
            : null,
        item.Model.SoftwareGenre?.Name,
        item.Attachments.Where(file => file.Kind == AttachmentKind.Photo).OrderByDescending(file => file.IsMain).ThenBy(file => file.Order).FirstOrDefault()?.Id,
        item.Model.Edition,
        item.IsPersonal);

    private static IEnumerable<string?> SearchableTexts(HardwareItem item) =>
    [
        item.Model!.Name, item.Model.Manufacturer?.Name, item.Model.Year?.ToString(System.Globalization.CultureInfo.InvariantCulture),
        item.Model.Family?.Name, item.Model.Category?.Name, item.Model.PeripheralType?.Name, item.Model.SoftwareType?.Name, item.Model.SoftwareGenre?.Name,
        item.Model.Platform?.Name, item.Medium?.Name, item.MediumFormat, item.HasSccChip ? "SCC" : null, item.IsMegaRom ? "MegaROM" : null, item.SoftwareVersion, item.SoftwareLanguage, item.Model.Connector, item.Model.Processor,
        item.Model.WorkType?.Name, item.Model.Authors, item.Model.Edition, item.Model.Dimensions, item.Languages, item.MissingParts,
        item.Condition?.Name, item.Location?.Name, item.KeyboardLayout, item.GraphicsCard, item.OperatingSystem?.Name, item.Battery, item.SupplyVoltage, item.SupplyConnector, item.SupplyReference, item.Reference, item.SerialNumber, item.Owner, item.Seller, item.Sale?.Buyer, item.Sale?.Note, item.Modifications, item.Notes,
        .. item.Model.Compatibilities.SelectMany(row => new[] { row.Family?.Name, row.MachineName, row.OperatingSystem?.Name }),
        .. item.Faults.SelectMany(row => new[] { row.Problem, row.Attempts, row.Solution }),
        .. item.Upkeeps.SelectMany(row => new[] { row.Task, row.Note }),
        .. item.Loans.SelectMany(row => new[] { row.Borrower, row.Purpose, row.Place, row.Note }),
        .. item.Storages.SelectMany(row => new[] { row.Type, row.Interface, row.Capacity }),
        .. item.Accessories.SelectMany(row => new[] { row.Name, row.Function, row.Characteristics, row.UsedWith }),
        .. item.Attachments.SelectMany(attachment => new[] { attachment.FileName, attachment.Caption }),
    ];
}
