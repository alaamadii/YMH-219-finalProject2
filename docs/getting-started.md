# Installation and getting started

## Current supported workflow

The repository currently builds and tests the backend on Windows. .NET 10 WinForms CLI build support and DevExpress WinForms 26.1.7 compatibility are verified. The development machine has DevExpress components and a local NuGet feed installed, but the available Universal Trial does not authorize creating this application under its EULA. DevExpress support confirmed on 2026-12-11 that it does not offer a free student licence. An authorized full licence or separate written authorization is therefore required, and the repository does not yet produce a runnable desktop executable.

Prerequisites:

- Windows 10/11 x64
- .NET SDK 10.0.402 or a compatible .NET 10 SDK
- Git
- Network access for the first NuGet restore and vulnerability audit
- DevExpress WinForms 26.1.7 with authorization that permits this project's development

```powershell
git clone https://github.com/alaamadii/theProbrain.git
cd theProbrain
git switch main
dotnet tool restore
dotnet restore ProjectBrainLite.slnx
dotnet build ProjectBrainLite.slnx --configuration Release --no-restore
dotnet test ProjectBrainLite.slnx --configuration Release --no-build
```

Run the formatting, migration, and package checks from [README.md](../README.md) before contributing. Production database initialization will eventually use `%LOCALAPPDATA%\ProjectBrainLite\projectbrain.db`; tests use isolated temporary databases.

Do not place API keys in source files, JSON, SQLite, command history, or chat. The implemented Windows credential adapter uses the `ProjectBrainLite/OpenAI` target in the current user's Credential Manager vault, but the settings UI is still pending.
