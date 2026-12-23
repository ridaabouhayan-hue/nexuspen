using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexusPen
{
    // ------------------------------------------------------------------ Probleem melden
    // Je ziet eerst precies wat er in de mail komt. NexusPen verstuurt zelf niets: je mailprogramma doet dat, als jij op Verzenden drukt.
    static class Report
    {
        // De mail: ruimte om te vertellen wat er misging, dan de versies, dan de laatste regels van de foutlog
        public static string Text(int logLines)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(L.T("Wat ging er mis?")).Append("\r\n\r\n\r\n\r\n");
            sb.Append("NexusPen ").Append(Program.Version).Append(StorePackage.Active ? " (Store)" : "").Append("\r\n");
            sb.Append(Windows()).Append("\r\n");
            string log = LogTail(logLines);
            if (log.Length > 0) sb.Append("\r\n").Append(log);
            return sb.ToString();
        }

        static string Windows()
        {
            string more = "";
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) more = " " + k.GetValue("DisplayVersion") + " (" + k.GetValue("CurrentBuild") + "." + k.GetValue("UBR") + ")"; } catch { }
            Version v = Environment.OSVersion.Version;
            return "Windows " + (v.Major == 10 ? (v.Build >= 22000 ? "11" : "10") : v.ToString()) + more;
        }

        public static string LogTail(int lines)
        {
            try
            {
                if (lines <= 0 || !File.Exists(Log.FilePath)) return "";
                string[] all = File.ReadAllLines(Log.FilePath, Encoding.UTF8);
                int from = Math.Max(0, all.Length - lines);
                return string.Join("\r\n", all, from, all.Length - from);
            }
            catch { return ""; }
        }

        // Het adres voor het mailprogramma. Windows geeft hooguit zo'n 2000 tekens door: dan minder regels foutlog.
        public static string MailTo()
        {
            string head = "mailto:" + About.Mail + "?subject=" + Uri.EscapeDataString("NexusPen " + Program.Version) + "&body=";
            for (int n = 60; ; n = n > 10 ? n - 5 : n - 1)
            {
                string url = head + Uri.EscapeDataString(Text(n));
                if (url.Length <= 1900 || n <= 0) return url;
            }
        }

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

        public ReportForm(Settings s) : base(s, L.T("Probleem melden"))
        {
            box = new TextBox();
            box.Multiline = true; box.ReadOnly = true; box.ScrollBars = ScrollBars.Vertical; box.BorderStyle = BorderStyle.None;
            box.TabStop = false;
            box.BackColor = t.Chip; box.ForeColor = t.Text;
            box.Text = Report.Text(60);
            Controls.Add(box);
            Arrange();
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); box.Select(0, 0); ActiveControl = null; }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0(L.T("Probleem melden"));
            string line = L.T("Dit komt in je mail. Er gaat niets weg tot jij op Verzenden drukt.");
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

        void Copy()
        {
            try { Clipboard.SetText(box.Text); good = true; note = L.F("Gekopieerd. Plak het in een mail aan {0}", About.Mail); }
            catch (Exception ex) { Log.Error("Melding kopiëren", ex); good = false; note = L.F("Mail naar {0}", About.Mail); }
            Again();
        }

        void Mail()
        {
            TopMost = false;   // je mailprogramma mag ervoor komen
            if (Report.HasMail() && About.Open(Report.MailTo())) { DialogResult = DialogResult.OK; return; }
            good = false; note = L.F("Geen mailprogramma gevonden. Kopieer de tekst en mail naar {0}", About.Mail);
            Again();
        }

        public void NoteForTest() { good = false; note = L.F("Geen mailprogramma gevonden. Kopieer de tekst en mail naar {0}", About.Mail); Again(); }
    }
}
