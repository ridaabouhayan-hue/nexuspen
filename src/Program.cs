using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle(NexusPen.App.Name)]
[assembly: System.Reflection.AssemblyProduct(NexusPen.App.Name)]
[assembly: System.Reflection.AssemblyCompany("Nexus of Language")]
[assembly: System.Reflection.AssemblyVersion("1.2.6.0")]

namespace NexusPen
{
    // ------------------------------------------------------------------ Start
    static class Program
    {
        static long uiPing;
        public static void Ping() { Interlocked.Exchange(ref uiPing, DateTime.UtcNow.Ticks); }
        // Bezig met iets wat even mag duren (afbeelding laden, schermafbeelding, scherm wisselen): de waakhond geeft zoveel seconden extra
        static long busyUntil;
        public static void Busy(int seconds) { Interlocked.Exchange(ref busyUntil, DateTime.UtcNow.AddSeconds(seconds).Ticks); }
        static bool IsBusy { get { return DateTime.UtcNow.Ticks < Interlocked.Read(ref busyUntil); } }
        public static volatile bool Quitting;   // je sluit NexusPen zelf af: dan nooit opnieuw starten
        // Reageert NexusPen al even niet? Dan laten de haken je toetsen en muiswiel gewoon door naar je eigen programma.
        public static bool UiStuck { get { long last = Interlocked.Read(ref uiPing); return last != 0 && !IsBusy && (DateTime.UtcNow.Ticks - last) / 1e4 > 1500; } }

        // ---- opnieuw starten na een vastloper of een fatale fout. De tekening komt terug (die wordt steeds bewaard).
        // Hooguit 3 keer in 10 minuten, zodat het nooit blijft herhalen.
        static string RestartLog { get { return Path.Combine(App.Folder, "herstarts.txt"); } }
        static bool restarting;
        public static void RestartSoon(string why)
        {
            if (SelfTest || restarting || Quitting) return;
            restarting = true;
            try
            {
                List<DateTime> recent = new List<DateTime>();
                try { foreach (string l in File.ReadAllLines(RestartLog)) { DateTime t; if (DateTime.TryParse(l, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out t) && (DateTime.Now - t).TotalMinutes < 10) recent.Add(t); } } catch { }
                if (recent.Count >= 3) { Log.Info("Niet opnieuw gestart (" + why + "): al 3 keer in 10 minuten"); return; }
                recent.Add(DateTime.Now);
                List<string> lines = new List<string>(); foreach (DateTime t in recent) lines.Add(t.ToString("o"));
                File.WriteAllLines(RestartLog, lines.ToArray());
                Log.Info("NexusPen start opnieuw na: " + why);
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, "--herstart " + Process.GetCurrentProcess().Id);
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch (Exception ex) { Log.Error("Opnieuw starten", ex); }
        }

        static void SetDpiAwareness()
        {
            // Per scherm de juiste schaal (100%, 125%, 150% door elkaar). Het manifest regelt dit ook al.
            // Lukt de aanroep niet omdat het manifest het al geregeld heeft, dan is dat goed en stoppen we.
            try { W.SetProcessDpiAwarenessContext(new IntPtr(-4)); return; } catch (EntryPointNotFoundException) { }
            try { W.SetProcessDpiAwareness(2); return; } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { }
            try { W.SetProcessDPIAware(); } catch { }
        }

        // Waakhond: als het programma in tekenmodus vastloopt, blokkeert het je hele scherm.
        // Dan stoppen we het programma, zodat je scherm altijd vrij komt. De tekening is al bewaard.
        static void StartWatchdog()
        {
            Thread t = new Thread(delegate()
            {
                long lastLoop = DateTime.UtcNow.Ticks;
                int strikes = 0;
                while (true)
                {
                    Thread.Sleep(1000);
                    long now = DateTime.UtcNow.Ticks;
                    bool resumed = (now - lastLoop) / 1e7 > 3; // pc kwam net uit slaapstand: niet meetellen
                    lastLoop = now;
                    if (resumed) { strikes = 0; Ping(); continue; }
                    long last = Interlocked.Read(ref uiPing);
                    Overlay ov = Overlay.Instance;
                    if (last == 0 || ov == null || !ov.DrawMode || Quitting || IsBusy || ov.ChoosingImage) { strikes = 0; continue; }   // afsluiten, iets wat even duurt, of de verkenner open: niet ingrijpen
                    double sec = (now - last) / 1e7;
                    strikes = sec > 5 ? strikes + 1 : 0;
                    if (strikes >= 2)
                    {
                        // ruim 5 seconden niets: het scherm moet vrij. Eerst een nieuwe NexusPen klaarzetten (die wacht tot deze weg is)
                        Log.Info("Programma reageerde " + sec.ToString("0") + " s niet in tekenmodus: noodstop zodat het scherm vrij komt");
                        RestartSoon("vastgelopen in tekenmodus");
                        try { Process.GetCurrentProcess().Kill(); } catch { }
                    }
                }
            });
            t.IsBackground = true;
            t.Name = "NexusPen waakhond";
            t.Start();
        }

        // .NET onthoudt welke code bij het opstarten nodig is en zet die de volgende keer alvast klaar (sneller starten)
        static void StartProfile()
        {
            try
            {
                string dir = App.Folder;
                Directory.CreateDirectory(dir);
                System.Runtime.ProfileOptimization.SetProfileRoot(dir);
                System.Runtime.ProfileOptimization.StartProfile("opstarten.profiel");
            }
            catch { }
        }

