# Proef op de testcomputer: NexusPen Test staat echt los naast de gewone NexusPen.
# Installeert ze allebei, start ze en haalt ze weer weg: daarom alleen op de testcomputer van GitHub.
$ErrorActionPreference = "Stop"
if (-not $env:GITHUB_ACTIONS) { throw "Alleen voor de testcomputer" }
Add-Type -Namespace Np -Name Win2 -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@
function Check([bool]$ok, [string]$text) { if (-not $ok) { throw "FOUT  $text" }; Write-Host "OK    $text" }
function Run([string]$exe, [string[]]$opt) { $p = Start-Process $exe -ArgumentList $opt -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(90000)) { $p.Kill(); throw "$exe hangt" }; $p.ExitCode }
function Wait-Box([string]$title) { for ($i = 0; $i -lt 60; $i++) { $h = [Np.Win2]::FindWindow("#32770", $title); if ($h -ne [IntPtr]::Zero) { return $h }; Start-Sleep -Milliseconds 250 }; return [IntPtr]::Zero }
$stil = "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"
$gewoon = Join-Path $env:LOCALAPPDATA "Programs\NexusPen"; $test = Join-Path $env:LOCALAPPDATA "Programs\NexusPen Test"
$ini = Join-Path $env:APPDATA "NexusPen\instellingen.ini"; $iniTest = Join-Path $env:APPDATA "NexusPen Test\instellingen.ini"
$all = @()
try {
  Check ((Run "out\NexusPen-Setup.exe" $stil) -eq 0 -and (Run "out\NexusPen-Test-Setup.exe" $stil) -eq 0) "Allebei geinstalleerd"
  Check ((Test-Path "$gewoon\NexusPen.exe") -and (Test-Path "$test\NexusPen-Test.exe") -and -not (Test-Path "$gewoon\NexusPen-Test.exe")) "Elk in een eigen map"
  Check ((Get-Item "$test\NexusPen-Test.exe").VersionInfo.ProductName -eq "NexusPen Test" -and (Get-Item "$gewoon\NexusPen.exe").VersionInfo.ProductName -eq "NexusPen") "Elk met een eigen naam"
  $menu = [Environment]::GetFolderPath("Programs")
  Check ((Test-Path "$menu\NexusPen.lnk") -and (Test-Path "$menu\NexusPen Test.lnk")) "Allebei in het startmenu"

  # alleen de testversie: de gewone instellingen blijven zoals ze zijn
  $was = (Get-FileHash $ini).Hash
  $t = Start-Process "$test\NexusPen-Test.exe" -PassThru; $null = $t.Handle; $all += $t
  Start-Sleep 7
  Check (-not $t.HasExited) "NexusPen Test draait"
  Check ((Get-FileHash $ini).Hash -eq $was) "De instellingen van de gewone NexusPen zijn niet aangeraakt"
  $g = Start-Process "$gewoon\NexusPen.exe" -PassThru; $null = $g.Handle; $all += $g
  $h = Wait-Box "NexusPen"
  Check ($h -ne [IntPtr]::Zero) "Andersom: de gewone NexusPen zegt dat NexusPen Test nog aan staat"
  [void][Np.Win2]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
  Check ($g.WaitForExit(10000) -and $g.ExitCode -eq 0) "Annuleren: die stopt"
  $t.Kill(); $t.WaitForExit()

  # de gewone draait: de testversie vraagt om die eerst af te sluiten
  $g = Start-Process "$gewoon\NexusPen.exe" -PassThru; $null = $g.Handle; $all += $g
  Start-Sleep 6
  Check (-not $g.HasExited) "De gewone NexusPen draait"
  $t = Start-Process "$test\NexusPen-Test.exe" -PassThru; $null = $t.Handle; $all += $t
  $h = Wait-Box "NexusPen Test"
  Check ($h -ne [IntPtr]::Zero) "Samen: NexusPen Test zegt dat de gewone nog aan staat"
  [void][Np.Win2]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)   # sluiten = annuleren
  Check ($t.WaitForExit(10000) -and $t.ExitCode -eq 0) "Annuleren: NexusPen Test stopt"

  # de testversie weghalen: de gewone blijft gewoon draaien
  Check ((Run "$test\unins000.exe" $stil) -eq 0) "NexusPen Test verwijderd"
  Start-Sleep 4
  Check (-not (Test-Path "$test\NexusPen-Test.exe") -and -not $g.HasExited -and (Test-Path "$gewoon\NexusPen.exe")) "De gewone NexusPen staat er nog en draait nog"
  Check (Test-Path $iniTest) "Stil verwijderen gooit geen instellingen weg"
  Check ((Run "$gewoon\unins000.exe" $stil) -eq 0) "De gewone NexusPen verwijderd"
  Start-Sleep 4
  Check ($g.HasExited -and -not (Test-Path "$gewoon\NexusPen.exe")) "Die is nu ook weg"
}
finally { foreach ($x in $all) { if (-not $x.HasExited) { try { $x.Kill() } catch { } } } }
