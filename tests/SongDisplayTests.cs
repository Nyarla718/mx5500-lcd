using System;
using System.Collections.Generic;
using Mx5500Lcd;

// Stands in for the font rasteriser and leaves ink: each character's code as dots, 16 wide for a full-width
// character and 8 for anything else. Two different texts make two different pictures.
public class InkPainter : ITextPainter
{
    public int Measure(string text, TextStyle style)
    {
        int w = 0;
        foreach (char c in text) w += c >= 0x2E80 ? 16 : 8;
        return w;
    }

    public void Draw(Frame frame, string text, TextStyle style, int x, int y)
    {
        foreach (char c in text)
        {
            for (int bit = 0; bit < 16; bit++)
                if ((c & (1 << bit)) != 0) frame.Set(x + bit % 8, y + bit / 8, true);
            x += c >= 0x2E80 ? 16 : 8;
        }
    }
}

// Stands in for Windows' media sessions.
public class FakeMedia : IMediaSource
{
    public Track Playing;   // null when nothing is playing
    public string Fails;    // when set, reading throws with this message

    public Track Current()
    {
        if (Fails != null) throw new Exception(Fails);
        return Playing;
    }
}

// The resident program one step at a time, with a stand-in keyboard, player and font.
// Seen from outside: the picture on the keyboard's LCD, the uploads the keyboard took, and the log.
public static partial class SongDisplayTests
{
    class Stage
    {
        public FakeKeyboard Keyboard = new FakeKeyboard();
        public bool KeyboardFound = true;
        public int Connections;
        public readonly FakeMedia Media = new FakeMedia();
        public readonly InkPainter Painter = new InkPainter();
        public readonly List<string> Log = new List<string>();
        public readonly SongDisplay Display;

        public Stage()
        {
            Display = new SongDisplay(Connect, Media, Painter, Log.Add);
        }

        IKeyboardLink Connect()
        {
            if (!KeyboardFound) return null;
            Connections++;
            return Keyboard;
        }

        // The screen for one page of a song's title, as it should look on the LCD.
        public Frame Screen(Track track, int page)
        {
            return NowPlayingScreen.Render(track, NowPlayingScreen.Pages(track, Painter), page, Painter);
        }

        // Steps every half second from `from` up to and including `until`.
        public void Run(double from, double until)
        {
            for (double now = from; now <= until + 0.001; now += 0.5) Display.Step(now);
        }

        public int Logged(string start)
        {
            int n = 0;
            foreach (string line in Log) if (line.StartsWith(start)) n++;
            return n;
        }
    }

    static Track Song(string title)
    {
        Track t = new Track(); t.Artist = "artist"; t.Title = title;
        return t;
    }

    [Test]
    public static void The_song_that_is_playing_is_put_on_the_LCD()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        Check.Equal(0, stage.Display.Step(0), "rest before the next step");
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD");
        Check.Sequence(new[] { "keyboard connected", "shown 1/1  artist / short" }, stage.Log, "log");
    }

    [Test]
    public static void A_long_title_turns_its_pages_on_the_LCD()
    {
        Stage stage = new Stage();
        Track song = Song("說好不哭 (with 五月天阿信)");
        stage.Media.Playing = song;
        stage.Run(0, 2.5);
        Check.True(stage.Keyboard.Shows(stage.Screen(song, 1)), "the second page is on the LCD");
        Check.Sequence(new[] { "keyboard connected", "shown 1/3  artist / " + song.Title, "shown 2/3  artist / " + song.Title }, stage.Log, "log");
    }

    [Test]
    public static void A_title_of_only_spaces_is_shown_and_the_keyboard_is_kept()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("  ");
        stage.Run(0, 3);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("  "), 0)), "the screen is on the LCD");
        Check.Equal(1, stage.Connections, "connections");
        Check.Equal(0, stage.Logged("keyboard lost"), "times the keyboard was called lost");
    }
}

public static partial class SongDisplayTests
{
    [Test]
    public static void When_playback_stops_the_song_comes_off_the_LCD()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        stage.Media.Playing = null;
        stage.Run(0.5, 2);
        Check.Equal<string>(null, stage.Keyboard.Picture, "picture");
        Check.Sequence(new[] { "keyboard connected", "shown 1/1  artist / short", "cleared" }, stage.Log, "log");
    }

    [Test]
    public static void The_progress_line_moves_on_the_LCD_without_another_line_in_the_log()
    {
        Stage stage = new Stage();
        Track song = Song("short"); song.Position = 0; song.Duration = 200;
        stage.Media.Playing = song;
        stage.Run(0, 9.5);
        song.Position = 100;
        stage.Run(10, 10);
        Check.True(stage.Keyboard.Shows(stage.Screen(song, 0)), "the LCD shows the song half played");
        Check.Equal(1, stage.Logged("shown"), "lines saying the song was shown");
    }

    [Test]
    public static void While_the_player_cannot_be_read_the_LCD_keeps_the_song_and_the_log_says_so_once()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        stage.Media.Fails = "no answer";
        stage.Run(0.5, 3);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is still on the LCD");
        Check.Equal(1, stage.Logged("media session: no answer"), "lines about the player");
        stage.Media.Fails = null;
        stage.Run(3.5, 5);
        Check.Sequence(new[] { 13 }, stage.Keyboard.Uploads, "data reports in each upload");
    }
}

