using System;
using System.Collections.Generic;

namespace Mx5500Lcd
{
    // Builds the HID++ 1.0 reports that replace the LCD's content.
    // The protocol is the MX5000's screen upload (see mx5000tools), which the MX5500 also accepts:
    // a short "begin" report, the screen description in thirteen 46-byte reports, a long "commit" report.
    // The screen description is a fixed prefix, a content section, and records that say how to draw the content.
    public static class ScreenUpload
    {
        const int DataReports = 13, PayloadPerReport = 42;
        static readonly byte[] Prefix = { 0x01, 0x00, 0x00, 0x00, 0x00, 0x02, 0x00, 0x00, 0x00 };

        // One picture filling the screen.
        public static List<byte[]> Build(Frame frame)
        {
            // content: a zero byte, width, height, the packed bitmap; padded to an even length
            // because the commit report gives the content length in two-byte units
            byte[] bitmap = frame.Pack();
            byte[] content = new byte[(3 + bitmap.Length + 1) / 2 * 2];
            content[1] = (byte)frame.Width;
            content[2] = (byte)frame.Height;
            Array.Copy(bitmap, 0, content, 3, bitmap.Length);
            // 50 FF 00 01 = a screen holding a picture; 30 x y 00 00 = draw it at (x, y).
            // x is 1 because a 100-wide picture is centred on the 102-wide panel.
            // y is 2 because the panel has rows below the picture's 40: two down puts the picture's last row
            // where the keyboard's own pages end. Set by eye on the keyboard, 2026-12-26.
            return Reports(content, new byte[] { 0x50, 0xFF, 0x00, 0x01, 0x30, 0x01, 0x02, 0x00, 0x00 });
        }

        // An empty screen: the "reset" of mx5000tools.
        public static List<byte[]> BuildClear()
        {
            return Reports(new byte[2], new byte[] { 0x50, 0x00, 0x00, 0x01 });
        }

        // The reports that turn the screen the keyboard holds into `next`. Both are whole uploads from this class;
        // onKeyboard is null when what the keyboard holds is not known.
        // The keyboard keeps the last screen's data and takes new data only from the first report on with no gap,
        // so a change is sent as the data reports up to the last one that differs, the last of them marked as the last.
        // Empty when nothing differs.
        public static List<byte[]> Changes(List<byte[]> onKeyboard, List<byte[]> next)
        {
            int commit = next.Count - 1;
            if (onKeyboard == null || onKeyboard.Count != next.Count || !Same(onKeyboard[commit], next[commit])) return next;
            int last = 0;
            for (int i = 1; i < commit; i++) if (!Same(onKeyboard[i], next[i])) last = i;
            if (last == 0) return new List<byte[]>();
            // Never one data report alone: only "a first report ... a last report" has been seen to work.
            if (last < 2) last = 2;

            List<byte[]> reports = new List<byte[]>();
            reports.Add(next[0]);
            for (int i = 1; i < last; i++) reports.Add(next[i]);
            byte[] closing = (byte[])next[last].Clone();
            closing[2] = 0x93;
            reports.Add(closing);
            reports.Add(next[commit]);
            return reports;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static List<byte[]> Reports(byte[] content, byte[] records)
        {
            byte[] stream = new byte[DataReports * PayloadPerReport];
            Array.Copy(Prefix, 0, stream, 0, Prefix.Length);
            Array.Copy(content, 0, stream, Prefix.Length, content.Length);
            Array.Copy(records, 0, stream, Prefix.Length + content.Length, records.Length);

            List<byte[]> reports = new List<byte[]>();
            reports.Add(new byte[] { 0x10, 0x01, 0x80, 0xA1, 0x01, 0x00, 0x00 });
            for (int block = 0; block < DataReports; block++)
            {
                byte[] report = new byte[4 + PayloadPerReport];
                report[0] = 0x12;
                report[1] = 0x01;
                report[2] = (byte)(block == 0 ? 0x90 : block == DataReports - 1 ? 0x93 : 0x91);
                report[3] = (byte)block;
                Array.Copy(stream, block * PayloadPerReport, report, 4, PayloadPerReport);
                reports.Add(report);
            }
            byte[] commit = new byte[20];
            commit[0] = 0x11; commit[1] = 0x01; commit[2] = 0x82; commit[3] = 0xA0; commit[4] = 0x01;
            commit[7] = (byte)(content.Length / 2);
            reports.Add(commit);
            return reports;
        }
    }
}
