param([switch]$AcceptLicense,[switch]$NoLaunch)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0

function Assert-EkkkWindows {
    if ($env:OS -ne 'Windows_NT' -or -not [Environment]::Is64BitOperatingSystem) { throw 'Windows 10/11 64비트에서 실행해 주세요.' }
    if ($PSVersionTable.PSVersion -lt [version]'5.1') { throw 'Windows PowerShell 5.1 이상이 필요합니다.' }
}
function Get-EkkkInstallDirectory {
    if (-not $env:LOCALAPPDATA) { throw 'Windows 로컬 앱 데이터 폴더를 찾을 수 없습니다.' }
    return Join-Path $env:LOCALAPPDATA 'Programs\EKKK Mini Mixer'
}
function Get-EkkkModelDirectory { return Join-Path $env:LOCALAPPDATA 'EKKK Mini Mixer\models' }
function Assert-EkkkAppStopped {
    if (Get-Process -Name 'EKKK Mini Mixer' -ErrorAction SilentlyContinue) { throw 'Mini Mixer를 트레이 메뉴에서 종료한 후 BAT를 다시 실행해 주세요. 앱을 강제 종료하지 않습니다.' }
}
function Confirm-EkkkLicenses([string]$BundleRoot) {
    Write-Host '앱과 모델은 무료입니다. API 키, 구독, 유료 서버, VoiceMeeter가 필요하지 않습니다.'
    Write-Host '최초 모델 다운로드 약 401MB. 인터넷 연결이 필요합니다.'
    Write-Host ('라이선스 전문: '+(Join-Path $BundleRoot 'licenses'))
    Write-Host '앱 MIT / 모델 OpenRAIL-M. 모델 Section 5 및 Attachment A 조건이 적용됩니다.'
    while ($true) {
        $answer=Read-Host '동의하고 설치: Y / 전문 보기: L / 취소: N'
        if ($answer -ieq 'Y') { return $true }
        if ($answer -ieq 'L') {
            Get-Content -LiteralPath (Join-Path $BundleRoot 'licenses\APP-LICENSE.txt') -Encoding UTF8 | Out-Host
            Get-Content -LiteralPath (Join-Path $BundleRoot 'licenses\MODEL-LICENSE.txt') -Encoding UTF8 | Out-Host
        } else { return $false }
    }
}
function Get-EkkkVerifiedSetup([string]$BundleRoot) {
    $manifest=Get-Content -LiteralPath (Join-Path $BundleRoot 'bundle-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.formatVersion -ne 1 -or $manifest.version -ne '1.0.0') { throw '지원하지 않는 설치 패키지입니다.' }
    $setup=Join-Path $BundleRoot 'EKKK-Mini-Mixer-1.0.0-Setup.exe'
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw '설치 EXE가 없습니다. ZIP 전체를 압축 해제해 주세요.' }
    if ((Get-Item -LiteralPath $setup).Length -ne [long]$manifest.setupSize) { throw '설치 EXE 크기가 다릅니다. ZIP을 다시 받아 주세요.' }
    if ((Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash -ine $manifest.setupSha256) { throw '설치 EXE SHA256 검증 실패. 실행하지 않았습니다. ZIP을 다시 받아 주세요.' }
    return $setup
}
function Invoke-EkkkSilentInstaller([string]$Setup,[string]$InstallDirectory) {
    # NSIS /D= must be the last argument and must not contain embedded quotes.
    $process=Start-Process -FilePath $Setup -ArgumentList @('/S',('/D='+$InstallDirectory)) -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw ('앱 설치 중단. 종료 코드: '+$process.ExitCode) }
}
function Invoke-EkkkModels([string]$InstallDirectory) {
    $script=Join-Path $InstallDirectory 'scripts\install-models.ps1'
    if (-not (Test-Path -LiteralPath $script -PathType Leaf)) { throw '음성 모델 설치 스크립트가 없습니다.' }
    # Both licenses were accepted once, before the silent app installer ran.
    & $script -AcceptLicense
}
function Assert-EkkkModelsReady([string]$InstallDirectory) {
    $manifest=Get-Content -LiteralPath (Join-Path $InstallDirectory 'models.lock.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $modelRoot=Get-EkkkModelDirectory
    $marker=Join-Path $modelRoot 'verified.json'
    if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) { throw '음성 모델 설치 완료 표시가 없습니다. BAT를 다시 실행해 주세요.' }
    if ((Get-Content -LiteralPath $marker -Raw -Encoding UTF8).Trim() -ne $manifest.revision) { throw '음성 모델 버전이 다릅니다.' }
    if (@($manifest.files).Count -lt 16) { throw '음성 모델 파일 목록이 올바르지 않습니다.' }
    $prefix=[IO.Path]::GetFullPath($modelRoot)+[IO.Path]::DirectorySeparatorChar
    foreach ($file in $manifest.files) {
        $target=[IO.Path]::GetFullPath((Join-Path $modelRoot $file.path))
        if (-not $target.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)) { throw '잘못된 모델 파일 경로입니다.' }
        if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { throw ('모델 파일이 없습니다: '+$file.path) }
        if ((Get-Item -LiteralPath $target).Length -ne [long]$file.size -or (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ine $file.sha256) { throw ('모델 파일 검증 실패: '+$file.path+'. BAT를 다시 실행해 주세요.') }
    }
}
function Open-EkkkExtensionGuide([string]$BundleRoot) {
    $guide=Join-Path $BundleRoot 'EXTENSION-INSTALL.ko.txt'
    if (Test-Path -LiteralPath $guide -PathType Leaf) { Start-Process -FilePath 'notepad.exe' -ArgumentList ('"'+$guide+'"') | Out-Null }
}
function Start-EkkkInstalledApp([string]$Executable) { Start-Process -FilePath $Executable | Out-Null }

