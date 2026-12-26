param([string]$Out = (Join-Path $PSScriptRoot 'idle-preview\index.html'), [int]$TextY = 0, [switch]$Ascii, [string]$Send)
# Builds the HTML preview of the "No Media" screen: the words first, a small sleeping character below.
# The words are drawn by the program's own text painter, so the dots are the ones the keyboard would get.
# Keep this file ASCII-only: Windows PowerShell 5.1 reads a file without a BOM as ANSI.
$root = Split-Path $PSScriptRoot -Parent
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'bin\Mx5500Lcd.Core.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $root 'bin\Mx5500Lcd.exe'))
$painter = New-Object Mx5500Lcd.App.GdiTextPainter((Join-Path $root 'fonts'))

# drop: the row taken out for the "breathing out" frames, which makes the body one dot shorter
$sprites = [ordered]@{
  note = @{ drop = 15; art = @(
    '..............##........',
    '..............#.##......',
    '..............#...##....',
    '..............#.....#...',
    '..............#......#..',
    '..............#......#..',
    '..............#.....###.',
    '..............#.....###.',
    '..............#.........',
    '..............#.........',
    '....#######...#.........',
    '..##.......##.#.........',
    '.#...........##.........',
    '#.............#.........',
    '#..##....##...#.........',
    '#.............#.........',
    '#.....##......#.........',
    '.#...........#..........',
    '..##.......##...........',
    '....#######.............') }
  cat = @{ drop = 5; art = @(
    '...#.............#........',
    '..#.#...........#.#.......',
    '.#...#.........#...#......',
    '.#....#########....#......',
    '#...................#.....',
    '#...................#.....',
    '#...#...#...#...#...#.....',
    '#....###.....###....#.....',
    '#.........#.........#.....',
    '#........#.#........#..##.',
    '#...................#.#..#',
    '.#.................#..#..#',
    '.#.................#.#...#',
    '..##.............##.#...#.',
    '....#############..#...#..',
    '....................###...') }
  ghost = @{ drop = 13; art = @(
    '......######......',
    '....##......##....',
    '...#..........#...',
    '..#............#..',
    '.#..............#.',
    '.#..............#.',
    '#................#',
    '#..#...#..#...#..#',
    '#...###....###...#',
    '#................#',
    '#.......##.......#',
    '#......#..#......#',
    '#.......##.......#',
    '#................#',
    '#................#',
    '#................#',
    '#.....#.....#....#',
    '#....#.#...#.#...#',
    '.#..#...#.#...#.#.',
    '..##.....#.....#..') }
  tape = @{ drop = 4; art = @(
    '.##########################.',
    '#..........................#',
    '#..######################..#',
    '#.#......................#.#',
    '#.#......................#.#',
    '#.#....#...#....#...#....#.#',
    '#.#.....###......###.....#.#',
    '#.#......................#.#',
    '#.#..........##..........#.#',
    '#.#......................#.#',
    '#..######################..#',
    '#..........................#',
    '#.....################.....#',
    '#....#................#....#',
    '#...#...#..........#...#...#',
    '#..#....................#..#',
    '#..........................#',
    '.##########################.') }
  girl = @{ drop = 12; art = @(
    '............###.........',
    '...........#...#........',
    '...........#............',
    '.......##########.......',
    '.....##############.....',
    '....################....',
    '...##################...',
    '..####################..',
    '..####################..',
    '..##.####.####.####.##..',
    '..##..##...##...##..##..',
    '..##................##..',
    '..##................##..',
    '..##..#..#....#..#..##..',
    '..##...##......##...##..',
    '..##.#.#........#.#.##..',
    '..##.......##.......##..',
    '..##................##..',
    '...###............###...',
    '......############......') }
  kao = @{ drop = 3; art = @(
    '...#.....................#...',
    '..#.......................#..',
    '.#.........................#.',
    '.#.........................#.',
    '#...........................#',
    '#...#####...........#####...#',
    '#...........................#',
    '#..........#..#..#..........#',
    '#..........#..#..#..........#',
    '#...........##.##...........#',
    '.#.........................#.',
    '.#.........................#.',
    '..#.......................#..',
    '...#.....................#...') }
  futon = @{ drop = 8; art = @(
    '....######..........................',
    '..##########........................',
    '.############.......................',
    '.####.###.###.......................',
    '###........##.....###########.......',
    '##..........##.###...........###....',
    '##.#..#.#..#.###................##..',
    '##..##...##..#....................#.',
    '##...........#.....................#',
    '##.....##....#.....................#',
    '.##.........##.....................#',
    '..###.....####.....................#',
    '....#####....######################.') }
}
$zs = @(
  @{ dx = 3;  y = 28; art = @('###', '.#.', '###') },
  @{ dx = 8;  y = 22; art = @('####', '..#.', '.#..', '####') },
  @{ dx = 14; y = 16; art = @('#####', '...#.', '..#..', '.#...', '#####') })

