param([string]$Setup='', [string]$OutputDirectory='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if (-not $Setup) { $Setup=Join-Path $root 'dist/EKKK-Mini-Mixer-1.0.0-Setup.exe' }
if (-not $OutputDirectory) { $OutputDirectory=Join-Path $root 'dist' }
if (-not (Test-Path -LiteralPath $Setup -PathType Leaf)) { throw 'Build the NSIS installer first.' }
$bundle=Join-Path $OutputDirectory 'OneClick'
New-Item -ItemType Directory -Force -Path (Join-Path $bundle 'licenses') | Out-Null
Copy-Item -LiteralPath $Setup -Destination (Join-Path $bundle 'EKKK-Mini-Mixer-1.0.0-Setup.exe') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Install.bat') -Destination $bundle -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'install-all.ps1') -Destination $bundle -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $bundle 'licenses/APP-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $root 'licenses/Supertonic-model-OpenRAIL-M.txt') -Destination (Join-Path $bundle 'licenses/MODEL-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $root 'docs/ONE-CLICK-INSTALL.ko.txt') -Destination (Join-Path $bundle 'README.ko.txt') -Force
Copy-Item -LiteralPath (Join-Path $root 'docs/EXTENSION-INSTALL.ko.txt') -Destination $bundle -Force
$setupItem=Get-Item -LiteralPath $Setup
@{formatVersion=1;version='1.0.0';setupSize=$setupItem.Length;setupSha256=(Get-FileHash -LiteralPath $Setup -Algorithm SHA256).Hash.ToLowerInvariant()} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $bundle 'bundle-manifest.json') -Encoding UTF8
Compress-Archive -Path "$bundle/*" -DestinationPath (Join-Path $OutputDirectory 'EKKK-Mini-Mixer-1.0.0-OneClick.zip') -Force
Write-Host ('Created: '+(Join-Path $OutputDirectory 'EKKK-Mini-Mixer-1.0.0-OneClick.zip'))
