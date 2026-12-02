param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference='Stop'
$full=(Resolve-Path $Directory).Path.TrimEnd('\','/')
$manifest=Join-Path $full 'uninstall-files.nsh'
$files=@(Get-ChildItem $full -Recurse -File | ForEach-Object { $_.FullName.Substring($full.Length+1) })
if ($files -notcontains 'uninstall-files.nsh') { $files += 'uninstall-files.nsh' }
$lines=@('; Generated file list. Delete only installed payloads; preserve unrelated user files.')
foreach ($relative in $files) {
  $safe=$relative.Replace('/','\').Replace('$','$$').Replace('"','$\"')
  $lines += ('Delete "$INSTDIR\'+$safe+'"')
}
$directories=Get-ChildItem $full -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending
foreach ($installedDirectory in $directories) {
  $safe=$installedDirectory.FullName.Substring($full.Length+1).Replace('/','\').Replace('$','$$').Replace('"','$\"')
  $lines += ('RMDir "$INSTDIR\'+$safe+'"')
}
Set-Content $manifest -Value $lines -Encoding UTF8