function Invoke-EkkkOneClick {
    param([string]$BundleRoot,[switch]$AcceptLicense,[switch]$NoLaunch)
    Assert-EkkkWindows
    Assert-EkkkAppStopped
    Write-Host '[1/5] 설치 EXE 무결성 확인'
    $setup=Get-EkkkVerifiedSetup $BundleRoot
    if (-not $AcceptLicense -and -not (Confirm-EkkkLicenses $BundleRoot)) { throw '사용자가 설치를 취소했습니다. 앱을 설치하지 않았습니다.' }
    $destination=Get-EkkkInstallDirectory
    Write-Host '[2/5] 앱 설치 (관리자 권한 불필요)'
    Invoke-EkkkSilentInstaller $setup $destination
    $executable=Join-Path $destination 'EKKK Mini Mixer.exe'
    if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) { throw '설치 후 실행 파일을 찾을 수 없습니다.' }
    Write-Host '[3/5] 무료 음성 모델 설치 / 기존 모델 검사'
    Invoke-EkkkModels $destination
    Write-Host '[4/5] 전체 모델 SHA256 최종 확인'
    Assert-EkkkModelsReady $destination
    Write-Host '[5/5] 완료'
    Write-Host '앱과 남성 5개 / 여성 5개 AI 음성 프로필을 설치했습니다.'
    Write-Host 'Chrome/Edge 확장은 한 번 직접 등록해야 합니다. 안내문을 엽니다.'
    Write-Host ('확장 폴더: '+(Join-Path $destination 'extension'))
    if (-not $NoLaunch) {
        Start-EkkkInstalledApp $executable
        try { Open-EkkkExtensionGuide $BundleRoot } catch { Write-Warning ('확장 안내: '+(Join-Path $BundleRoot 'EXTENSION-INSTALL.ko.txt')) }
    }
}

# Dot sourcing loads functions for flow/integrity tests; it never installs anything.
if ($MyInvocation.InvocationName -ne '.') {
    $gate=$null
    $locked=$false
    try {
        Assert-EkkkWindows
        $gate=[Threading.Mutex]::new($false,'Local\EkkkMiniMixerOneClickInstall')
        $locked=$gate.WaitOne(0)
        if (-not $locked) { throw '다른 설치가 진행 중입니다. 먼저 열린 설치 창을 확인해 주세요.' }
        Invoke-EkkkOneClick -BundleRoot $PSScriptRoot -AcceptLicense:$AcceptLicense -NoLaunch:$NoLaunch
        exit 0
    } catch {
        Write-Host ('설치 미완료: '+$_.Exception.Message) -ForegroundColor Red
        Write-Host '인터넷과 디스크 공간을 확인한 뒤 BAT를 다시 실행하면 정상 모델 파일은 재사용합니다.'
        exit 1
    } finally {
        if ($locked -and $null -ne $gate) { $gate.ReleaseMutex() }
        if ($null -ne $gate) { $gate.Dispose() }
    }
}
