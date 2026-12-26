param([int]$Seconds = 120)
# One question: when the computer sends the old tool's small "update" report (two reports instead of fifteen),
# does a picture that is already on the LCD change?
# Shows a 32 x 16 box with a diagonal, then once a second repaints its top-left 21 x 8 dots all black or all white.
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null

$bits = New-Object byte[] 64
for ($x = 0; $x -lt 32; $x++) {
  $bits[$x] = 0x80; $bits[32 + $x] = 0x01                              # top and bottom edges
  $y = [int][Math]::Floor($x / 2)
  if ($y -lt 8) { $bits[$x] = $bits[$x] -bor (0x80 -shr $y) } else { $bits[32 + $x] = $bits[32 + $x] -bor (0x80 -shr ($y - 8)) }
}
$bits[0] = 0xFF; $bits[32] = 0xFF; $bits[31] = 0xFF; $bits[63] = 0xFF  # left and right edges
$image = [byte[]](0, 32, 16) + $bits + [byte]0
Send-Screen $image ([byte[]](0x50, 0xFF, 0x00, 0x01, 0x30, 35, 12, 0, 0)) | Out-Null

$times = @()
for ($k = 0; $k -lt $Seconds; $k++) {
  Start-Sleep -Milliseconds 900
  $fill = 0xFF; if ($k % 2) { $fill = 0x00 }
  $patch = New-Object byte[] 22
  $patch[0] = 16                                                       # content byte 2 is the picture's height: keep it
  for ($i = 1; $i -lt 22; $i++) { $patch[$i] = $fill }
  $sw = [Diagnostics.Stopwatch]::StartNew()
  Raw '10 01 80 A1 01 00 00' | Out-Null
  $rep = New-Object byte[] 46
  $rep[0] = 0x12; $rep[1] = 0x01; $rep[2] = 0x92; $rep[4] = 0x01; $rep[6] = 1; $rep[10] = [byte]$patch.Length   # offset 2, in two-byte units
  [Array]::Copy($patch, 0, $rep, 13, $patch.Length)
  $res = [HidPP]::Send($rep, 60)
  $times += $sw.ElapsedMilliseconds
  if ($k -lt 3) { "update ${k}: " + ($res -join ' | ') + " | $($sw.ElapsedMilliseconds) ms" }
}
$sorted = $times | Sort-Object
"median {0} ms per update" -f $sorted[[int]($sorted.Count / 2)]
