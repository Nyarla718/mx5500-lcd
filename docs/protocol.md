# What the MX5500's LCD accepts

Found by sending reports to one keyboard and watching its LCD. The keyboard cannot be read back, so "works" here means a person saw it. The scripts that asked each question are in [`prototype/`](../prototype); the script is named where a finding comes from one.

## The connection

The keyboard speaks HID++ 1.0 over Bluetooth HID. Windows exposes its vendor collections as three devices, told apart by their path (`vid&0002046d_pid&b30b` and a collection number) and by report length:

| Collection | First byte | Length |
| :--- | :--- | :--- |
| `col05` | `10` | 7 bytes |
| `col06` | `11` | 20 bytes |
| `col07` | `12` | 46 bytes |

A report takes about 60 ms to send.

## An upload

An upload replaces what the LCD shows until the LCD page is turned. It is the MX5000's screen upload (see mx5000tools):

1. Begin: `10 01 80 A1 01 00 00`. The keyboard answers `10 01 80 A1 …`.
2. Data: thirteen reports `12 01 <kind> <block>` followed by 42 bytes of the screen description. `kind` is `90` for the first, `91` for a middle one, `93` for the last; `block` counts from 0.
3. Commit: `11 01 82 A0 01 00 00 <n>`, where `n` is half the length of the content section. The keyboard answers `10 00 50 01 <last block>` for data it took, then `10 01 82 A0 …`.

The screen description is a fixed prefix `01 00 00 00 00 02 00 00 00`, a content section of an even length, and records that say how to draw the content.

| Screen | Content | Records |
| :--- | :--- | :--- |
| A picture | `00 <width> <height>`, then the bitmap | `50 FF 00 01`, `30 <x> <y> 00 00` |
| Still text in a built-in font | the text | `50 03 00 01`, `<font 10, 11 or 12> <x> <y> 00 00 <length>` |
| A line of text the keyboard rolls | the text | `50 03 00 52`, `00 00 <length - 1> <characters on show> 01 21 <x> <y> 00` |
| Nothing (the keyboard's own page shows) | `00 00` | `50 00 00 01` |

The bitmap is in bands of eight rows, one byte for each column, the band's top row in bit 7. The program sends a 100 x 40 picture at x = 1, y = 2: the panel is 102 dots wide and has rows below the fortieth, and this position puts the picture's last row where the keyboard's own pages end.

A whole upload takes about a second. A picture of 16 x 16 takes about 0.3 s and one of 48 x 40 about 0.6 s (`anim-bench.ps1`).

## Sending only what changed

The keyboard keeps the data of the screen it shows. It takes a shorter upload when the data reports run from block 0 with no gap, the last one sent marked `93`, followed by the usual commit: it then repaints with the new data in front of what it kept. The first three blocks take about 0.35 s (`sparse-try.ps1`).

Other partial uploads are refused. The changed report alone, or block 0 and the changed report with a gap between, gets the answer `10 00 50 02 …`; the commit is still answered `10 01 82 A0 …`, and the LCD does not change. So the answer to the commit does not say that the data was taken: `50 02` does.

The MX5000's "update" report (`12 01 92 …`) is acknowledged and changes nothing on the LCD, for a picture and for text (`update-try.ps1`, `update-text-try.ps1`).

## What the keyboard says without being asked

`10 00 0B 00 <page>`: the LCD turned to page 1 to 6. It says this only when a page is turned; no request for the page it is on is known.

## What it moves by itself

- A rolling line of built-in text moves left at one fixed speed. In its record the byte before `21` must be `01` (with 2 or 6 the layout is refused), the first byte is the high part of the text's offset, and the last byte changes nothing (`roll-try.ps1`).
- The three-line scroll mode shows its first three lines and stands still (`scroll-test.ps1`).
- One screen can hold still built-in text, a small picture and a rolling line when the three share no dots. A 96 x 40 picture with the rolling line over it came out scrambled (`hybrid-test.ps1`, `idle-preview.ps1`).
- A layout the keyboard refuses shows as the LCD flashing between black and white, with the previous layout applied to the new content.

Nothing found lets the keyboard step through stored pictures or count time by itself: a picture that changes has to be sent again.
