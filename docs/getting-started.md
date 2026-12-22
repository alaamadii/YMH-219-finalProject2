# Installation and getting started

## Current supported workflow

The C# desktop app uses DevExpress WinForms. For a prebuilt copy, install the .NET 10 Windows Desktop Runtime and run `ProjectBrain.Desktop.exe` from the complete win-x64 publish folder. For a source build follow the steps below.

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

Start the application from the repository root.

```powershell
dotnet run --project src/ProjectBrain.Desktop/ProjectBrain.Desktop.csproj -c Release --no-build
```

On first launch the app initializes SQLite at `%LOCALAPPDATA%\ProjectBrainLite\projectbrain.db`. See the [user guide](user-guide.md) and [README](../README.md) for the demo profile, local Ollama setup and verification commands.

Use **Settings → Manage API key** for optional OpenAI access. Keep credentials out of project data and source control.
