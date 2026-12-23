using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexusPen
{
    // ------------------------------------------------------------------ Probleem melden
    // Je ziet eerst precies wat er in de mail komt. NexusPen verstuurt zelf niets: je mailprogramma doet dat, als jij op Verzenden drukt.
    static class Report
    {
        const int MaxUrl = 1900;   // Windows geeft hooguit zo'n 2000 tekens door aan het mailprogramma

        // De mail: ruimte om te vertellen wat er misging, dan de versies, dan de laatste fouten (de nieuwste eerst).
        // Dit is precies wat je in het venster ziet en wat in de mail komt: niet meer dan er past.
        public static string Text() { return Text(ReadLog()); }

        public static string Text(string[] log)
        {
            string head = L.T("Wat ging er mis?") + "\r\n\r\n\r\n\r\n" + App.Full + (StorePackage.Managed ? " (Store)" : "") + "\r\n" + Windows() + "\r\n";
            List<string> parts = Entries(log);
            string body = head;
            foreach (string p in parts)
            {
                string next = body + "\r\n" + p;
                if (Url(next).Length > MaxUrl) break;
                body = next;
            }
            return body;
        }

        // De foutlog in stukken: eerst de laatste fouten (elk de melding en het begin van waar het misging), dan de laatste gewone regels
        static List<string> Entries(string[] log)
        {
            List<string> errors = new List<string>(), rest = new List<string>();
            for (int i = 0; i < log.Length; i++)
            {
                if (!Start.IsMatch(log[i])) continue;
                bool bad = log[i].Length > 20 && log[i].Substring(20).StartsWith("FOUT", StringComparison.Ordinal);
                StringBuilder sb = new StringBuilder(Short(log[i]));
                for (int k = i + 1; bad && k < log.Length && k <= i + 5 && !Start.IsMatch(log[k]); k++) sb.Append("\r\n").Append(Short(log[k]));
                (bad ? errors : rest).Insert(0, Private(sb.ToString()));
            }
            List<string> l = errors.GetRange(0, Math.Min(3, errors.Count));
            l.AddRange(rest.GetRange(0, Math.Min(6, rest.Count)));
            return l;
        }
        static readonly Regex Start = new Regex(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d ");
        static string Short(string s) { return s.Length > 160 ? s.Substring(0, 160) : s; }

        // Namen van mappen en bestanden (en je Windows-naam) horen niet in een mail: daar kan de naam van een cursist in staan
        public static string Private(string s)
        {
            s = Regex.Replace(s, @"(?:[A-Za-z]:\\|\\\\|~\\)[^\r\n""<>|*?']*", "<...>");
            try { string me = Environment.UserName; if (me != null && me.Length > 2) s = Regex.Replace(s, @"\b" + Regex.Escape(me) + @"\b", "<...>", RegexOptions.IgnoreCase); } catch { }
            return s;
        }

        static string[] ReadLog()
        {
            try { return File.Exists(Log.FilePath) ? File.ReadAllLines(Log.FilePath, Encoding.UTF8) : new string[0]; } catch { return new string[0]; }
        }

        static string Windows()
        {
            string more = "";
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) more = " " + k.GetValue("DisplayVersion") + " (" + k.GetValue("CurrentBuild") + "." + k.GetValue("UBR") + ")"; } catch { }
            Version v = Environment.OSVersion.Version;
            return "Windows " + (v.Major == 10 ? (v.Build >= 22000 ? "11" : "10") : v.ToString()) + more;
        }

        static string Url(string text) { return "mailto:" + About.Mail + "?subject=" + Uri.EscapeDataString(App.Full) + "&body=" + Uri.EscapeDataString(text); }
        // Een idee: alleen de vraag en de versie, geen foutlog
        public static string IdeaTo() { return Url(L.T("Wat zou NexusPen beter maken?") + "\r\n\r\n\r\n\r\n" + App.Full); }
        public static string MailTo() { return Url(Text()); }

        // Is er een programma dat mail kan openen?
        public static bool HasMail()
        {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\mailto\UserChoice")) if (k != null && k.GetValue("ProgId") != null) return true; } catch { }
            try { using (RegistryKey k = Registry.ClassesRoot.OpenSubKey(@"mailto\shell\open\command")) return k != null && !string.IsNullOrEmpty(k.GetValue("") as string); } catch { return false; }
        }
    }

    class ReportForm : CardForm
    {
        readonly TextBox box;
        string note; bool good;

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);

        public ReportForm(Settings s) : base(s, L.T("Probleem melden"))
        {
            box = new TextBox();
            box.Multiline = true; box.ReadOnly = true; box.ScrollBars = ScrollBars.Vertical; box.BorderStyle = BorderStyle.None;
            box.TabStop = false;
            box.BackColor = t.Chip; box.ForeColor = t.Text;
            box.Text = Report.Text();
            // bij een donker thema ook een donkere schuifbalk
            if (!t.IsLight) box.HandleCreated += delegate { try { SetWindowTheme(box.Handle, "DarkMode_Explorer", null); } catch { } };
            Controls.Add(box);
            Arrange();
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); box.Select(0, 0); ActiveControl = null; }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0(L.T("Probleem melden"));
            string line = L.T("Dit komt in je mail.");
            float lh = High(line, 13, false, w);
            Words(line, x, y - 6 * S, w, lh + 2 * S, 13, false, t.Muted, true);
            y += lh + 6 * S;
            RectangleF r = new RectangleF(x, y, w, 190 * S);
            texts.Add(delegate(Graphics g) { Fill(g, r, t.Chip, 9); });
            Font old = box.Font;
            box.Font = UiFont.Make(12 * S, false);
            if (old != null && !ReferenceEquals(old, Control.DefaultFont)) old.Dispose();
            box.SetBounds((int)(r.X + 12 * S), (int)(r.Y + 10 * S), (int)(r.Width - 16 * S), (int)(r.Height - 20 * S));
            y += r.Height + 12 * S;
            string to = note ?? About.Mail;
            float nh = High(to, 13, true, w);
            Words(to, x, y, w, nh + 2 * S, 13, true, note == null ? t.Text : good ? ColorTranslator.FromHtml(t.IsLight ? "#15803D" : "#4ADE80") : ColorTranslator.FromHtml(t.IsLight ? "#B91C1C" : "#F87171"), true);
            y += nh + 18 * S;
            string copy = L.T("Kopiëren");
            Button(new RectangleF(x, y, Wide(copy, 13, true) + 32 * S, 38 * S), copy, false, Copy);
            return Buttons(y, L.T("Sluiten"), delegate { DialogResult = DialogResult.Cancel; }, L.T("Mail openen"), Mail);
        }

        // Na het openen van de mail: Instellingen gaat dicht (dan staat je mail niet erachter), en de tekst is nog te kopiëren
        public static void Show(Overlay ov, Form settings)
        {
            string text;
            using (ReportForm f = new ReportForm(ov.Cfg))
            {
                if (f.ShowDialog(settings) != DialogResult.OK) return;
                text = f.box.Text;
            }
            settings.Close();
            ov.StepAside();
            if (ov.Bar != null) ov.Bar.ShowToastAction(L.F("Gaat er geen mail open? Mail naar {0}", About.Mail), L.T("Kopiëren"), "dupliceer", delegate { try { Clipboard.SetText(text); } catch { } });
        }

        void Copy()
        {
            try { Clipboard.SetText(box.Text); good = true; note = L.F("Gekopieerd. Plak het in een mail aan {0}", About.Mail); }
            catch (Exception ex) { Log.Error("Melding kopiëren", ex); good = false; note = L.F("Mail naar {0}", About.Mail); }
            Again();
        }

        void Mail()
        {
            if (Report.HasMail() && About.Open(Report.MailTo())) { DialogResult = DialogResult.OK; return; }
            good = false; note = L.F("Geen mailprogramma gevonden. Kopieer de tekst en mail naar {0}", About.Mail);
            Again();
        }

        public void NoteForTest() { good = false; note = L.F("Geen mailprogramma gevonden. Kopieer de tekst en mail naar {0}", About.Mail); Again(); }
    }
}
