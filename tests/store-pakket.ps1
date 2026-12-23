# Proef op de testcomputer: het Store-pakket ondertekenen met een testcertificaat, installeren, starten, nakijken en verwijderen.
# Haalt de instellingen van NexusPen weg: daarom alleen op de testcomputer van GitHub.
$ErrorActionPreference = "Stop"
if (-not $env:GITHUB_ACTIONS) { throw "Alleen voor de testcomputer (dit wist de instellingen van NexusPen)" }
$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "out"
Add-Type -Namespace Np -Name Win -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@
function Find-Screen { [Np.Win]::FindWindow([NullString]::Value, "NexusPen (start)") }
function Wait-Screen([int]$sec) { for ($i = 0; $i -lt $sec * 5; $i++) { $h = Find-Screen; if ($h -ne [IntPtr]::Zero) { return $h }; Start-Sleep -Milliseconds 200 }; return [IntPtr]::Zero }
function Press([IntPtr]$h, [int]$key) { [void][Np.Win]::PostMessage($h, 0x100, [IntPtr]$key, [IntPtr]1); Start-Sleep -Milliseconds 200 }
function Check([bool]$ok, [string]$text) { if (-not $ok) { throw "FOUT  $text" }; Write-Host "OK    $text" }
function Stop-Pen { Get-Process NexusPen -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1 }

$id = Get-Content (Join-Path $root "installer\store\identiteit.json") -Raw -Encoding UTF8 | ConvertFrom-Json
# ondertekenen met een certificaat dat alleen op deze computer bestaat
$cert = New-SelfSignedCertificate -Type Custom -Subject $id.Publisher -KeyUsage DigitalSignature -FriendlyName "NexusPen test" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
$cer = Join-Path $out "test.cer"; Export-Certificate -Cert $cert -FilePath $cer | Out-Null
Import-Certificate -FilePath $cer -CertStoreLocation "Cert:\LocalMachine\TrustedPeople" | Out-Null
$msix = Join-Path $out "NexusPen-test.msix"; Copy-Item (Join-Path $out "NexusPen-Store.msix") $msix -Force
$sign = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
& $sign.FullName sign /fd SHA256 /sha1 $cert.Thumbprint $msix | Out-Null
Check ($LASTEXITCODE -eq 0) "Pakket ondertekend"

$plain = Join-Path $env:APPDATA "NexusPen"
if (Test-Path $plain) { Remove-Item $plain -Recurse -Force }
Add-AppxPackage -Path $msix
$pkg = Get-AppxPackage -Name $id.Name
Check ($null -ne $pkg) "Geinstalleerd: $($pkg.PackageFullName)"
$app = "shell:AppsFolder\$($pkg.PackageFamilyName)!NexusPen"
$data = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalCache\Roaming\NexusPen"
$ini = Join-Path $data "instellingen.ini"; $log = Join-Path $data "foutlog.txt"
try {
  Start-Process $app
  $h = Wait-Screen 30
  Check ($h -ne [IntPtr]::Zero) "Eerste start uit het pakket: het akkoordscherm komt"
  1..5 | ForEach-Object { Press $h 0x09 }
  Press $h 0x0D
  Start-Sleep 8
  $p = Get-Process NexusPen -ErrorAction SilentlyContinue
  Check ((Find-Screen) -eq [IntPtr]::Zero -and $null -ne $p) "Akkoord: NexusPen start"
  Check ($p.Path -like "*\WindowsApps\*") "Draait uit het pakket"
  Check (Test-Path $ini) "Instellingen staan in de map van het pakket"
  $s = Get-Content $ini
  Check ([bool]($s -match '^TermsAccepted=1$')) "Akkoord is bewaard"
  Check ([bool]($s -match '^TrialStart=20\d\d-')) "NexusPen weet dat hij uit de Store komt: de proef loopt"
  Check ([bool]($s -match '^MakerView=0$')) "Geen pagina Gebruik voor een klant"
  Check (-not (Test-Path (Join-Path $plain "instellingen.ini"))) "Niets op de gewone plek"
  Start-Sleep 25   # de Store krijgt de tijd om te antwoorden
  Check (-not (Get-Process -Id $p.Id -ErrorAction SilentlyContinue).HasExited) "Blijft draaien"
  Stop-Pen
  Start-Process $app
  Check ((Wait-Screen 8) -eq [IntPtr]::Zero -and $null -ne (Get-Process NexusPen -ErrorAction SilentlyContinue)) "Volgende start: geen akkoordscherm meer"
  # de echte zelftest van het programma, maar dan binnen het pakket: starten met Windows aan en uit, en de map vinden
  Stop-Pen
  Invoke-CommandInDesktopPackage -PackageFamilyName $pkg.PackageFamilyName -AppId "NexusPen" -Command (Join-Path $pkg.InstallLocation "NexusPen.exe") -Args "--pakkettest"
  $res = Join-Path $data "pakkettest.txt"
  for ($i = 0; $i -lt 300 -and -not (Test-Path $res); $i++) { Start-Sleep -Milliseconds 200 }
  Check (Test-Path $res) "Proef binnen het pakket gedraaid"
  Start-Sleep 1
  $lines = Get-Content $res -Encoding UTF8; $lines | ForEach-Object { Write-Host "      $_" }
  Check (-not ($lines -match '^FOUT') -and [bool]($lines -match '^KLAAR')) "Proef binnen het pakket is goed"
}
finally {
  Stop-Pen
  if (Test-Path $log) { Write-Host "--- foutlog uit het pakket"; Get-Content $log -Encoding UTF8 -Tail 40 | ForEach-Object { Write-Host "    $_" } }
}
Remove-AppxPackage -Package $pkg.PackageFullName
Check ($null -eq (Get-AppxPackage -Name $id.Name)) "Verwijderd"
Check (-not (Test-Path $data)) "Na verwijderen zijn de gegevens weg"
