# BUILD

## Quick Build

Run from this folder:

```powershell
.\build-publish.ps1
```

The script publishes a Windows x64 portable single-file app to:

```text
publish\GitProfileManager.exe
```

The publish folder is kept focused on the portable executable; debug symbol files are removed by the script.

## SDK Handling

The build script first looks for a .NET 8 SDK.

If it is missing, the script tries to download a local SDK into:

```text
.tools\dotnet
```

If the download is blocked or the machine has no internet access, install the .NET 8 SDK manually:

```text
https://dotnet.microsoft.com/download/dotnet/8.0
```

Then run:

```powershell
.\build-publish.ps1
```

## Manual Publish Command

```powershell
dotnet publish .\src\GitProfileManager\GitProfileManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o .\publish
```
