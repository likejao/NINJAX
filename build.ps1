# Compila o NINJAX no Windows. Requer o SDK do .NET 8: https://dotnet.microsoft.com/download/dotnet/8.0
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet run --project Tests
if ($LASTEXITCODE -ne 0) { throw 'Os testes falharam.' }

dotnet publish Bloxstrap/Bloxstrap.csproj -c Release -r win-x64 --self-contained true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishSingleFile=true -p:DebugType=none -o publish
if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }

Write-Host "`nPronto: $PSScriptRoot\publish\NINJAX.exe" -ForegroundColor Green
