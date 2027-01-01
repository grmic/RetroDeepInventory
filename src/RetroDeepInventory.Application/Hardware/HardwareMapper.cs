using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Application.Hardware;

/// <summary>Passe de la fiche saisie aux objets de la collection, et inversement.</summary>
internal static class HardwareMapper
{
    public static HardwareDraft ToTemplate(HardwareModel model) => new()
    {
        Kind = model.Kind,
        Name = model.Name,
        Manufacturer = model.Manufacturer?.Name,
        Year = model.Year,
        Family = model.Family?.Name,
        Category = model.Category?.Name,
        PeripheralType = model.PeripheralType?.Name,
        SoftwareType = model.SoftwareType?.Name,
        SoftwareGenre = model.SoftwareGenre?.Name,
        Platform = model.Platform?.Name,
        WorkType = model.WorkType?.Name,
        Authors = model.Authors,
        Edition = model.Edition,
        PageCount = model.PageCount,
        Dimensions = model.Dimensions,
        Connector = model.Connector,
        Processor = model.Processor,
        Memory = model.Memory,
        Display = model.Display,
        Sound = model.Sound,
        Ports = model.Ports,
        BuiltInLanguage = model.BuiltInLanguage,
        Specs = [.. model.Specs.OrderBy(spec => spec.Order).Select(spec => new SpecDraft(spec.Name, spec.Value))],
        Compatibilities = [.. model.Compatibilities.OrderBy(row => row.Order)
            .Select(row => new CompatibilityDraft(row.Family?.Name, row.MachineName, row.Note, row.OperatingSystem?.Name))],
    };

    public static HardwareDraft ToDraft(HardwareItem item) => ToTemplate(item.Model!) with
    {
        Id = item.Id,
        KeyboardLayout = item.KeyboardLayout,
        GraphicsCard = item.GraphicsCard,
        OperatingSystem = item.OperatingSystem?.Name,
        Battery = item.Battery,
        BatteryCount = item.BatteryCount,
        HasSupply = item.HasSupply,
        SupplyVoltage = item.SupplyVoltage,
        SupplyConnector = item.SupplyConnector,
        SupplyReference = item.SupplyReference,
        Reference = item.Reference,
        Medium = item.Medium?.Name,
        MediumCount = item.MediumCount,
        MediumFormat = item.MediumFormat,
        HasSccChip = item.HasSccChip,
        IsMegaRom = item.IsMegaRom,
        SoftwareVersion = item.SoftwareVersion,
        SoftwareLanguage = item.SoftwareLanguage,
        IsOriginalCopy = item.IsOriginalCopy,
        WorkFormat = item.WorkFormat,
        IsComplete = item.IsComplete,
        MissingParts = item.MissingParts,
        Languages = item.Languages,
        SerialNumber = item.SerialNumber,
        Owner = item.Owner,
        Working = item.Working,
        Rarity = item.Rarity,
        IsPersonal = item.IsPersonal,
        ConditionId = item.ConditionId,
        HasOriginalBox = item.HasOriginalBox,
        BoxConditionId = item.BoxConditionId,
        HasOriginalManual = item.HasOriginalManual,
        ManualConditionId = item.ManualConditionId,
        Modifications = item.Modifications,
        Location = item.Location?.Name,
        PurchasePrice = item.PurchasePrice,
        PurchaseCurrency = item.PurchaseCurrency,
        PurchaseDate = item.PurchaseDate,
        Seller = item.Seller,
        Notes = item.Notes,
        EnteredOn = item.EnteredOn,
        UpdatedOn = item.UpdatedOn,
        Faults = [.. item.Faults.OrderBy(fault => fault.Order)
            .Select(fault => new FaultDraft(fault.Date, fault.Problem, fault.Attempts, fault.Solution, fault.IsResolved))],
        Upkeeps = [.. item.Upkeeps.OrderBy(upkeep => upkeep.Order)
            .Select(upkeep => new UpkeepDraft(upkeep.Task, upkeep.PlannedOn, upkeep.DoneOn, upkeep.Note))],
        Loans = [.. item.Loans.OrderBy(loan => loan.Order).Select(loan => new LoanDraft
        {
            Borrower = loan.Borrower,
            Contact = loan.Contact,
            Purpose = loan.Purpose,
            Place = loan.Place,
            LentOn = loan.LentOn,
            DueOn = loan.DueOn,
            ReturnedOn = loan.ReturnedOn,
            ConditionBeforeId = loan.ConditionBeforeId,
            ConditionAfterId = loan.ConditionAfterId,
            Note = loan.Note,
        })],
        Sale = item.Sale is { } sale
            ? new SaleDraft(sale.SoldOn, sale.Price, sale.Fees, sale.Currency, sale.Buyer, sale.Contact, sale.Note)
            : null,
        Storages = [.. item.Storages.OrderBy(storage => storage.Order)
            .Select(storage => new StorageDraft(storage.Type, storage.Interface, storage.Capacity))],
        Accessories = [.. item.Accessories.OrderBy(accessory => accessory.Order).Select(accessory => new AccessoryDraft(
            accessory.Name, accessory.Quantity, accessory.IsPresent, accessory.ConditionId, accessory.Note,
            accessory.Function, accessory.Characteristics, accessory.UsedWith))],
        Estimates = [.. item.Estimates.OrderByDescending(estimate => estimate.Date).ThenByDescending(estimate => estimate.Id)
            .Select(estimate => new EstimateDraft(
                estimate.Date, estimate.Low, estimate.High, estimate.Currency, estimate.Country, estimate.Source, estimate.Note))],
        Attachments = [.. item.Attachments.OrderBy(attachment => attachment.Order).Select(attachment => new AttachmentDraft(
            attachment.Id, attachment.Kind, attachment.FileName, attachment.IsMain, attachment.Caption))],
    };

