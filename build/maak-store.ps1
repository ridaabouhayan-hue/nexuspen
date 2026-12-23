# Maakt out\NexusPen-Store.msix: het pakket voor de Microsoft Store (Microsoft ondertekent het zelf).
# Eerst build\build.ps1 draaien. Nodig: de Windows SDK (makeappx en makepri).
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out"; $dir = Join-Path $out "store"
$exe = Join-Path $out "NexusPen.exe"
if (-not (Test-Path $exe)) { throw "Bouw eerst NexusPen.exe (build\build.ps1)" }

function Sdk([string]$tool) {
  $f = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\$tool" -ErrorAction SilentlyContinue | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
  if (-not $f) { throw "$tool niet gevonden (Windows SDK)" }
  $f.FullName
}
$id = Get-Content (Join-Path $root "installer\store\identiteit.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$v = (Select-String -Path (Join-Path $root "src\Program.cs") -Pattern 'Version = "([0-9.]+)"').Matches[0].Groups[1].Value
if ($v -notmatch '^\d+\.\d+\.\d+$') { throw "Vreemd versienummer: $v" }

if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $dir | Out-Null
Copy-Item $exe $dir
Copy-Item (Join-Path $root "installer\store\Assets") $dir -Recurse
$esc = { param($t) [System.Security.SecurityElement]::Escape($t) }
$m = Get-Content (Join-Path $root "installer\store\AppxManifest.xml") -Raw -Encoding UTF8
$m = $m.Replace("{NAAM}", (& $esc $id.Name)).Replace("{UITGEVERSNAAM}", (& $esc $id.PublisherDisplayName)).Replace("{UITGEVER}", (& $esc $id.Publisher)).Replace("{VERSIE}", "$v.0")
[IO.File]::WriteAllText((Join-Path $dir "AppxManifest.xml"), $m, (New-Object Text.UTF8Encoding $false))

# lijst van de icoontjes in alle maten (resources.pri)
$pri = Sdk "makepri.exe"; $cfg = Join-Path $out "priconfig.xml"
& $pri createconfig /cf $cfg /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw "makepri createconfig mislukt" }
# alle maten in een bestand (standaard maakt makepri losse bestanden per schaal, en die werken niet in een enkel pakket)
[xml]$c = Get-Content $cfg; $pk = $c.resources.packaging; if ($pk) { [void]$c.resources.RemoveChild($c.resources.SelectSingleNode("packaging")) }; $c.Save($cfg)
& $pri new /pr $dir /cf $cfg /mn (Join-Path $dir "AppxManifest.xml") /of (Join-Path $dir "resources.pri") /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw "makepri new mislukt" }
if (@(Get-ChildItem $dir -Filter "resources*.pri").Count -ne 1) { throw "Losse resources-bestanden: de icoontjes in andere maten werken dan niet" }
$dump = Join-Path $out "pri.xml"; & $pri dump /if (Join-Path $dir "resources.pri") /of $dump /o | Out-Null
$txt = Get-Content $dump -Raw
foreach ($q in "scale-200", "scale-400", "targetsize-48", "altform-unplated") { if ($txt -notmatch [regex]::Escape($q)) { throw "Icoontjes niet in resources.pri: $q" } }
$msix = Join-Path $out "NexusPen-Store.msix"
& (Sdk "makeappx.exe") pack /d $dir /p $msix /o
if ($LASTEXITCODE -ne 0) { throw "makeappx mislukt" }
Write-Host "Klaar: $msix ($($id.Name) $v.0, $($id.Publisher))"
