# De keuring van Microsoft (Windows App Certification Kit) op het testpakket. Laat zien wat er nog niet goed is.
$ErrorActionPreference = "Stop"
$out = Join-Path (Split-Path -Parent $PSScriptRoot) "out"
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
if (-not (Test-Path $kit)) { throw "App Certification Kit niet gevonden" }
$xml = Join-Path $out "keuring.xml"; if (Test-Path $xml) { Remove-Item $xml }
& $kit reset | Out-Null
& $kit test -appxpackagepath (Join-Path $out "NexusPen-test.msix") -reportoutputpath $xml | Out-Null
if (-not (Test-Path $xml)) { throw "De keuring gaf geen verslag (code $LASTEXITCODE)" }
[xml]$r = Get-Content $xml
Write-Host "KEURING: $($r.REPORT.OVERALL_RESULT)"
foreach ($t in $r.SelectNodes("//TEST")) {
  $res = $t.RESULT.InnerText
  Write-Host ("  {0,-8} {1}{2}" -f $res, $t.NAME, $(if ($t.OPTIONAL -eq "TRUE") { " (optioneel)" } else { "" }))
  if ($res -notmatch "PASS|NOT") { foreach ($m in $t.SelectNodes(".//MESSAGE")) { Write-Host "             $($m.TEXT)" } }
}
if ($r.REPORT.OVERALL_RESULT -notmatch "PASS") { exit 1 }
