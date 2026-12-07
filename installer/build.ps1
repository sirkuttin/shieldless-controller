# Builds the Shieldless Controller installer: publishes the tray app self-contained, fetches the driver
# installers (verified by SHA-256), and compiles installer\ShieldlessController.iss with Inno Setup 6.
# Output: artifacts\ShieldlessControllerSetup-<version>.exe
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$appProject = Join-Path $root 'src\ShieldController.App\ShieldController.App.csproj'
$version = ([xml](Get-Content $appProject)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No <Version> in $appProject" }

$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish'
if (Test-Path $publish) { Remove-Item -Recurse -Force $publish }
dotnet publish $appProject -c Release -r win-x64 --self-contained true -o $publish -p:DebugType=none
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

$redistDir = Join-Path $PSScriptRoot 'redist'
New-Item -ItemType Directory -Force $redistDir | Out-Null
$redist = @(
    @{
        Name   = 'ViGEmBus_1.22.0_x64_x86_arm64.exe'
        Url    = 'https://github.com/nefarius/ViGEmBus/releases/download/v1.22.0/ViGEmBus_1.22.0_x64_x86_arm64.exe'
        Sha256 = '89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A'
    },
    @{
        Name   = 'HidHide_1.5.230_x64.exe'
        Url    = 'https://github.com/nefarius/HidHide/releases/download/v1.5.230.0/HidHide_1.5.230_x64.exe'
        Sha256 = 'F4BBBCB82E6258641B887C74BC81C4C5F66E4AA811808DFC304347687B7605F6'
    }
)
foreach ($file in $redist) {
    $path = Join-Path $redistDir $file.Name
    if (-not (Test-Path $path)) {
        Write-Host "Downloading $($file.Name)"
        Invoke-WebRequest $file.Url -OutFile $path
    }
    $hash = (Get-FileHash $path -Algorithm SHA256).Hash
    if ($hash -ne $file.Sha256) {
        Remove-Item $path
        throw "$($file.Name): SHA-256 $hash doesn't match the pinned $($file.Sha256)"
    }
}

$iscc = @(
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup)' }

& $iscc "/DAppVersion=$version" "/DPublishDir=$publish" "/DRedistDir=$redistDir" "/O$artifacts" (Join-Path $PSScriptRoot 'ShieldlessController.iss')
if ($LASTEXITCODE) { throw 'Inno Setup failed' }
Get-Item (Join-Path $artifacts "ShieldlessControllerSetup-$version.exe")
