[CmdletBinding()]
param([switch]$Test,[switch]$Probe,[switch]$Package,[switch]$BuildSmoke)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path -LiteralPath "$fx\csc.exe")) { $fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$csc=Join-Path $fx 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'Install .NET Framework 4.8 on Windows.' }
New-Item -ItemType Directory -Force -Path 'artifacts','dist','assets' | Out-Null
$base=@('/nologo','/codepage:65001','/optimize+','/warn:4','/platform:anycpu','/r:System.dll','/r:System.Core.dll','/r:System.Xaml.dll','/r:System.Runtime.Serialization.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll")
if ($Probe) {
    & $csc @base '/out:artifacts\ShellProbe.exe' src\Shell.cs src\Model.cs src\Catalog.cs src\Planner.cs src\Boundaries.cs tests\ShellProbe.cs
    if ($LASTEXITCODE) { throw 'Probe compilation failed.' }
    return
}
& $csc /nologo /codepage:65001 /r:System.Drawing.dll /out:artifacts\MakeIcon.exe tools\MakeIcon.cs
if ($LASTEXITCODE) { throw 'Icon tool compilation failed.' }
& .\artifacts\MakeIcon.exe
if ($LASTEXITCODE) { throw 'Icon generation failed.' }
$files=@(Get-ChildItem -LiteralPath src -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$common=$base+@('/win32icon:assets\Deskloom.ico','/win32manifest:src\app.manifest','/resource:src\Theme.xaml,Theme','/resource:assets\Deskloom.ico,Deskloom.ico')
& $csc @common /target:winexe /main:Deskloom.Program /out:dist\Deskloom.exe @files
if ($LASTEXITCODE) { throw 'Build failed.' }
Write-Host 'Built dist\Deskloom.exe'
if ($Test) {
    & $csc @common /target:exe /main:Deskloom.Tests /out:artifacts\Tests.exe @files tests\Tests.cs tests\FeatureTests.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & .\artifacts\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
if ($BuildSmoke) {
    & $csc @common /target:exe /main:Deskloom.WindowSmoke /out:artifacts\WindowSmoke.exe @files tests\WindowSmoke.cs
    if ($LASTEXITCODE) { throw 'Window smoke test compilation failed.' }
}
if ($Package) {
    Compress-Archive -LiteralPath '.\dist\Deskloom.exe','.\README.md' -DestinationPath '.\dist\Deskloom-Windows.zip' -Force
    Compress-Archive -LiteralPath 'src','tests','tools','build.ps1','README.md','DEVELOPMENT.md','.gitignore' -DestinationPath 'dist\Deskloom-source.zip' -Force
    Get-FileHash -LiteralPath '.\dist\Deskloom-Windows.zip','.\dist\Deskloom-source.zip'
}
