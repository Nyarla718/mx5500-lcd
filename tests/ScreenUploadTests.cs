using System;
using System.Collections.Generic;
using Mx5500Lcd;

// The reports that put a 100x40 picture on the keyboard's LCD.
// The expected bytes are the ones the keyboard accepted and displayed during the protocol experiments.
public static partial class ScreenUploadTests
{
    static string Hex(byte[] bytes, int from, int count) { return BitConverter.ToString(bytes, from, count); }

    [Test]
    public static void A_pixel_is_one_bit_in_eight_row_bands_with_the_top_row_as_the_high_bit()
    {
        Frame frame = new Frame(100, 40);
        frame.Set(0, 0, true);    // band 0, column 0, top row
        frame.Set(0, 7, true);    // band 0, column 0, bottom row
        frame.Set(1, 8, true);    // band 1, column 1, top row
        byte[] packed = frame.Pack();
        Check.Equal(500, packed.Length, "packed length");
        Check.Equal((byte)0x81, packed[0], "column 0 of band 0");
        Check.Equal((byte)0x80, packed[101], "column 1 of band 1");
    }
}

public static partial class ScreenUploadTests
{
    [Test]
    public static void An_upload_is_a_begin_report_thirteen_data_reports_and_a_commit_report()
    {
        Frame frame = new Frame(100, 40);
        frame.Set(0, 0, true);
        List<byte[]> reports = ScreenUpload.Build(frame);

        Check.Equal(15, reports.Count, "report count");
        Check.Equal("10-01-80-A1-01-00-00", Hex(reports[0], 0, reports[0].Length), "begin report");

        // first data report: block 0, the fixed nine-byte prefix, then the picture header (0, width 100, height 40) and its first column
        Check.Equal(46, reports[1].Length, "data report length");
        Check.Equal("12-01-90-00-01-00-00-00-00-02-00-00-00-00-64-28-80", Hex(reports[1], 0, 17), "first data report");
        Check.Equal("12-01-91-01", Hex(reports[2], 0, 4), "second data report");
        Check.Equal("12-01-91-0B", Hex(reports[12], 0, 4), "twelfth data report");

        // last data report: block 12. The picture ends at offset 513 of the stream (9 + 3 + 500 + 1 pad),
        // which is byte 9 of block 12; the placement record follows: a picture at x=1, y=2.
        // The panel has rows below the picture's 40: two down puts its last row where the keyboard's own pages end.
        Check.Equal("12-01-93-0C", Hex(reports[13], 0, 4), "last data report");
        Check.Equal("50-FF-00-01-30-01-02-00-00", Hex(reports[13], 4 + 9, 9), "placement record");

        // commit: 0xFC is half the picture section's length (504 bytes)
        Check.Equal("11-01-82-A0-01-00-00-FC-00-00-00-00-00-00-00-00-00-00-00-00", Hex(reports[14], 0, reports[14].Length), "commit report");
    }
}

public static partial class ScreenUploadTests
{
    [Test]
    public static void Clearing_uploads_an_empty_screen()
    {
        // the "reset" sequence of mx5000tools: two zero bytes of content, the record 50 00 00 01, a commit for one unit
        List<byte[]> reports = ScreenUpload.BuildClear();
        Check.Equal(15, reports.Count, "report count");
        Check.Equal("10-01-80-A1-01-00-00", Hex(reports[0], 0, 7), "begin report");
        Check.Equal("12-01-90-00-01-00-00-00-00-02-00-00-00-00-00-50-00-00-01-00", Hex(reports[1], 0, 20), "first data report");
        Check.Equal("11-01-82-A0-01-00-00-01-00", Hex(reports[14], 0, 9), "commit report");
    }
}

public static partial class ScreenUploadTests
{
    [Test]
    public static void A_change_is_sent_as_the_reports_from_the_first_up_to_the_last_one_that_differs()
    {
        // The keyboard keeps the data of the screen it shows, but takes new data only from the first report on, with no gap.
        // Seen on the keyboard, 2026-12-26: begin, reports 0 to 2, commit repainted the screen with the new time;
        // report 2 alone, or reports 0 and 2, got the answer 10 00 50 02 and changed nothing.
        Frame before = new Frame(100, 40);
        Frame after = new Frame(100, 40);
        after.Set(90, 0, true);   // band 0, column 90: byte 9 + 3 + 90 = 102 of the stream, which is byte 18 of block 2

        List<byte[]> reports = ScreenUpload.Changes(ScreenUpload.Build(before), ScreenUpload.Build(after));

        Check.Equal(5, reports.Count, "begin, three data reports, commit");
        Check.Equal("10-01-80-A1-01-00-00", Hex(reports[0], 0, 7), "begin report");
        Check.Equal("12-01-90-00", Hex(reports[1], 0, 4), "block 0");
        Check.Equal("12-01-91-01", Hex(reports[2], 0, 4), "block 1");
        Check.Equal("12-01-93-02", Hex(reports[3], 0, 4), "block 2, marked as the last");
        Check.Equal((byte)0x80, reports[3][4 + 18], "the new dot");
        Check.Equal("11-01-82-A0-01-00-00-FC", Hex(reports[4], 0, 8), "commit report");
    }
}

public static partial class ScreenUploadTests
{
    [Test]
    public static void Nothing_is_sent_when_the_keyboard_already_holds_the_screen()
    {
        Frame frame = new Frame(100, 40);
        frame.Set(5, 5, true);
        Check.Equal(0, ScreenUpload.Changes(ScreenUpload.Build(frame), ScreenUpload.Build(frame)).Count, "reports");
    }

    [Test]
    public static void The_whole_screen_is_sent_when_what_the_keyboard_holds_is_unknown_or_of_another_kind()
    {
        List<byte[]> picture = ScreenUpload.Build(new Frame(100, 40));
        Check.Equal(15, ScreenUpload.Changes(null, picture).Count, "nothing known");
        // after the empty screen, whose content has another length
        Check.Equal(15, ScreenUpload.Changes(ScreenUpload.BuildClear(), picture).Count, "after a clear");
    }
}
