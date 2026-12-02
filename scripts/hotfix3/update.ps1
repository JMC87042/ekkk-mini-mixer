param([string]$InstallDirectory='', [switch]$NoLaunch)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
function Assert-EkkkUpdateStopped {
    if (Get-Process -Name 'EKKK Mini Mixer' -ErrorAction SilentlyContinue) { throw '앱을 트레이 메뉴에서 종료한 후 Update.bat를 다시 실행하세요. 강제 종료하지 않습니다.' }
}
function Get-EkkkUpdateBackupRoot { return Join-Path $env:LOCALAPPDATA 'EKKK Mini Mixer\updates' }
function Install-EkkkPatchFile([string]$Source,[string]$Destination) {
    $temporary=$Destination+'.ekkk-update.tmp'
    try {
        Copy-Item -LiteralPath $Source -Destination $temporary -Force
        Move-Item -LiteralPath $temporary -Destination $Destination -Force
    } finally { if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Force } }
}
function Invoke-EkkkPatch {
    param([string]$BundleRoot,[string]$InstallDirectory)
    Assert-EkkkUpdateStopped
    if (-not $InstallDirectory) { $InstallDirectory=Join-Path $env:LOCALAPPDATA 'Programs\EKKK Mini Mixer' }
    if (-not (Test-Path -LiteralPath (Join-Path $InstallDirectory 'EKKK Mini Mixer.exe') -PathType Leaf)) { throw '기존 설치를 찾지 못했습니다. 사용자 지정 설치라면 PowerShell의 -InstallDirectory 옵션으로 폴더를 지정해 주세요.' }
    $manifest=Get-Content -LiteralPath (Join-Path $BundleRoot 'patch-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.formatVersion -ne 1 -or $manifest.patchId -ne '1.0.0-hotfix3') { throw '지원하지 않는 수정 패키지입니다.' }
    $allowed=@('EKKK Mini Mixer.exe','EKKK Mini Mixer.dll','Ekkk.Core.dll','youtube.html','extension/manifest.json','extension/background.js','extension/content.js','extension/popup.js','extension/popup.html','extension/pump.js')
    if (@($manifest.files).Count -ne $allowed.Count) { throw '수정 파일 목록이 올바르지 않습니다.' }
    $names=@($manifest.files | ForEach-Object { $_.name })
    if (@($names | Select-Object -Unique).Count -ne $allowed.Count) { throw '중복된 수정 파일 이름입니다.' }
    $pending=@()
    foreach ($file in $manifest.files) {
        if ($allowed -cnotcontains $file.name) { throw '허용되지 않은 수정 파일 경로입니다.' }
        $source=Join-Path (Join-Path $BundleRoot 'files') $file.name
        $target=Join-Path $InstallDirectory $file.name
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw ('필요한 수정 파일이 없습니다: '+$file.name) }
        $wasMissing=-not (Test-Path -LiteralPath $target -PathType Leaf)
        if ($wasMissing -and $file.name -cne 'extension/pump.js') { throw ('필요한 기존 파일이 없습니다: '+$file.name) }
        if ((Get-Item -LiteralPath $source).Length -ne [long]$file.size -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ine $file.sha256) { throw ('수정 파일 SHA256 검증 실패: '+$file.name) }
        $current=if ($wasMissing) { '' } else { (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash }
        if ($current -ieq $file.sha256) { continue }
        if (-not $wasMissing -and @($file.allowedBaseSha256) -inotcontains $current) { throw ('예상한 기존 버전과 다릅니다. 덮어쓰지 않았습니다: '+$file.name) }
        $pending+=@{source=$source;target=$target;name=$file.name;wasMissing=$wasMissing}
    }
    if ($pending.Count -eq 0) { Write-Host '이미 최신 수정판입니다.';return $InstallDirectory }
    $backup=Join-Path (Get-EkkkUpdateBackupRoot) ('hotfix3-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')+'-'+[guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    foreach ($item in $pending) {
        if (-not $item.wasMissing) {
            $backupFile=Join-Path $backup $item.name
            New-Item -ItemType Directory -Path (Split-Path $backupFile) -Force | Out-Null
            Copy-Item -LiteralPath $item.target -Destination $backupFile -Force
        }
    }
    $attempted=[Collections.Generic.List[object]]::new()
    try {
        foreach ($item in $pending) { $attempted.Add($item);Install-EkkkPatchFile $item.source $item.target }
        foreach ($file in $manifest.files) {
            if ((Get-FileHash -LiteralPath (Join-Path $InstallDirectory $file.name) -Algorithm SHA256).Hash -ine $file.sha256) { throw ('설치 후 검증 실패: '+$file.name) }
        }
    } catch {
        $reason=$_.Exception.Message
        $restored=$true
        foreach ($item in $attempted) {
            try {
                if ($item.wasMissing) { if (Test-Path -LiteralPath $item.target) { Remove-Item -LiteralPath $item.target -Force } }
                else { Copy-Item -LiteralPath (Join-Path $backup $item.name) -Destination $item.target -Force }
            } catch { $restored=$false }
        }
        if ($restored) { throw ('업데이트를 중단하고 기존 파일을 복구했습니다. '+$reason) }
        throw ('업데이트 복구가 완료되지 않았습니다. 백업 위치: '+$backup+'. 원인: '+$reason)
    }
    Write-Host '수정판 3 적용 완료: 에크크 두 캐릭터 아이콘'
    Write-Host '음성 모델과 사용자 설정은 그대로 유지했습니다.'
    Write-Host '수정판 2를 이미 적용했다면 확장을 다시 설치할 필요는 없습니다. 이전 버전이면 확장과 라운지를 새로고침하고 다시 연결하세요.'
    return $InstallDirectory
}
if ($MyInvocation.InvocationName -ne '.') {
    $gate=$null;$held=$false;$result=$null
    try {
        if ($env:OS -ne 'Windows_NT') { throw 'Windows에서 Update.bat를 실행하세요.' }
        Assert-EkkkUpdateStopped
        $gate=[Threading.Mutex]::new($false,'Local\EkkkMiniMixerV1')
        try { $held=$gate.WaitOne(0) } catch [Threading.AbandonedMutexException] { $held=$true }
        if (-not $held) { throw '앱이 실행 중입니다. 트레이에서 종료한 뒤 다시 시도하세요.' }
        $result=Invoke-EkkkPatch -BundleRoot $PSScriptRoot -InstallDirectory $InstallDirectory
    } catch {
        Write-Host ('업데이트 실패: '+$_.Exception.Message) -ForegroundColor Red
    } finally {
        if ($held -and $null -ne $gate) { $gate.ReleaseMutex() }
        if ($null -ne $gate) { $gate.Dispose() }
    }
    if (-not $result) { exit 1 }
    # Ask the Windows shell to refresh executable/shortcut icons without restarting Explorer.
    try {
        if (-not ('EkkkMiniMixer.ShellIcons' -as [type])) {
            Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; namespace EkkkMiniMixer { public static class ShellIcons { [DllImport("shell32.dll")] public static extern void SHChangeNotify(uint e, uint f, IntPtr a, IntPtr b); } }'
        }
        [EkkkMiniMixer.ShellIcons]::SHChangeNotify(0x08000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
    } catch { Write-Host '바탕화면 아이콘이 이전 모습이면 바탕화면에서 F5를 누르세요.' }
    if (-not $NoLaunch) {
        try { Start-Process -FilePath (Join-Path $result 'EKKK Mini Mixer.exe') | Out-Null }
        catch { Write-Host '시작 메뉴에서 EKKK Mini Mixer를 실행해 주세요.' }
    }
    exit 0
}
