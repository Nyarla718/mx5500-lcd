using System;
using System.Collections.Generic;

namespace Mx5500Lcd
{
    public enum TextStyle { Title, Artist, Time }

    // The font rasteriser as the screen sees it. y is the top of the glyphs.
    public interface ITextPainter
    {
        int Measure(string text, TextStyle style);
        void Draw(Frame frame, string text, TextStyle style, int x, int y);
    }

    // What is playing. Position and Duration are in seconds and are null when the player reports none (a live stream).
    public class Track
    {
        public string Artist, Title;
        public int? Position, Duration;
        // Whether the song has a progress line: the player says where it is and how long it is.
        public bool Timed { get { return Position.HasValue && Duration.HasValue && Duration.Value > 0; } }
    }

    // Lays out the "now playing" screen for one page of the title.
    public static class NowPlayingScreen
    {
        public const int Width = 100, Height = 40, MaxPages = 6;
        const int ArtistX = 7, TitleY = 11, ProgressY = 30, MarksY = 33;
        // The keyboard has six LCD pages; this screen covers the second one, the media page.
        public const int LcdPage = 2;
        const int LcdPages = 6;

        // The pages of the track's title, always at least one.
        public static List<string> Pages(Track track, ITextPainter painter)
        {
            return TitlePager.Split(track.Title, delegate(string s) { return painter.Measure(s, TextStyle.Title); }, Width, MaxPages);
        }

        // pages: what Pages gave for this track. page: which of them to show; past the last shows the last.
        public static Frame Render(Track track, IList<string> pages, int page, ITextPainter painter)
        {
            Frame frame = new Frame(Width, Height);
            if (page >= pages.Count) page = pages.Count - 1;

            DrawPlayMark(frame);

            string artist = TitlePager.Truncate(track.Artist, delegate(string t) { return painter.Measure(t, TextStyle.Artist); }, Width - ArtistX);
            painter.Draw(frame, artist, TextStyle.Artist, ArtistX, 0);

            // The elapsed time is not written out: a number that changes every second would have to be sent
            // every second, and the keyboard's radio would never rest. The progress line shows it instead.
            if (track.Timed) DrawProgress(frame, track.Position.Value, track.Duration.Value);

            string text = pages[page];
            painter.Draw(frame, text, TextStyle.Title, (Width - painter.Measure(text, TextStyle.Title)) / 2, TitleY);

            if (pages.Count > 1) DrawPageMarks(frame, pages.Count, page);
            DrawLcdPageIndicator(frame);
            return frame;
        }

        // Two rows: the part played is solid on both, the rest is a dotted track on the lower row.
        static void DrawProgress(Frame frame, int position, int duration)
        {
            int played = (int)Math.Round((double)Width * Math.Min(position, duration) / duration);
            for (int x = 0; x < Width; x++)
            {
                if (x < played) frame.Fill(x, ProgressY, 1, 2);
                else if (x % 2 == 0) frame.Set(x, ProgressY + 1, true);
            }
        }

        // A small right-pointing triangle in the top left corner.
        static void DrawPlayMark(Frame frame)
        {
            int[] widths = { 1, 2, 3, 4, 3, 2, 1 };
            for (int row = 0; row < widths.Length; row++) frame.Fill(0, 1 + row, widths[row], 1);
        }

        // A copy of what the keyboard draws along the bottom of its own pages, because our picture covers it:
        // a tick for each LCD page, 18 dots apart, and a 3x3 block for the page on show.
        // The columns were set by eye against the keyboard's own pages, which cannot be read back:
        // ticks from picture column 4, and the block growing to the left of its page's tick column, not around it.
        static void DrawLcdPageIndicator(Frame frame)
        {
            for (int i = 0; i < LcdPages; i++)
            {
                int x = 4 + i * 18;
                if (i == LcdPage - 1) frame.Fill(x - 2, Height - 3, 3, 3);
                else frame.Fill(x, Height - 2, 1, 2);
            }
        }

        // The current page of the title is a 7x3 bar, the others 3x3 squares, 3 apart, centred.
        static void DrawPageMarks(Frame frame, int count, int current)
        {
            int x = (Width - (7 + (count - 1) * 6)) / 2;
            for (int i = 0; i < count; i++)
            {
                int w = i == current ? 7 : 3;
                frame.Fill(x, MarksY, w, 3);
                x += w + 3;
            }
        }
    }
}
