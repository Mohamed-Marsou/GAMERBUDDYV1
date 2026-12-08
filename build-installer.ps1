# Tests, publishes and builds the setup program into "final".
# For a new version: change <Version> in Directory.Build.props and Version in App.cs, then run this.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$version = ([xml](Get-Content Directory.Build.props)).Project.PropertyGroup.Version
if (-not (Select-String -Path src\GamerBuddy.App\App.cs -SimpleMatch "Version = `"$version`"")) { throw "App.cs does not say version $version." }
$iscc = Get-ChildItem "$env:LOCALAPPDATA\Programs\Inno Setup*\ISCC.exe", "${env:ProgramFiles}\Inno Setup*\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup*\ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup is not installed (https://jrsoftware.org/isinfo.php).' }

dotnet test tests/GamerBuddy.Tests --nologo -v q
if ($LASTEXITCODE) { throw 'Tests failed.' }

# A new folder each time, so no file from an earlier build is shipped by accident.
$out = Join-Path $PSScriptRoot ("artifacts\publish-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
dotnet publish src/GamerBuddy.App -c Release -r win-x64 --self-contained true -p:DebugType=none -p:DebugSymbols=false -o $out --nologo -v q
if ($LASTEXITCODE) { throw 'Publish failed.' }

& $iscc.FullName /Qp "/DAppVersion=$version" "/DSource=$out" installer\GamerBuddy.iss
if ($LASTEXITCODE) { throw 'Inno Setup failed.' }

$setup = Get-Item "final\GamerBuddy-Setup-$version.exe"
"{0}  {1:N0} MB" -f $setup.FullName, ($setup.Length / 1MB)
"SHA-256 " + (Get-FileHash $setup.FullName -Algorithm SHA256).Hash
