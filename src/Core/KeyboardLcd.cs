using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Mx5500Lcd
{
    // The keyboard as a wire: one HID++ report out, one report in. Both throw when the keyboard is gone.
    public interface IKeyboardLink : IDisposable
    {
        // The first byte is the report id (0x10, 0x11 or 0x12).
        void Write(byte[] report);
        // The next report from the keyboard, or null when none arrives in time.
        byte[] Read(int timeoutMs);
    }

    // The keyboard went to sleep, out of range or was switched off.
    public class KeyboardLostException : Exception
    {
        public KeyboardLostException(string message) : base(message) { }
    }

    // The keyboard's LCD over one connection: show a frame, clear, hear a page turn.
    // It keeps the upload the keyboard last confirmed, so that a changed frame goes as its changed part only,
    // and forgets it whenever what the keyboard holds is no longer known: after an upload that was not confirmed,
    // a clear, or a turned LCD page. It also reads what the keyboard says back (ScreenUpload is what goes out).
    // Make a new one for each connection: a keyboard that reconnects holds nothing of ours.
    public class KeyboardLcd
    {
        const int BeginAnswerMs = 1500, CommitAnswerMs = 3000;

        readonly IKeyboardLink link;
        List<byte[]> held;   // the upload whose data the keyboard holds, null when that is not known
        int? turnedTo;       // the LCD page the keyboard reported and PageTurned has not yet returned
        int turns;           // how many page turns the keyboard has reported
        bool refused;        // the keyboard refused the data of the upload in progress

        public KeyboardLcd(IKeyboardLink link) { this.link = link; }

        // Puts the frame on the LCD. True when the keyboard confirmed it, or already showed it.
        public bool Show(Frame frame)
        {
            List<byte[]> screen = ScreenUpload.Build(frame);
            List<byte[]> reports = ScreenUpload.Changes(held, screen);
            if (reports.Count == 0) return true;
            held = null;
            int turnsBefore = turns;
            bool confirmed = Send(reports);
            // a page turned during the upload leaves what the keyboard holds unknown
            if (confirmed && turns == turnsBefore) held = screen;
            return confirmed;
        }

        // Takes our screen off the LCD. True when the keyboard confirmed it.
        public bool Clear()
        {
            held = null;
            return Send(ScreenUpload.BuildClear());
        }

        // Listens to the keyboard for up to timeoutMs. Returns the LCD page it turned to since the last call,
        // the last one when it turned several, or null when it turned none.
        public int? PageTurned(int timeoutMs)
        {
            if (turnedTo == null)
                for (byte[] report = Read(timeoutMs); report != null; report = Read(0)) Take(report);
            int? page = turnedTo;
            turnedTo = null;
            return page;
        }

        bool Send(List<byte[]> reports)
        {
            Write(reports[0]);
            if (!Answered(0x80, 0xA1, BeginAnswerMs)) return false;
            refused = false;
            for (int i = 1; i < reports.Count; i++) Write(reports[i]);
            // The keyboard answers the commit even when it refused the data, with the LCD left as it was.
            return Answered(0x82, 0xA0, CommitAnswerMs) && !refused;
        }

        // Waits for the keyboard's answer to a register request (10 01 <subId> <register> ...).
        // False on an error answer (10 01 8F <subId> <register> ...) or when no answer arrives in time.
        bool Answered(byte subId, byte register, int timeoutMs)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (true)
            {
                int left = timeoutMs - (int)waited.ElapsedMilliseconds;
                if (left <= 0) return false;
                byte[] report = Read(left);
                if (report == null) return false;
                if (report.Length >= 4 && report[2] == subId && report[3] == register) return true;
                if (report.Length >= 5 && report[2] == 0x8F && report[3] == subId && report[4] == register) return false;
                Take(report);
            }
        }

        // What the keyboard says without being asked.
        void Take(byte[] report)
        {
            if (report.Length < 5) return;
            // 10 00 0B 00 <page>: the LCD turned to another page, which also takes our screen off it
            if (report[2] == 0x0B) { turnedTo = report[4]; turns++; held = null; }
            // 10 00 50 02 ..: it could not place the data of an upload (10 00 50 01 <last block> when it could)
            else if (report[2] == 0x50 && report[3] == 0x02) refused = true;
        }

        void Write(byte[] report)
        {
            try { link.Write(report); }
            catch (Exception e) { throw new KeyboardLostException((e.InnerException ?? e).Message); }
        }

        byte[] Read(int timeoutMs)
        {
            try { return link.Read(timeoutMs); }
            catch (Exception e) { throw new KeyboardLostException((e.InnerException ?? e).Message); }
        }
    }
}