function Stamp($frame, [string[]]$art, [int]$x0, [int]$y0) {
  for ($y = 0; $y -lt $art.Count; $y++) { for ($x = 0; $x -lt $art[$y].Length; $x++) {
    if ($art[$y][$x] -eq '#') { $frame.Set($x0 + $x, $y0 + $y, $true) } } }
}

$words = 'No Media'

# -Send <id>: put the screen on the keyboard the way that runs by itself, in one upload:
#   the words in the keyboard's own big font, a small still picture of the character,
#   and a line of z's in the built-in font that the keyboard rolls.
# The three never share dots. Tried 2026-12-26: a 96 x 40 picture with the rolling line on top of it
# came out scrambled and flashing between black and white; a 32 x 24 picture beside the line was steady.
# The z's sit left of the character because rolling text moves to the left, away from it.
if ($Send) {
  $painter.Dispose()
  $s = $sprites[$Send]; $art = $s.art; $w = ($art | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum
  $h = [int][Math]::Ceiling($art.Count / 8) * 8            # a picture's height is a whole number of 8-row bands
  $window = 5                                              # characters of the rolling line on show, about 6 dots each
  $gx = [int]((102 - ($window * 6 + 4 + $w)) / 2)          # the z window, a gap, then the character, centred together
  $f = New-Object Mx5500Lcd.Frame $w, $h
  Stamp $f $art 0 ($h - $art.Count)
  $roll = [Text.Encoding]::ASCII.GetBytes('Z   z   Z   z   Z   z   ')                 # 24 characters
  $text = [Text.Encoding]::ASCII.GetBytes($words)                                    # 8 characters
  $image = [byte[]](0, $w, $h) + $f.Pack(); if ($image.Length % 2) { $image += [byte]0 }
  $records = [byte[]](0x50, 0x03, 0x00, 0x52,
    0, 0, ($roll.Length - 1), $window, 1, 0x21, $gx, 31, 0,                          # the rolling line
    0x11, 18, 16, 0, ($roll.Length / 2), $text.Length,                               # the words, big font: 16 dots tall, y is its bottom row
    0x30, ($gx + $window * 6 + 4), (40 - $h), 0, (($roll.Length + $text.Length) / 2)) # the picture
  . (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null
  $r = Send-Screen ($roll + $text + $image) $records | Select-Object -Last 1
  "sent ${Send}: picture ${w}x${h} | " + ($r -replace '^.*-> ', '')
  return
}

$textX = [int]((100 - $painter.Measure($words, [Mx5500Lcd.TextStyle]::Title)) / 2)
$json = @()
foreach ($id in $sprites.Keys) {
  $s = $sprites[$id]; $art = $s.art; $w = ($art | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum
  $squashed = @(('.' * $w)) + @($art | Where-Object { $true } | Select-Object -First $s.drop) + @($art | Select-Object -Skip ($s.drop + 1))
  $x0 = [int]((100 - ($w + 20)) / 2)
  $frames = @()
  for ($k = 0; $k -lt 4; $k++) {
    $f = New-Object Mx5500Lcd.Frame 100, 40
    $painter.Draw($f, $words, [Mx5500Lcd.TextStyle]::Title, $textX, $TextY)
    for ($x = 0; $x -lt 100; $x += 2) { $f.Set($x, 39, $true) }                 # the ground, dotted like the progress line
    $body = $art; if ($k -ge 2) { $body = $squashed }
    Stamp $f $body $x0 (39 - $art.Count)
    for ($z = 0; $z -lt 3; $z++) { if ($k -lt 3 -and $z -le $k) { Stamp $f $zs[$z].art ($x0 + $w + $zs[$z].dx) $zs[$z].y } }
    $rows = @()
    for ($y = 0; $y -lt 40; $y++) { $r = New-Object char[] 100; for ($x = 0; $x -lt 100; $x++) { if ($f.Get($x, $y)) { $r[$x] = '#' } else { $r[$x] = '.' } }; $rows += (-join $r) }
    if ($Ascii -and $k -eq 2) { "--- $id"; $rows }
    $frames += '[' + (($rows | ForEach-Object { '"' + $_ + '"' }) -join ',') + ']'
  }
  $json += '"' + $id + '":[' + ($frames -join ',') + ']'
}
$painter.Dispose()
$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'idle-template.html'), [Text.Encoding]::UTF8)
[void](New-Item -ItemType Directory -Force (Split-Path $Out -Parent))
[IO.File]::WriteAllText($Out, $template.Replace('/*FRAMES*/', '{' + ($json -join ',') + '}'), (New-Object Text.UTF8Encoding $false))
"wrote $Out"
