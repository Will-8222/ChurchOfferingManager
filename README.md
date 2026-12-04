Church Offering Manager

A simple, locally hosted church offering management application designed to replace spreadsheet-based offering tracking with an organized, easy-to-use system.

Church Offering Manager allows churches to record offerings, track weekly and monthly totals, review historical records, and generate reports — all without relying on a cloud service or internet connection.

Features

Offering Entry

Record Sunday Morning offerings.

Record Sunday Night offerings.

Record Wednesday Night Missions offerings.

Track monthly Church Principal (Loan) offerings.

Track monthly School offerings.

Prevent duplicate entries for the same service or monthly offering period.

Dashboard

View the current Sunday's offering totals.

View monthly Sunday offering totals.

Track monthly and yearly Church Principal totals.

View Missions and School offering totals separately.

Reports & Statistics

Browse offering history.

Edit previously entered offerings.

Generate monthly reports.

View annual offering summaries.

Review offering statistics and trends.

Backup & Restore

Create backups of the church offering database.

Restore the database from a previous backup.

Automatically create a safety backup before restoring.

Preserve offering records when updating or reinstalling the application.

Technology

Church Offering Manager is built using:

C# / .NET 10

ASP.NET Core Razor Pages

WPF

WebView2

Entity Framework Core

SQLite

Bootstrap

The application runs locally on the Windows computer and uses an embedded WebView2 browser for its interface.

Installation

Download the latest installer from the repository's Releases section.

Download ChurchOfferingManagerSetup.exe.

Run the installer.

Follow the installation prompts.

Launch Church Offering Manager from the Start Menu or desktop shortcut.

The installer includes the application and its .NET dependencies. Microsoft Edge WebView2 Runtime is installed if it is not already present.

Data Storage

Offering records are stored locally in a SQLite database:

%LOCALAPPDATA%\ChurchOfferingManager\churchofferings.db

Application backups and WebView2 user data are also stored under the application's local AppData folder.

Important: Uninstalling or updating the application does not intentionally remove the offering database. However, maintaining separate backups is strongly recommended.

Development Requirements

To build the application from source, you will need:

Windows 10 or Windows 11

Visual Studio 2026 or a compatible .NET development environment

.NET 10 SDK

Microsoft Edge WebView2 Runtime

Inno Setup (only if building the Windows installer)

The solution contains two projects:

ChurchOfferingManager — ASP.NET Core application and offering management functionality.

ChurchOfferingManager.Desktop — WPF desktop application that hosts the web interface.

Project Goals

The goal of this project is to provide a straightforward, dependable way for churches to manage offering records without the complexity of larger church management systems.

It is designed to be:

Easy to use.

Locally stored and offline-capable.

Simple to maintain.

Easy to back up and restore.

Suitable for churches that currently rely on spreadsheets.
