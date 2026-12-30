// Starts the EpinelPS server, waits until it answers, then opens EpinelPSLauncher.
// Lives in the folder that holds the EpinelPS and EpinelPSLauncher folders. Changes nothing in either.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Start NIKKE")]
[assembly: AssemblyDescription("Starts the EpinelPS server and launcher together")]
[assembly: AssemblyVersion("1.0.1.0")]

static class StartNikke
{
    const int WaitSeconds = 120;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

    static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Server = Path.Combine(Base, "EpinelPS", "EpinelPS.exe");
    static readonly string Launcher = Path.Combine(Base, "EpinelPSLauncher", "EpinelPSLauncher.exe");

    [STAThread]
    static int Main()
    {
        Application.EnableVisualStyles();
        bool first;
        using (var once = new Mutex(true, "StartNikke.EpinelPS", out first))
        {
            if (!first) return 0; // double-clicked twice
            var form = new Form { Text = "NIKKE", ClientSize = new Size(340, 84), FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen };
            try { form.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            var label = new Label { Text = "Checking...", AutoSize = false, Bounds = new Rectangle(16, 14, 308, 22), Font = new Font("Segoe UI", 10) };
            form.Controls.Add(label);
            form.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Bounds = new Rectangle(16, 46, 308, 18) });

            string error = null;
            bool closed = false;
            form.FormClosed += delegate { closed = true; };
            form.Shown += delegate
            {
                var t = new Thread(delegate()
                {
                    string e;
                    try { e = Run(delegate(string s) { if (!closed) form.BeginInvoke((Action)delegate { label.Text = s; }); }, delegate { return closed; }); }
                    catch (Exception ex) { e = ex.Message; }
                    error = e;
                    if (!closed) form.BeginInvoke((Action)form.Close);
                });
                t.IsBackground = true;
                t.Start();
            };
            Application.Run(form);
            if (error == null) return 0;
            MessageBox.Show(error, "NIKKE could not start", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }

    static string Run(Action<string> say, Func<bool> cancelled)
    {
        if (!File.Exists(Server)) return "I can't find the server here:\n" + Server;
        if (!File.Exists(Launcher)) return "I can't find the launcher here:\n" + Launcher;

        if (!Answers())
        {
            Process server = Find("EpinelPS", Server);
            if (server == null)
            {
                foreach (int port in new[] { 443, 80 })
                {
                    string owner = PortOwner(port);
                    if (owner != null)
                        return "Another program is using port " + port + ", which the NIKKE server needs:\n\n" + owner +
                               "\n\nIf the BD2 server is open, close it first. BD2 and NIKKE can't run at the same time.\nThen start this again.";
                }
                // --headless skips the server's own update question. Saying yes to it would replace this server.
                server = Process.Start(new ProcessStartInfo(Server, "--headless")
                    { WorkingDirectory = Path.GetDirectoryName(Server), UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized });
            }
            var clock = Stopwatch.StartNew();
            while (!Answers())
            {
                if (cancelled()) return null;
                if (server != null && server.HasExited)
                    return "The NIKKE server closed while starting.\n\nOpen EpinelPS.exe yourself to see its message.";
                if (clock.Elapsed.TotalSeconds > WaitSeconds)
                    return "The NIKKE server didn't answer after " + WaitSeconds + " seconds.\n\nLook at the EpinelPS window in the taskbar. It may show an error.";
                say("Starting the server... " + (int)clock.Elapsed.TotalSeconds + " s");
                Thread.Sleep(500);
            }
        }
        if (cancelled()) return null;

        Process open = Find("EpinelPSLauncher", Launcher);
        if (open != null)
        {
            if (open.MainWindowHandle != IntPtr.Zero) { ShowWindow(open.MainWindowHandle, 9); SetForegroundWindow(open.MainWindowHandle); }
            return null;
        }
        say("Opening the launcher...");
        Process.Start(new ProcessStartInfo(Launcher) { WorkingDirectory = Path.GetDirectoryName(Launcher), UseShellExecute = true });
        return null;
    }

    // The server's front page starts with its own name, so another web server is not mistaken for it.
    // It serves http and https from one process, and both are open before it answers.
    static bool Answers()
    {
        try
        {
            var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1/");
            r.Proxy = null; r.Timeout = 2000; r.AllowAutoRedirect = false;
            using (var a = r.GetResponse())
            using (var s = new StreamReader(a.GetResponseStream()))
                return s.ReadToEnd().StartsWith("EpinelPS") && Listening(443);
        }
        catch (WebException) { return false; }
        catch (IOException) { return false; }
    }

    static bool Listening(int port)
    {
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == port);
    }

    static Process Find(string name, string path)
    {
        return Process.GetProcessesByName(name).FirstOrDefault(p =>
        {
            try { return string.Equals(p.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase); }
            catch { return true; } // running, but not readable from here
        });
    }

    static string PortOwner(int port)
    {
        if (!Listening(port)) return null;
        try
        {
            var p = Process.Start(new ProcessStartInfo("netstat.exe", "-ano -p TCP") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
            string text = p.StandardOutput.ReadToEnd();
            foreach (string line in text.Split('\n'))
            {
                string[] c = line.Split(new[] { ' ', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                int pid;
                if (c.Length < 5 || !c[1].EndsWith(":" + port) || !c[2].EndsWith(":0") || !int.TryParse(c[4], out pid)) continue;
                if (pid == 4) return "Windows (System)";
                Process q = Process.GetProcessById(pid);
                try { return q.ProcessName + "  (" + q.MainModule.FileName + ")"; } catch { return q.ProcessName; }
            }
        }
        catch { }
        return "unknown program";
    }
}
