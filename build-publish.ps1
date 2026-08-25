param(
    [string]$Configuration = "Release",
    [string]$SdkVersion = "8.0.414"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "src\GitProfileManager\GitProfileManager.csproj"
$publishDir = Join-Path $root "publish"
$toolsDir = Join-Path $root ".tools"
$localDotnetDir = Join-Path $toolsDir "dotnet"
$localDotnet = Join-Path $localDotnetDir "dotnet.exe"

function Test-DotnetSdk {
    param([string]$DotnetPath)
    try {
        $sdks = & $DotnetPath --list-sdks 2>$null
        return ($LASTEXITCODE -eq 0 -and ($sdks | Select-String -Pattern "^8\."))
    }
    catch {
        return $false
    }
}

function Install-LocalDotnetSdk {
    New-Item -ItemType Directory -Force -Path $toolsDir | Out-Null
    $installScript = Join-Path $toolsDir "dotnet-install.ps1"
    $url = "https://dot.net/v1/dotnet-install.ps1"

    Write-Host "No .NET 8 SDK found. Trying to download a local SDK to .tools\dotnet..."
    try {
        Invoke-WebRequest -Uri $url -OutFile $installScript -UseBasicParsing
        & powershell -NoProfile -ExecutionPolicy Bypass -File $installScript -Version $SdkVersion -InstallDir $localDotnetDir -Architecture x64
    }
    catch {
        Write-Host ""
        Write-Host "Could not download/install .NET SDK automatically." -ForegroundColor Yellow
        Write-Host "Please install .NET 8 SDK manually, then run this script again:"
        Write-Host "https://dotnet.microsoft.com/download/dotnet/8.0"
        throw
    }
}

$dotnet = "dotnet"
if (-not (Test-DotnetSdk $dotnet)) {
    if (-not (Test-Path -LiteralPath $localDotnet)) {
        Install-LocalDotnetSdk
    }

    if (-not (Test-DotnetSdk $localDotnet)) {
        throw "A .NET 8 SDK is still not available. Install .NET 8 SDK and run this script again."
    }

    $dotnet = $localDotnet
}

& $dotnet publish $project `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $publishDir

if ($LASTEXITCODE -ne 0) {
    throw "Publish failed."
}

Get-ChildItem -LiteralPath $publishDir -Filter "*.pdb" -File -ErrorAction SilentlyContinue | Remove-Item -Force

Write-Host ""
Write-Host "Published portable app to:" -ForegroundColor Green
Write-Host $publishDir