    public static void Apply(
        HardwareDraft draft, HardwareModel model, Guid? manufacturerId, Func<string?, Guid?> findFamily, Func<string?, Guid?> findSystem, Guid? categoryId, Guid? peripheralTypeId,
        Guid? softwareTypeId, Guid? softwareGenreId, Guid? platformId, Guid? workTypeId)
    {
        model.Name = draft.Name!.Trim();
        model.NormalizedKey = HardwareModel.KeyOf(draft.Kind, draft.Name, draft.Edition);
        model.Manufacturer = null;
        model.ManufacturerId = manufacturerId;
        model.Year = draft.Year;
        model.Family = null;
        model.FamilyId = findFamily(draft.Family);
        model.Category = null;
        model.CategoryId = categoryId;
        model.PeripheralType = null;
        model.PeripheralTypeId = peripheralTypeId;
        model.SoftwareType = null;
        model.SoftwareTypeId = softwareTypeId;
        model.SoftwareGenre = null;
        model.SoftwareGenreId = softwareGenreId;
        model.Platform = null;
        model.PlatformId = platformId;
        var isWork = draft.Kind == HardwareKind.Work;
        model.WorkType = null;
        model.WorkTypeId = workTypeId;
        model.Authors = isWork ? Clean(draft.Authors) : null;
        model.Edition = isWork ? Clean(draft.Edition) : null;
        model.PageCount = isWork ? draft.PageCount : null;
        model.Dimensions = isWork ? Clean(draft.Dimensions) : null;
        model.Connector = draft.Kind == HardwareKind.Peripheral ? Clean(draft.Connector) : null;
        model.Processor = Clean(draft.Processor);
        model.Memory = Clean(draft.Memory);
        model.Display = Clean(draft.Display);
        model.Sound = Clean(draft.Sound);
        model.Ports = Clean(draft.Ports);
        model.BuiltInLanguage = Clean(draft.BuiltInLanguage);
        model.Specs.Clear();
        model.Specs.AddRange(draft.Specs.Select((spec, index) => new ModelSpec
        {
            ModelId = model.Id,
            Order = index,
            Name = spec.Name!.Trim(),
            Value = spec.Value!.Trim(),
        }));
        model.Compatibilities.Clear();
        if (draft.Kind != HardwareKind.Machine)
        {
            model.Compatibilities.AddRange(draft.Compatibilities.Select((row, index) => new Compatibility
            {
                ModelId = model.Id,
                Order = index,
                FamilyId = findFamily(row.Family),
                MachineName = Clean(row.Machine),
                NormalizedMachineName = Clean(row.Machine) is { } machine ? ReferenceEntry.Normalize(machine) : null,
                OperatingSystemId = draft.Kind == HardwareKind.Software ? findSystem(row.OperatingSystem) : null,
                Note = Clean(row.Note),
            }));
        }
    }

