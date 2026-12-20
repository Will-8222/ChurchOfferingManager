# Church Offering Manager

A locally hosted Windows application for recording church offerings, reviewing historical records, and generating reports without relying on a cloud service.

## Features

### Offerings and dashboard

- Record Sunday morning, Sunday night, Wednesday missions, loan/principal, school, and Special / Other offerings. Use notes to describe special offerings; multiple special offerings can be recorded on the same date.
- Quickly add an offering for today from the dashboard, including optional notes for Special / Other. Use Enter Offering to choose another date or add notes to other types. Sunday and Wednesday entries require their matching service day.
- Sunday offering entry defaults to morning before 2:00 PM and night from 2:00 PM based on the computer's local time; you can change the selection.
- Prevent duplicate entries for the same service or monthly loan/school period.
- Browse and edit offering history, view dashboard totals, and review statistics and trends.

### Reports

- View monthly reports by week and yearly reports by month.
- Filter reports by offering category and select a month or year.
- Export monthly and yearly reports to PDF or Excel, or print a clean report layout.
- Show a centered church logo or name on printed and PDF reports. The logo takes precedence when enabled and available; otherwise, the enabled church name is used.

### Settings and data management

- Set the church name and upload a PNG, JPG, or WEBP logo.
- Independently enable or disable Loan and School offerings. Disabled types cannot be entered or imported and are hidden from history, dashboard, statistics, reports, exports, and their totals. Existing records are preserved and reappear when the type is re-enabled.
- Independently show or hide the navigation-bar logo and church name. Printed and PDF reports have separate branding controls.
- Download a database backup or configure automatic backups on startup and/or shutdown, including a retention limit. Enable automatic backups, choose the events and folder, and save the settings; the latest backup status appears in Settings. Desktop shortcuts open the local safety-backup folder and the saved automatic-backup folder; downloads go to the location chosen in the download dialog.
- Restore a database backup; a safety backup is created first. After the backup is validated and prepared, use the restart button in the Restore Database section to apply it. Changes made before restarting are replaced by the restored backup.
- Wipe the database from the Settings danger zone after typing the confirmation. This immediately clears offering records and church settings, after saving a safety database backup in the local Backups folder. Existing backups, automatic backup settings, and uploaded logo files remain on disk. A pending restore must be completed first.
- Preview and import offerings using a standard CSV template. Legacy Excel and Word imports are available for specific older formats.

## Importing offerings

In **Settings > Data Management > Import Offerings**, download the CSV template and fill it in using a spreadsheet editor or text editor. Save it as UTF-8 CSV with one offering per row, for example:

```csv
Date,OfferingType,Amount,Notes
2026-01-04,SundayMorning,125.50,
2026-01-07,Wednesday,40.00,
2026-01-01,Special,200.00,Relief fund
```

- The `Notes` column is optional; existing three-column files with the header `Date,OfferingType,Amount` remain supported. Quote notes containing commas or line breaks.
- Use dates in `YYYY-MM-DD` format, from 2000 through 2100. Sunday and Wednesday offerings must fall on the corresponding day; loan, school, and special entries can use any date.
- Offering types are `SundayMorning`, `SundayNight`, `Wednesday`, `Loan`, `School`, and `Special` (case-insensitive). Amounts must be positive, use a decimal point, and have at most two decimal places. Do not include currency symbols or thousands separators.
- Each CSV can contain up to 200 offerings and be at most 1 MB. Split larger imports into batches. An invalid row prevents the preview; correct it and upload the file again.
- Review the preview before importing. Duplicate service entries on the same date, and duplicate loan or school entries in the same month, are skipped. Special entries are always imported, even on repeated imports, so check the preview carefully.

### Legacy Import (Specific Formats)

These importers were built for particular older records, not arbitrary Excel or Word files. Use the CSV template for other layouts, and always review the preview before importing:

- **Yearly Excel tracker:** month-named worksheets (January through December; `Febuary` is also accepted). Weekly Sunday morning, Sunday night, and Wednesday values are in columns B, C, and D, rows 3–7; loan is in E10 and school in E12. Choose the year during import.
- **Older monthly Excel workbooks:** the first worksheet has weekly values in columns B, C, and D, rows 2–6, and the loan amount in E9. Include the month name in each filename; upload up to 12 files and choose the year.
- **Word documents:** paragraphs contain a numeric date such as `1/4/2026`, followed by recognized service labels such as `Sunday Morning`, `Sunday Night`, or `Wednesday Night`, and dollar amounts such as `$125.50`. Choose the year; matching service entries are extracted.

## Installation

Download the latest installer from the repository's [Releases](../../releases) section, if available. Run `ChurchOfferingManagerSetup.exe` and follow the installation prompts, then launch Church Offering Manager from the Start menu or desktop shortcut.

The installer includes the application and its .NET dependencies. Microsoft Edge WebView2 Runtime is installed if it is not already present.

## Data and backups

Offering records are stored locally in a SQLite database:

```text
%LOCALAPPDATA%\ChurchOfferingManager\churchofferings.db
```

Backups and WebView2 user data may also be stored under the application's local AppData folder. Automatic backups can be saved to a folder chosen in Settings, including a cloud-synced folder.

**Keep separate backups.** Uninstalling or updating the application does not intentionally remove the offering database, but a separate backup protects against data loss. The database backup does not include the uploaded logo file; keep a copy of the original logo separately.

## Development

Requirements:

- Windows 10 or Windows 11
- Visual Studio 2026 or a compatible .NET development environment
- .NET 10 SDK
- Microsoft Edge WebView2 Runtime
- Inno Setup when building a Windows installer

Open `ChurchOfferingManager.slnx` in Visual Studio and build the solution. The two projects are:

- **ChurchOfferingManager**: ASP.NET Core Razor Pages application using Entity Framework Core and SQLite.
- **ChurchOfferingManager.Desktop**: WPF desktop host using WebView2.

The application also uses Bootstrap, ClosedXML for Excel workbooks, and QuestPDF for PDF reports. Database migrations are applied when the application starts.

### Building the installer

1. Publish the desktop project to a clean folder from the repository root:

   ```powershell
   dotnet publish .\ChurchOfferingManager.Desktop\ChurchOfferingManager.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\artifacts\publish
   ```

2. Download Microsoft's **Evergreen Bootstrapper** from the [WebView2 download page](https://developer.microsoft.com/microsoft-edge/webview2/) and save it as `Prerequisites\MicrosoftEdgeWebView2Setup.exe` in the repository. The bootstrapper is not included in this repository and requires an internet connection on a computer that needs the runtime.
3. Set `MyAppVersion` in `Installer\ChurchOfferingManager.iss` for the release, then open that script in Inno Setup and compile it. The installer is written to `artifacts\installer`.

The script keeps the existing installer AppId and installs the machine-wide WebView2 Runtime before the application when needed. It excludes databases and uploaded logos from the publish payload, and preserves existing logos in the application's uploads folder during upgrades and uninstall. Standard users receive modify access to that uploads folder only; uploaded logos are therefore shared with other users of that installation. The database and backups remain in each user's AppData folder.

If Inno Setup reports that no files match `artifacts\publish\*`, publish the desktop project using step 1 before compiling. If it reports that the WebView2 installer is missing, verify the `Prerequisites` filename above.

## Project goals

Provide a straightforward, locally stored offering manager that is easy to use, maintain, back up, and restore, particularly for churches moving away from spreadsheets.
