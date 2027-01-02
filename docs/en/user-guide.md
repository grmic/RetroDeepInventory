# User guide

[Français](../fr/guide-utilisateur.md) · [Administrator guide](administrator-guide.md) · [Home](../../README.en.md)

RetroDeepInventory keeps the inventory of your retro computer collection: machines, peripherals, software, books and documents, photos, documents and prices. Everything stays on your computer. This guide covers everyday use. Installation, the web server, accounts and backups are described in the [administrator guide](administrator-guide.md).

- [First steps](#first-steps)
- [Dashboard](#dashboard)
- [Fill in a record](#fill-in-a-record)
- [Find an item](#find-an-item)
- [Follow the life of an item](#follow-the-life-of-an-item)
- [Get help from the AI](#get-help-from-the-ai)
- [Export and import](#export-and-import)
- [Print labels](#print-labels)
- [Use a browser, a phone or a tablet](#use-a-browser-a-phone-or-a-tablet)
- [Change the language](#change-the-language)
- [Frequently asked questions](#frequently-asked-questions)

## First steps

1. [Install the software](administrator-guide.md#install), then open it. An empty collection is created.
2. Open "Machines", "Peripherals", "Software" or "Books and documents", then click "Add".
3. Enter at least a name, then click "Save". Everything else is optional and can wait.

Your data is backed up once a day when it has changed. **Photos and documents are not in this backup at first**: tick "Also back up photos and documents" in "Settings", "Backup" to protect them too.

## Dashboard

![Dashboard](../images/dashboard.en.png)

It opens at startup and shows:

- the number of machines, peripherals, software titles, and books and documents;
- the estimated value and the price paid, currency by currency;
- current loans, faults, and maintenance for the next 30 days, with late items first.

Click a line to open its record. Sold items are not counted.

## Fill in a record

![A machine's record](../images/record.en.png)

Drop-down lists suggest values, but you can always type something else. If a value does not exist yet, "Create and save" adds it to the list. To rename or delete a value, open "Settings", "Suggested values". A value used in a record cannot be deleted.

| Part | What goes there |
|---|---|
| Model | Name, manufacturer, reference written on the item or its box, machine (Commodore, MSX, Atari…), category, year |
| Technical sheet | Processor, memory, display, sound, ports and other specifications |
| Record dates | Entry date and update date. The software fills them in when you save, and you can change them |
| Your item | Working state, condition, original box and manual with their condition, keyboard, a machine's graphics card and operating system, rarity (No, Yes, Rare, Very rare, Impossible to find), serial number, location, owner |
| Storage | For a machine or peripheral: its disks and drives, one per line, with the type, interface and capacity. For example, a 120 GB IDE hard disk and a 50 GB SCSI hard disk |
| Battery and power supply | For a machine or peripheral: battery type, number of batteries, and the charger or power supply with its voltage, connector and reference. Tick "Available" if you have it |
| Accessories and cables | What comes with the item, what it is for, and what is missing |
| Purchase and estimated price | Price paid, seller, and your estimates. Buttons open a price search in your browser |
| Photos and documents | Photos, invoices, manuals |

The technical sheet is shared by all items of the same model. If you own two Commodore 64s, create two records with the same name and manufacturer: each keeps its own condition, photos and price.

To go faster, open the first record and click "Duplicate": a new record opens, already filled in. It joins the collection only if you save it. The serial number, purchase, faults, maintenance, loans, sale, photos and documents are not copied, because they belong to the first item.

**Peripherals.** Enter the type, the connector, and the compatible machines or models. A machine's record then shows the compatible peripherals and software in your collection.

**Software.** Enter the platform (MSX, Amiga…), the type, the genre and the media, with their number, format and capacity. An MSX cartridge can also have an SCC sound chip or be a MegaROM. "Original copy" is set to Yes or No: Yes for a copy sold by the publisher, No for a duplicate made later. The same title can exist on several platforms. Under "Compatible with", each row can name the operating system it needs (MS-DOS, Windows 98, MSX-DOS…), with or without a machine. The choices come from the "Operating systems" list, in "Settings" then "Suggested values", which machine records also use.

**Books and documents.** Books, manuals, data sheets, magazines, posters, catalogues, schematics: enter the title, publisher, type, issue or edition, authors, ISBN or reference, pages, dimensions, format (paper or digital) and languages. "Complete" is set to Yes or No, with what is missing. The condition is not shown for a digital item. Two issues of the same magazine are two different works. If you own a paper book and its PDF, create one record and attach the PDF. With the related machines filled in, the machine's record shows the work (in the software, not in the browser). "Fill in with AI" and "Fill in from the Internet" are not available here.

**Photos and documents.** A photo can be a JPEG, PNG, WebP or HEIC (iPhone) file, up to 50 MB. A HEIC photo is converted to JPEG, without the place where it was taken, and the original is not kept. A document can be a PDF, EPUB, text, Markdown, CSV, RTF, Word, Excel, LibreOffice or image file, up to 500 MB. Choose the main photo: it appears in lists and exports. Click a thumbnail to see the photo larger, even before saving the record in the software; Escape or another click closes it.

## Find an item

![List view](../images/list.en.png)

- **By words**: type in "Search". The list narrows as you type.
- **"Records" or "List" view**: in the "List" view, "Columns…" chooses what is shown. Tick "Photo" to see the main photo of each item in the first column, and click a photo to see it larger (in the software, the Space key shows the photo of the selected row). Click a heading to sort, drag its edge to resize it, or drag the heading to move the column. To edit an item, select its row then "Edit", or double-click it: its record opens beside the list and follows the selected row. "Close record" gives the space back to the list.
- **Sold items**: they are hidden. Tick "Also show sold items" to see them.
- **By sentence**: once an AI is chosen, type for example "my Commodores from before 1985 that work but have no box", then click "Search with AI". The criteria it understood are shown, and a click removes any of them. Results always come from your collection. A synonym that is not in your lists, such as "screen" for "Monitor", is not recognised.

### Write a query

A search that starts with "?" is a query. It is exact and does not use the AI. For example, MSX machines without an estimated price:

```
? machine:MSX and not estimate
```

As you type, a list suggests the fields, then the values in your collection. The arrows choose, Tab or Enter writes, Esc closes. The "?" button in the search box shows examples to try and every field. In the browser it is called "Query help", and there are no suggestions while you type.

| Writing | Meaning | Example |
| --- | --- | --- |
| `field:value` | contains this text, or equals this number, date or choice | `manufacturer:texas` |
| `field=value`, `field!=value` | is exactly, is not (an empty field counts as different) | `machine=MSX` |
| `<` `>` `<=` `>=` | compares a number, a date or the rarity | `year<1985`, `rarity>=rare` |
| `field` | is filled in, or is "yes" | `box`, `fault` |
| `not field` | is empty, or is not "yes" | `not photo` |
| `and`, `or`, `( )` | combines. With no word, it means "and". "and" comes before "or" | `box and (machine:MSX or machine:Atari)` |
| `sort:field+`, `sort:field-` | sorts upwards or downwards, at the end of the query. Records without a value come last | `machine:MSX sort:year-` |
| `\| words` | also looks for words in the whole record | `? machine:MSX \| konami` |

- Put a value of several words in quotation marks: `manufacturer:"Texas Instruments"`.
- Capitals and accents do not matter.
- Write a date as `1985`, `1985-06`, `1985-06-24` or `24.6.1985`.
- "machine" also finds the platform of a program and compatible machines.
- "estimate" compares the minimum and the maximum of the latest estimate: either is enough. Currencies are not converted.
- "fault" only counts faults that are not repaired yet.
- A sale field, such as `sold`, also shows sold items.
- **Language**: the words follow the language of the interface. English is always accepted. In the browser, a bookmark is shown in the language of the person who opens it.

### Keep a query

The "★" button in the search box opens "My queries":

1. Write your query, then click "★".
2. Give it a name and click "Save the shown query".
3. To run it again, click "★", then its name.

- A name already in use replaces the old query.
- The list is the same for machines, peripherals, software, and books and documents. A query that does not suit the open page is greyed out, and its tooltip says why.
- Queries are kept in your collection, so they are in its backups too. They change language with the interface.
- The database export removes them as soon as you leave out or anonymise personal data, because a query can name a person or a place. Only conversations with the AI do not count.
- **In the browser**: "My queries" is above the list. You need the right to edit records to add or delete one. An account that cannot see personal data does not see queries that mention it, or those with free words after "|".

## Follow the life of an item

- **Fault**: "Describe a fault" keeps the date, the problem, what you already tried and the solution. Tick "Repaired" when it is fixed.
- **Maintenance**: note a job to do, such as removing a battery, with a date. On that date, "Maintenance due" appears above the list. Without a date, the job is due at once.
- **Loan**: note who, why, the dates, and the condition before and after. Keep finished loans: they form the history of the item.
- **Sale**: tick "This item has been sold", then note the date, price, fees and buyer. The record stays in the collection, with the sold items.

## Get help from the AI

The AI and the Internet are optional. The AI is chosen once in ["Settings", "AI"](administrator-guide.md#choose-an-ai).

- **Fill in from the Internet** reads a Wikipedia article and suggests values. Internet access is off at first: the software asks for your permission the first time.
- **Fill in with AI** asks the chosen model. If Internet access is allowed, the AI reads the Wikipedia article first. If there is none and a search key is saved, it reads pages found with Tavily, listed below the message. Otherwise it answers from memory and is wrong more often. From memory, it fills in only the empty fields, and suggests nothing if it does not know the item well. For software it does not know well, it still suggests its values, but leaves them unticked. A typing mistake in the name is accepted (“Halfe-Life” finds “Half-Life”) if the numbers are right and the name has at least eight characters. Enter the manufacturer, the machine and the category first: they help it recognise the item.
- **Photo read by the AI**: if "Send the photo to the AI" is on in "Settings", "AI", "Fill in with AI" also reads what is written on the main photo. Choose another one near the button, such as the back of the box, or "No photo". A value from the article wins over the photo, and the photo wins over the AI's memory.
- **Chat with the AI** answers questions about a saved record. A question that names no item is about the open record. In a fault, "Ask the AI for help" helps to find the cause. The AI turns down topics unrelated to the collection or to computing. With Wikipedia ticked, it receives the start of the article and the passages related to your question. If a search key is saved, also tick "Search elsewhere on the Internet if Wikipedia is not enough": the AI searches if the article or its first answer does not give what you ask. The pages it read appear below its answer, and the question sent to Tavily above the input box. To force a search, write "search the Internet" in your question.

Tick only the values you accept, then check the record and save it. **The AI can be wrong**: always check, especially before working on an open device.

| Function | What is sent |
|---|---|
| Fill in from the Internet | To Wikipedia: the name and the manufacturer |
| Fill in with AI | To the AI: the name, the manufacturer, the technical values already in the record and the suggested values, and a reduced photo if sending it is on. To Wikipedia, if Internet access is allowed, then to Tavily, without an article and with a key: the name and the manufacturer |
| Search with AI | To the AI: your sentence |
| Search elsewhere on the Internet | To Tavily: the name, manufacturer and platform of the item, with words from your question. So do not write anything private in a question |
| Chat with the AI | To the AI: your question, the technical sheet, modifications, accessories and faults. Never prices, people, places, the serial number or notes |

With the built-in AI, or LM Studio or Ollama on your computer, these requests do not leave your machine.

## Export and import

| You want to | Do this |
|---|---|
| Print or send a record | "Export the record…", then PDF. HTML and text also contain the whole record |
| Get a table of your collection | "Export and import", "Tables". Choose Excel, LibreOffice, CSV, HTML or text, then the columns |
| Get all the tables in one file | "Tables", then "All tables" in the drop-down list. Excel and LibreOffice/OpenOffice have one sheet per table, HTML puts them one after the other |
| Give a list with nothing personal | The same, with "Without personal data" |
| Copy the whole collection | "Database", "Keep everything (backup)" |
| Share the collection | "Database", "Protect my data (sharing)". Each group of data is kept, anonymised or excluded |
| Add many items at once | "Tables", "Save a template…", fill in that CSV, then "Choose a CSV…" |

- **Personal record**: tick this box at the top of a record, or below the notes in the browser, to treat the whole record as personal data. It is then left out of tables, unless you use "Include personal records". In "Database", the "Personal records" line lets you keep or exclude them. A message says how many records were left out. You can still export the record on its own, but not "Without personal data". Automatic backups keep them.
- The main photo can be included in Excel, LibreOffice and HTML tables.
- A database export can be encrypted with a password of at least 12 characters. **Without that password, nobody can open the file again, not even you.**
- In the "Storage" column of a CSV, write the type, interface and capacity separated by `>`, and the disks separated by `|`: `Hard disk > IDE > 120 GB | Hard disk > SCSI > 50 GB`.
- A CSV is fully checked before the import. If it contains an error, nothing is created and the errors are listed. Importing the same file twice creates duplicates. The limit is 20 MB and 10,000 lines.
- **Importing a database replaces your collection.** A copy of the old one is kept in the backup folder.

## Print labels

A label shows the item's name, manufacturer, year and a QR code. A phone that reads the code opens the record in its browser.

1. Open "Export and import", "Labels", and tick the items. "All" does not take personal records: tick them one by one.
2. Choose Word or LibreOffice, then your A4 sheet: 63.5 × 33.9 mm (24 per page), 63.5 × 38.1 mm (21), 70 × 37 mm (24), 99.1 × 38.1 mm (14) or 99.1 × 57 mm (10).
3. If the sheet is partly used, enter the first free label.
4. Check the web server address, then click "Export…".
5. Print at 100%, without "fit to page". Try it on plain paper first.

In the browser, "Labels with a QR code" does the same for the records on screen, except personal records: ask for their label from the record itself.

For the code to work, the [web server](administrator-guide.md#open-web-access) must be running and the phone must be on the same network. If the computer's name or the port changes, labels already in place stop working.

## Use a browser, a phone or a tablet

![The collection on a phone](../images/phone.en.png)

Ask the administrator for the address, your account name and your temporary password. At the first sign-in, you choose your own password, with at least 12 characters.

- **Browser warning**: it is normal on the first visit when the server uses the certificate created by the software. Check that the address is the one the administrator gave you before you continue.
- **What you can do depends on your role**: a missing button is an action your role does not allow. A read-only account sees neither personal data nor personal records.
- **Exporting** downloads the records on screen, with the current search and sorting. Personal records are left out unless you include them.
- **AI conversations**: if your account cannot edit records, they disappear when the server stops.
- **Record changed elsewhere**: if someone changed the record after you opened it, nothing is saved. Open it again to see the changes.
- **In the desktop software**, a record changed in a browser appears within a few seconds. What you are typing stays in place. A page already open in a browser must be reloaded.

After several refused passwords, wait a few minutes. If you forgot yours, the administrator can give you a new one.

## Change the language

Open "Settings", "General", "Language". At first, the software uses the language of your system, or French if that language is not translated: the menu is then "Configuration", "Général", "Langue". A change applies the next time the software starts. In the browser, the "English" or "Français" button acts at once. Your records and the values in the lists are not translated.

In the same place, "Date format" sets how dates are written, for example 31.12.2026, 31/12/2026 or 2026-12-31. The change is immediate, and also applies to exports. CSV and text files always keep year-month-day. In the browser, each person can choose their own format: click your name at the top of the page.

## Frequently asked questions

**An item has disappeared from the list.** Clear the search and the criteria, then tick "Also show sold items".

**I deleted a record by mistake.** A [backup](administrator-guide.md#restore-a-backup) can bring it back, but the whole collection then returns to that date.

**The AI is very slow.** The first request loads the model and can take several minutes. On Windows and Linux, the built-in AI uses a graphics card that has its own memory. Without one, or if the model is too large for it, the processor does the work and the answer takes longer. Check that "Use the graphics card" is ticked in "Settings", "AI", or choose a smaller model.

**How do I know if there is a new version?** "About", "Check for updates". Nothing installs itself.
