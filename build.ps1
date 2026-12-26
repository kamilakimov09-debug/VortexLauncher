$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "Установите .NET 8 SDK: winget install Microsoft.DotNet.SDK.8" }
dotnet publish VortexLauncher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
if ($LASTEXITCODE -ne 0) { throw "Сборка не удалась, скопируйте текст ошибок выше." }
Write-Host "Готово: $PSScriptRoot\dist\VortexLauncher.exe"
