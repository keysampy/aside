using System;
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
            Check("no Discord means nothing happens", delegate
            {
                var session = new MuteSession(new FakeMic { Missing = true });
                Equal(MuteResult.NotFound, session.KeyDown());
                Equal(MuteResult.LeftAlone, session.KeyUp());
            });
            Check("settings survive a round trip", delegate
            {
                var saved = new Settings { Key = Keys.F9, ButtonName = "Stummschalten" };
                Settings loaded = Settings.Parse(saved.ToString());
                Equal(Keys.F9, loaded.Key);
                Equal("Stummschalten", loaded.ButtonName);
            });
            Check("broken settings fall back to defaults", delegate
            {
                Settings loaded = Settings.Parse("key = NotAKey\nkey = 99999\nbutton =\nnonsense");
                Equal(Settings.DefaultKey, loaded.Key);
                Equal(Settings.DefaultButtonName, loaded.ButtonName);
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

        private sealed class FakeMic : IMicrophone
        {
            public volatile bool Muted;
            public volatile bool Missing;
            public int Toggles;

            public bool? IsMuted
            {
                get { return Missing ? (bool?)null : Muted; }
            }

            public bool Toggle()
            {
                if (Missing) return false;
                Muted = !Muted;
                Toggles++;
                return true;
            }
        }
    }
}
