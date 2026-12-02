param([string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference='Stop'
$script:passed=0
$source=Join-Path $ProjectRoot 'scripts/install-all.ps1'
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('ekkk-oneclick-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
function Check([bool]$Condition,[string]$Label) {
    if (-not $Condition) { throw ('FAIL: '+$Label) }
    $script:passed++;Write-Host ('PASS: '+$Label)
}
function Expect-Failure([scriptblock]$Action,[string]$Pattern,[string]$Label) {
    $caught=$null
    try { & $Action } catch { $caught=$_.Exception.Message }
    Check ($null -ne $caught -and $caught -match $Pattern) $Label
}
function New-Fixture {
    $root=Join-Path $testRoot ([guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $root | Out-Null
    $setup=Join-Path $root 'EKKK-Mini-Mixer-1.0.0-Setup.exe'
    [IO.File]::WriteAllBytes($setup,[Text.Encoding]::ASCII.GetBytes('inert-test-payload'))
    @{formatVersion=1;version='1.0.0';setupSize=(Get-Item $setup).Length;setupSha256=(Get-FileHash $setup).Hash} | ConvertTo-Json | Set-Content (Join-Path $root 'bundle-manifest.json')
    return $root
}
try {
    foreach ($path in (Get-ChildItem (Join-Path $ProjectRoot 'scripts') -Filter '*.ps1')) {
        $tokens=$null;$errors=$null
        [Management.Automation.Language.Parser]::ParseFile($path.FullName,[ref]$tokens,[ref]$errors) | Out-Null
        Check (@($errors).Count -eq 0) ('PowerShell parse: '+$path.Name)
    }
    & {
        . $source
        $fixture=New-Fixture
        $destination=Join-Path $fixture 'user name with spaces/app'
        $script:steps=[Collections.Generic.List[string]]::new()
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped {}
        function Confirm-EkkkLicenses { return $true }
        function Get-EkkkInstallDirectory { return $destination }
        function Invoke-EkkkSilentInstaller { param($Setup,$InstallDirectory);$script:steps.Add('install');New-Item -ItemType Directory -Path $InstallDirectory -Force | Out-Null;Set-Content (Join-Path $InstallDirectory 'EKKK Mini Mixer.exe') 'inert'; }
        function Invoke-EkkkModels { $script:steps.Add('models') }
        function Assert-EkkkModelsReady { $script:steps.Add('verify') }
        function Start-EkkkInstalledApp { $script:steps.Add('launch') }
        function Open-EkkkExtensionGuide { $script:steps.Add('guide') }
        Invoke-EkkkOneClick -BundleRoot $fixture
        Check (($script:steps -join ',') -eq 'install,models,verify,launch,guide') 'One consent → app install → model install → full verify → launch → extension guide'
        $script:steps.Clear()
        Invoke-EkkkOneClick -BundleRoot $fixture -AcceptLicense -NoLaunch
        Check (($script:steps -join ',') -eq 'install,models,verify') 'NoLaunch never starts app or opens guide'
    }
    & {
        . $source
        $fixture=New-Fixture
        $setup=Join-Path $fixture 'EKKK-Mini-Mixer-1.0.0-Setup.exe'
        [IO.File]::WriteAllBytes($setup,[Text.Encoding]::ASCII.GetBytes('INERT-test-payload'))
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped {}
        $script:didInstall=$false
        function Invoke-EkkkSilentInstaller { $script:didInstall=$true }
        Expect-Failure { Invoke-EkkkOneClick -BundleRoot $fixture -AcceptLicense } 'SHA256' 'Tampered equal-length EXE is rejected before execution'
        Check (-not $script:didInstall) 'Rejected EXE cannot reach installer'
        Remove-Item $setup
        Expect-Failure { Get-EkkkVerifiedSetup $fixture } 'EXE' 'Missing payload is an actionable error'
    }
    & {
        . $source
        $fixture=New-Fixture
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped {}
        function Confirm-EkkkLicenses { return $false }
        $script:didInstall=$false
        function Invoke-EkkkSilentInstaller { $script:didInstall=$true }
        Expect-Failure { Invoke-EkkkOneClick -BundleRoot $fixture } '취소' 'License cancellation stops installation'
        Check (-not $script:didInstall) 'No files installed after declined license'
    }
    & {
        . $source
        $script:capturedArgs=$null
        function Start-Process {
            param($FilePath,$ArgumentList,[switch]$Wait,[switch]$PassThru)
            $script:capturedArgs=$ArgumentList
            return [pscustomobject]@{ExitCode=7}
        }
        Expect-Failure { Invoke-EkkkSilentInstaller '/fake/setup.exe' 'C:\Users\Name With Spaces\Programs\EKKK Mini Mixer' } '7' 'Nonzero NSIS exit code propagates as failure'
        Check ($script:capturedArgs.Count -eq 2 -and $script:capturedArgs[0] -ceq '/S' -and $script:capturedArgs[1] -ceq '/D=C:\Users\Name With Spaces\Programs\EKKK Mini Mixer') 'Silent switch and unquoted last /D= preserve destination with spaces'
    }
    & {
        . $source
        $fixture=New-Fixture
        $destination=Join-Path $fixture 'installed'
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped {}
        function Get-EkkkInstallDirectory { return $destination }
        function Invoke-EkkkSilentInstaller { New-Item -ItemType Directory -Path $destination -Force | Out-Null;Set-Content (Join-Path $destination 'EKKK Mini Mixer.exe') 'inert' }
        function Invoke-EkkkModels { throw 'download-unavailable' }
        $script:launched=$false
        function Start-EkkkInstalledApp { $script:launched=$true }
        Expect-Failure { Invoke-EkkkOneClick -BundleRoot $fixture -AcceptLicense } 'download-unavailable' 'Download failure stops the success path'
        Check (-not $script:launched) 'Failed model install never auto-starts app'
    }
    & {
        . $source
        $fixture=New-Fixture
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped {}
        function Get-EkkkInstallDirectory { return (Join-Path $fixture 'not-created') }
        function Invoke-EkkkSilentInstaller {}
        $script:modelsCalled=$false
        function Invoke-EkkkModels { $script:modelsCalled=$true }
        Expect-Failure { Invoke-EkkkOneClick -BundleRoot $fixture -AcceptLicense } '실행 파일' 'Missing installed EXE prevents model install'
        Check (-not $script:modelsCalled) 'Installer did not silently succeed without payload'
    }
    & {
        . $source
        $fixture=New-Fixture
        function Assert-EkkkWindows {}
        function Assert-EkkkAppStopped { throw 'already-running' }
        Expect-Failure { Invoke-EkkkOneClick -BundleRoot $fixture -AcceptLicense } 'already-running' 'Running app blocks install without forced termination'
    }
    & {
        . $source
        $fixture=New-Fixture
        $models=Join-Path $fixture 'models'
        New-Item -ItemType Directory -Path $models | Out-Null
        function Get-EkkkModelDirectory { return $models }
        $files=@()
        foreach ($i in 1..16) {
            $name="part-$i.bin";$path=Join-Path $models $name
            Set-Content $path "payload-$i"
            $files+=@{path=$name;size=(Get-Item $path).Length;sha256=(Get-FileHash $path).Hash}
        }
        $manifest=@{revision='test-revision';files=$files}
        $manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $fixture 'models.lock.json')
        Set-Content (Join-Path $models 'verified.json') 'test-revision'
        Assert-EkkkModelsReady $fixture
        Check $true 'Every model file and revision are verified using real SHA256'
        Add-Content (Join-Path $models 'part-2.bin') 'tampered'
        Expect-Failure { Assert-EkkkModelsReady $fixture } '검증 실패' 'Incomplete/corrupt model cannot pass completion'
        # Restore and test independent revision guard.
        Set-Content (Join-Path $models 'part-2.bin') 'payload-2'
        Set-Content (Join-Path $models 'verified.json') 'other-revision'
        Expect-Failure { Assert-EkkkModelsReady $fixture } '버전' 'Wrong model revision rejected'
        Set-Content (Join-Path $models 'verified.json') 'test-revision'
        $manifest.files[0].path='../outside.bin'
        $manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $fixture 'models.lock.json')
        Expect-Failure { Assert-EkkkModelsReady $fixture } '경로' 'Model paths cannot escape the model directory'
    }
    Write-Host ('RESULT: '+$script:passed+' one-click checks passed; Windows NSIS/BAT execution is NOT tested here.')
} finally { Remove-Item -LiteralPath $testRoot -Recurse -Force }