public static partial class SongDisplayTests
{
    [Test]
    public static void Without_a_keyboard_it_waits_and_the_log_says_so_once()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.KeyboardFound = false;
        Check.Equal(SongDisplay.WaitMs, stage.Display.Step(0), "rest while there is no keyboard");
        stage.Display.Step(3);
        Check.Sequence(new[] { "waiting for the keyboard" }, stage.Log, "log");
        stage.KeyboardFound = true;
        stage.Display.Step(6);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD");
    }

    [Test]
    public static void A_keyboard_that_goes_away_is_let_go_and_gets_the_song_when_it_is_back()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        FakeKeyboard asleep = stage.Keyboard;
        asleep.Gone = true;
        Check.Equal(SongDisplay.LostMs, stage.Display.Step(0.5), "rest after losing the keyboard");
        Check.True(asleep.Disposed, "the lost connection is closed");
        Check.Equal(1, stage.Logged("keyboard lost: the keyboard is gone"), "lines about the loss");

        stage.Keyboard = new FakeKeyboard();   // it wakes up holding nothing of ours
        stage.Display.Step(3);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD again");
        Check.Sequence(new[] { 13 }, stage.Keyboard.Uploads, "data reports in each upload");
        Check.Equal(2, stage.Logged("shown 1/1"), "lines saying the song was shown");
    }

    [Test]
    public static void After_a_reconnect_nothing_is_sent_until_the_LCD_is_back_on_the_media_page()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Keyboard.TurnTo(6);
        stage.Display.Step(0);
        stage.Keyboard.Gone = true;
        stage.Display.Step(0.5);

        stage.Keyboard = new FakeKeyboard();
        stage.Run(3, 6);
        Check.Equal(0, stage.Keyboard.Uploads.Count, "uploads while the LCD is taken to be on page 6");
        stage.Keyboard.TurnTo(2);
        stage.Display.Step(6.5);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD");
    }
}

public static partial class SongDisplayTests
{
    [Test]
    public static void A_screen_the_keyboard_refuses_is_sent_again_on_the_next_step()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Keyboard.RefuseData = true;
        stage.Run(0, 1);
        stage.Keyboard.RefuseData = false;
        stage.Display.Step(1.5);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD");
        Check.Sequence(new[] { "keyboard connected", "NOT CONFIRMED 1/1  artist / short", "shown 1/1  artist / short" }, stage.Log, "log");
    }

    [Test]
    public static void A_clear_the_keyboard_refuses_is_sent_again_on_the_next_step()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        stage.Media.Playing = null;
        stage.Keyboard.RefuseData = true;
        stage.Run(0.5, 1);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is still on the LCD");
        stage.Keyboard.RefuseData = false;
        stage.Display.Step(1.5);
        Check.Equal<string>(null, stage.Keyboard.Picture, "picture");
        Check.Sequence(new[] { "keyboard connected", "shown 1/1  artist / short", "clear NOT CONFIRMED", "cleared" }, stage.Log, "log");
    }

    [Test]
    public static void On_another_LCD_page_nothing_is_sent_and_the_song_returns_with_the_media_page()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        stage.Keyboard.TurnTo(3);
        stage.Run(0.5, 5);
        Check.Sequence(new[] { 13 }, stage.Keyboard.Uploads, "data reports in each upload, on page 3");
        stage.Keyboard.TurnTo(2);
        stage.Display.Step(5.5);
        Check.True(stage.Keyboard.Shows(stage.Screen(Song("short"), 0)), "the song is on the LCD");
        Check.Sequence(new[] { "keyboard connected", "shown 1/1  artist / short", "LCD page 3", "LCD page 2", "shown 1/1  artist / short" }, stage.Log, "log");
    }

    [Test]
    public static void Closing_takes_the_song_off_the_LCD_and_lets_the_keyboard_go()
    {
        Stage stage = new Stage();
        stage.Media.Playing = Song("short");
        stage.Display.Step(0);
        stage.Display.Close();
        Check.Equal<string>(null, stage.Keyboard.Picture, "picture");
        Check.True(stage.Keyboard.Disposed, "the connection is closed");
    }
}
