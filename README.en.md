# RetroDeepInventory

[Français](README.md)

Inventory software for a retro computer collection: machines, peripherals, software, books and documents, photos, documents and prices. It runs on macOS (Apple Silicon), Windows and Linux, and keeps everything on your computer.

![Dashboard](docs/images/dashboard.en.png)

## Documentation

- **[User guide](docs/en/user-guide.md)**: fill in records, search, export, print labels, use the AI and the browser.
- **[Technical guide for the administrator](docs/en/administrator-guide.md)**: install, open web access, manage accounts, back up, read the logs, troubleshoot.

## What it does

- Complete records, with condition, accessories, faults, maintenance, loans and sales.
- Exports to PDF, Excel, LibreOffice, CSV, HTML and text, and import from a CSV or a database.
- An optional AI, built in or through LM Studio and Ollama, to fill in a record, search with a sentence, answer a question and understand a fault. It can read Wikipedia and, with a free key, search elsewhere on the Internet.
- Access from a browser, a phone or a tablet, with accounts and roles.
- Automatic backups and a log of operations.
- An interface in French and English.

## Install

Download the file for your system from the [releases](https://github.com/grmic/RetroDeepInventory/releases), then follow the [installation steps](docs/en/administrator-guide.md#install).

## Run from the source code

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows, macOS with Apple Silicon, or Linux.

```sh
dotnet run --project src/RetroDeepInventory.Desktop
```

## Personal data

Every stored piece of data is classified in the code with `[PersonalData]`: people, contacts and places, prices, serial numbers, free text, files. The database export lets you keep, anonymise or leave out each group. A test fails if a new piece of data is not classified.

The export can be encrypted with a password (AES-256-GCM, key derived with PBKDF2-SHA512). An imported database is never opened directly: it is checked, then its data is copied into a new database. The collection it replaces is kept as a backup.

Wikipedia receives only the name and manufacturer of the item. To fill in a record, the AI you chose also receives the suggested choices, and a reduced photo if you turned that on. With an optional Tavily key, the AI also searches elsewhere on the Internet to answer a question: Tavily receives the name of the item and words from the question.

## Code layout

| Project | Role | May depend on |
| --- | --- | --- |
| `Domain` | Rules of the collection | nothing |
| `Application` | Use cases, module interfaces | `Domain` |
| `Data.Sqlite` | Database | `Application` |
| `Files` | Photos, documents and model files | `Application` |
| `Online` | Updates, Wikipedia, Tavily, LM Studio, Ollama and model downloads | `Application` |
| `EmbeddedAi` | Built-in AI, with LLamaSharp and llama.cpp | `Application` |
| `Pdf` | PDF record, drawn with Skia | `Application` |
| `Presentation` | Translated texts and labels, shared by the software and the browser | `Application` |
| `UI` | Avalonia screens | `Application`, `Presentation` |
| `Web` | Server and browser pages | `Application`, `Presentation` |
| `Desktop` | Assembles the modules, starts the application | all |

`Architecture.Tests` checks these dependencies at every automatic build.

## Develop

```sh
dotnet test
```

- **Texts:** no text in the screens. French is in `src/RetroDeepInventory.Presentation/Localization/Strings.resx`, English in `Strings.en.resx`. To add a language, add a `Strings.xx.resx` file, its code in `AppLanguage.cs`, its name in `SettingsViewModel.cs` and its lists in `StarterLists.cs`. The texts `Query_Field…`, `Query_Value…`, `Query_And`, `Query_Or`, `Query_Not` and `Query_Sort` are the words of queries, each a single word, separated by ";": the first is shown, the others are accepted. A test refuses a word with two meanings. The tests report missing translations. Code comments, technical log messages and the original AI prompts are in French.
- **Database:** after a model change, `dotnet tool restore`, then `dotnet ef migrations add ChangeName --context InventoryDbContext --project src/RetroDeepInventory.Data.Sqlite`. Web accounts have their own database: `--context AccountDbContext --output-dir Accounts/Migrations`.
- **Packages:** versions are in `Directory.Packages.props` and locked by the `packages.lock.json` files. A known vulnerability fails the build.
- **Built-in AI:** `RETRODEEPINVENTORY_MODELE=/path/model.gguf dotnet test tests/RetroDeepInventory.EmbeddedAi.Tests` adds a test with a real model.
- **Libraries:** a new library must be added with its licence to `THIRD-PARTY-NOTICES.txt`. A test checks this.
- **Icon:** `python3 build/icon/draw.py` draws it again.
- **Telemetry:** Avalonia's build tools send usage statistics. `AVALONIA_TELEMETRY_OPTOUT=1` turns them off. The application sends no statistics.

## Publish a release

On GitHub, create a release with a tag such as `v0.1.0`. GitHub tests the code, builds the binaries for the three systems, checks that each one starts, then attaches them to the release with their checksums.

## Licence

[MIT](LICENSE), © 2026 Micg. The software is provided as is, without warranty, and the author excludes liability under the terms of this licence. The libraries it uses keep their own licences: see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
