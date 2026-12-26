# Vortex Launcher

A Windows Minecraft launcher built with C# and WPF (.NET 8).

## Download

Download the latest `VortexLauncher.exe` from the **Releases** section of this GitHub repository.

## Build locally

Requirements: Windows and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet restore VortexLauncher.csproj
dotnet publish VortexLauncher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

The executable will be created at `dist/VortexLauncher.exe`. You can also run `build.ps1` in PowerShell.

## Publish a release

1. Push the project to GitHub (branch `main` or `master`).
2. Create and push a version tag, for example:

   ```powershell
   git tag v1.0.0
   git push origin v1.0.0
   ```

3. GitHub Actions builds the Windows x64 executable and attaches it to a GitHub Release automatically.

The workflow requires the repository's default `GITHUB_TOKEN`; no personal access token needs to be added.

## Notes

- The workflow targets Windows x64 and .NET 8.
- The executable is self-contained, so users do not need to install the .NET runtime separately.
- Keep passwords, access tokens, and private credentials out of the repository.
