using System;
using System.IO;
using System.Text;

namespace PubgOptimizer
{
    public sealed class AppLogger
    {
        private readonly object sync = new object();
        public event Action<string> MessageWritten;

        public AppLogger()
        {
            AppPaths.EnsureCreated();
            RotateIfNeeded();
        }

        public void Write(string message)
        {
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}", DateTime.Now, message);
            lock (sync)
            {
                try { File.AppendAllText(AppPaths.LogFile, line + Environment.NewLine, Encoding.UTF8); }
                catch { }
            }
            Action<string> handler = MessageWritten;
            if (handler != null) handler(line);
        }

        private static void RotateIfNeeded()
        {
            try
            {
                if (File.Exists(AppPaths.LogFile) && new FileInfo(AppPaths.LogFile).Length >= 2L * 1024L * 1024L)
                {
                    if (File.Exists(AppPaths.PreviousLogFile)) File.Delete(AppPaths.PreviousLogFile);
                    File.Move(AppPaths.LogFile, AppPaths.PreviousLogFile);
                }
            }
            catch { }
        }
    }
}
