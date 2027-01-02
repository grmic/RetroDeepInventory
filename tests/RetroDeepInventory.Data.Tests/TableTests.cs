using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using RetroDeepInventory.Application.Attachments;
using RetroDeepInventory.Application.Exchange.Tables;
using RetroDeepInventory.Application.Hardware;
using RetroDeepInventory.Application.ReferenceLists;
using RetroDeepInventory.Domain;
using RetroDeepInventory.Domain.Hardware;

namespace RetroDeepInventory.Data.Tests;

public sealed class TableTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly TableTexts Labels = new()
    {
        Title = "Machines",
        Language = "fr",
        Columns = Enum.GetValues<TableColumn>().ToDictionary(column => column, column => column.ToString()),
        Working = Enum.GetValues<WorkingState>().ToDictionary(state => state, state => state.ToString()),
        Rarity = Enum.GetValues<Rarity>().ToDictionary(rarity => rarity, rarity => rarity.ToString()),
        WorkFormats = Enum.GetValues<WorkFormat>().ToDictionary(format => format, format => format.ToString()),
        Yes = "Oui",
        No = "Non",
        Photo = "Photo",
        Absent = "absent",
    };

    private readonly TestDatabase _database = new();

    private ITableExchange Tables => _database.Get<ITableExchange>();

    private IHardwareService Hardware => _database.Get<IHardwareService>();

    public async ValueTask InitializeAsync() => await _database.Storage.InitializeAsync(None);

    public ValueTask DisposeAsync()
    {
        _database.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Csv_brings_every_importable_value_back()
    {
        var state = (await _database.Get<IReferenceListService<Condition>>().ListAsync(None))[2];
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "=1+1; \"piège\"",
            Manufacturer = "Commodore",
            Year = 1982,
            Family = "Commodore",
            Category = "Micro-ordinateur",
            Specs = [new("Puce sonore", "SID: 6581"), new("Poids", "1,8 kg")],
            KeyboardLayout = "QWERTZ",
            GraphicsCard = "Matrox Mystique",
            OperatingSystem = "OS/2 Warp 4",
            Storages = [new("Disque dur", "IDE", "1,2 Go"), new("SSD", null, "120 Go"), new(null, "SCSI", null), new("Lecteur Zip", null, null)],
            Battery = "NiCd 3,6 V (soudée)",
            BatteryCount = 4,
            HasSupply = true,
            SupplyVoltage = "9 V alternatif (CA)",
            SupplyConnector = "DIN 7 broches",
            SupplyReference = "PSU 251053-01",
            Working = WorkingState.PartlyWorking,
            Rarity = Rarity.VeryRare,
            ConditionId = state.Id,
            HasOriginalBox = true,
            BoxConditionId = state.Id,
            HasOriginalManual = true,
            ManualConditionId = state.Id,
            Accessories = [new("Manette", 2, true, null, null), new("Manuel", 1, false, null, null)],
            Location = "Cave",
            PurchasePrice = 1234.5m,
            PurchaseCurrency = "EUR",
            PurchaseDate = new DateOnly(2025, 3, 14),
            Owner = "Alix",
            Seller = "-Camille",
            Estimates = [new(new DateOnly(2026, 1, 2), 100.5m, 180.5m, "CHF", "CH", null, null)],
            Sale = new(new DateOnly(2026, 5, 6), 300.5m, 12.3m, "CHF", "Dana", null, null),
            Notes = "Première ligne\nDeuxième ligne",
            Reference = "RC-742",
            EnteredOn = new DateOnly(2019, 5, 6),
            UpdatedOn = new DateOnly(2020, 7, 8),
        };
        Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);

        var csv = await ExportAsync(TableFormat.Csv, includesSold: true);
        Assert.Contains("'=1+1", Encoding.UTF8.GetString(csv), StringComparison.Ordinal);
        await Hardware.DeleteAsync((await ListAsync())[0].Id, None);
        var content = await ReadAsync(csv);
        Assert.Empty(content.Issues);
        await Tables.ImportAsync(content, None);

        var loaded = (await Hardware.GetAsync(Assert.Single(await ListAsync()).Id, None))!;
        Assert.Equal(JsonSerializer.Serialize(draft), JsonSerializer.Serialize(loaded with { Id = null }));
        Assert.Single(Directory.GetFiles(_database.Folder, "*.sauvegarde.db"));
    }

    [Fact]
    public async Task Csv_brings_works_back()
    {
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Work, Name = "Tilt", Manufacturer = "Éditions Mondiales", WorkType = "Magazine", Authors = "A. Dupont, B. Martin", Edition = "N° 42",
            Year = 1987, PageCount = 132, Dimensions = "A4", WorkFormat = WorkFormat.Paper, Languages = "Français, Anglais", IsComplete = false,
            MissingParts = "Couverture", Rarity = Rarity.Rare, Location = "Cave", Reference = "ISSN 0753-6968", EnteredOn = new DateOnly(2020, 1, 2),
            UpdatedOn = new DateOnly(2020, 1, 3),
        };
        Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);
        Assert.NotNull((await Hardware.SaveAsync(draft with { Edition = "N° 43", IsComplete = true, MissingParts = null }, true, None)).Id);
        using var output = new MemoryStream();
        await Tables.WriteAsync(
            output, new TableRequest(HardwareKind.Work, TableFormat.Csv, TableColumns.For(HardwareKind.Work), false, Labels), None);
        foreach (var item in await Hardware.SearchAsync(HardwareKind.Work, null, None))
        {
            await Hardware.DeleteAsync(item.Id, None);
        }

        var content = await Tables.ReadAsync(new MemoryStream(output.ToArray()), HardwareKind.Work, Labels, None);
        Assert.Empty(content.Issues);
        await Tables.ImportAsync(content, None);

        var items = await Hardware.SearchAsync(HardwareKind.Work, null, None);
        Assert.Equal(["N° 42", "N° 43"], items.Select(item => item.Edition).Order(StringComparer.Ordinal));
        var loaded = (await Hardware.GetAsync(items.Single(item => item.Edition == "N° 42").Id, None))!;
        Assert.Equal(JsonSerializer.Serialize(draft), JsonSerializer.Serialize(loaded with { Id = null }));
    }

    [Theory]
    [InlineData("Name,Year,PurchasePrice\nZX81,1981,49.95\n")]
    [InlineData("name\tYEAR\tPurchasePrice\r\nZX81\t1981\t49,95")]
    [InlineData("Name;Year;PurchasePrice\r\n\r\n;;\r\nZX81;1981;\"49.95\"\r\n")]
    public async Task Usual_csv_variants_are_understood(string csv)
    {
        var row = Assert.Single((await ReadAsync(Encoding.UTF8.GetBytes(csv))).Rows);
        Assert.Equal(("ZX81", 1981, 49.95m, "CHF"), (row.Name, row.Year, row.PurchasePrice, row.PurchaseCurrency));
    }

    [Fact]
    public async Task An_old_excel_file_keeps_its_accents() =>
        Assert.Equal("Matériel", Assert.Single((await ReadAsync(Encoding.Latin1.GetBytes("Name\nMatériel\n"))).Rows).Name);

    [Fact]
    public async Task Errors_name_their_line_and_nothing_is_saved()
    {
        var content = await ReadAsync(Encoding.UTF8.GetBytes(
            "Name;Year;PurchasePrice;PurchaseDate;Condition;HasOriginalBox;SalePrice\r\n"
            + "\"Deux\r\nlignes\";1981;;;;;\r\n"
            + ";1981;;;;;\r\n"
            + "ZX81;dix;1,234.50;31.02.2025;Parfait;peut-être;\r\n"
            + "Oric;99999;;;;;50\r\n"));

        Assert.Equal(
            [
                (4, null), (5, TableColumn.Year), (5, TableColumn.PurchasePrice), (5, TableColumn.PurchaseDate), (5, TableColumn.Condition),
                (5, TableColumn.HasOriginalBox), (6, null), (6, TableColumn.SoldOn),
            ],
            content.Issues.Select(issue => (issue.Line, issue.Column)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Tables.ImportAsync(content, None));
        Assert.Empty(await ListAsync());
    }

    [Theory]
    [InlineData("", TableFileProblem.NoRows)]
    [InlineData("Name\r\n", TableFileProblem.NoRows)]
    [InlineData("Titre\r\nZX81", TableFileProblem.NoNameColumn)]
    [InlineData("Name;NAME\r\nZX81;ZX80", TableFileProblem.RepeatedColumn)]
    [InlineData("Name\r\n\"ZX81", TableFileProblem.BrokenQuotes)]
    [InlineData("Name\r\n\"ZX\"81", TableFileProblem.BrokenQuotes)]
    public async Task Unusable_files_are_refused(string csv, TableFileProblem problem)
    {
        var refusal = await Assert.ThrowsAsync<TableRejectedException>(() => ReadAsync(Encoding.UTF8.GetBytes(csv)));
        Assert.Equal(problem, refusal.Problem);
    }

    [Fact]
    public async Task Too_many_rows_are_refused()
    {
        var csv = "Name\n" + string.Concat(Enumerable.Repeat("ZX81\n", 10_001));
        var refusal = await Assert.ThrowsAsync<TableRejectedException>(() => ReadAsync(Encoding.UTF8.GetBytes(csv)));
        Assert.Equal(TableFileProblem.TooManyRows, refusal.Problem);
    }

    [Fact]
    public async Task An_empty_cell_does_not_erase_a_known_sheet()
    {
        await Hardware.SaveAsync(
            new HardwareDraft { Kind = HardwareKind.Machine, Name = "ZX81", Processor = "Z80", Specs = [new("RAM", "1 Ko")] }, true, None);
        await Tables.ImportAsync(await ReadAsync("Name;Year\nzx81;1981\n"u8.ToArray()), None);

        var items = await ListAsync();
        Assert.Equal(2, items.Count);
        var sheet = await Hardware.GetAsync(items[0].Id, None);
        Assert.Equal(("Z80", 1981), (sheet!.Processor, sheet.Year));
        Assert.Single(sheet.Specs);
    }

    [Fact]
    public async Task The_old_title_of_the_machine_column_is_still_read()
    {
        var content = await Tables.ReadAsync(new MemoryStream("Name;Famille\nVG-8020;MSX\n"u8.ToArray()), HardwareKind.Machine, Labels, None);
        Assert.Empty(content.IgnoredColumns);
        Assert.Equal("MSX", Assert.Single(content.Rows).Family);
    }

    [Fact]
    public async Task Software_compatibilities_are_imported()
    {
        var content = await Tables.ReadAsync(
            new MemoryStream("Name;Compatibilities;Medium;MediumCount;MediumFormat\nGEOS;Commodore > C64 | Apple | > Oric;Disquette;2;170 Ko\n"u8.ToArray()), HardwareKind.Software, Labels, None);
        var row = Assert.Single(content.Rows);
        Assert.Equal(
            [new CompatibilityDraft("Commodore", "C64", null), new("Apple", null, null), new(null, "Oric", null)], row.Compatibilities);
        await Tables.ImportAsync(content, None);
        Assert.Equal(
            "2 x Disquette", Assert.Single(await Hardware.SearchAsync(HardwareKind.Software, "disquette oric 170", None)).Medium);
    }

    [Fact]
    public async Task The_operating_system_of_software_is_written_and_read_again()
    {
        CompatibilityDraft[] rows = [new("Commodore", "C64", null, "GEOS"), new("IBM", null, null, "Windows 98"), new(null, null, null, "MS-DOS 5.0"), new("Apple", null, null)];
        var draft = new HardwareDraft { Kind = HardwareKind.Software, Name = "Tableur", Compatibilities = rows };
        Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);
        var content = await Tables.ReadAsync(
            new MemoryStream("Name;Compatibilities\nTableur 2;Commodore > C64 > GEOS | IBM > > Windows 98 | > > MS-DOS 5.0 | Apple\n"u8.ToArray()), HardwareKind.Software, Labels, None);
        Assert.Equal(rows, Assert.Single(content.Rows).Compatibilities);
        using var written = new MemoryStream();
        await Tables.WriteAsync(
            written, new TableRequest(HardwareKind.Software, TableFormat.Csv, [TableColumn.Name, TableColumn.Compatibilities], false, Labels), None);
        Assert.Contains("Commodore > C64 > GEOS | IBM > > Windows 98 | > > MS-DOS 5.0 | Apple", System.Text.Encoding.UTF8.GetString(written.ToArray()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("MSX", "Cartouche", true)]
    [InlineData("msx2", "cartouche", true)]
    [InlineData(" > MSX 2", "Cartouche", true)]
    [InlineData("MSX", "Cartridge", true)]
    [InlineData("MSX", "Cassette", false)]
    [InlineData("Atari", "Cartouche", false)]
    public async Task Only_an_msx_cartridge_has_a_sound_chip_and_a_megarom(string machine, string medium, bool expected)
    {
        var csv = $"Name;Compatibilities;Medium;HasSccChip;IsMegaRom\nNemesis 2;{machine};{medium};{Labels.Yes};{Labels.Yes}\n";
        var content = await Tables.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)), HardwareKind.Software, Labels, None);
        if (!expected)
        {
            // Une case cochée n'est jamais perdue sans le dire.
            Assert.Equal(DraftProblem.NotAnMsxCartridge, Assert.Single(content.Issues).Problem);
            return;
        }

        await Tables.ImportAsync(content, None);

        var found = await Hardware.SearchAsync(HardwareKind.Software, "scc megarom", None);
        Assert.Single(found);
        var saved = await Hardware.GetAsync(Assert.Single(await Hardware.SearchAsync(HardwareKind.Software, null, None)).Id, None);
        Assert.Equal((true, true), (saved!.HasSccChip, saved.IsMegaRom));
    }

    [Fact]
    public async Task Csv_tells_an_original_copy_from_a_duplicate()
    {
        var original = new HardwareDraft { Kind = HardwareKind.Software, Name = "Turrican", IsOriginalCopy = true };
        foreach (var draft in new[] { original, original with { IsOriginalCopy = false }, original with { IsOriginalCopy = null } })
        {
            Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);
        }

        var machine = await Hardware.SaveAsync(original with { Kind = HardwareKind.Machine }, true, None);
        Assert.Null((await Hardware.GetAsync(machine.Id!.Value, None))!.IsOriginalCopy);

        using var output = new MemoryStream();
        await Tables.WriteAsync(
            output, new TableRequest(HardwareKind.Software, TableFormat.Csv, TableColumns.For(HardwareKind.Software), false, Labels), None);
        var content = await Tables.ReadAsync(new MemoryStream(output.ToArray()), HardwareKind.Software, Labels, None);
        Assert.Empty(content.Issues);
        Assert.Equal([null, false, true], content.Rows.Select(row => row.IsOriginalCopy).Order());
    }

    [Fact]
    public async Task A_personal_record_is_left_out_unless_it_is_included()
    {
        var id = (await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Machine secrete", IsPersonal = true }, true, None)).Id!.Value;
        Assert.NotNull((await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "Machine visible" }, true, None)).Id);

        async Task<(int LeftOut, byte[] Content)> WriteAsync(bool includesPersonal)
        {
            using var output = new MemoryStream();
            var request = new TableRequest(HardwareKind.Machine, TableFormat.Csv, TableColumns.For(HardwareKind.Machine), false, Labels) { IncludesPersonal = includesPersonal };
            return (await Tables.WriteAsync(output, request, None), output.ToArray());
        }

        var (leftOut, reduced) = await WriteAsync(false);
        Assert.Equal(1, leftOut);
        Assert.DoesNotContain("secrete", Encoding.UTF8.GetString(reduced), StringComparison.Ordinal);
        Assert.Contains("Machine visible", Encoding.UTF8.GetString(reduced), StringComparison.Ordinal);

        (leftOut, var full) = await WriteAsync(true);
        Assert.Equal(0, leftOut);
        var content = await Tables.ReadAsync(new MemoryStream(full), HardwareKind.Machine, Labels, None);
        Assert.Empty(content.Issues);
        Assert.Equal([("Machine secrete", true), ("Machine visible", false)], content.Rows.Select(row => (row.Name!, row.IsPersonal)));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Tables.WriteRecordAsync(
            Stream.Null, new RecordRequest(id, TableFormat.Csv, WithoutPersonalData: true, Labels, new Dictionary<RecordText, string>()), None));
    }

    [Fact]
    public async Task Each_platform_and_each_copy_has_its_own_row()
    {
        var csv = "Name;Platform;Medium;Year\nPac-Man;MSX;Cartouche;1984\nPac-Man;Commodore 64;Cassette;1983\nPac-Man;MSX;Cartouche;\n";
        await Tables.ImportAsync(
            await Tables.ReadAsync(new MemoryStream(Encoding.UTF8.GetBytes(csv)), HardwareKind.Software, Labels, None), None);
        Assert.Equal(3, (await Hardware.SearchAsync(HardwareKind.Software, "pac-man", None)).Count);
        var copies = await Hardware.SearchAsync(HardwareKind.Software, "msx", None);
        Assert.Equal(["MSX", "MSX"], copies.Select(item => item.WorksWith));
        Assert.All(copies, item => Assert.Equal(1984, Hardware.GetAsync(item.Id, None).Result!.Year));
    }

    [Fact]
    public async Task The_template_is_an_accepted_header()
    {
        using var template = new MemoryStream();
        await Tables.WriteTemplateAsync(template, HardwareKind.Machine, Labels, None);
        var content = await ReadAsync([.. template.ToArray(), .. "ZX81\r\n"u8]);
        Assert.Empty(content.IgnoredColumns);
        Assert.Single(content.Rows);
    }

    [Fact]
    public async Task Other_formats_escape_their_content()
    {
        await Hardware.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Machine,
                Name = "<script>alert(1)</script> & =1+1\u0001",
                Year = 1982,
                PurchaseDate = new DateOnly(2025, 3, 14),
                PurchasePrice = 99.5m,
                PurchaseCurrency = "CHF",
                Notes = "Un\nDeux",
            },
            true,
            None);

        var html = Encoding.UTF8.GetString(await ExportAsync(TableFormat.Html));
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("Un<br>Deux", html, StringComparison.Ordinal);
        Assert.Contains("Name : <script>", Encoding.UTF8.GetString(await ExportAsync(TableFormat.Text)), StringComparison.Ordinal);

        var excel = await ExportAsync(TableFormat.Excel);
        var sheet = ReadXml(excel, "xl/worksheets/sheet1.xml");
        Assert.DoesNotContain(sheet.Descendants(), element => element.Name.LocalName == "f");
        Assert.Contains(sheet.Descendants(), element => element.Name.LocalName == "v" && element.Value == "45730");
        Assert.Contains(sheet.Descendants(), element => element.Name.LocalName == "t" && element.Value == "<script>alert(1)</script> & =1+1");

        var openDocument = await ExportAsync(TableFormat.OpenDocument);
        using (var archive = new ZipArchive(new MemoryStream(openDocument)))
        {
            Assert.Equal("mimetype", archive.Entries[0].FullName);
        }

        Assert.Contains(
            ReadXml(openDocument, "content.xml").Descendants().Attributes(), attribute => attribute.Name.LocalName == "date-value" && attribute.Value == "2025-03-14");
        if (Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS") is { Length: > 0 } folder)
        {
            await File.WriteAllBytesAsync(Path.Combine(folder, "essai.xlsx"), excel, None);
            await File.WriteAllBytesAsync(Path.Combine(folder, "essai.ods"), openDocument, None);
        }
    }

    [Theory]
    [InlineData("MM/dd/yyyy", "mm/dd/yyyy", "month/day/year")]
    [InlineData("yyyy-MM-dd", "yyyy-mm-dd", "year-month-day")]
    [InlineData("d MMM yyyy", "dd.mm.yyyy", "day.month.year")]
    public async Task Spreadsheets_write_dates_in_the_chosen_format(string format, string excel, string openDocument)
    {
        var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
        culture.DateTimeFormat.ShortDatePattern = format;
        CultureInfo.CurrentCulture = culture;
        await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "ZX81" }, true, None);

        var styles = ReadXml(await ExportAsync(TableFormat.Excel), "xl/styles.xml").Descendants();
        Assert.Equal(excel, Assert.Single(styles, element => element.Name.LocalName == "numFmt").Attribute("formatCode")!.Value);
        var date = Assert.Single(ReadXml(await ExportAsync(TableFormat.OpenDocument), "content.xml").Descendants(), element => element.Name.LocalName == "date-style");
        Assert.Equal(openDocument, string.Concat(date.Elements().Select(part => part.Name.LocalName == "text" ? part.Value : part.Name.LocalName)));
    }

    [Fact]
    public async Task Only_chosen_columns_and_unsold_items_are_written()
    {
        await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = "ZX81", Seller = "Camille" }, true, None);
        await Hardware.SaveAsync(
            new HardwareDraft { Kind = HardwareKind.Machine, Name = "Oric", Sale = new(new DateOnly(2026, 1, 1), null, null, null, null, null, null) }, true, None);

        using var output = new MemoryStream();
        await Tables.WriteAsync(
            output, new TableRequest(HardwareKind.Machine, TableFormat.Csv, [TableColumn.Year, TableColumn.Name], false, Labels), None);

        Assert.Equal("\uFEFFYear;Name\r\n;ZX81\r\n", Encoding.UTF8.GetString(output.ToArray()));
    }

    [Fact]
    public async Task A_record_contains_its_lists_and_photos_or_no_personal_data()
    {
        byte[] photo = [0xFF, 0xD8, 0xFF, 1, 2, 3];
        var source = new AttachmentSource("camille.jpg", () => Task.FromResult<Stream>(new MemoryStream(photo)));
        var id = (await Hardware.SaveAsync(
            new HardwareDraft
            {
                Kind = HardwareKind.Machine,
                Name = "Amiga <500>",
                Processor = "68000",
                Seller = "Camille",
                Accessories = [new("Souris", 1, true, null, "Offerte par Camille")],
                Loans = [new() { Borrower = "Club Camille", Purpose = "Exposition", LentOn = new DateOnly(2026, 2, 3) }],
                Attachments = [new(Guid.CreateVersion7(), AttachmentKind.Photo, "camille.jpg", true, "\"Face\"", source)],
            },
            true,
            None)).Id!.Value;

        var page = await ExportRecordAsync(id, TableFormat.Html, false);
        Assert.Contains("<h1>Amiga &lt;500&gt;</h1>", page, StringComparison.Ordinal);
        Assert.Contains("Exposition", page, StringComparison.Ordinal);
        Assert.Contains(new DateOnly(2026, 2, 3).ToString("d", CultureInfo.CurrentCulture), page, StringComparison.Ordinal);
        Assert.Contains("alt=\"&quot;Face&quot;\" src=\"data:image/jpeg;base64," + Convert.ToBase64String(photo), page, StringComparison.Ordinal);
        Assert.Contains("Offerte par Camille", await ExportRecordAsync(id, TableFormat.Text, false), StringComparison.Ordinal);

        foreach (var format in new[] { TableFormat.Html, TableFormat.Text, TableFormat.Csv })
        {
            var shared = await ExportRecordAsync(id, format, true);
            Assert.Contains("68000", shared, StringComparison.Ordinal);
            Assert.DoesNotContain("camille", shared, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("base64", shared, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Main_photos_are_in_sheets_and_pages_but_not_in_csv_or_text()
    {
        static AttachmentDraft Photo(int width, int height, SkiaSharp.SKColor color, bool isMain)
        {
            using var bitmap = new SkiaSharp.SKBitmap(width, height);
            bitmap.Erase(color);
            using var content = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            var bytes = content.ToArray();
            return new(Guid.CreateVersion7(), AttachmentKind.Photo, "a.png", isMain, null, new AttachmentSource("a.png", () => Task.FromResult<Stream>(new MemoryStream(bytes))));
        }

        async Task<Guid> AddAsync(string name, params AttachmentDraft[] photos) =>
            (await Hardware.SaveAsync(new HardwareDraft { Kind = HardwareKind.Machine, Name = name, Notes = "secret", Attachments = photos }, true, None)).Id!.Value;
        await AddAsync("Amiga", Photo(1200, 600, SkiaSharp.SKColors.Red, false), Photo(300, 900, SkiaSharp.SKColors.Blue, true));
        await AddAsync("Bravo");
        var last = await AddAsync("C64", Photo(1600, 800, SkiaSharp.SKColors.Green, true));

        async Task<byte[]> WriteAsync(TableFormat format, bool withPhotos = true)
        {
            using var output = new MemoryStream();
            await Tables.WriteAsync(
                output, new TableRequest(HardwareKind.Machine, format, [TableColumn.Name, TableColumn.Year], false, Labels) { WithPhotos = withPhotos }, None);
            if (Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS") is { Length: > 0 } folder && withPhotos)
            {
                await File.WriteAllBytesAsync(Path.Combine(folder, $"photos.{format}"), output.ToArray(), None);
            }

            return output.ToArray();
        }

        static List<(int Width, int Height, SkiaSharp.SKColor Color)> PhotosIn(byte[] package)
        {
            using var archive = new ZipArchive(new MemoryStream(package));
            return [.. archive.Entries.Where(entry => entry.Name.EndsWith(".jpeg", StringComparison.Ordinal)).Select(entry =>
            {
                using var content = new MemoryStream();
                using var source = entry.Open();
                source.CopyTo(content);
                using var bitmap = SkiaSharp.SKBitmap.Decode(content.ToArray());
                return (bitmap.Width, bitmap.Height, bitmap.GetPixel(5, 5));
            })];
        }

        var excel = await WriteAsync(TableFormat.Excel);
        foreach (var package in new[] { excel, await WriteAsync(TableFormat.OpenDocument) })
        {
            var photos = PhotosIn(package);
            Assert.Equal([(160, 480), (480, 240)], photos.Select(photo => (photo.Width, photo.Height)));
            Assert.True(photos[0].Color.Blue > 200 && photos[1].Color.Green > 100);
        }

        XNamespace place = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
        Assert.Equal(["1", "1", "3", "3"], ReadXml(excel, "xl/drawings/drawing1.xml").Descendants(place + "row").Select(row => row.Value));
        var page = Encoding.UTF8.GetString(await WriteAsync(TableFormat.Html));
        Assert.Equal(3, page.Split("<img alt=\"\" src=\"data:image/jpeg;base64,").Length);
        foreach (var format in new[] { TableFormat.Csv, TableFormat.Text })
        {
            Assert.Equal(await WriteAsync(format, withPhotos: false), await WriteAsync(format));
        }

        Assert.Empty(PhotosIn(await WriteAsync(TableFormat.Excel, withPhotos: false)));

        // Une seule fiche.
        async Task<byte[]> WriteRecordAsync(bool withoutPersonalData)
        {
            using var output = new MemoryStream();
            await Tables.WriteRecordAsync(
                output, new RecordRequest(last, TableFormat.OpenDocument, withoutPersonalData, Labels, new Dictionary<RecordText, string>()), None);
            return output.ToArray();
        }

        Assert.Single(PhotosIn(await WriteRecordAsync(false)));
        Assert.Empty(PhotosIn(await WriteRecordAsync(true)));
    }

    [Fact]
    public async Task All_tables_share_one_file()
    {
        static AttachmentDraft Photo(SkiaSharp.SKColor color)
        {
            using var bitmap = new SkiaSharp.SKBitmap(400, 300);
            bitmap.Erase(color);
            using var content = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            var bytes = content.ToArray();
            return new(Guid.CreateVersion7(), AttachmentKind.Photo, "a.png", true, null, new AttachmentSource("a.png", () => Task.FromResult<Stream>(new MemoryStream(bytes))));
        }

        async Task AddAsync(HardwareDraft draft) => Assert.NotNull((await Hardware.SaveAsync(draft, true, None)).Id);
        await AddAsync(new() { Kind = HardwareKind.Machine, Name = "Amiga 500", Attachments = [Photo(SkiaSharp.SKColors.Red)] });
        await AddAsync(new() { Kind = HardwareKind.Machine, Name = "Secret", IsPersonal = true });
        await AddAsync(new() { Kind = HardwareKind.Peripheral, Name = "Lecteur 1541" });
        await AddAsync(new() { Kind = HardwareKind.Software, Name = "Turrican", Attachments = [Photo(SkiaSharp.SKColors.Blue)] });
        await AddAsync(new() { Kind = HardwareKind.Software, Name = "Secret 2", IsPersonal = true });

        TableRequest Request(HardwareKind kind, TableFormat format) =>
            new(kind, format, [TableColumn.Name, TableColumn.Year], false, Labels with { Title = $"<{kind}>" }) { WithPhotos = true };
        async Task<byte[]> WriteAsync(TableFormat format)
        {
            using var output = new MemoryStream();
            Assert.Equal(2, await Tables.WriteAllAsync(output, "Tous & tout", [.. Enum.GetValues<HardwareKind>().Select(kind => Request(kind, format))], None));
            if (Environment.GetEnvironmentVariable("RETRODEEPINVENTORY_SCREENSHOTS") is { Length: > 0 } folder)
            {
                await File.WriteAllBytesAsync(Path.Combine(folder, $"tous.{format}"), output.ToArray(), None);
            }

            return output.ToArray();
        }

        string[] titles = [.. Enum.GetValues<HardwareKind>().Select(kind => $"<{kind}>")];
        var excel = await WriteAsync(TableFormat.Excel);
        Assert.Equal(titles, ReadXml(excel, "xl/workbook.xml").Descendants().Where(element => element.Name.LocalName == "sheet").Select(sheet => sheet.Attribute("name")!.Value));
        Assert.Contains("Amiga 500", ReadXml(excel, "xl/worksheets/sheet1.xml").Root!.Value, StringComparison.Ordinal);
        Assert.Contains("Turrican", ReadXml(excel, "xl/worksheets/sheet3.xml").Root!.Value, StringComparison.Ordinal);
        Assert.Contains("photo3-1.jpeg", ReadXml(excel, "xl/drawings/_rels/drawing3.xml.rels").ToString(), StringComparison.Ordinal);

        var sheets = ReadXml(await WriteAsync(TableFormat.OpenDocument), "content.xml").Descendants().Where(element => element.Name.LocalName == "table").ToList();
        Assert.Equal(titles, sheets.Select(sheet => sheet.Attributes().Single(attribute => attribute.Name.LocalName == "name").Value));
        Assert.Contains("Lecteur 1541", sheets[1].Value, StringComparison.Ordinal);
        Assert.Contains("Pictures/photo3-1.jpeg", sheets[2].ToString(), StringComparison.Ordinal);

        var page = Encoding.UTF8.GetString(await WriteAsync(TableFormat.Html));
        Assert.Contains("<h1>Tous &amp; tout</h1>", page, StringComparison.Ordinal);
        Assert.Equal(titles.Length, page.Split("<table>").Length - 1);
        Assert.Contains("<h2 id=\"t3\">&lt;Software&gt;</h2>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", page, StringComparison.Ordinal);

        IReadOnlyList<TableRequest>[] refused =
        [
            [], [Request(HardwareKind.Machine, TableFormat.Csv)], [Request(HardwareKind.Machine, TableFormat.Excel), Request(HardwareKind.Work, TableFormat.Html)],
        ];
        foreach (var requests in refused)
        {
            await Assert.ThrowsAsync<ArgumentException>(() => Tables.WriteAllAsync(Stream.Null, "Tous", requests, None));
        }
    }

    [Fact]
    public async Task A_record_becomes_a_pdf_with_as_many_pages_as_needed()
    {
        // La photo illisible est laissée de côté.
        var photo = new AttachmentSource("a.jpg", () => Task.FromResult<Stream>(new MemoryStream([0xFF, 0xD8, 0xFF, 1, 2, 3])));
        var draft = new HardwareDraft
        {
            Kind = HardwareKind.Machine,
            Name = "Sharp X68000 (シャープ)",
            Notes = new string('m', 900),
            Attachments = [new(Guid.CreateVersion7(), AttachmentKind.Photo, "a.jpg", true, null, photo)],
        };
        var small = (await Hardware.SaveAsync(draft, true, None)).Id!.Value;
        var large = (await Hardware.SaveAsync(
            draft with
            {
                Name = "Grande fiche",
                Attachments = [],
                Upkeeps = [.. Enumerable.Range(1, 60).Select(number => new UpkeepDraft($"Contrôle {number}", null, null, "Remarque"))],
            }, true, None)).Id!.Value;

        Assert.Equal(1, PageCount(await ExportRecordAsync(small, TableFormat.Pdf, false)));
        Assert.InRange(PageCount(await ExportRecordAsync(large, TableFormat.Pdf, false)), 3, 8);
        Assert.Equal(1, PageCount(await ExportRecordAsync(large, TableFormat.Pdf, true)));

        static int PageCount(string pdf)
        {
            Assert.StartsWith("%PDF-", pdf, StringComparison.Ordinal);
            Assert.InRange(pdf.Length, 1000, 3_000_000);
            return pdf.Split("/Type /Page\n").Length - 1;
        }
    }

    private async Task<string> ExportRecordAsync(Guid id, TableFormat format, bool withoutPersonalData)
    {
        using var output = new MemoryStream();
        await Tables.WriteRecordAsync(
            output,
            new RecordRequest(
                id, format, withoutPersonalData, Labels, Enum.GetValues<RecordText>().ToDictionary(text => text, text => text.ToString())),
            None);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private Task<IReadOnlyList<HardwareSummary>> ListAsync() => Hardware.SearchAsync(HardwareKind.Machine, null, None);

    private Task<TableContent> ReadAsync(byte[] csv) => Tables.ReadAsync(new MemoryStream(csv), HardwareKind.Machine, Labels, None);

    private async Task<byte[]> ExportAsync(TableFormat format, bool includesSold = false)
    {
        using var output = new MemoryStream();
        await Tables.WriteAsync(
            output, new TableRequest(HardwareKind.Machine, format, TableColumns.For(HardwareKind.Machine), includesSold, Labels), None);
        return output.ToArray();
    }

    private static XDocument ReadXml(byte[] package, string name)
    {
        using var archive = new ZipArchive(new MemoryStream(package));
        using var content = archive.GetEntry(name)!.Open();
        return XDocument.Load(content);
    }
}
