using System;

namespace Mx5500Lcd
{
    // What is playing, as the program sees the player.
    public interface IMediaSource
    {
        // Null when nothing is playing. Throws when the player cannot be read.
        Track Current();
    }

    // The resident program, one step at a time: it keeps the song that is playing on the keyboard's LCD.
    // A step finds the keyboard when there is none, hears whether the LCD page turned, asks the player what
    // is playing, lets the Director decide, and puts the screen on the LCD or takes it off.
    // The caller owns only the clock and the resting: call Step in a loop, rest for as long as it says.
    public class SongDisplay
    {
        // How long a step listens to the keyboard, which is also the pause between two steps.
        const int ListenMs = 500;
        // How long to rest when no keyboard was found, and after one was lost.
        public const int WaitMs = 3000, LostMs = 2000;

        readonly Func<IKeyboardLink> connect;
        readonly IMediaSource media;
        readonly ITextPainter painter;
        readonly Action<string> log;
        readonly Director director;
        IKeyboardLink link;     // null while there is no keyboard
        KeyboardLcd lcd;
        bool waiting;           // the log already says there is no keyboard
        bool playerDown;        // the log already says the player cannot be read
        string logged;          // the last line about a screen, so that a refresh of the same page is one line

        // connect: opens the keyboard, null when it is not there.
        // log: takes one line for each thing worth telling the user.
        public SongDisplay(Func<IKeyboardLink> connect, IMediaSource media, ITextPainter painter, Action<string> log)
        {
            this.connect = connect; this.media = media; this.painter = painter; this.log = log;
            director = new Director(painter);
        }

        // now: seconds since the program started.
        // Returns the milliseconds to rest before the next step: 0 while a keyboard is connected,
        // because listening to it is the rest.
        public int Step(double now)
        {
            if (link == null)
            {
                link = connect();
                if (link == null)
                {
                    if (!waiting) log("waiting for the keyboard");
                    waiting = true;
                    return WaitMs;
                }
                waiting = false;
                lcd = new KeyboardLcd(link);
                director.Reconnected();
                logged = null;
                log("keyboard connected");
            }

            try
            {
                int? page = lcd.PageTurned(ListenMs);
                if (page.HasValue)
                {
                    director.LcdPageChanged(page.Value);
                    logged = null;
                    log("LCD page " + page.Value);
                }

                // A player that cannot be read is not a player that stopped: the LCD stays as it is.
                Track track;
                try { track = media.Current(); playerDown = false; }
                catch (Exception e)
                {
                    if (!playerDown) log("media session: " + e.Message);
                    playerDown = true;
                    return 0;
                }

                Decision decision = director.Tick(now, track);
                if (decision.Action == DirectorAction.Show)
                {
                    bool confirmed = lcd.Show(NowPlayingScreen.Render(track, decision.Pages, decision.Page, painter));
                    if (!confirmed) director.NotConfirmed();
                    Say((confirmed ? "shown " : "NOT CONFIRMED ") + (decision.Page + 1) + "/" + decision.Pages.Count + "  " + track.Artist + " / " + track.Title);
                }
                else if (decision.Action == DirectorAction.Clear)
                {
                    bool confirmed = lcd.Clear();
                    if (!confirmed) director.NotConfirmed();
                    Say(confirmed ? "cleared" : "clear NOT CONFIRMED");
                }
                return 0;
            }
            catch (KeyboardLostException e)
            {
                log("keyboard lost: " + e.Message);
                link.Dispose();
                link = null; lcd = null;
                return LostMs;
            }
        }

        // Takes our screen off the LCD and lets the keyboard go.
        public void Close()
        {
            if (link == null) return;
            try { lcd.Clear(); } catch (KeyboardLostException) { }
            link.Dispose();
            link = null; lcd = null;
        }

        // One line for each page of each song, not one for every refresh of its progress line or every retry.
        void Say(string line)
        {
            if (line != logged) log(line);
            logged = line;
        }
    }
}
