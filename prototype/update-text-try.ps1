param([int]$Seconds = 150)
# One question: when the computer sends the old tool's small "update" report once a second,
# does still text that is already on the LCD change? (For a picture it did not: tried 2026-12-26.)
# Shows a clock in the keyboard's big font that should count 0:00, 0:01, 0:02 ...
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null

$t = [Text.Encoding]::ASCII.GetBytes('  0:00  ')                       # 8 characters
Send-Screen $t ([byte[]](0x50, 0x03, 0x00, 0x01, 0x11, 26, 26, 0, 0, 8)) | Out-Null

$clock = [Diagnostics.Stopwatch]::StartNew()
$times = @()
for ($k = 1; $k -le $Seconds; $k++) {
  $wait = $k * 1000 - $clock.ElapsedMilliseconds; if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
  $data = [Text.Encoding]::ASCII.GetBytes(('  {0}:{1:D2}  ' -f [int][Math]::Floor($k / 60), ($k % 60)))
  $sw = [Diagnostics.Stopwatch]::StartNew()
  Raw '10 01 80 A1 01 00 00' | Out-Null
  $rep = New-Object byte[] 46
  $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = 0x92; $rep[4] = 0x01; $rep[6] = 0; $rep[10] = [byte]$data.Length    # offset 0
  [Array]::Copy($data, 0, $rep, 13, $data.Length)
  $res = [HidPP]::Send($rep, 60)
  $times += $sw.ElapsedMilliseconds
  if ($k -le 3) { "update ${k}: " + ($res -join ' | ') + " | $($sw.ElapsedMilliseconds) ms" }
}
$sorted = $times | Sort-Object
"median {0} ms per update" -f $sorted[[int]($sorted.Count / 2)]
