param([int]$Frames = 6, [int]$Blocks = 13, [switch]$SkipInit, [switch]$Small)
# Times repeated full-screen uploads, split into the three phases.
$root = $PSScriptRoot
. (Join-Path $root 'hidpp.ps1')
function Make-Frame([int]$n) {
  if ($Small) {
    # 100x16 image only: 200 bytes of bitmap, fits in 6 blocks
    $b2 = New-Object byte[] 200
    for ($band = 0; $band -lt 2; $band++) { for ($x = 0; $x -lt 100; $x++) { if ($x -ge ($n * 8) -and $x -lt ($n * 8 + 6)) { $b2[$band * 100 + $x] = 0xFF } } }
    $t2 = [byte[]](0, 100, 16) + $b2 + [byte]0
    return ,([byte[]](0x01, 0, 0, 0, 0, 0x02, 0, 0, 0) + $t2 + [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, 1, 12, 0, 0))
  }
  # a vertical bar that moves 8 px per frame, on a 100x40 image
  $bits = New-Object byte[] 500
  for ($band = 0; $band -lt 5; $band++) { for ($x = 0; $x -lt 100; $x++) { if ($x -ge ($n * 8) -and $x -lt ($n * 8 + 6)) { $bits[$band * 100 + $x] = 0xFF } } }
  $text = [byte[]](0, 100, 40) + $bits + [byte]0
  return ,([byte[]](0x01, 0, 0, 0, 0, 0x02, 0, 0, 0) + $text + [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, 1, 0, 0, 0))
}
$all = [System.Diagnostics.Stopwatch]::StartNew()
for ($f = 0; $f -lt $Frames; $f++) {
  $data = Make-Frame $f
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  $r1 = ""
  if (-not $SkipInit) { $r1 = Raw "10 01 80 A1 01 00 00" }
  $t1 = $sw.ElapsedMilliseconds
  for ($r = 0; $r -lt $Blocks; $r++) {
    $sub = 0x91; if ($r -eq 0) { $sub = 0x90 } elseif ($r -eq $Blocks - 1) { $sub = 0x93 }
    $rep = New-Object byte[] 46
    $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = $sub; $rep[3] = $r
    for ($k = 0; $k -lt 42; $k++) { $p = $r * 42 + $k; if ($p -lt $data.Length) { $rep[4 + $k] = $data[$p] } }
    [HidPP]::Write($rep) | Out-Null
  }
  $t2 = $sw.ElapsedMilliseconds
  $half = "FC"; if ($Small) { $half = "66" }
  $r3 = Raw "11 01 82 A0 01 00 00 $half"
  $t3 = $sw.ElapsedMilliseconds
  "frame {0}: init {1} ms, data {2} ms, commit {3} ms, total {4} ms | {5}" -f $f, $t1, ($t2 - $t1), ($t3 - $t2), $t3, ($r3 -replace '^.*-> ', '')
}
"all: {0} ms for {1} frames" -f $all.ElapsedMilliseconds, $Frames
