using System.Collections.Generic;

namespace Mx5500Lcd
{
    public enum DirectorAction { Nothing, Show, Clear }

    public class Decision
    {
        public DirectorAction Action;
        // For Show: the pages of the song's title and which of them to show.
        public List<string> Pages;
        public int Page;
        public static readonly Decision Nothing = new Decision();
        public static readonly Decision Clear = new Decision { Action = DirectorAction.Clear };
        public static Decision Show(List<string> pages, int page) { return new Decision { Action = DirectorAction.Show, Pages = pages, Page = page }; }
    }

    // Decides when a screen goes to the keyboard and which page of the title it shows.
    // It sends when there is something new to see: another song, the next page of a long title,
    // or, for a song with a known length, its progress line every ten seconds.
    // Each send keeps the keyboard's radio busy, so it sends no more often than that.
    public class Director
    {
        const double PageSeconds = 2.5;
        const int Rounds = 2;
        const double RefreshSeconds = 10;

        readonly ITextPainter painter;
        string shown;         // the song on the LCD, null when it shows none of ours
        List<string> pages;   // the pages of its title, split once when the song is first seen
        int page;             // the page of its title on the LCD
        int turnsLeft;        // page turns still to make before resting on the first page
        double lastTurn;      // when the page on the LCD was put there
        double lastSend;      // when a screen last went to the keyboard
        // The keyboard reports its LCD page only when it changes, so until the first report
        // the director assumes the media page is the one showing.
        bool onMediaPage = true;

        // painter measures the title, which decides how many pages it takes.
        public Director(ITextPainter painter) { this.painter = painter; }

        // The keyboard said its LCD turned to another page. Turning a page also removes our screen from the LCD.
        public void LcdPageChanged(int lcdPage)
        {
            onMediaPage = lcdPage == NowPlayingScreen.LcdPage;
            shown = null;
        }

        // now: seconds since the program started. track: null when nothing is playing.
        public Decision Tick(double now, Track track)
        {
            if (!onMediaPage) return Decision.Nothing;
            if (track == null)
            {
                if (shown == null) return Decision.Nothing;
                shown = null;
                return Decision.Clear;
            }
            string song = track.Artist + "\n" + track.Title;
            if (song != shown)
            {
                shown = song; page = 0; lastTurn = now; lastSend = now;
                pages = NowPlayingScreen.Pages(track, painter);
                // every page twice, then one more turn back to the first
                turnsLeft = pages.Count > 1 ? pages.Count * Rounds : 0;
                return Decision.Show(pages, 0);
            }
            if (turnsLeft > 0 && now - lastTurn >= PageSeconds)
            {
                page = (page + 1) % pages.Count; turnsLeft--; lastTurn = now; lastSend = now;
                return Decision.Show(pages, page);
            }
            // the same page again so the progress line moves; a live stream has no length and no line
            if (track.Duration.HasValue && now - lastSend >= RefreshSeconds)
            {
                lastSend = now;
                return Decision.Show(pages, page);
            }
            return Decision.Nothing;
        }
    }
}
