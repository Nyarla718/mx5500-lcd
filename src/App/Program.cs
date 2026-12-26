using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Mx5500Lcd.App
{
    public static class Program
    {
        // run           keeps the song that is playing on the keyboard's LCD until Ctrl+C
        // show [page]   puts one page of the song that is playing on the LCD, once
        // clear         takes our screen off the LCD
        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string command = args.Length > 0 ? args[0] : "run";
            if (command == "run") return Run();
            if (command == "show") return Show(args.Length > 1 ? int.Parse(args[1]) : 0);
            if (command == "clear") return Clear();
            Console.WriteLine("usage: Mx5500Lcd [run | show [page] | clear]");
            return 1;
        }

        static string FontFolder()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "fonts");
        }

        static void Log(string text)
        {
            Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + text);
        }

        // SongDisplay does the work; this gives it the real keyboard, player, font and clock.
        static int Run()
        {
            bool first;
            using (Mutex single = new Mutex(true, "Mx5500Lcd.run", out first))
            using (GdiTextPainter painter = new GdiTextPainter(FontFolder()))
            {
                if (!first) { Console.WriteLine("already running"); return 5; }

                bool stop = false;
                Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; stop = true; };

                SongDisplay display = new SongDisplay(delegate { return Mx5500Device.Open(); }, new MediaReader(), painter, Log);
                Stopwatch clock = Stopwatch.StartNew();
                while (!stop)
                {
                    int rest = display.Step(clock.Elapsed.TotalSeconds);
                    if (rest > 0) Thread.Sleep(rest);
                }
                display.Close();
                Log("stopped");
                return 0;
            }
        }

        static int Clear()
        {
            using (Mx5500Device device = Mx5500Device.Open())
            {
                if (device == null) { Console.WriteLine("keyboard not found"); return 3; }
                bool confirmed = new KeyboardLcd(device).Clear();
                Console.WriteLine(confirmed ? "keyboard confirmed the empty screen" : "keyboard did not confirm");
                return confirmed ? 0 : 4;
            }
        }

        static int Show(int page)
        {
            Track track = new MediaReader().Current();
            if (track == null) { Console.WriteLine("nothing is playing"); return 2; }

            using (GdiTextPainter painter = new GdiTextPainter(FontFolder()))
            {
                List<string> pages = NowPlayingScreen.Pages(track, painter);
                Console.WriteLine(track.Artist + " / " + track.Title);
                Console.WriteLine("pages: " + string.Join(" | ", pages));
                Console.WriteLine(track.Timed ? "position " + track.Position + " of " + track.Duration + " s" : "no timeline (live)");
                Frame frame = NowPlayingScreen.Render(track, pages, page, painter);
                for (int y = 0; y < frame.Height; y++)
                {
                    char[] row = new char[frame.Width];
                    for (int x = 0; x < frame.Width; x++) row[x] = frame.Get(x, y) ? '#' : '.';
                    Console.WriteLine(new string(row));
                }
                using (Mx5500Device device = Mx5500Device.Open())
                {
                    if (device == null) { Console.WriteLine("keyboard not found"); return 3; }
                    bool confirmed = new KeyboardLcd(device).Show(frame);
                    Console.WriteLine(confirmed ? "keyboard confirmed the screen" : "keyboard did not confirm the screen");
                    return confirmed ? 0 : 4;
                }
            }
        }
    }
}