    public static HardwareItem ToItem(
        HardwareDraft draft,
        Guid modelId,
        Guid? locationId,
        Guid? mediumId,
        Guid? operatingSystemId,
        HardwareItem? existing,
        Dictionary<Guid, StoredFile> newFiles)
    {
        var isSoftware = draft.Kind == HardwareKind.Software;
        var isWork = draft.Kind == HardwareKind.Work;
        var item = new HardwareItem
        {
            Id = existing?.Id ?? Guid.CreateVersion7(),
            ModelId = modelId,
            KeyboardLayout = Clean(draft.KeyboardLayout),
            GraphicsCard = Clean(draft.GraphicsCard),
            OperatingSystemId = operatingSystemId,
            Battery = Clean(draft.Battery),
            BatteryCount = draft.BatteryCount,
            HasSupply = draft.HasSupply,
            SupplyVoltage = Clean(draft.SupplyVoltage),
            SupplyConnector = Clean(draft.SupplyConnector),
            SupplyReference = Clean(draft.SupplyReference),
            Reference = Clean(draft.Reference),
            MediumId = mediumId,
            MediumCount = isSoftware ? draft.MediumCount : null,
            MediumFormat = isSoftware ? Clean(draft.MediumFormat) : null,
            HasSccChip = draft.HasSccChip,
            IsMegaRom = draft.IsMegaRom,
            SoftwareVersion = isSoftware ? Clean(draft.SoftwareVersion) : null,
            SoftwareLanguage = isSoftware ? Clean(draft.SoftwareLanguage) : null,
            IsOriginalCopy = isSoftware ? draft.IsOriginalCopy : null,
            WorkFormat = isWork ? draft.WorkFormat : null,
            IsComplete = isWork ? draft.IsComplete : null,
            MissingParts = isWork && draft.IsComplete == false ? Clean(draft.MissingParts) : null,
            Languages = isWork ? WorkLanguages.Join([draft.Languages]) : null,
            SerialNumber = Clean(draft.SerialNumber),
            Owner = Clean(draft.Owner),
            Working = draft.Working,
            Rarity = draft.Rarity,
            IsPersonal = draft.IsPersonal,

            // Un fichier ne s'use pas.
            ConditionId = isWork && draft.WorkFormat == WorkFormat.Digital ? null : draft.ConditionId,
            HasOriginalBox = draft.HasOriginalBox,
            BoxConditionId = draft.HasOriginalBox ? draft.BoxConditionId : null,
            HasOriginalManual = draft.HasOriginalManual,
            ManualConditionId = draft.HasOriginalManual ? draft.ManualConditionId : null,
            Modifications = Clean(draft.Modifications),
            LocationId = locationId,
            PurchasePrice = draft.PurchasePrice,
            PurchaseCurrency = draft.PurchasePrice is null ? null : Code(draft.PurchaseCurrency),
            PurchaseDate = draft.PurchaseDate,
            Seller = Clean(draft.Seller),
            Notes = Clean(draft.Notes),
            EnteredOn = draft.EnteredOn,
            UpdatedOn = draft.UpdatedOn,
        };
        item.Faults.AddRange(draft.Faults.Select((fault, index) => new Fault
        {
            ItemId = item.Id,
            Order = index,
            Date = fault.Date,
            Problem = fault.Problem!.Trim(),
            Attempts = Clean(fault.Attempts),
            Solution = Clean(fault.Solution),
            IsResolved = fault.IsResolved,
        }));
        item.Upkeeps.AddRange(draft.Upkeeps.Select((upkeep, index) => new Upkeep
        {
            ItemId = item.Id,
            Order = index,
            Task = upkeep.Task!.Trim(),
            PlannedOn = upkeep.PlannedOn,
            DoneOn = upkeep.DoneOn,
            Note = Clean(upkeep.Note),
        }));
        item.Loans.AddRange(draft.Loans.Select((loan, index) => new Loan
        {
            ItemId = item.Id,
            Order = index,
            Borrower = loan.Borrower!.Trim(),
            Contact = Clean(loan.Contact),
            Purpose = Clean(loan.Purpose),
            Place = Clean(loan.Place),
            LentOn = loan.LentOn,
            DueOn = loan.DueOn,
            ReturnedOn = loan.ReturnedOn,
            ConditionBeforeId = loan.ConditionBeforeId,
            ConditionAfterId = loan.ReturnedOn is null ? null : loan.ConditionAfterId,
            Note = Clean(loan.Note),
        }));
        item.Sale = draft.Sale is { } sale
            ? new Sale
            {
                ItemId = item.Id,
                SoldOn = sale.SoldOn,
                Price = sale.Price,
                Fees = sale.Fees,
                Currency = sale is { Price: null, Fees: null } ? null : Code(sale.Currency),
                Buyer = Clean(sale.Buyer),
                Contact = Clean(sale.Contact),
                Note = Clean(sale.Note),
            }
            : null;
        item.Storages.AddRange(draft.Storages.Select((storage, index) => new StorageDevice
        {
            ItemId = item.Id,
            Order = index,
            Type = Clean(storage.Type),
            Interface = Clean(storage.Interface),
            Capacity = Clean(storage.Capacity),
        }));
        item.Accessories.AddRange(draft.Accessories.Select((accessory, index) => new Accessory
        {
            ItemId = item.Id,
            Order = index,
            Name = accessory.Name!.Trim(),
            Quantity = accessory.Quantity,
            IsPresent = accessory.IsPresent,
            ConditionId = accessory.IsPresent ? accessory.ConditionId : null,
            Function = Clean(accessory.Function),
            Characteristics = Clean(accessory.Characteristics),
            UsedWith = Clean(accessory.UsedWith),
            Note = Clean(accessory.Note),
        }));
        item.Estimates.AddRange(draft.Estimates.Select(estimate => new Estimate
        {
            ItemId = item.Id,
            Date = estimate.Date,
            Low = estimate.Low!.Value,
            High = estimate.High,
            Currency = Code(estimate.Currency),
            Country = estimate.Country!,
            Source = Clean(estimate.Source),
            Note = Clean(estimate.Note),
        }));

        // Une seule photo principale : la première marquée, sinon la première photo.
        var main = draft.Attachments.FirstOrDefault(attachment => attachment is { Kind: AttachmentKind.Photo, IsMain: true })
            ?? draft.Attachments.FirstOrDefault(attachment => attachment.Kind == AttachmentKind.Photo);
        var order = 0;
        foreach (var attachment in draft.Attachments)
        {
            var kept = existing?.Attachments.Find(old => old.Id == attachment.Id);
            if (!newFiles.TryGetValue(attachment.Id, out var file) && kept is null)
            {
                continue;
            }

            item.Attachments.Add(new Attachment
            {
                Id = attachment.Id,
                ItemId = item.Id,
                Order = order++,
                Kind = kept?.Kind ?? attachment.Kind,
                FileName = kept?.FileName ?? file!.FileName,
                StoredName = file?.StoredName ?? kept!.StoredName,
                Size = file?.Size ?? kept!.Size,
                IsMain = attachment == main,
                Caption = Clean(attachment.Caption),
            });
        }

        return item;
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string Code(string? code) => code!.Trim().ToUpperInvariant();
}
