using System;
using System.Collections.Generic;
using System.IO;
using Mx5500Lcd;

// Stands in for the keyboard. It takes reports the way the real one was seen to on 2026-12-26:
// it answers the begin report; it keeps the data of the screen it holds and takes new data only
// as reports from the first one on with no gap, the last of them marked as the last;
// data it takes is answered 10 00 50 01, data it cannot place 10 00 50 02 with the screen left as it was,
// and the commit is answered 82 A0 either way.
// Turning its LCD page takes our picture off, and here also drops the data it holds:
// what the real one keeps then is not known, so the fake is strict about it.
public class FakeKeyboard : IKeyboardLink
{
    const int DataReports = 13, Payload = 42, Prefix = 9;

    // The picture on the LCD as rows of '#' and '.', joined by line breaks. Null when the LCD shows none of ours.
    public string Picture;
    // The number of data reports in each upload it took.
    public readonly List<int> Uploads = new List<int>();
    // How many uploads it refused.
    public int Refused;
    public bool Silent;       // answers nothing, like a keyboard out of range whose link is still open
    public bool RefuseData;   // answers 50 02 to any data
    public bool Gone;         // reading and writing throw, like a keyboard that went to sleep or was switched off
    public bool Disposed;

    readonly Queue<byte[]> answers = new Queue<byte[]>();
    readonly List<byte[]> incoming = new List<byte[]>();
    byte[] held;   // the screen description it holds, null when none

    // The user presses a page key.
    public void TurnTo(int page)
    {
        Picture = null;
        held = null;
        answers.Enqueue(new byte[] { 0x10, 0x00, 0x0B, 0x00, (byte)page, 0x00, 0x00 });
    }

    // Whether the LCD shows exactly this frame.
    public bool Shows(Frame frame) { return Picture == Rows(frame); }

    static string Rows(Frame frame)
    {
        string[] rows = new string[frame.Height];
        for (int y = 0; y < frame.Height; y++)
        {
            char[] c = new char[frame.Width];
            for (int x = 0; x < frame.Width; x++) c[x] = frame.Get(x, y) ? '#' : '.';
            rows[y] = new string(c);
        }
        return string.Join("\n", rows);
    }

    public void Write(byte[] report)
    {
        if (Gone) throw new IOException("the keyboard is gone");
        if (Silent) return;
        if (report[0] == 0x10 && report[2] == 0x80 && report[3] == 0xA1)
        {
            incoming.Clear();
            answers.Enqueue(new byte[] { 0x10, 0x01, 0x80, 0xA1, 0x00, 0x00, 0x00 });
        }
        else if (report[0] == 0x12) incoming.Add(report);
        else if (report[0] == 0x11 && report[2] == 0x82 && report[3] == 0xA0) Commit(report);
    }

    public byte[] Read(int timeoutMs)
    {
        if (Gone) throw new IOException("the keyboard is gone");
        return answers.Count > 0 ? answers.Dequeue() : null;
    }

    public void Dispose() { Disposed = true; }

    void Commit(byte[] commit)
    {
        if (Placeable())
        {
            if (held == null) held = new byte[DataReports * Payload];
            foreach (byte[] report in incoming) Array.Copy(report, 4, held, report[3] * Payload, Payload);
            Uploads.Add(incoming.Count);
            Repaint(commit[7] * 2);
            answers.Enqueue(new byte[] { 0x10, 0x00, 0x50, 0x01, (byte)(incoming.Count - 1), 0x00, 0x00 });
        }
        else
        {
            Refused++;
            answers.Enqueue(new byte[] { 0x10, 0x00, 0x50, 0x02, 0x01, 0x00, 0x00 });
        }
        incoming.Clear();
        answers.Enqueue(new byte[] { 0x10, 0x01, 0x82, 0xA0, 0x00, 0x00, 0x00 });
    }

    bool Placeable()
    {
        if (RefuseData || incoming.Count < 2) return false;
        if (incoming.Count < DataReports && held == null) return false;   // a part of a screen it does not hold
        for (int i = 0; i < incoming.Count; i++)
        {
            int kind = i == 0 ? 0x90 : i == incoming.Count - 1 ? 0x93 : 0x91;
            if (incoming[i][2] != kind || incoming[i][3] != i) return false;
        }
        return true;
    }

    void Repaint(int contentLength)
    {
        int records = Prefix + contentLength;
        if (held[records] != 0x50 || held[records + 1] != 0xFF) { Picture = null; return; }   // the empty screen
        int width = held[Prefix + 1], height = held[Prefix + 2];
        Frame frame = new Frame(width, height);
        for (int band = 0; band < height / 8; band++)
            for (int x = 0; x < width; x++)
                for (int bit = 0; bit < 8; bit++)
                    if ((held[Prefix + 3 + band * width + x] & (0x80 >> bit)) != 0) frame.Set(x, band * 8 + bit, true);
        Picture = Rows(frame);
    }
}
