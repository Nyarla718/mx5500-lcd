param([int]$Seconds = 150, [string]$Variant = 'A')
# One question: does the keyboard keep the last screen's data, so that sending only the data reports
# that changed (plus begin and commit) repaints the screen? If so, the elapsed time can tick every second
# for three reports instead of fifteen.
# Shows the real song screen with a made-up song and lets its elapsed time count up once a second.
#   Variant A: begin, the changed reports (the last one sent marked as the last, 0x93), commit
#   Variant B: the same, and always the first report (0x90) too
#   Variant C: every report from the first up to the last changed one, with no gap
# Tried 2026-12-26: with A the keyboard answered 10 00 50 02 00 (a full upload gets 10 00 50 01 0C)
# and the time on the LCD did not move.
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null
$root = Split-Path $PSScriptRoot -Parent
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'bin\Mx5500Lcd.Core.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'bin\Mx5500Lcd.exe'))
$painter = New-Object Mx5500Lcd.App.GdiTextPainter((Join-Path $root 'fonts'))

function Reports([int]$second) {
  $t = New-Object Mx5500Lcd.Track
  $t.Artist = 'Test'; $t.Title = 'TIME TEST'; $t.Position = $second; $t.Duration = 600
  return ,([Mx5500Lcd.ScreenUpload]::Build([Mx5500Lcd.NowPlayingScreen]::Render($t, 0, $painter)))
}
function Hex([byte[]]$b) { return ($b | ForEach-Object { $_.ToString('X2') }) -join ' ' }

# the whole screen once
$last = Reports 0
Raw (Hex $last[0]) | Out-Null
for ($i = 1; $i -le 13; $i++) { [HidPP]::Write($last[$i]) | Out-Null }
Raw (Hex $last[14]) | Out-Null

$clock = [Diagnostics.Stopwatch]::StartNew()
$times = @()
for ($k = 1; $k -le $Seconds; $k++) {
  $wait = $k * 1000 - $clock.ElapsedMilliseconds; if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
  $now = Reports $k
  $changed = @()
  for ($i = 1; $i -le 13; $i++) { if ((Hex $now[$i]) -ne (Hex $last[$i])) { $changed += $i } }
  if ($changed.Count -eq 0) { continue }
  if ($Variant -eq 'B' -and $changed -notcontains 1) { $changed = @(1) + $changed }
  if ($Variant -eq 'C') { $changed = @(1..$changed[-1]) }               # every report from the first up to the last changed one
  $sw = [Diagnostics.Stopwatch]::StartNew()
  Raw (Hex $now[0]) | Out-Null
  foreach ($i in $changed) {
    $r = [byte[]]$now[$i].Clone()
    if ($i -eq $changed[-1]) { $r[2] = 0x93 }                          # the last report sent closes the data
    [HidPP]::Write($r) | Out-Null
  }
  $res = Raw (Hex $now[14])
  $times += $sw.ElapsedMilliseconds
  if ($k -le 4) { "second ${k}: blocks " + (($changed | ForEach-Object { $_ - 1 }) -join ',') + " | $($sw.ElapsedMilliseconds) ms | " + ($res -replace '^.*-> ', '') }
  $last = $now
}
$sorted = $times | Sort-Object
"median {0} ms per update" -f $sorted[[int]($sorted.Count / 2)]
