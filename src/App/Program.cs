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

        // The loop is thin on purpose: Director decides what goes to the keyboard and when.
        static int Run()
        {
            bool first;
            using (Mutex single = new Mutex(true, "Mx5500Lcd.run", out first))
            using (GdiTextPainter painter = new GdiTextPainter(FontFolder()))
            {
                if (!first) { Console.WriteLine("already running"); return 5; }

                bool stop = false;
                Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; stop = true; };

                Stopwatch clock = Stopwatch.StartNew();
                Mx5500Device device = null;
                Director director = null;
                string pagedSong = null;
                int pageCount = 1;
                bool waiting = false;
                // The upload whose data the keyboard holds, so that a change can be sent as its changed part only.
                // Null when that is not known: at the start, after another LCD page, a clear or a failed upload.
                List<byte[]> onKeyboard = null;
                string logged = null;

                while (!stop)
                {
                    if (device == null)
                    {
                        device = Mx5500Device.Open();
                        if (device == null)
                        {
                            if (!waiting) Log("waiting for the keyboard");
                            waiting = true;
                            Thread.Sleep(3000);
                            continue;
                        }
                        waiting = false;
                        director = new Director();   // a keyboard that reconnects shows none of our screens
                        onKeyboard = null;
                        Log("keyboard connected");
                    }

                    try
                    {
                        // Reading is also the pause between ticks.
                        byte[] report = device.Read(500);
                        if (report != null) device.Unhandled.Enqueue(report);
                        while (device.Unhandled.Count > 0)
                        {
                            byte[] r = device.Unhandled.Dequeue();
                            // 10 00 0B 00 <page>: the LCD turned to another page
                            if (r.Length >= 5 && r[2] == 0x0B)
                            {
                                director.LcdPageChanged(r[4]);
                                onKeyboard = null;
                                Log("LCD page " + r[4]);
                            }
                        }

                        Track track = null;
                        try { track = MediaReader.Current(); }
                        catch (Exception e) { Log("media session: " + e.Message); }

                        if (track != null)
                        {
                            string song = track.Artist + "\n" + track.Title;
                            if (song != pagedSong)
                            {
                                pagedSong = song;
                                pageCount = NowPlayingScreen.Pages(track, painter).Count;
                            }
                        }

                        Decision decision = director.Tick(clock.Elapsed.TotalSeconds, track, pageCount);
                        if (decision.Action == DirectorAction.Show)
                        {
                            List<byte[]> screen = ScreenUpload.Build(NowPlayingScreen.Render(track, decision.Page, painter));
                            List<byte[]> reports = ScreenUpload.Changes(onKeyboard, screen);
                            bool ok = reports.Count == 0 || device.Upload(reports);
                            onKeyboard = ok ? screen : null;
                            // one line for each page of each song, not one for every refresh of its progress line
                            string line = (decision.Page + 1) + "/" + pageCount + "  " + track.Artist + " / " + track.Title;
                            if (!ok) Log("NOT CONFIRMED " + line);
                            else if (line != logged) Log("shown " + line);
                            logged = line;
                        }
                        else if (decision.Action == DirectorAction.Clear)
                        {
                            bool ok = device.Upload(ScreenUpload.BuildClear());
                            onKeyboard = null;
                            logged = null;
                            Log(ok ? "cleared" : "clear NOT CONFIRMED");
                        }
                    }
                    catch (Exception e)
                    {
                        // The keyboard went to sleep, out of range or was switched off.
                        Exception inner = e.InnerException ?? e;
                        Log("keyboard lost: " + inner.Message);
                        device.Dispose();
                        device = null;
                        Thread.Sleep(2000);
                    }
                }

                if (device != null)
                {
                    try { device.Upload(ScreenUpload.BuildClear()); } catch (Exception) { }
                    device.Dispose();
                }
                Log("stopped");
                return 0;
            }
        }

        static int Clear()
        {
            using (Mx5500Device device = Mx5500Device.Open())
            {
                if (device == null) { Console.WriteLine("keyboard not found"); return 3; }
                bool confirmed = device.Upload(ScreenUpload.BuildClear());
                Console.WriteLine(confirmed ? "keyboard confirmed the empty screen" : "keyboard did not confirm");
                return confirmed ? 0 : 4;
            }
        }

        static int Show(int page)
        {
            Track track = MediaReader.Current();
            if (track == null) { Console.WriteLine("nothing is playing"); return 2; }

            using (GdiTextPainter painter = new GdiTextPainter(FontFolder()))
            {
                List<string> pages = NowPlayingScreen.Pages(track, painter);
                Console.WriteLine(track.Artist + " / " + track.Title);
                Console.WriteLine("pages: " + string.Join(" | ", pages));
                Console.WriteLine(track.Duration.HasValue ? "position " + track.Position + " of " + track.Duration + " s" : "no timeline (live)");
                Frame frame = NowPlayingScreen.Render(track, page, painter);
                for (int y = 0; y < frame.Height; y++)
                {
                    char[] row = new char[frame.Width];
                    for (int x = 0; x < frame.Width; x++) row[x] = frame.Get(x, y) ? '#' : '.';
                    Console.WriteLine(new string(row));
                }
                using (Mx5500Device device = Mx5500Device.Open())
                {
                    if (device == null) { Console.WriteLine("keyboard not found"); return 3; }
                    bool confirmed = device.Upload(ScreenUpload.Build(frame));
                    Console.WriteLine(confirmed ? "keyboard confirmed the screen" : "keyboard did not confirm the screen");
                    return confirmed ? 0 : 4;
                }
            }
        }
    }
}
