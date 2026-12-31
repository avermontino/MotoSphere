# Builds MotoSphere frontend + self-contained .NET 9 desktop release + Inno Setup installer
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    $dotnet = "dotnet"
}

Write-Host "1/4 Building React + TypeScript UI..." -ForegroundColor Cyan
npm.cmd run build
if ($LASTEXITCODE -ne 0) { throw "Frontend build failed." }

Write-Host "2/4 Running automated unit tests..." -ForegroundColor Cyan
npm.cmd test
if ($LASTEXITCODE -ne 0) { throw "Frontend tests failed." }

& $dotnet test "$repoRoot\tests\MotoSphere.Core.Tests\MotoSphere.Core.Tests.csproj" -c Release
if ($LASTEXITCODE -ne 0) { throw ".NET unit tests failed." }

Write-Host "3/4 Publishing Self-Contained Windows Desktop Release (.NET 9 bundled)..." -ForegroundColor Cyan
$publishDir = "$repoRoot\dist\app"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
& $dotnet publish "$repoRoot\src-dotnet\MotoSphere.App\MotoSphere.App.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishReadyToRun=false `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw ".NET publish failed." }

Write-Host "4/4 Checking Inno Setup for installer build..." -ForegroundColor Cyan
$isccCandidates = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
    & $iscc "$repoRoot\scripts\installer.iss"
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup installer build failed." }
    Write-Host "Installer built successfully inside dist\installer\!" -ForegroundColor Green
} else {
    Write-Host "Inno Setup (ISCC.exe) not found; skipping installer step." -ForegroundColor Yellow
}
