using System;
using System.Threading;
using System.Windows.Forms;

namespace Aside
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool isFirst;
            using (new Mutex(true, "Aside.SingleInstance", out isFirst))
            {
                if (!isFirst) return;

                Application.EnableVisualStyles();
                string path = Settings.DefaultPath;
                using (var app = new TrayApp(Settings.Load(path), path)) Application.Run(app);
            }
        }
    }
}