        // De testversie samen met de gewone NexusPen: twee tekenlagen en dezelfde sneltoetsen, dat zit elkaar in de weg.
        const string OwnMutex = "NexusPen_EenKeerStarten", TestMutex = "NexusPenTest_EenKeerStarten";
        static bool OtherClosed()
        {
            while (true)
            {
                try { using (Mutex.OpenExisting(App.Test ? OwnMutex : TestMutex)) { } }
                catch (WaitHandleCannotBeOpenedException) { return true; }
                catch { return true; }
                if (Overlay.StartCollapsed) return false;   // bij het aanmelden bij Windows: stil, een van de twee is genoeg
                try { L.Set(Settings.Load().Language); } catch { }
                if (MessageBox.Show(L.F("{0} staat nog aan. Sluit die eerst af (rechtsklik op het logo) en klik dan op Opnieuw.", App.Test ? "NexusPen" : "NexusPen Test"), App.Name, MessageBoxButtons.RetryCancel, MessageBoxIcon.Information) != DialogResult.Retry) return false;
            }
        }

        public static bool SelfTest;
        public static int SelfTestErrors;

        [STAThread]
        static int Main(string[] args)
        {
            SelfTest = Array.IndexOf(args, "--zelftest") >= 0;
            if (Array.IndexOf(args, "--pakketkind") >= 0) return StorePackage.HasName ? 7 : 8;   // (zie StorePackage.ProveForTest)
            if (Array.IndexOf(args, "--pakkettest") >= 0) return StorePackage.ProveForTest();
            // filmpjes voor de website (alleen op GitHub): werkt als een zelftest, maar maakt korte opnames van elk gereedschap
            int ri = Array.IndexOf(args, "--reclame");
            string reclameDir = ri >= 0 && ri + 1 < args.Length ? args[ri + 1] : null;
            if (reclameDir != null) SelfTest = true;
            // opnieuw gestart door de waakhond: eerst wachten tot de oude NexusPen echt weg is
            int hi = Array.IndexOf(args, "--herstart");
            if (hi >= 0 && hi + 1 < args.Length)
            {
                int oldPid;
                if (int.TryParse(args[hi + 1], out oldPid))
                    try { using (Process old = Process.GetProcessById(oldPid)) old.WaitForExit(15000); } catch { }
            }
            Overlay.StartCollapsed = Array.IndexOf(args, "--opstarten") >= 0;   // bij het opstarten van Windows: ingeklapt beginnen
            if (StorePackage.StartedByWindows()) Overlay.StartCollapsed = true;   // (in het Store-pakket kan Windows geen --opstarten meegeven)
            SetDpiAwareness();
            if (reclameDir != null) Reclame.BiggerScreen();
            // eerst dit, dan pas zelf "ik draai" zeggen: anders wachten de twee op elkaar
            if (!SelfTest && hi < 0 && !OtherClosed()) return 0;
            bool created;
            using (Mutex m = new Mutex(true, SelfTest ? "NexusPen_Zelftest" : App.Test ? TestMutex : OwnMutex, out created))
            {
                if (!created && hi >= 0)
                {
                    // opnieuw gestart: de oude is misschien nog net bezig met stoppen. Even wachten, zonder melding.
                    try { created = m.WaitOne(30000); } catch (AbandonedMutexException) { created = true; }
                    if (!created) return 0;
                }
                if (!created)
                {
                    if (Overlay.StartCollapsed) return 0;   // bij het opstarten van Windows: stil, hij draait al
                    if (ConsentForm.ShowExisting()) return 0;   // het akkoordscherm staat nog open: dat naar voren
                    try { L.Set(Settings.Load().Language); } catch { }   // in jouw taal
                    MessageBox.Show(L.T("NexusPen draait al. Kijk rechtsonder bij de klok."), App.Name);
                    return 0;
                }
                StartProfile();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    SelfTestErrors++;
                    Log.Error("Onverwachte fout", e.Exception);
                    if (SelfTest) { Console.Error.WriteLine(e.Exception); return; }
                    Overlay ov = Overlay.Instance;
                    if (ov != null) { ov.EmergencyMouseMode(); ov.ReportError(); }
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Log.Error("Fatale fout", e.ExceptionObject as Exception);
                    if (e.IsTerminating && !Quitting)
                    {
                        RestartSoon("fatale fout");   // NexusPen stopt: meteen een nieuwe starten
                        try { Process.GetCurrentProcess().Kill(); } catch { }   // niet wachten op het foutrapport van Windows (dat houdt de oude soms lang open)
                    }
                };
                Log.Info("Start " + App.Full + (SelfTest ? " (zelftest)" : "") + " op " + Environment.OSVersion + ", .NET " + Environment.Version + ", " + Screen.AllScreens.Length + " scherm(en)");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                // eerst akkoord met de voorwaarden (een keer, en opnieuw als ze veranderen); anders start NexusPen niet
                if (!SelfTest && !About.AskConsent()) { Log.Info("Niet akkoord met de voorwaarden: afgesloten"); return 0; }
                if (!SelfTest) StartWatchdog();
                Overlay main = new Overlay();
                if (reclameDir != null) main.RunMarketing(reclameDir);
                else if (SelfTest) main.RunSelfTest();
                Application.Run(main);
                return SelfTest ? (SelfTestErrors == 0 ? 0 : 1) : 0;
            }
        }

        public const string Version = "1.22.1";
    }
}
