using System;
using System.Collections.Generic;
using Mx5500Lcd;

// The LCD as the rest of the program uses it: show a frame, clear, hear a page turn.
// What goes over the wire is observed on the stand-in keyboard: the picture it shows and the uploads it took.
public static partial class KeyboardLcdTests
{
    static Frame Dots(params int[] columns)
    {
        Frame frame = new Frame(100, 40);
        foreach (int x in columns) frame.Set(x, 0, true);
        return frame;
    }

    [Test]
    public static void A_frame_shown_is_on_the_keyboards_LCD()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        Frame frame = Dots(5);
        Check.True(new KeyboardLcd(keyboard).Show(frame), "confirmed");
        Check.True(keyboard.Shows(frame), "picture");
        Check.Sequence(new[] { 13 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void A_changed_frame_goes_as_its_first_reports_only_and_the_LCD_shows_it()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        lcd.Show(Dots(5));
        Frame changed = Dots(5, 90);   // column 90 of the top band is in the third data report
        Check.True(lcd.Show(changed), "confirmed");
        Check.True(keyboard.Shows(changed), "picture");
        Check.Sequence(new[] { 13, 3 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void The_frame_the_keyboard_already_shows_is_not_sent_again()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        lcd.Show(Dots(5));
        Check.True(lcd.Show(Dots(5)), "confirmed");
        Check.Sequence(new[] { 13 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void Data_the_keyboard_refuses_is_not_a_frame_shown_and_the_whole_frame_goes_the_next_time()
    {
        // The keyboard answers the commit even when it refused the data, and the LCD stays as it was.
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        lcd.Show(Dots(5));
        keyboard.RefuseData = true;
        Check.True(!lcd.Show(Dots(5, 90)), "the refused frame is not confirmed");
        Check.True(keyboard.Shows(Dots(5)), "picture after the refusal");
        keyboard.RefuseData = false;
        Check.True(lcd.Show(Dots(5, 90)), "confirmed");
        Check.Sequence(new[] { 13, 13 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void A_keyboard_that_does_not_answer_has_not_shown_the_frame()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        keyboard.Silent = true;
        Check.True(!lcd.Show(Dots(5)), "not confirmed");
        keyboard.Silent = false;
        Check.True(lcd.Show(Dots(5)), "confirmed");
        Check.True(keyboard.Shows(Dots(5)), "picture");
    }
}

public static partial class KeyboardLcdTests
{
    [Test]
    public static void A_turned_LCD_page_is_reported_once_and_the_whole_frame_goes_after_it()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        lcd.Show(Dots(5));
        Check.Equal<int?>(null, lcd.PageTurned(0), "no page turned yet");
        keyboard.TurnTo(3);
        Check.Equal<int?>(3, lcd.PageTurned(0), "page turned");
        Check.Equal<int?>(null, lcd.PageTurned(0), "reported once");
        Check.True(lcd.Show(Dots(5, 90)), "confirmed");
        Check.Sequence(new[] { 13, 13 }, keyboard.Uploads, "data reports in each upload");
        Check.Equal(0, keyboard.Refused, "uploads refused");
    }

    [Test]
    public static void Of_several_pages_turned_the_last_is_reported()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        keyboard.TurnTo(3); keyboard.TurnTo(4); keyboard.TurnTo(5);
        Check.Equal<int?>(5, lcd.PageTurned(0), "page turned");
    }

    [Test]
    public static void A_page_turned_while_a_frame_went_up_is_still_reported_and_the_whole_frame_goes_after_it()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        keyboard.TurnTo(3);            // its report is waiting when the upload starts
        lcd.Show(Dots(5));
        Check.Equal<int?>(3, lcd.PageTurned(0), "page turned");
        lcd.Show(Dots(5, 90));
        Check.Sequence(new[] { 13, 13 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void Clearing_takes_the_picture_off_and_the_whole_frame_goes_the_next_time()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        lcd.Show(Dots(5));
        Check.True(lcd.Clear(), "clear confirmed");
        Check.Equal<string>(null, keyboard.Picture, "picture after the clear");
        Check.True(lcd.Show(Dots(5)), "confirmed");
        Check.True(keyboard.Shows(Dots(5)), "picture");
        Check.Sequence(new[] { 13, 13, 13 }, keyboard.Uploads, "data reports in each upload");
    }

    [Test]
    public static void A_keyboard_that_is_gone_is_reported_as_lost()
    {
        FakeKeyboard keyboard = new FakeKeyboard();
        KeyboardLcd lcd = new KeyboardLcd(keyboard);
        keyboard.Gone = true;
        bool lostShowing = false, lostListening = false;
        try { lcd.Show(Dots(5)); } catch (KeyboardLostException) { lostShowing = true; }
        try { lcd.PageTurned(0); } catch (KeyboardLostException) { lostListening = true; }
        Check.True(lostShowing, "showing a frame reports the loss");
        Check.True(lostListening, "listening reports the loss");
    }
}
