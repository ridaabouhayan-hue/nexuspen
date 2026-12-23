# Proef op de testcomputer: de allereerste start van een klant.
# Weigeren sluit NexusPen, akkoord start hem, en daarna vraagt hij het niet nog eens.
# Haalt de instellingen van NexusPen weg: daarom alleen op de testcomputer van GitHub.
# Met -Naam "NexusPen Test" voor de testversie: die laat de pagina Gebruik wel zien.
param([string]$Exe = "out\NexusPen.exe", [string]$Naam = "NexusPen")
$ErrorActionPreference = "Stop"
if (-not $env:GITHUB_ACTIONS) { throw "Alleen voor de testcomputer (dit wist de instellingen van NexusPen)" }
Add-Type -Namespace Np -Name Win -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@
$ini = Join-Path $env:APPDATA "$Naam\instellingen.ini"
$screen = "$Naam (start)"

function Find-Screen { [Np.Win]::FindWindow([NullString]::Value, $screen) }
function Wait-Screen([int]$sec) {
  for ($i = 0; $i -lt $sec * 5; $i++) { $h = Find-Screen; if ($h -ne [IntPtr]::Zero) { return $h }; Start-Sleep -Milliseconds 200 }
  return [IntPtr]::Zero
}
function Press([IntPtr]$h, [int]$key) { [void][Np.Win]::PostMessage($h, 0x100, [IntPtr]$key, [IntPtr]1); Start-Sleep -Milliseconds 150 }
function Start-Pen { $p = Start-Process $Exe -PassThru; $null = $p.Handle; $p }
function Check([bool]$ok, [string]$text) { if (-not $ok) { throw "FOUT  $text" }; Write-Host "OK    $text" }

Get-ChildItem (Split-Path $ini) -Filter "instellingen.ini*" -ErrorAction SilentlyContinue | Remove-Item -Force
$all = @()
try {
  # 1. weigeren (Esc)
  $p = Start-Pen; $all += $p
  $h = Wait-Screen 20
  Check ($h -ne [IntPtr]::Zero) "Eerste start: het akkoordscherm komt"
  $q = Start-Pen; $all += $q
  Check ($q.WaitForExit(10000) -and -not $p.HasExited) "Nog een keer starten: geen tweede NexusPen"
  Press $h 0x1B
  Check ($p.WaitForExit(10000) -and $p.ExitCode -eq 0) "Niet akkoord: NexusPen stopt"
  Check (-not (Test-Path $ini)) "Niet akkoord: er is niets bewaard"

  # 2. alleen Enter doet niets; met Tab naar Akkoord en dan Enter wel
  $p = Start-Pen; $all += $p
  $h = Wait-Screen 20
  Check ($h -ne [IntPtr]::Zero) "Daarna: het akkoordscherm komt weer"
  Press $h 0x0D
  Start-Sleep 1
  Check ((Find-Screen) -ne [IntPtr]::Zero) "Enter alleen geeft geen akkoord"
  1..5 | ForEach-Object { Press $h 0x09 }
  Press $h 0x0D
  Start-Sleep 6
  Check ((Find-Screen) -eq [IntPtr]::Zero -and -not $p.HasExited) "Akkoord: NexusPen start"
  $s = Get-Content $ini
  Check ([bool]($s -match '^TermsAccepted=1$')) "Akkoord is bewaard"
  Check ([bool]($s -match '^TermsAcceptedAt=20\d\d-')) "Met datum en tijd"
  Check ([bool]($s -match '^Usage=(0|False)$')) "Statistieken staan uit"
  if ($Naam -eq "NexusPen") { Check ([bool]($s -match '^MakerView=(0|False)$')) "Geen pagina Gebruik voor een klant" }
  else { Check ([bool]($s -match '^MakerView=(1|True)$')) "Testversie: met de pagina Gebruik" }
  Check (-not (Get-ChildItem (Join-Path $env:APPDATA "$Naam\gebruik") -Filter *.log -ErrorAction SilentlyContinue)) "Er is niets bijgehouden"
  $p.Kill(); $p.WaitForExit()

  # 3. de volgende start vraagt niets meer
  $p = Start-Pen; $all += $p
  Check ((Wait-Screen 6) -eq [IntPtr]::Zero -and -not $p.HasExited) "Volgende start: geen akkoordscherm meer"
}
finally {
  foreach ($x in $all) { if (-not $x.HasExited) { try { $x.Kill() } catch { } } }
}
