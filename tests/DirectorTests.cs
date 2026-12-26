using System;
using System.Collections.Generic;
using Mx5500Lcd;

// The director decides, moment by moment, whether to send a screen to the keyboard and which page.
// Times are seconds since the program started. Titles are measured by the stand-in painter
// (16 for a full-width character, 8 for anything else, 100 to a page), so their page counts are:
// "short" one, "【廢片】炸魚番長" and "【實況】炸魚番長" two, "說好不哭 (with 五月天阿信)" three.
public static partial class DirectorTests
{
    const string TwoPages = "【廢片】炸魚番長", TwoPagesToo = "【實況】炸魚番長", ThreePages = "說好不哭 (with 五月天阿信)";

    static Director NewDirector() { return new Director(new RecordingPainter()); }

    static Track Song(string title, int? duration)
    {
        Track t = new Track(); t.Artist = "artist"; t.Title = title; t.Duration = duration;
        if (duration.HasValue) t.Position = 0;
        return t;
    }

    // Ticks every half second up to and including `until` and lists what was sent, as "time:page".
    static List<string> Sent(Director director, Track track, double from, double until)
    {
        List<string> sent = new List<string>();
        for (double now = from; now <= until + 0.001; now += 0.5)
        {
            Decision d = director.Tick(now, track);
            if (d.Action == DirectorAction.Show) sent.Add(now.ToString("0.0") + ":" + d.Page);
            if (d.Action == DirectorAction.Clear) sent.Add(now.ToString("0.0") + ":clear");
        }
        return sent;
    }

    [Test]
    public static void A_new_song_is_shown_at_once_on_its_first_page()
    {
        Check.Sequence(new[] { "0.0:0" }, Sent(NewDirector(), Song("short", null), 0, 2));
    }

    [Test]
    public static void A_page_to_show_comes_with_the_pages_of_the_title()
    {
        Decision d = NewDirector().Tick(0, Song(ThreePages, null));
        Check.Sequence(new[] { "說好不哭", "(with", "五月天阿信)" }, d.Pages, "pages");
    }
}

public static partial class DirectorTests
{
    [Test]
    public static void A_title_of_several_pages_turns_a_page_every_two_and_a_half_seconds_twice_round_then_rests_on_the_first()
    {
        // three pages: 0 1 2, 0 1 2, back to 0, then quiet (a live stream has no progress to refresh)
        Check.Sequence(new[] { "0.0:0", "2.5:1", "5.0:2", "7.5:0", "10.0:1", "12.5:2", "15.0:0" },
            Sent(NewDirector(), Song(ThreePages, null), 0, 60));
    }
}

public static partial class DirectorTests
{
    [Test]
    public static void A_song_with_a_known_length_is_sent_again_every_ten_seconds_so_the_progress_line_moves()
    {
        // one page: shown once, then only the refreshes
        Check.Sequence(new[] { "0.0:0", "10.0:0", "20.0:0", "30.0:0" },
            Sent(NewDirector(), Song("short", 240), 0, 30));
    }
}

public static partial class DirectorTests
{
    [Test]
    public static void A_song_change_in_the_middle_of_paging_starts_over_with_the_new_song()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song(ThreePages, null), 0, 3);          // 0.0:0 2.5:1
        sent.AddRange(Sent(director, Song(TwoPages, null), 3.5, 9));               // new song at 3.5
        Check.Sequence(new[] { "0.0:0", "2.5:1", "3.5:0", "6.0:1", "8.5:0" }, sent);
    }

    [Test]
    public static void Nothing_is_sent_while_the_LCD_is_on_another_page_and_the_song_returns_when_the_media_page_does()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song(TwoPages, null), 0, 1);            // 0.0:0
        director.LcdPageChanged(3);                                                // the user turns to the temperature page
        sent.AddRange(Sent(director, Song(TwoPagesToo, null), 1.5, 20));           // even a new song is not sent
        director.LcdPageChanged(2);                                                // back on the media page
        sent.AddRange(Sent(director, Song(TwoPagesToo, null), 20.5, 23));
        Check.Sequence(new[] { "0.0:0", "20.5:0", "23.0:1" }, sent);
    }
}

public static partial class DirectorTests
{
    [Test]
    public static void When_playback_stops_the_song_is_cleared_once_and_it_comes_back_when_playback_resumes()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song("short", null), 0, 1);     // 0.0:0
        sent.AddRange(Sent(director, null, 1.5, 5));                       // stopped: cleared once
        sent.AddRange(Sent(director, Song("short", null), 5.5, 7));        // playing again
        Check.Sequence(new[] { "0.0:0", "1.5:clear", "5.5:0" }, sent);
    }
}

public static partial class DirectorTests
{
    [Test]
    public static void A_song_whose_length_the_player_gives_as_nothing_is_not_sent_again()
    {
        // the screen draws no progress line for it, so there is nothing new to see
        Track song = Song("short", -1);
        Check.Sequence(new[] { "0.0:0" }, Sent(NewDirector(), song, 0, 30));
    }

    [Test]
    public static void A_screen_the_keyboard_did_not_confirm_is_sent_again()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song("short", null), 0, 0);     // 0.0:0, and the keyboard does not confirm it
        director.NotConfirmed();
        sent.AddRange(Sent(director, Song("short", null), 0.5, 3));        // sent again, once
        Check.Sequence(new[] { "0.0:0", "0.5:0" }, sent);
    }

    [Test]
    public static void A_clear_the_keyboard_did_not_confirm_is_sent_again()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song("short", null), 0, 0);     // 0.0:0
        sent.AddRange(Sent(director, null, 0.5, 0.5));                     // 0.5:clear, and the keyboard does not confirm it
        director.NotConfirmed();
        sent.AddRange(Sent(director, null, 1, 3));                         // cleared again, once
        Check.Sequence(new[] { "0.0:0", "0.5:clear", "1.0:clear" }, sent);
    }

    [Test]
    public static void A_keyboard_that_reconnects_gets_the_song_again()
    {
        Director director = NewDirector();
        List<string> sent = Sent(director, Song("short", null), 0, 1);     // 0.0:0
        director.Reconnected();
        sent.AddRange(Sent(director, Song("short", null), 1.5, 3));
        Check.Sequence(new[] { "0.0:0", "1.5:0" }, sent);
    }

    [Test]
    public static void A_keyboard_that_reconnects_is_taken_to_be_on_the_LCD_page_it_last_reported()
    {
        Director director = NewDirector();
        director.LcdPageChanged(6);
        director.Reconnected();
        List<string> sent = Sent(director, Song("short", null), 0, 3);     // still on page 6: nothing
        director.LcdPageChanged(2);
        sent.AddRange(Sent(director, Song("short", null), 3.5, 4));
        Check.Sequence(new[] { "3.5:0" }, sent);
    }
}
