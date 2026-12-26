param([int]$Hold = 8, [int]$Only = 0)   # -Only n: put just variant n on the LCD and leave it there
# Can one screen hold a picture of ours and text that the keyboard moves by itself?
# Shows "TEST n" for 3 seconds, then variant n for $Hold seconds, for four variants.
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null

# A placeholder picture, 32 x 24: a sleeping cat. '#' is a lit dot.
$art = @(
  '................................',
  '......##..............##........',
  '.....#..#............#..#.......',
  '....#....#..........#....#......',
  '....#.....##########.....#......',
  '...#......................#.....',
  '..#........................#....',
  '..#........................#....',
  '.#..........................#...',
  '.#...#...#........#...#.....#...',
  '.#....###..........###......#...',
  '.#..........................#...',
  '.#............##............#...',
  '.#...........#..#...........#...',
  '.#..........................#...',
  '..#........................#....',
  '..#........................#.###',
  '...#......................#.#...',
  '....##..................##..#...',
  '......##################....#...',
  '...........................#....',
  '........................###.....',
  '................................',
  '................................')
$W = 32; $H = 24
$bits = New-Object byte[] ($W * $H / 8)
for ($y = 0; $y -lt $H; $y++) { for ($x = 0; $x -lt $W; $x++) {
  if ($art[$y][$x] -eq '#') { $i = [int][Math]::Floor($y / 8) * $W + $x; $bits[$i] = $bits[$i] -bor (0x80 -shr ($y % 8)) }
} }
$image = [byte[]](0, $W, $H) + $bits + [byte]0          # 100 bytes, even
$roll = [System.Text.Encoding]::ASCII.GetBytes('z   z   Z   z   Z   Z   ')   # 24 characters
$zzz = [System.Text.Encoding]::ASCII.GetBytes('zzZ ')

function Show([int]$n, [byte[]]$content, [byte[]]$records) {
  if ($Only -and $n -ne $Only) { return }
  if ($Only) { $r = Send-Screen $content $records | Select-Object -Last 1; "test ${n}: " + ($r -replace '^.*-> ', ''); return }
  $t =[System.Text.Encoding]::ASCII.GetBytes("TEST $n")
  Send-Screen $t ([byte[]](0x50, 0x03, 0x00, 0x01, 0x11, 20, 24, 0, 0, $t.Length)) | Out-Null
  Start-Sleep -Seconds 3
  $r = Send-Screen $content $records | Select-Object -Last 1
  "test ${n}: " + ($r -replace '^.*-> ', '')
  Start-Sleep -Seconds $Hold
}

# 1: rolling text first, the picture after it in the content; rolling screen with the text font byte
Show 1 ($roll + $image) ([byte[]](0x50, 0x03, 0x00, 0x52,  0, 0, 23, 6, 1, 0x21, 50, 20, 0,  0x30, 4, 8, 0, 12))
# 2: the same, with the picture byte (FF) in the screen header
Show 2 ($roll + $image) ([byte[]](0x50, 0xFF, 0x00, 0x52,  0, 0, 23, 6, 1, 0x21, 50, 20, 0,  0x30, 4, 8, 0, 12))
# 3: picture first, then still text in the built-in font
Show 3 ($image + $zzz) ([byte[]](0x50, 0xFF, 0x00, 0x01,  0x30, 4, 8, 0, 0,  0x11, 50, 24, 0, 50, 3))
# 4: picture first, rolling text after it in the content
Show 4 ($image + $roll) ([byte[]](0x50, 0xFF, 0x00, 0x52,  0, 50, 23, 6, 1, 0x21, 50, 20, 0,  0x30, 4, 8, 0, 0))
"done"
