# Bouwt NexusPen.exe en de tests met de C#-compiler die in Windows zit (.NET Framework 4.8).
# Gebruik: powershell -ExecutionPolicy Bypass -File build\build.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe" }
$out = Join-Path $root "out"
New-Item -ItemType Directory -Force -Path $out | Out-Null

$src = @(Get-ChildItem (Join-Path $root "src") -Filter *.cs -Recurse | ForEach-Object { $_.FullName })
$res = @(Get-ChildItem (Join-Path $root "assets\fonts") -Filter *.ttf | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$res += @(Get-ChildItem (Join-Path $root "assets\sounds") -Filter *.wav | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
# de licentieteksten zitten in het programma zelf (Instellingen > Over NexusPen)
$res += @(Get-ChildItem (Join-Path $root "assets\fonts") -Filter OFL-*.txt | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$res += "/resource:$root\assets\LICENSE-Lucide.txt,LICENSE-Lucide.txt", "/resource:$root\assets\sounds\HERKOMST.txt,HERKOMST.txt"
$refs = "/r:System.dll", "/r:System.Core.dll", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll"

Write-Host "NexusPen.exe bouwen..."
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /warn:4 `
    "/out:$out\NexusPen.exe" "/win32icon:$root\assets\NexusPen.ico" "/win32manifest:$root\assets\NexusPen.manifest" `
    @refs @res @src
if ($LASTEXITCODE -ne 0) { throw "Bouwen van NexusPen.exe mislukt" }

Write-Host "Tests bouwen..."
$tests = @(Get-ChildItem (Join-Path $root "tests") -Filter *.cs | ForEach-Object { $_.FullName })
& $csc /nologo /target:exe /platform:anycpu /main:NexusPen.Tests "/out:$out\NexusPen.Tests.exe" @refs @res @src @tests
if ($LASTEXITCODE -ne 0) { throw "Bouwen van de tests mislukt" }

Write-Host "Tests draaien..."
& "$out\NexusPen.Tests.exe"
if ($LASTEXITCODE -ne 0) { throw "Er zijn tests mislukt" }

# NexusPen Test: hetzelfde programma, maar los naast de gewone NexusPen (zie src\App.cs). Het vierde getal van de versie is
# het hoeveelste bouwsel van GitHub Actions dit is; op je eigen computer 0.
Write-Host "NexusPen-Test.exe bouwen..."
$nr = if ($env:GITHUB_RUN_NUMBER) { [int]$env:GITHUB_RUN_NUMBER } else { 0 }
[IO.File]::WriteAllText("$out\Bouwnummer.cs", "namespace NexusPen { static class BuildNumber { public const string Text = `"$nr`"; } }")
& $csc /nologo /target:winexe /optimize+ /platform:anycpu /warn:4 /define:TESTVERSIE `
    "/out:$out\NexusPen-Test.exe" "/win32icon:$root\assets\NexusPen-Test.ico" "/win32manifest:$root\assets\NexusPen.manifest" `
    @refs @res @src "$out\Bouwnummer.cs"
if ($LASTEXITCODE -ne 0) { throw "Bouwen van NexusPen-Test.exe mislukt" }
Write-Host "Klaar: $out\NexusPen.exe en $out\NexusPen-Test.exe"
