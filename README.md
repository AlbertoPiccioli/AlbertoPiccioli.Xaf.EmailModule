# XAF Email Module

A DevExpress XAF module for sending and reading emails from XAF applications.

## Features

- **SMTP Provider** — Send emails via SMTP/IMAP using MailKit, with support for HTML body, PDF attachments, sent folder copy (IMAP), and demo mode.
- **Microsoft Graph Provider** — Send and read emails via Microsoft Graph API using Azure AD app credentials (ClientSecretCredential), with support for HTML body, PDF attachments, inbox reading, and demo mode.
- **Provider Selection** — Choose between SMTP and Microsoft Graph at the settings level. The UI automatically shows/hides fields based on the selected provider.
- **Demo Mode** — Redirect all outgoing emails to a test recipient, regardless of the provider.
- **XAF Integration** — Includes a settings business object (`EmailSettings`), navigation item, detail view controller with a "Test Settings" action, and conditional field visibility.

## Supported Providers

| Feature | SMTP | Microsoft Graph |
|---|---|---|
| Send email | Yes | Yes |
| Send async | Yes | Yes |
| PDF attachments | Yes | Yes |
| HTML body | Yes | Yes |
| Demo mode | Yes | Yes |
| Read inbox | No | Yes |
| Read unread messages | No | Yes |

## Getting Started

1. Add the `AlbertoPiccioli.Xaf.EmailModule` NuGet package to your XAF application (`dotnet add package AlbertoPiccioli.Xaf.EmailModule`).
2. Register the module in your application's `Module.cs`.
3. Add `EmailSettings` to your `DbContext`.
4. Run the application and navigate to the **Email Settings** view to configure your provider.

### SMTP Configuration

Set the provider to **Smtp** and fill in:
- SMTP Server and Port
- Username and Password
- (Optional) Enable IMAP and configure the sent folder

### Microsoft Graph Configuration

Set the provider to **MicrosoftGraph** and fill in:
- Tenant ID, Client ID, Client Secret (from your Azure AD app registration)
- Sender Email (the mailbox to send from)

The Azure AD app requires the `Mail.Send` and `Mail.Read` application permissions in Microsoft Graph.

## Requirements

- .NET 9.0
- DevExpress XAF v25.2
