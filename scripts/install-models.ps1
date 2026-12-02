param([switch]$AcceptLicense,[string]$OfflineSource='')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$manifest=Get-Content (Join-Path $root 'models.lock.json') -Raw | ConvertFrom-Json
$license=Join-Path $root 'licenses/Supertonic-model-OpenRAIL-M.txt'
if (-not $AcceptLicense) {
  Get-Content $license
  Write-Host 'The model is free under OpenRAIL-M. Section 5 and Attachment A apply. No API key or payment is required.'
  if ((Read-Host 'Accept model license? Type YES') -cne 'YES') { exit 1 }
}
$targetRoot=Join-Path $env:LOCALAPPDATA 'EKKK Mini Mixer/models'
[Net.ServicePointManager]::SecurityProtocol=[Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
foreach ($file in $manifest.files) {
  $target=Join-Path $targetRoot $file.path
  New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
  if ((Test-Path $target) -and (Get-FileHash $target -Algorithm SHA256).Hash -eq $file.sha256) { continue }
  Write-Host "Installing $($file.path)"
  $part="$target.part"
  if ($OfflineSource) { Copy-Item (Join-Path $OfflineSource $file.path) $part -Force }
  else {
    $url="https://huggingface.co/$($manifest.repository)/resolve/$($manifest.revision)/$($file.path)"
    Invoke-WebRequest -Uri $url -OutFile $part -UseBasicParsing
  }
  if ((Get-FileHash $part -Algorithm SHA256).Hash -ne $file.sha256) { Remove-Item $part -Force;throw "SHA256 mismatch: $($file.path)" }
  Move-Item $part $target -Force
}
Set-Content -Path (Join-Path $targetRoot 'verified.json') -Value $manifest.revision -Encoding UTF8
Write-Host 'Installed 10 Supertonic 3 voice profiles (5 M / 5 F). Restart Mini Mixer if needed.'
