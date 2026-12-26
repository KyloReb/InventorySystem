$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root 'publish\InventorySystem'
$bootstrapper = Join-Path $root 'publish\Bootstrapper'
$package = Join-Path $root 'publish\ClientPackage'

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
if (Test-Path $bootstrapper) { Remove-Item -Recurse -Force $bootstrapper }
if (Test-Path $package) { Remove-Item -Recurse -Force $package }
New-Item -ItemType Directory -Force -Path $out | Out-Null

dotnet publish (Join-Path $root 'InventorySystem\InventorySystem.csproj') -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE -ne 0) { throw 'App publish failed.' }

dotnet publish (Join-Path $root 'deploy\SetupBootstrapper\SetupBootstrapper.csproj') -c Release -o $bootstrapper
if ($LASTEXITCODE -ne 0) { throw 'Bootstrapper publish failed.' }

Copy-Item (Join-Path $root 'appsettings.template.json') (Join-Path $out 'appsettings.json') -Force
Copy-Item (Join-Path $root 'DEPLOY.md') (Join-Path $out 'DEPLOY.md') -Force
Copy-Item (Join-Path $root 'README.md') (Join-Path $out 'README.md') -Force

New-Item -ItemType Directory -Force -Path (Join-Path $out 'database') | Out-Null
foreach ($script in @('01_schema.sql', '03_add_audit_columns.sql', '04_password_recovery.sql', '05_recovery_hardening.sql', '06_otp_hardening.sql')) {
    Copy-Item (Join-Path $root ('database\' + $script)) (Join-Path $out ('database\' + $script)) -Force
}

New-Item -ItemType Directory -Force -Path $package | Out-Null
Copy-Item (Join-Path $bootstrapper '*') $package -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $package 'app') | Out-Null
Copy-Item (Join-Path $out '*') (Join-Path $package 'app') -Recurse -Force
Copy-Item (Join-Path $root 'DEPLOY.md') (Join-Path $package 'DEPLOY.md') -Force

$localDbMsi = Join-Path $root 'deploy\vendor\SqlLocalDB.msi'
if (Test-Path $localDbMsi) {
    Copy-Item $localDbMsi $package -Force
}

$iscc = @($env:INNO_ISCC, 'C:\Program Files (x86)\Inno Setup 6\iscc.exe', 'C:\Program Files\Inno Setup 6\iscc.exe', 'E:\OpenCode\InnoSetup6\iscc.exe') |
    Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if ($iscc -and (Test-Path (Join-Path $package 'SqlLocalDB.msi'))) {
    $version = ([xml](Get-Content (Join-Path $root 'InventorySystem\InventorySystem.csproj') -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    & $iscc ("/DMyAppVersion=$version") (Join-Path $root 'deploy\installer\InventorySystem.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup installer build failed.' }
}

Write-Output "Published app: $out"
Write-Output "Client package: $package (place SqlLocalDB.msi beside setup.exe)"
