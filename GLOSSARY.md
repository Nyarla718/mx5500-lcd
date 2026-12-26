# mx5500-lcd

The words this project uses for the keyboard's LCD and for what the program puts on it.

## Language

**LCD page**:
One of the six pages the keyboard's LCD cycles through with its page keys: time, media, temperature, favourites, key counter, inbox.
_Avoid_: screen, tab, a bare "page"

**Media page**:
The second LCD page, the one the song screen covers. On its own the keyboard shows "No Media" there.
_Avoid_: noMedia page, music page

**Page indicator**:
The row of six ticks the keyboard draws along the bottom of every LCD page, with a block for the page on show. The song screen carries a copy of it.
_Avoid_: page marks, tabs

**Title page**:
One of the pieces a title is split into when it is too wide for the large type. One is on the LCD at a time.
_Avoid_: slide, a bare "page"

**Page marks**:
The row of small squares under the progress line, one for each title page, with a bar for the one on show.
_Avoid_: page indicator, dots

**Frame**:
A one-bit picture, 100 dots wide and 40 high for the LCD.
_Avoid_: bitmap, image

**Song screen**:
The frame for one title page of a song: play mark, artist, title page, progress line, page marks, page indicator.
_Avoid_: overlay, now-playing page

**Report**:
One HID packet to or from the keyboard, 7, 20 or 46 bytes long by its first byte.
_Avoid_: packet, message

**Upload**:
The reports that replace what the LCD shows: a begin report, data reports, a commit report.
_Avoid_: send, write

**Link**:
The connection to the keyboard as a wire that carries one report at a time.
_Avoid_: session, channel

**Timed**:
Said of a song whose player gives its position and a length above zero. Only a timed song has a progress line.
_Avoid_: seekable, has duration
