using System;
using System.IO;

namespace Aside
{
    /// <summary>A plain text log for finding problems. Off unless the settings file turns it on.</summary>
    public sealed class Log
    {
        private readonly string _path;
        private readonly object _lock = new object(); // the keyboard and the worker write from different threads
        private string _lastStatus;

        public Log(string path)
        {
            _path = path;
        }

        public void Write(string text)
        {
            lock (_lock)
            {
                _lastStatus = null; // the next status belongs to this line, so show it even if it is the same
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + text + Environment.NewLine;
                try { File.AppendAllText(_path, line); }
                catch (IOException) { } // a lost line is better than a stuck microphone
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Skips a status that is the same as the last one.</summary>
        public void WriteStatus(string status)
        {
            lock (_lock)
            {
                if (status == _lastStatus) return;
                Write(status);
                _lastStatus = status;
            }
        }
    }
}
