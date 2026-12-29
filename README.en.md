# RetroDeepInventory

[Français](README.md)

Inventory software for a retro computer collection: machines, peripherals, software, photos, documents and prices. It runs on macOS (Apple Silicon), Windows and Linux, and keeps everything on your computer.

![Dashboard](docs/images/dashboard.en.png)

## Documentation

- **[User guide](docs/en/user-guide.md)**: fill in records, search, export, print labels, use the AI and the browser.
- **[Technical guide for the administrator](docs/en/administrator-guide.md)**: install, open web access, manage accounts, back up, read the logs, troubleshoot.

## What it does

- Complete records, with condition, accessories, faults, maintenance, loans and sales.
- Exports to PDF, Excel, LibreOffice, CSV, HTML and text, and import from a CSV or a database.
- An optional AI, built in or through LM Studio and Ollama, to fill in a record, search with a sentence and understand a fault.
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

The notes for developers are in the [French README](README.md#organisation-du-code).

## Licence

[MIT](LICENSE), © 2026 Micg. The software is provided as is, without warranty, and the author excludes liability under the terms of this licence. The libraries it uses keep their own licences: see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
