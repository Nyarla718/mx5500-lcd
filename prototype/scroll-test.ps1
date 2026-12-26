param([int]$Loops = 1, [int]$Hold = 10)
# Nine questions about what the keyboard can move or change by itself, or with one small report.
# Each test follows a "TEST n" label that stays for 3 seconds. Keep this file ASCII-only.
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null

function Label([int]$n) {
  $t = [Text.Encoding]::ASCII.GetBytes("TEST $n ")
  Send-Screen $t ([byte[]](0x50, 0x03, 0x00, 0x01, 0x11, 20, 24, 0, 0, 6)) | Out-Null
  Start-Sleep -Seconds 3
}

# Rolling text with the three bytes of its record whose meaning nobody wrote down.
# The old tool always sends 0, 1, 0. If one of them is the step or the speed, the text will move differently.
$digits = [Text.Encoding]::ASCII.GetBytes('0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ')
function Roll([int]$n, [byte]$first, [byte]$middle, [byte]$last) {
  Label $n
  $r = Send-Screen $digits ([byte[]](0x50, 0x03, 0x00, 0x52, $first, 0, ($digits.Length - 1), 8, $middle, 0x21, 20, 24, $last)) | Select-Object -Last 1
  "test ${n}: rolling $first $middle $last | " + ($r -replace '^.*-> ', '')
  Start-Sleep -Seconds $Hold
}

# The old tool's "update": the begin report, then one report that overwrites up to 24 bytes of the screen's content.
function Update([int]$offset, [byte[]]$data) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  Raw '10 01 80 A1 01 00 00' | Out-Null
  $rep = New-Object byte[] 46
  $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = 0x92; $rep[4] = 0x01; $rep[6] = [byte]($offset / 2); $rep[10] = [byte]$data.Length
  [Array]::Copy($data, 0, $rep, 13, $data.Length)
  $res = [HidPP]::Send($rep, 250)
  "  update at {0}: {1} | {2} ms" -f $offset, ($res -join ' | '), $sw.ElapsedMilliseconds
}

for ($loop = 0; $loop -lt $Loops; $loop++) {
  Roll 1 0 1 0
  Roll 2 0 2 0
  Roll 3 0 8 0
  Roll 4 1 1 0
  Roll 5 8 1 0
  Roll 6 0 1 1
  Roll 7 0 1 8

  # 8: still text, then the update report changes its letters once a second
  Label 8
  $t = [Text.Encoding]::ASCII.GetBytes('FRAME A ')
  Send-Screen $t ([byte[]](0x50, 0x03, 0x00, 0x01, 0x11, 20, 24, 0, 0, 8)) | Out-Null
  "test 8: text updates"
  foreach ($c in 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I') { Start-Sleep -Milliseconds 1000; Update 0 ([Text.Encoding]::ASCII.GetBytes("FRAME $c ")) }

  # 9: a 32 x 16 picture (a frame with a diagonal), then the update report repaints its top-left 21 x 8 dots
  Label 9
  $bits = New-Object byte[] 64
  for ($x = 0; $x -lt 32; $x++) {
    $bits[$x] = 0x80; $bits[32 + $x] = 0x01                              # top and bottom edges
    $y = [int]($x / 2); if ($y -lt 8) { $bits[$x] = $bits[$x] -bor (0x80 -shr $y) } else { $bits[32 + $x] = $bits[32 + $x] -bor (0x80 -shr ($y - 8)) }
  }
  $bits[0] = 0xFF; $bits[32] = 0xFF; $bits[31] = 0xFF; $bits[63] = 0xFF  # left and right edges
  $image = [byte[]](0, 32, 16) + $bits + [byte]0
  Send-Screen $image ([byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, 35, 12, 0, 0)) | Out-Null
  "test 9: picture updates"
  for ($k = 0; $k -lt 8; $k++) {
    Start-Sleep -Milliseconds 1000
    $fill = 0xFF; if ($k % 2) { $fill = 0x00 }
    $patch = New-Object byte[] 22
    $patch[0] = 16                                                       # content byte 2 is the picture's height: keep it
    for ($i = 1; $i -lt 22; $i++) { $patch[$i] = $fill }
    Update 2 $patch
  }
  Start-Sleep -Seconds 2
}
"done"
