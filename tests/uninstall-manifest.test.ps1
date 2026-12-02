$ErrorActionPreference='Stop'
$root=Join-Path ([IO.Path]::GetTempPath()) ('ekkk-uninstall-'+[guid]::NewGuid().ToString('N'))
try {
    New-Item -ItemType Directory -Path (Join-Path $root 'nested space/deeper') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $root 'nested space/price$1.txt') -Value 'fixture'
    Set-Content -LiteralPath (Join-Path $root 'nested space/deeper/example.txt') -Value 'fixture'
    & (Join-Path $PSScriptRoot '../scripts/make-uninstall-manifest.ps1') -Directory $root
    $lines=@(Get-Content -LiteralPath (Join-Path $root 'uninstall-files.nsh'))
    foreach ($expected in @('Delete "$INSTDIR\nested space\price$$1.txt"','Delete "$INSTDIR\nested space\deeper\example.txt"','Delete "$INSTDIR\uninstall-files.nsh"','RMDir "$INSTDIR\nested space\deeper"','RMDir "$INSTDIR\nested space"')) {
        if ($lines -cnotcontains $expected) { throw ('Missing generated instruction: '+$expected) }
    }
    $deep=[Array]::IndexOf($lines,'RMDir "$INSTDIR\nested space\deeper"')
    $parent=[Array]::IndexOf($lines,'RMDir "$INSTDIR\nested space"')
    if ($deep -ge $parent) { throw 'Parent directory was removed before its child' }
    Write-Host 'PASS: uninstall manifest handles nested directories, spaces, dollar signs and removal order'
} finally { if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force } }
