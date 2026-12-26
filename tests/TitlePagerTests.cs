using System;
using System.Collections.Generic;
using Mx5500Lcd;

// The title is too wide for the large font, so it is split into pages shown one after another.
// Widths here are a stand-in for the real font: 16 for a full-width character, 8 for anything else.
public static partial class TitlePagerTests
{
    static int Width(string s)
    {
        int w = 0;
        foreach (char c in s) w += c >= 0x2E80 ? 16 : 8;
        return w;
    }

    static List<string> Split(string title) { return TitlePager.Split(title, Width, 100, 6); }

    [Test]
    public static void A_title_that_fits_stays_on_one_page()
    {
        Check.Sequence(new[] { "後來的我們" }, Split("後來的我們"));
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void A_long_title_breaks_after_a_closing_bracket_and_keeps_the_pages_even()
    {
        Check.Sequence(new[] { "【廢片】", "炸魚番長" }, Split("【廢片】炸魚番長"));
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void Spaces_are_the_preferred_breaks_and_do_not_start_or_end_a_page()
    {
        Check.Sequence(new[] { "說好不哭", "(with", "五月天阿信)" }, Split("說好不哭 (with 五月天阿信)"));
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void A_Latin_word_is_split_only_when_it_is_wider_than_a_page()
    {
        // "I Supercali" would make two even pages, but it cuts a word that a break at the space avoids.
        Check.Sequence(new[] { "I", "Supercalifra", "gilistic" }, Split("I Supercalifragilistic"));
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void A_title_longer_than_the_page_limit_ends_with_an_ellipsis_that_still_fits()
    {
        // 40 full-width characters need 7 pages of 6; the limit is 6 pages.
        List<string> pages = Split(new string('字', 40));
        Check.Equal(6, pages.Count, "page count");
        Check.True(pages[5].EndsWith("\u2026"), "last page ends with an ellipsis: " + pages[5]);
        Check.True(Width(pages[5]) <= 100, "last page fits: " + Width(pages[5]));
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void A_character_made_of_several_code_units_is_never_cut_in_half()
    {
        // 14 emoji, each two UTF-16 units and one full-width cell: three pages, every page whole emoji.
        string emoji = "\uD83D\uDE00";
        string title = string.Concat(System.Linq.Enumerable.Repeat(emoji, 14));
        foreach (string page in TitlePager.Split(title, s => s.Length * 8, 100, 6))
            Check.Equal(0, page.Length % 2, "UTF-16 units on page \"" + page + "\"");
    }
}

public static partial class TitlePagerTests
{
    [Test]
    public static void A_page_never_starts_with_a_closing_mark()
    {
        // Twelve full-width cells make two pages of six, and the even break falls right before the bracket.
        // The break moves one character back, so the bracket stays with the word it closes.
        Check.Sequence(new[] { "今天天氣真", "好】", "出門散步去" }, Split("今天天氣真好】出門散步去"));
    }

    [Test]
    public static void A_title_of_only_spaces_is_one_empty_page()
    {
        // every title has a first page, so the screen always has one to show
        List<string> pages = Split("   ");
        Check.Equal(1, pages.Count, "page count");
        Check.Equal("", pages[0], "the page");
    }
}
