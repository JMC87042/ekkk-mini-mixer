param([string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference='Stop'
$source=Join-Path $ProjectRoot 'scripts/hotfix3/update.ps1'
$script:passed=0
$root=Join-Path ([IO.Path]::GetTempPath()) ('ekkk-update-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
function Check([bool]$Condition,[string]$Label) { if (-not $Condition) { throw ('FAIL: '+$Label) };$script:passed++;Write-Host ('PASS: '+$Label) }
function Expect-Failure([scriptblock]$Action,[string]$Pattern,[string]$Label) {
    $caught=$null;try { & $Action | Out-Null } catch { $caught=$_.Exception.Message }
    Check ($null -ne $caught -and $caught -match $Pattern) $Label
}
function New-Fixture {
    $case=Join-Path $root ([guid]::NewGuid().ToString('N'))
    $bundle=Join-Path $case 'bundle';$app=Join-Path $case 'installed app with spaces'
    New-Item -ItemType Directory -Path (Join-Path $bundle 'files'),$app | Out-Null
    Set-Content (Join-Path $app 'EKKK Mini Mixer.exe') 'inert host'
    Set-Content (Join-Path $app 'settings.json') 'do-not-change-settings'
    Set-Content (Join-Path $app 'model.bin') 'do-not-download-or-change-models'
    $files=@()
    $names=@('EKKK Mini Mixer.exe','EKKK Mini Mixer.dll','Ekkk.Core.dll','youtube.html','extension/manifest.json','extension/background.js','extension/content.js','extension/popup.js','extension/popup.html','extension/pump.js')
    New-Item -ItemType Directory -Path (Join-Path $app 'extension'),(Join-Path $bundle 'files/extension') | Out-Null
    foreach ($name in $names) {
        if ($name -ne 'extension/pump.js') { Set-Content (Join-Path $app $name) "OLD-$name" }
        Set-Content (Join-Path (Join-Path $bundle 'files') $name) "NEW-$name"
        $item=Get-Item (Join-Path (Join-Path $bundle 'files') $name)
        $files+=@{name=$name;size=$item.Length;sha256=(Get-FileHash $item.FullName).Hash;allowedBaseSha256=if ($name -eq 'extension/pump.js') { @() } else { @((Get-FileHash (Join-Path $app $name)).Hash) }}
    }
    @{formatVersion=1;patchId='1.0.0-hotfix3';files=$files} | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $bundle 'patch-manifest.json')
    return @{bundle=$bundle;app=$app;case=$case}
}
try {
    $tokens=$null;$errors=$null;[Management.Automation.Language.Parser]::ParseFile($source,[ref]$tokens,[ref]$errors) | Out-Null
    Check (@($errors).Count -eq 0) 'Updater PowerShell syntax parses'
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        $result=Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app
        Check ($result -eq $f.app) 'Update supports installation paths containing spaces'
        Check ((Get-Content (Join-Path $f.app 'EKKK Mini Mixer.exe') -Raw).StartsWith('NEW')) 'Executable with embedded icon is replaced together with app resources'
        Check ((Get-Content (Join-Path $f.app 'EKKK Mini Mixer.dll') -Raw).StartsWith('NEW')) 'App DLL is updated'
        Check ((Get-Content (Join-Path $f.app 'Ekkk.Core.dll') -Raw).StartsWith('NEW')) 'Core DLL is updated'
        Check (Test-Path (Join-Path $f.app 'extension/pump.js')) 'New background-pump module is installed in the existing extension folder'
        Check ((Get-Content (Join-Path $f.app 'extension/manifest.json') -Raw).StartsWith('NEW')) 'Existing extension manifest is updated in place'
        Check ((Get-Content (Join-Path $f.app 'settings.json') -Raw).StartsWith('do-not-change')) 'Settings and connection token storage are untouched'
        Check ((Get-Content (Join-Path $f.app 'model.bin') -Raw).StartsWith('do-not-download')) 'Voice model payload is untouched'
        $before=@(Get-ChildItem (Join-Path $f.case 'backups') -Directory).Count
        Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app | Out-Null
        Check (@(Get-ChildItem (Join-Path $f.case 'backups') -Directory).Count -eq $before) 'Applying the same patch twice does not replace or back up files again'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        Add-Content (Join-Path (Join-Path $f.bundle 'files') 'youtube.html') 'tampered'
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } 'SHA256' 'Corrupt patch payload is rejected before any file replacement'
        Check ((Get-Content (Join-Path $f.app 'EKKK Mini Mixer.dll') -Raw).StartsWith('OLD')) 'Preflight failure leaves all application files unchanged'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        Set-Content (Join-Path $f.app 'Ekkk.Core.dll') 'different-version'
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } '기존 버전' 'Unknown installed version is not overwritten'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        $script:copyCount=0
        function Install-EkkkPatchFile {
            param($Source,$Destination)
            $script:copyCount++
            if ($script:copyCount -eq 2) { throw 'simulated-disk-error' }
            Copy-Item -LiteralPath $Source -Destination $Destination -Force
        }
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } '복구했습니다' 'Partial installation failure rolls back already replaced files'
        Check ((Get-Content (Join-Path $f.app 'EKKK Mini Mixer.dll') -Raw).StartsWith('OLD')) 'Original app DLL is restored after rollback'
        Check ((Get-Content (Join-Path $f.app 'Ekkk.Core.dll') -Raw).StartsWith('OLD')) 'Original core DLL remains after rollback'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped { throw 'running-app' }
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } 'running-app' 'Running app prevents update without forced termination'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        $m=Get-Content (Join-Path $f.bundle 'patch-manifest.json') -Raw | ConvertFrom-Json
        $m.files[0].name='../settings.json';$m | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $f.bundle 'patch-manifest.json')
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } '허용되지' 'Updater cannot write paths outside the allowlisted application and extension files'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        function Install-EkkkPatchFile {
            param($Source,$Destination)
            Copy-Item -LiteralPath $Source -Destination $Destination -Force
            if ($Destination.EndsWith('pump.js')) { throw 'after-new-module' }
        }
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } '복구했습니다' 'Rollback also covers failure after installing the new background module'
        Check (-not (Test-Path (Join-Path $f.app 'extension/pump.js'))) 'Rollback removes only the new module and restores the old extension'
        Check ((Get-Content (Join-Path $f.app 'extension/manifest.json') -Raw).StartsWith('OLD')) 'Extension manifest is restored together with application DLLs'
    }
    & {
        . $source;$f=New-Fixture
        function Assert-EkkkUpdateStopped {}
        function Get-EkkkUpdateBackupRoot { return (Join-Path $f.case 'backups') }
        function Install-EkkkPatchFile {
            param($Source,$Destination)
            Copy-Item -LiteralPath $Source -Destination $Destination -Force
            if ($Destination.EndsWith('.exe')) { throw 'after-executable' }
        }
        Expect-Failure { Invoke-EkkkPatch -BundleRoot $f.bundle -InstallDirectory $f.app } '복구했습니다' 'Failure after executable replacement restores the original executable'
        Check ((Get-Content (Join-Path $f.app 'EKKK Mini Mixer.exe') -Raw).StartsWith('OLD')) 'Original executable is recovered after icon update failure'
    }
    Write-Host ('RESULT: '+$script:passed+' update checks passed. Actual Windows update is not tested here.')
} finally { Remove-Item -LiteralPath $root -Recurse -Force }
