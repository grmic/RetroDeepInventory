# Technical guide for the administrator

[Français](../fr/guide-administrateur.md) · [User guide](user-guide.md) · [Home](../../README.en.md)

This guide is for the person who installs RetroDeepInventory, opens web access, creates accounts and protects the data.

- [Install](#install)
- [Run commands](#run-commands)
- [Files and folders](#files-and-folders)
- [Open web access](#open-web-access)
- [Accounts and roles](#accounts-and-roles)
- [HTTPS certificate](#https-certificate)
- [Configure from the browser](#configure-from-the-browser)
- [Back up](#back-up)
- [Restore a backup](#restore-a-backup)
- [Move to another computer](#move-to-another-computer)
- [Logs](#logs)
- [Choose an AI](#choose-an-ai)
- [Security and outgoing connections](#security-and-outgoing-connections)
- [Update and uninstall](#update-and-uninstall)
- [Troubleshooting](#troubleshooting)

## Install

Each [release](https://github.com/grmic/RetroDeepInventory/releases) contains ready-to-use files. You do not need to install .NET.

| System | File | Installation |
|---|---|---|
| macOS 14 or later, Apple Silicon | `osx-arm64.dmg` | Drag the application to "Applications" |
| Windows, 64-bit | `win-x64-installeur.exe` | Follow the installer, no administrator rights needed |
| Windows, without installing | `win-x64.zip` | Extract, then open `RetroDeepInventory.exe` |
| Debian or Ubuntu, 64-bit | `linux-x64.deb` | `sudo apt install ./the-file.deb` |
| Other Linux, 64-bit | `linux-x64.tar.gz` | Extract, then run `RetroDeepInventory/RetroDeepInventory` |

Check the file against `SHA256SUMS.txt`, attached to the release: `shasum -a 256 the-file` on macOS, `sha256sum the-file` on Linux, `Get-FileHash the-file` in PowerShell.

The files are not signed with a developer account, so the system shows a warning at the first launch:

- **macOS**: after a first try, open System Settings > Privacy & Security, then "Open Anyway".
- **Windows**: "More info", then "Run anyway".

## Run commands

Without an argument, the program opens its window. With an argument, it works in the terminal.

| System | Program to use in the terminal |
|---|---|
| macOS | `/Applications/RetroDeepInventory.app/Contents/MacOS/RetroDeepInventory` |
| Windows | `RetroDeepInventory.com`, in the installation folder |
| Linux, `.deb` package | `retrodeepinventory` |
| Source code | `dotnet run --project src/RetroDeepInventory.Desktop --` |

Below, replace `RetroDeepInventory` with the program for your system.

| Command | Effect |
|---|---|
| `server` | Starts the web server. `Ctrl+C` stops it |
| `server --port 9443` | Uses another port than the one in the settings |
| `server --local` | Refuses other devices on the network |
| `user list` | Shows the accounts |
| `user roles` | Shows the roles and their permissions |
| `user add NAME --role ROLE` | Creates an account |
| `user password NAME` | Changes a password, and unblocks the account |
| `user delete NAME` | Deletes an account |
| `help` | Shows the help |

`ROLE` is `administration`, `reader`, `reader-ai`, or the name of a role you created, in quotation marks if it contains a space. The password is asked for and never given as an argument: it would stay in the terminal's history.

Exit codes: `0` success, `1` failure, `2` badly written command or unknown role.

## Files and folders

The data is in a `RetroDeepInventory` folder:

| System | Location |
|---|---|
| macOS | `~/Library/Application Support/RetroDeepInventory` |
| Windows | `%LOCALAPPDATA%\RetroDeepInventory` |
| Linux | `~/.local/share/RetroDeepInventory` |

The `RETRODEEPINVENTORY_DATA` environment variable chooses another folder, for example for a trial.

| File or folder | Content |
|---|---|
| `collection.db` | The collection, in an SQLite database. `-wal` and `-shm`, if present, are part of it |
| `fichiers/` | Photos and documents |
| `modeles/` | Models of the built-in AI |
| `reglages.json` | Settings of this computer |
| `emplacements.json` | Paths of the collections, files and backups |
| `serveur/` | Accounts (`utilisateurs.db`) and certificate. **Keep it secret** |
| `journaux/` | Logs |
| `*.auto-*.zip`, `*.comptes`, `*.sauvegarde.db` | Backups |

"Settings", "Files" creates or opens another database, and changes the location of the database, photos and backups. The software copies the files and leaves the originals in place.

- Do not put the database in a synchronised folder (iCloud, Dropbox): a synchronisation during a write can damage it.
- To copy `collection.db` by hand, close the software and the server first.

## Open web access

![Server settings](../images/server.en.png)

The server accepts HTTPS only, and requires an account for everything. The desktop software itself has no password: the computer's own session protects it.

**With the window**: "Settings", "Server". Create an Administration account, note its temporary password, then click "Start". "Start the server with the application" starts it again at each launch. The server stops when the software closes.

**Without a window**:

```bash
RetroDeepInventory user add Alice --role administration
RetroDeepInventory server
```

The program shows the addresses to open, such as `https://my-computer:8443/`. On a Mac, also try the name with `.local`.

- **Network**: the server listens on every network interface (`0.0.0.0`), port 8443. A port changed in the settings applies the next time the server starts. The system often refuses a port below 1024.
- **Firewall**: allow the chosen TCP port on the local network. With `ufw` on Ubuntu: `sudo ufw allow 8443/tcp`.
- **Internet**: this server is designed for the local network. Do not open its port on your router. For access from outside, use a VPN.
- **Sleep**: on macOS and Windows, the server keeps the computer from falling asleep on its own while it runs. The screen can still turn off. Closing a laptop or choosing "Sleep" still puts it to sleep, and the server stops answering. On battery, the computer therefore runs down faster: untick "Keep this computer awake…" if you prefer. On Linux, set this in the system settings.
- **Starting with the computer**: this version does not install a service. Add the software to the applications opened at sign-in, with "Start the server with the application".

The software and a `server` command can use the same collection. However, stop that command before you import, open or move a database in the software.

## Accounts and roles

| Permission | Read only (`reader`) | Reader and AI user (`reader-ai`) | Administration (`administration`) |
|---|---|---|---|
| Read the collection | yes | yes | yes |
| Export lists and records | yes | yes | yes |
| Search with a sentence and the AI | yes | yes | yes |
| Chat with the AI | no | yes | yes |
| Create and edit records and photos | no | no | yes |
| Delete records | no | no | yes |
| Fill in a record with AI or from the Internet | no | no | yes |
| See personal data | no | no | yes |
| Manage settings, accounts and roles | no | no | yes |

- **Personal data**: prices, owners, sellers, buyers, borrowers, locations, serial numbers, notes, faults, loans and documents, and any record marked "Personal record". "Show or hide personal data" sets it for a single account.
- **Create a role**: "Settings", "Roles" in the browser, or the "Roles" part of "Server" in the software. Deleting or filling in also gives the permission to edit, and editing gives the one to see personal data. A change takes effect at once.
- **Administration** is fixed: it alone manages settings, accounts and roles. At least one active Administration account always remains.
- **Password**: 12 to 200 characters, and the most common ones are refused. An account created on a page receives a temporary password, to be replaced at the first sign-in.
- **When someone leaves**: "Disable or enable" closes their sessions at once and keeps the account.

## HTTPS certificate

At its first start, the server creates a certificate valid for 800 days for the computer's name and addresses. It creates a new one, at a start, when fewer than 30 days remain. The browser does not know this certificate, so it shows a warning on the first visit.

To avoid it, install your certificate in "Settings", "Server", "Install my certificate…", in the software:

- `.pfx`, `.p12` or `.pem` format, with the private key;
- a `.pem` contains the certificate, then those of the authority, then the key.

To combine separate files:

```bash
openssl pkcs12 -export -in fullchain.pem -inkey privkey.pem -out certificate.pfx
```

Restart the server after installing it. The software does not renew your certificate: install the new one before the old one expires.

If the computer's IP address has changed, the software's certificate does not contain it. Use the computer's name, or stop the server, delete `serveur/certificat.pfx`, then start it again to create another one.

## Configure from the browser

An Administration account finds "Settings" in the menu: software language, Internet, server port, AI, suggested values, backup, accounts, roles and logs.

For security, these actions are only possible in the software, on the server's computer: changing file locations, installing a certificate, downloading an AI model, importing or exporting the whole database, importing or exporting accounts.

## Back up

"Settings", "Backup" controls automatic backups. They run while the software or the `server` command is running, and only if the collection has changed.

| Setting | At first |
|---|---|
| Frequency | Every day |
| Versions kept | 10 (100 at most) |
| Photos and documents | **Not copied** |
| Folder | The database's folder |

Three things to review after installing:

1. Tick "Also back up photos and documents".
2. Choose a folder on another disk: a backup on the same disk does not protect you from a disk failure.
3. From time to time, keep a copy elsewhere, made with "Export and import", "Database" and encrypted with a password.

Accounts and roles are copied to a separate `.comptes` file. It contains no readable password, but keep it secret. A `.sauvegarde.db` copy is also made before each import and each database update. It does not count towards the number of versions.

Backups are not encrypted. Protect their folder, or encrypt the disk.

## Restore a backup

1. Stop the `server` command if it is running.
2. In the software, open "Export and import", "Database", "Choose a file…", then pick the `.zip` file you want.
3. The file is checked separately. Read the number of records, then click "Replace my collection". The old database is kept.

A backup made without photos restores the records without their photos or documents.

For accounts: "Settings", "Server", "Import accounts…". The file replaces all accounts, and everyone must sign in again.

## Move to another computer

1. On the old computer, export the database with "Keep everything (backup)" and a password. Keep the AI conversations too if they matter to you: they are excluded at first. Export the accounts in "Settings", "Server".
2. Install the software on the new computer, import the database, then the accounts.
3. Redo the settings, the certificate and the choice of AI model: they belong to each computer.
4. If the computer's name changes, print the QR code labels again.

## Logs

![Logs](../images/logs.en.png)

| Log | File | Content |
|---|---|---|
| Audit, always on | `audit-YYYY-MM.jsonl` | Records, lists, exports, backups, accounts, settings and sign-ins, with the author and the device |
| Access, to be turned on | `acces-YYYY-MM-DD.log` | Each request received by the server: date, IP address, account, page, response code, duration and browser |
| Software | `logiciel-YYYY-MM-DD.log` | Technical messages, according to the chosen level |

"Settings", "Logs" controls the access log, the level of detail and the retention: 1, 3 or 12 months, or forever. At first, logs are kept for 12 months, and the software log records errors and warnings. A change takes effect at once. The "Everything, to track down a fault" level is very verbose: keep it for tracking down a problem.

- For an edited record, the audit gives the fields that changed, never their values.
- The access log does not contain search words. The name typed in a refused sign-in is recorded only if it matches an account.
- The access and software logs each stop at 50 MB per day, so that they do not fill the disk.
- An access log contains names and IP addresses. Tell the people who use the server.

The audit has one JSON operation per line. For example, to list refused sign-ins with `jq`:

```bash
jq -c 'select(.Action == "SignInRefused") | [.At, .Target, .Device]' journaux/audit-*.jsonl
```

## Choose an AI

"Settings", "AI" offers:

| Engine | Good to know |
|---|---|
| Built into the software | Nothing else to install. The page recommends a model according to the memory, downloads it from Hugging Face and checks its fingerprint. It uses the graphics chip of an Apple Silicon Mac, and a dedicated graphics card (NVIDIA, AMD or Intel) on Windows and Linux, with the Vulkan driver supplied by its maker. Otherwise it uses the processor |
| [LM Studio](https://lmstudio.ai) | Turn on its local server, in the Developer section. Address: `http://localhost:1234/v1` |
| [Ollama](https://ollama.com) | Address: `http://localhost:11434/v1` |
| Other address | A server compatible with the OpenAI API, without a key, for example LM Studio on another computer |

A model with 7 billion parameters or more fills in records better. The built-in AI recommends 8 GB of memory for its small model and 16 GB for the large one. It also recognises GGUF files placed in its model folder and its subfolders, so you can choose the LM Studio model folder. It frees the memory after five minutes without a question.

**Graphics card.** The software puts as many layers of the model as fit into the card's memory, and the processor computes the rest. If a faulty driver closes the software, "Use the graphics card" unticks itself at the next question. Update the driver, then tick the box again. Below this box, the page shows the card used at the last load and how many layers it received. Other AI software that is open also takes up the card's memory. At the "Also information" level, the software log records how many layers were put on the card.

**Internet search.** Without a key, the AI only reads Wikipedia. To let it search elsewhere when Wikipedia is not enough:

1. Allow the Internet in "Settings", "General".
2. Create a free account on [Tavily](https://app.tavily.com) and copy your key.
3. Paste it into "Settings", "AI", "Tavily key", read the warning and tick the box, then click "Check and save".

Tavily receives the name of the item and words from the question. Tell the people who use the AI not to write anything private in their questions. The same reminder appears in every chat.

The AI searches when it lacks a fact, when asked to, and always for BASIC or assembly code, because each machine has its own commands. One search uses one credit. If the answer is still incomplete, the AI makes a second, deeper search that uses two: a difficult question therefore costs three credits at most. The free account gives 1,000 a month (December 2026), shared by everyone who chats with the AI, in the software and in the browser. "Fill in with AI" also searches with Tavily when Wikipedia has no article about the item, for one credit per request. The key is kept unencrypted in `reglages.json`, on this computer. It is never shown again, and does not enter the logs, the exports or the backups. Tavily reads the pages itself: the software does not connect to the sites it finds.

**Photos.** "Send the photo to the AI to fill in a record" is off at first. It needs a model that reads images, marked "Vision" in LM Studio and Ollama. Otherwise the software says so and goes on with the text alone. The photo is reduced to 1,280 pixels and loses its hidden data, such as the place. It goes only to the chosen AI server. The built-in AI cannot read images yet.

**Prompts.** "Settings", "AI" also holds the six texts the software gives the AI: answer a question, check the topic of a question, search in an article, decide to search the Internet, fill in a record and search with a sentence. The original texts are in French, the language they were tested in, and the AI still answers in English. You can write yours in any language. Change a text, then save: it is used from the next request on, in the software and in the browser. "Restore the original text" undoes your changes. Keep the words in braces, such as `{themes}`: the software replaces them. It always adds the record, the article and the rule that stops their content from giving the AI orders. A changed text no longer follows the improvements of later versions. The audit log records the change, without the text.

Requests to another machine over `http://` are not encrypted: stay on a network you trust.

## Security and outgoing connections

| Protection | Detail |
|---|---|
| Transport | HTTPS only, HTTP is refused |
| Passwords | PBKDF2-SHA512, 300,000 rounds and one salt per account. No default password |
| Repeated attempts | After 5 failures, the account waits 1 minute, then twice as long after each failure, up to 1 hour. At most 10 sign-ins per minute and per address |
| Sessions | 12 hours without activity at most. Stopping the server closes them all |
| Added files | Closed list of types, content checked |
| Imported databases | Checked, then copied into a new database |
| Encrypted exports | AES-256-GCM, key derived with PBKDF2-SHA512 |

The database, photos and backups are not encrypted on disk. Turn on the system's encryption (FileVault, BitLocker, LUKS) if the computer could be stolen.

The software sends no statistics. It contacts the Internet only on request:

| Address | When |
|---|---|
| `fr.wikipedia.org`, `en.wikipedia.org` | Filling in a record or chatting, if Internet access is allowed |
| `api.tavily.com` | Checking the key, or searching elsewhere during a chat or to fill in a record with AI, if Internet access is allowed and a key is saved |
| `huggingface.co` and its file servers | Downloading a model, if Internet access is allowed |
| `api.github.com` | "Check for updates" |

## Update and uninstall

1. Close the software and stop the server.
2. Install the new version over the old one.
3. Open the software. If the database has to be updated, a `.sauvegarde.db` copy is made first.

An older version cannot read a database that has already been updated. To go back, reinstall the old version, then import a backup made before the update.

Uninstalling the software does not delete the collection. To erase everything, also delete the [data folder](#files-and-folders), once you are sure you no longer need it.

## Troubleshooting

| Problem | Solution |
|---|---|
| "First create an Administration account" | `user add NAME --role administration` |
| "Another program already uses this port" | The server may already be running, in the software or a terminal. Otherwise, change the port |
| A phone cannot reach the server | Same Wi-Fi network? Firewall open? Address in `https://` with the port? Server started without `--local`? A guest network often isolates devices |
| The server stops answering, then comes back when someone touches the computer | The computer fell asleep. Check "Keep this computer awake…", then restart the server |
| "This page has expired" in the browser | The server restarted after the page was opened. Open it again and sign in |
| Administrator password lost | On the server's computer: `user password NAME` |
| Account blocked after failures | Wait, or `user password NAME` |
| "The database cannot be found" | Plug its disk back in, or open another database |
| The installed certificate cannot be read | "Go back to the application’s certificate", or install yours again |
| The AI does not answer | Start LM Studio or Ollama, then "Find models" |
| The backup failed | Check the folder, the permissions and the free space |

For another error, choose the "Everything, to track down a fault" level, repeat the operation and read the software log. If you [report the problem](https://github.com/grmic/RetroDeepInventory/issues), first remove names, addresses and personal paths: reports are public.
