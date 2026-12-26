param([string]$Label = 'A', [int]$First = 0, [int]$Middle = 1, [int]$Last = 0, [int]$Window = 8)
# One screen for one question: does the rolling line move differently when one of its three
# undocumented bytes changes? The old tool always sends First 0, Middle 1, Last 0.
# Top: "TEST <label>" in still text. Bottom: 0123...XYZ rolling, $Window characters on show.
. (Join-Path $PSScriptRoot 'hidpp.ps1') | Out-Null
$roll = [Text.Encoding]::ASCII.GetBytes('0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ')      # 36 characters
$text = [Text.Encoding]::ASCII.GetBytes(("TEST $Label").PadRight(8))               # 8 characters
$records = [byte[]](0x50, 0x03, 0x00, 0x52,
  $First, 0, ($roll.Length - 1), $Window, $Middle, 0x21, 20, 34, $Last,
  0x11, 20, 16, 0, ($roll.Length / 2), $text.Length)
$r = Send-Screen ($roll + $text) $records | Select-Object -Last 1
"test ${Label}: first $First middle $Middle last $Last | " + ($r -replace '^.*-> ', '')
