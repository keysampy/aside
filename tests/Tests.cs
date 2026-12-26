using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Aside.Tests
{
    /// <summary>A plain console test runner, so the project needs nothing but Windows to build and test.</summary>
    internal static class Tests
    {
        private static int _failed;

        private static int Main()
        {
            Check("holding the key mutes, letting go unmutes", delegate
            {
                var mic = new FakeMic { Muted = false };
                var session = new MuteSession(mic);
                Equal(MuteResult.Muted, session.KeyDown());
                Equal(true, mic.Muted);
                Equal(MuteResult.Unmuted, session.KeyUp());
                Equal(false, mic.Muted);
            });
            Check("someone already muted stays muted", delegate
            {
                var mic = new FakeMic { Muted = true };
                var session = new MuteSession(mic);
                Equal(MuteResult.LeftAlone, session.KeyDown());
                Equal(MuteResult.LeftAlone, session.KeyUp());
                Equal(true, mic.Muted);
                Equal(0, mic.Toggles);
            });
            Check("unmuting by hand while holding is respected", delegate
            {
                var mic = new FakeMic { Muted = false };
                var session = new MuteSession(mic);
                session.KeyDown();
                mic.Muted = false;
                Equal(MuteResult.LeftAlone, session.KeyUp());
                Equal(false, mic.Muted);
            });
            Check("Discord vanishing mid-hold still gives the microphone back", delegate
            {
                var mic = new FakeMic { Muted = false };
                var session = new MuteSession(mic);
                session.KeyDown();
                mic.Missing = true;
                Equal(MuteResult.NotFound, session.KeyUp());
                Equal(true, session.OwesUnmute);
                mic.Missing = false;
                Equal(MuteResult.Unmuted, session.KeyUp());
                Equal(false, session.OwesUnmute);
                Equal(false, mic.Muted);
            });
            Check("the worker retries by itself until Discord is back", delegate
            {
                var mic = new FakeMic { Muted = false };
                using (var worker = new MuteWorker(mic))
                {
                    worker.Start();
                    worker.Post(true);
                    WaitUntil(delegate { return mic.Muted; });
                    mic.Missing = true;
                    worker.Post(false);
                    Thread.Sleep(100);
                    mic.Missing = false;
                    WaitUntil(delegate { return !mic.Muted; });
                }
            });
            Check("fast tapping doesn't leave a backlog, and the last tap wins", delegate
            {
                foreach (bool endsHeld in new[] { false, true })
                {
                    var mic = new FakeMic { LagMs = 100 };
                    using (var worker = new MuteWorker(mic))
                    {
                        MuteResult? last = null;
                        worker.Reported += delegate(MuteResult? result, bool found) { last = result; };
                        worker.Start();
                        for (int i = 0; i < 20; i++)
                        {
                            worker.Post(true);
                            Thread.Sleep(5);
                            worker.Post(false);
                            Thread.Sleep(5);
                        }
                        if (endsHeld) worker.Post(true);
                        int before = mic.Toggles;
                        Thread.Sleep(500);
                        Equal(endsHeld, mic.Muted);
                        if (endsHeld) Equal<MuteResult?>(MuteResult.Muted, last);
                        int after = mic.Toggles - before; // one under way and one to catch up, at most
                        if (after > 2) throw new Exception(after + " switches after the last tap");
                    }
                    Equal(false, mic.Muted);
                }
            });
            Check("the worker looks for Discord at the start", delegate
            {
                using (var worker = new MuteWorker(new FakeMic()))
                {
                    bool found = false;
                    worker.Reported += delegate(MuteResult? result, bool inReach) { found = inReach; };
                    worker.Start();
                    WaitUntil(delegate { return found; });
                }
            });
            Check("a long hold still reads as muted", delegate
            {
                using (var worker = new MuteWorker(new FakeMic(), TimeSpan.FromMilliseconds(10)))
                {
                    int reports = 0;
                    MuteResult? last = null;
                    worker.Reported += delegate(MuteResult? result, bool found) { last = result; reports++; };
                    worker.Start();
                    worker.Post(true);
                    WaitUntil(delegate { return reports > 5; });
                    Equal<MuteResult?>(MuteResult.Muted, last);
                }
            });
            Check("a quick tap works while Discord still shows the old state", delegate
            {
                var mic = new FakeMic { LagMs = 80 };
                var session = new MuteSession(mic);
                Equal(MuteResult.Muted, session.KeyDown());
                Equal(MuteResult.Unmuted, session.KeyUp());
                Equal(false, mic.Muted);
            });
            Check("a slow answer isn't mistaken for a missed press", delegate
            {
                var mic = new FakeMic { LagMs = 800 };
                var session = new MuteSession(mic);
                Equal(MuteResult.Muted, session.KeyDown());
                Equal(MuteResult.Unmuted, session.KeyUp());
                Equal(2, mic.Toggles);
                Equal(false, mic.Muted);
            });
            Check("a switch made by something else is noticed, our own isn't", delegate
            {
                var mic = new FakeMic();
                using (var worker = new MuteWorker(mic, TimeSpan.FromMilliseconds(10)))
                {
                    int outside = 0;
                    bool? nowMuted = null;
                    MuteResult? last = null;
                    worker.SwitchedElsewhere += delegate(bool muted) { nowMuted = muted; outside++; };
                    worker.Reported += delegate(MuteResult? result, bool found) { last = result; };
                    worker.Start();
                    worker.Post(true);
                    WaitUntil(delegate { return last == MuteResult.Muted; });
                    worker.Post(false);
                    WaitUntil(delegate { return last == MuteResult.Unmuted; });
                    Thread.Sleep(50);
                    Equal(0, outside);
                    mic.Muted = true;
                    WaitUntil(delegate { return outside == 1; });
                    Equal<bool?>(true, nowMuted);
                }
            });
            Check("a press Discord ignores is tried again, both ways", delegate
            {
                var mic = new FakeMic { Ignores = 1 };
                var session = new MuteSession(mic);
                Equal(MuteResult.Muted, session.KeyDown());
                Equal(true, mic.Muted);
                mic.Ignores = 2;
                Equal(MuteResult.Unmuted, session.KeyUp());
                Equal(false, mic.Muted);
            });
            Check("a slow press that lands after the second one is put right", delegate
            {
                var mic = new FakeMic { FirstPressTakesMs = 1400 };
                var session = new MuteSession(mic);
                Equal(MuteResult.Muted, session.KeyDown());
                Thread.Sleep(1500);
                Equal<bool?>(true, mic.IsMuted);
            });
            Check("a hidden release is noticed when the repeats stop", delegate
            {
                var key = new KeyTracker();
                key.Down(0);
                for (int t = 500; t <= 2000; t += 33) key.Down(t);
                Equal(false, key.MissedRelease(2500));
                Equal(true, key.MissedRelease(3000));
                Equal(true, key.Up());
                Equal(false, key.MissedRelease(9000));
            });
            Check("a hidden release after a quick tap is noticed too", delegate
            {
                var key = new KeyTracker();
                key.Down(0);
                key.Down(500);
                key.Up();
                key.Down(10000);
                Equal(false, key.MissedRelease(11000)); // the first repeat can take a second
                Equal(true, key.MissedRelease(11600));
            });
            Check("a long hold is never cut short", delegate
            {
                var key = new KeyTracker();
                key.Down(0);
                for (int t = 1000; t <= 600000; t += 400) // the slowest Windows allows
                {
                    Equal(false, key.MissedRelease(t - 1));
                    Equal(false, key.Down(t));
                }
            });
            Check("no guessing when the keyboard doesn't repeat", delegate
            {
                var key = new KeyTracker();
                key.Down(0);
                Equal(false, key.MissedRelease(600000));
            });
            Check("no guessing after another key took over the repeating", delegate
            {
                var key = new KeyTracker();
                key.Down(0);
                key.Down(500);
                key.OtherKeyDown();
                Equal(false, key.MissedRelease(600000));
                key.Up();
                key.Down(700000);
                Equal(true, key.MissedRelease(702000));
            });
            Check("no Discord means nothing happens", delegate
            {
                var session = new MuteSession(new FakeMic { Missing = true });
                Equal(MuteResult.NotFound, session.KeyDown());
                Equal(MuteResult.LeftAlone, session.KeyUp());
            });
            Check("only open windows of the asked processes are looked into", delegate
            {
                Equal(0, DiscordMicrophone.OpenWindows(new System.Collections.Generic.HashSet<int>()).Count);
                using (var window = new QuietWindow())
                using (Process me = Process.GetCurrentProcess())
                {
                    var mine = new System.Collections.Generic.HashSet<int> { me.Id };
                    window.Show();
                    Equal(true, DiscordMicrophone.OpenWindows(mine).Contains(window.Handle));
                    window.Hide(); // what closing Discord to the tray does
                    Equal(false, DiscordMicrophone.OpenWindows(mine).Contains(window.Handle));
                }
            });
            Check("looking for a Discord that is not there costs no memory", delegate
            {
                var mic = new DiscordMicrophone("a button no window has");
                for (int i = 0; i < 50; i++) Equal((bool?)null, mic.IsMuted);
                long before;
                using (Process me = Process.GetCurrentProcess()) before = me.PrivateMemorySize64;
                for (int i = 0; i < 400; i++) Equal((bool?)null, mic.IsMuted);
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long grown;
                using (Process me = Process.GetCurrentProcess()) grown = me.PrivateMemorySize64 - before;
                Equal(true, grown < 4 * 1024 * 1024); // the old search grew by about 12 MB here
            });
            Check("settings survive a round trip", delegate
            {
                var saved = new Settings { Key = Keys.F9, ButtonName = "Stummschalten", Log = true };
                Settings loaded = Settings.Parse(saved.ToString());
                Equal(Keys.F9, loaded.Key);
                Equal("Stummschalten", loaded.ButtonName);
                Equal(true, loaded.Log);
            });
            Check("settings save to disk, and a failed save is reported", delegate
            {
                string folder = Path.Combine(Path.GetTempPath(), "aside-test-" + Guid.NewGuid());
                string file = Path.Combine(folder, "settings.ini");
                try
                {
                    Equal(true, new Settings { Key = Keys.F9 }.Save(file));
                    Equal(Keys.F9, Settings.Load(file).Key);
                    Equal(false, new Settings().Save(Path.Combine(file, "settings.ini"))); // a file, not a folder
                }
                finally { Directory.Delete(folder, true); }
            });
            Check("broken settings fall back to defaults", delegate
            {
                Settings loaded = Settings.Parse("key = NotAKey\nkey = 99999\nbutton =\nnonsense");
                Equal(Settings.DefaultKey, loaded.Key);
                Equal(Settings.DefaultButtonName, loaded.ButtonName);
                Equal(false, loaded.Log);
            });

            Console.WriteLine(_failed == 0 ? "All tests passed." : _failed + " failed.");
            return _failed;
        }

        private static void Check(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("ok    " + name);
            }
            catch (Exception e)
            {
                _failed++;
                Console.WriteLine("FAIL  " + name + ": " + e.Message);
            }
        }

        private static void WaitUntil(Func<bool> condition)
        {
            if (!SpinWait.SpinUntil(condition, 3000)) throw new Exception("timed out");
        }

        private static void Equal<T>(T expected, T actual)
        {
            if (!Equals(expected, actual)) throw new Exception("expected " + expected + ", got " + actual);
        }

        /// <summary>Off the screen, and never takes the focus from whoever runs the tests.</summary>
        private sealed class QuietWindow : Form
        {
            public QuietWindow()
            {
                StartPosition = FormStartPosition.Manual;
                Location = new System.Drawing.Point(-3000, -3000);
                ShowInTaskbar = false;
            }

            protected override bool ShowWithoutActivation { get { return true; } }
        }

        private sealed class FakeMic : IMicrophone
        {
            public volatile bool Muted;
            public volatile bool Missing;
            public int Toggles;
            public int Ignores; // presses that do nothing, as when Discord is redrawing
            public int LagMs; // how long IsMuted keeps showing the old state, like Discord does

            public int FirstPressTakesMs; // the first press lands this late, once

            private readonly Stopwatch _sinceFirst = new Stopwatch();
            private readonly Stopwatch _sinceToggle = new Stopwatch();

            public bool? IsMuted
            {
                get
                {
                    if (Missing) return null;
                    if (_sinceFirst.IsRunning && _sinceFirst.ElapsedMilliseconds >= FirstPressTakesMs)
                    {
                        _sinceFirst.Reset();
                        Muted = !Muted;
                        FirstPressTakesMs = 0;
                    }
                    bool stale = _sinceToggle.IsRunning && _sinceToggle.ElapsedMilliseconds < LagMs;
                    return stale ? !Muted : Muted;
                }
            }

            public bool Toggle()
            {
                if (Missing) return false;
                if (Ignores-- > 0) return true;
                if (FirstPressTakesMs > 0 && !_sinceFirst.IsRunning)
                {
                    _sinceFirst.Start();
                    return true;
                }
                Muted = !Muted;
                Toggles++;
                _sinceToggle.Restart();
                return true;
            }
        }
    }
}
