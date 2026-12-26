param([int]$W = 16, [int]$H = 16, [int]$Frames = 12)
# Times uploads of a small picture, to learn how fast a PC-driven animation can run.
# The picture is a filled square that bounces left and right inside a W x H box in the middle of the LCD.
. (Join-Path $PSScriptRoot 'hidpp.ps1')
$bands = [int][Math]::Ceiling($H / 8)
$x0 = [int]((102 - $W) / 2); $y0 = [int]((40 - $H) / 2)
$all = [System.Diagnostics.Stopwatch]::StartNew()
$times = @()
for ($f = 0; $f -lt $Frames; $f++) {
  $bits = New-Object byte[] ($bands * $W)
  $span = $W - 6; $pos = $f % (2 * $span); if ($pos -ge $span) { $pos = 2 * $span - $pos }
  for ($band = 0; $band -lt $bands; $band++) { for ($x = $pos; $x -lt $pos + 6; $x++) { $bits[$band * $W + $x] = 0x7E } }
  $content = [byte[]](0, $W, $H) + $bits
  if ($content.Length % 2) { $content += [byte]0 }
  $data = [byte[]](0x01, 0, 0, 0, 0, 0x02, 0, 0, 0) + $content + [byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, $x0, $y0, 0, 0)
  $blocks = [int][Math]::Ceiling($data.Length / 42); if ($blocks -lt 2) { $blocks = 2 }
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  $r1 = Raw "10 01 80 A1 01 00 00"
  for ($r = 0; $r -lt $blocks; $r++) {
    $sub = 0x91; if ($r -eq 0) { $sub = 0x90 } elseif ($r -eq $blocks - 1) { $sub = 0x93 }
    $rep = New-Object byte[] 46
    $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = $sub; $rep[3] = $r
    for ($k = 0; $k -lt 42; $k++) { $p = $r * 42 + $k; if ($p -lt $data.Length) { $rep[4 + $k] = $data[$p] } }
    [HidPP]::Write($rep) | Out-Null
  }
  $r3 = Raw ("11 01 82 A0 01 00 00 {0:X2}" -f [int]($content.Length / 2))
  $times += $sw.ElapsedMilliseconds
  if ($f -lt 2) { "frame {0}: {1} blocks, {2} ms | {3}" -f $f, $blocks, $sw.ElapsedMilliseconds, ($r3 -replace '^.*-> ', '') }
}
$sorted = $times | Sort-Object
"{0}x{1}: {2} frames in {3} ms, median {4} ms per frame" -f $W, $H, $Frames, $all.ElapsedMilliseconds, $sorted[[int]($sorted.Count / 2)]
