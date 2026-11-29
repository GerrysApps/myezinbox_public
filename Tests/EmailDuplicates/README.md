Run on Windows with the .NET 9 SDK:

```powershell
dotnet run --project Tests/EmailDuplicates/EmailDuplicates.csproj
```

This console regression harness compiles the production `EmailsTable` and
`SqliteTable` against SQLite. It uses a temporary database and substitutes only
the UI/registry helpers and message DTO; no real mailbox or app data is accessed.

It verifies existing-database migration, deleting freshly downloaded objects using
their assigned row IDs, moving mail to Trash and refreshing, permanent deletion,
Spam deletion, both cleanup paths, quoted Message-IDs, preexisting duplicate rows,
account isolation/reset, and persisted history in a second process.
