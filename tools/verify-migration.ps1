# Verifies that the real v2.1 library migrates cleanly.
#
# Works on a COPY: the importer renames source files to *.migrated, and this script
# must never touch the only surviving copy of the original data.
# Prints counts and redacted ids only — nothing here writes account data into the repo.

param(
    [string]$SourceFolder = "E:\Desktop\GameLister v2.1"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $SourceFolder)) {
    Write-Error "Source folder not found: $SourceFolder"
    exit 1
}

$work = Join-Path $env:TEMP "gamelister-migration-check"
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Path $work | Out-Null

Get-ChildItem $SourceFolder -File |
    Where-Object { $_.Extension -in ".haha69joke", ".hahaha69joke", ".topSecret" } |
    ForEach-Object { Copy-Item $_.FullName $work }

Write-Host "Source folder : $SourceFolder"
Write-Host "Working copy  : $work"
Write-Host ""

dotnet run --project tools/MigrationCheck --verbosity quiet -- $work
