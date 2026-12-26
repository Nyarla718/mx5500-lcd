using System;
using System.Collections.Generic;
using Mx5500Lcd;

// Stands in for the font rasteriser: 16 wide for a full-width character, 8 for anything else.
// It records what it was asked to draw and draws nothing, so the frame holds only the screen's own marks.
public class RecordingPainter : ITextPainter
{
    public readonly List<string> Drawn = new List<string>();

    public int Measure(string text, TextStyle style)
    {
        int w = 0;
        foreach (char c in text) w += c >= 0x2E80 ? 16 : 8;
        return w;
    }

    public void Draw(Frame frame, string text, TextStyle style, int x, int y)
    {
        Drawn.Add(style + " \"" + text + "\" at " + x + "," + y);
    }
}

// The "now playing" screen: artist on top, one page of the title in large type, a progress line, page marks.
public static partial class NowPlayingScreenTests
{
    static Track Song(string artist, string title, int? position, int? duration)
    {
        Track t = new Track(); t.Artist = artist; t.Title = title; t.Position = position; t.Duration = duration;
        return t;
    }

    static Frame Render(Track track, int page, ITextPainter painter)
    {
        return NowPlayingScreen.Render(track, NowPlayingScreen.Pages(track, painter), page, painter);
    }

    static string Row(Frame frame, int y)
    {
        char[] c = new char[frame.Width];
        for (int x = 0; x < frame.Width; x++) c[x] = frame.Get(x, y) ? '#' : '.';
        return new string(c);
    }

    [Test]
    public static void Page_marks_sit_centred_under_the_progress_line_with_the_current_page_as_a_bar()
    {
        // three pages, showing the second: square, bar, square = 3 + 3 + 7 + 3 + 3 = 19 wide, so it starts at 40
        Frame frame = Render(Song("周杰倫", "說好不哭 (with 五月天阿信)", null, null), 1, new RecordingPainter());
        string expected = new string('.', 40) + "###...#######...###" + new string('.', 41);
        for (int y = 33; y <= 35; y++) Check.Equal(expected, Row(frame, y), "row " + y);
        Check.Equal(new string('.', 100), Row(frame, 32), "row above the marks");
        Check.Equal(new string('.', 100), Row(frame, 36), "row below the marks");
    }
}

public static partial class NowPlayingScreenTests
{
    [Test]
    public static void The_current_page_of_the_title_is_drawn_centred_under_the_artist()
    {
        RecordingPainter painter = new RecordingPainter();
        Render(Song("周杰倫", "說好不哭 (with 五月天阿信)", null, null), 1, painter);
        // "(with" is 40 wide, so it starts at (100 - 40) / 2; the artist sits right of the play mark
        Check.Sequence(new[] { "Artist \"周杰倫\" at 7,0", "Title \"(with\" at 30,11" }, painter.Drawn, "text drawn");
    }
}

public static partial class NowPlayingScreenTests
{
    [Test]
    public static void Progress_is_a_solid_line_for_the_part_played_and_a_dotted_track_for_the_rest()
    {
        // 61 of 244 seconds is a quarter: 25 of the 100 columns
        RecordingPainter painter = new RecordingPainter();
        Frame frame = Render(Song("五月天", "後來的我們", 61, 244), 0, painter);
        string dotted = string.Concat(System.Linq.Enumerable.Repeat(".#", 37));   // columns 25..98, lit on even columns
        Check.Equal(new string('#', 25) + new string('.', 75), Row(frame, 30), "upper row");
        Check.Equal(new string('#', 25) + dotted + ".", Row(frame, 31), "lower row");
        // no elapsed time: a number that changes every second would have to be sent every second
        Check.Sequence(new[] { "Artist \"五月天\" at 7,0", "Title \"後來的我們\" at 10,11" }, painter.Drawn, "text drawn");
    }
}

public static partial class NowPlayingScreenTests
{
    [Test]
    public static void A_long_artist_name_is_cut_with_an_ellipsis_at_the_right_edge()
    {
        // room for the artist: 100 - 7 (play mark) = 93, so ten letters and the ellipsis (88)
        RecordingPainter painter = new RecordingPainter();
        Render(Song("OfficialChannelName", "後來的我們", 61, 244), 0, painter);
        Check.True(painter.Drawn.Contains("Artist \"OfficialCh\u2026\" at 7,0"), "artist cut to fit: " + string.Join(" | ", painter.Drawn));
    }
}

public static partial class NowPlayingScreenTests
{
    [Test]
    public static void A_live_stream_with_a_short_title_shows_no_progress_and_no_page_marks()
    {
        RecordingPainter painter = new RecordingPainter();
        Frame frame = Render(Song("夜桜やえch.", "雑談配信", 0, -1), 0, painter);
        for (int y = 28; y < 37; y++) Check.Equal(new string('.', 100), Row(frame, y), "row " + y);
        Check.Sequence(new[] { "Artist \"夜桜やえch.\" at 7,0", "Title \"雑談配信\" at 18,11" }, painter.Drawn, "text drawn");
    }
}

public static partial class NowPlayingScreenTests
{
    static string Lit(params int[] columns)
    {
        char[] c = new string('.', 100).ToCharArray();
        foreach (int x in columns) c[x] = '#';
        return new string(c);
    }

    [Test]
    public static void The_keyboards_own_page_indicator_stays_at_the_bottom_with_the_media_page_marked()
    {
        // The keyboard draws six ticks along the bottom of every page, 18 dots apart, and a 3x3 block for the page on show.
        // Ours is the second page. Set by eye against the keyboard's own pages: ticks at picture columns 4, 40, 58, 76, 94,
        // and the block in columns 20 to 22: it grows to the left of its own tick's column, 22, not around it.
        Frame frame = Render(Song("夜桜やえch.", "雑談配信", 0, -1), 0, new RecordingPainter());
        Check.Equal(Lit(20, 21, 22), Row(frame, 37), "row 37: only the block");
        Check.Equal(Lit(4, 20, 21, 22, 40, 58, 76, 94), Row(frame, 38), "row 38");
        Check.Equal(Lit(4, 20, 21, 22, 40, 58, 76, 94), Row(frame, 39), "row 39");
    }
}
