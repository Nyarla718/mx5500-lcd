# mx5500-lcd

Shows the song that is playing on the LCD of a Logitech MX5500 Bluetooth keyboard, on Windows, without Logitech's software or a driver.

The keyboard's own media page says "No Media" on a current Windows. While a song plays, this program puts its own screen over that page: the artist on top, the title in large type one page at a time, a progress line, and a copy of the keyboard's page indicator along the bottom.

## What it does

- It shows the song only while the LCD is on the media page, the second of the keyboard's six. On the other pages it sends nothing.
- A title too wide for the large type is split into pages. They turn every 2.5 seconds, twice round, then the first page stays.
- A song with a known length gets its progress line again every 10 seconds. A live stream has no line.
- When playback stops, the screen comes off and the keyboard's own page shows again.
- When the keyboard sleeps or goes out of range, the program waits and puts the song back when it returns.

It reads what is playing from Windows' media sessions, the source of the volume flyout: browsers, Spotify and most players publish there.

## Requirements

- Windows 10 or 11 with the .NET Framework 4 that ships with it. No SDK: `build.cmd` uses the framework's own `csc.exe`, so the code is C# 5.
- The keyboard paired over Bluetooth (vendor 046D, product B30B).

## Build and test

```
build.cmd
```

It compiles the core library, the program and the tests into `bin\`, then runs the tests. The build cannot replace `bin\Mx5500Lcd.exe` while it is running: stop the program first.

## Run

```
bin\Mx5500Lcd.exe            keep the song on the LCD until Ctrl+C (the same as "run")
bin\Mx5500Lcd.exe show [n]   put page n of the song that is playing on the LCD, once, and print it
bin\Mx5500Lcd.exe clear      take our screen off the LCD
```

`run` prints one line for each thing it does (keyboard connected, a page shown, the LCD page turned, the keyboard lost). Only one `run` works at a time. Nothing starts it at login.

## Structure

`src\Core` holds everything that can be tested without a keyboard, a player or a font. `src\App` holds the three real adapters and the entry point. Terms are in [GLOSSARY.md](GLOSSARY.md).

| Module | What it holds |
| :--- | :--- |
| `Core\SongDisplay.cs` | The program one step at a time: find the keyboard, hear a page turn, ask the player, decide, show or clear. Its seams are `IKeyboardLink`, `IMediaSource`, `ITextPainter` and the clock. |
| `Core\Director.cs` | When a screen goes to the keyboard and which title page it shows. |
| `Core\KeyboardLcd.cs` | The LCD over one connection: show a frame, clear, hear a page turn. Keeps what the keyboard holds, so a changed frame goes as its changed part only, and reads the keyboard's answers. |
| `Core\ScreenUpload.cs` | The reports that put a picture on the LCD. |
| `Core\NowPlayingScreen.cs` | The layout of the song screen as a 100 x 40 one-bit frame. |
| `Core\TitlePager.cs` | Splitting a title into pages at natural breaks. |
| `Core\Frame.cs` | A one-bit picture and its packing into the keyboard's byte layout. |
| `App\Mx5500Device.cs` | `IKeyboardLink`: reads and writes reports on the keyboard's three vendor HID collections. |
| `App\MediaReader.cs` | `IMediaSource`: Windows' media sessions. |
| `App\GdiTextPainter.cs` | `ITextPainter`: text drawn by Windows' rasteriser, one bit per pixel. |
| `App\Program.cs` | The commands, the single-instance check and the loop that calls `SongDisplay.Step`. |

`tests\` has its own small runner (`TestRunner.cs`) and the stand-ins for the three seams: `FakeKeyboard`, `FakeMedia`, and the painters `RecordingPainter` and `InkPainter`. `FakeKeyboard` takes reports by the rules seen on the real keyboard.

`prototype\` holds the PowerShell scripts that found out what the keyboard accepts, and the HTML previews of the layouts. They are kept as a record and are not part of the build.

What the keyboard accepts, and what it was seen not to do, is in [docs/protocol.md](docs/protocol.md).

## Known limits

- The keyboard cannot be asked which LCD page it is on: it reports a page only when one is turned. Until the first report the program takes it to be on the media page, and after a reconnect on the page it last reported.
- A whole screen takes about a second to send, so nothing on it changes every second.
- Japanese, Korean and Simplified Chinese titles fall back to a thinner font than Traditional Chinese and Latin ones. An emoji the font lacks shows as a box.
- The positions of the picture and of the page indicator were set by eye on one keyboard.

## Licence, fonts and credits

- The code is under the MIT License ([LICENSE](LICENSE)).
- The artist line is Fusion Pixel 10 px, in `fonts\` under the SIL Open Font License (`fonts\OFL.txt`). The title is Microsoft JhengHei Bold, which comes with Windows.
- The screen upload is the MX5000's, worked out by the mx5000tools project; the MX5500 accepts it too.
