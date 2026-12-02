param([string]$Configuration='Release',[switch]$Installer)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  dotnet run --project tests/Ekkk.Tests -c $Configuration
  if ($LASTEXITCODE) { throw 'Core tests failed' }
  if (Test-Path "$root/dist/portable") { Remove-Item -LiteralPath "$root/dist/portable" -Recurse -Force }
  dotnet publish src/Ekkk.App/Ekkk.App.csproj -c $Configuration -r win-x64 --self-contained true -o dist/portable
  if ($LASTEXITCODE) { throw 'Windows publish failed' }
  Copy-Item extension dist/portable/extension -Recurse -Force
  Copy-Item docs dist/portable/docs -Recurse -Force
  Copy-Item scripts dist/portable/scripts -Recurse -Force
  Copy-Item README.txt,CHANGELOG.txt,LICENSE dist/portable -Force
  Copy-Item scripts/Run.bat dist/portable/Run.bat -Force
  & "$PSScriptRoot/make-uninstall-manifest.ps1" -Directory "$root/dist/portable"
  Compress-Archive -Path dist/portable/* -DestinationPath dist/EKKK-Mini-Mixer-1.0.0-Portable-win-x64.zip -Force
  if ($Installer) {
    & makensis /DAPPDIR="$root\dist\portable" /DOUTFILE="$root\dist\EKKK-Mini-Mixer-1.0.0-Setup.exe" scripts/installer.nsi
    if ($LASTEXITCODE) { throw 'NSIS packaging failed' }
    & "$PSScriptRoot/make-one-click-package.ps1"
  }
} finally { Pop-Location }
