using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Vaste gegevens: adressen, bedrijf en de versie van de voorwaarden
    static class About
    {
        public const string Company = "Nexus of Language", Kvk = "85717304";
        public const string Mail = "nexuspen@nexusoflanguage.com";
        public const string SupportUrl = "https://nexusoflanguage.com/nexuspen";
        public const string TermsUrl = "https://nexusoflanguage.com/nexuspen/terms";
        public const string PrivacyUrl = "https://nexusoflanguage.com/nexuspen/privacy";

        // Zijn de voorwaarden of de privacyverklaring echt veranderd, maak dit dan "2": iedereen ziet het akkoordscherm dan nog een keer.
        public const string TermsVersion = "1";

        // naam, soort, bestand (zit in het programma zelf)
        public static readonly string[][] Licenses = {
            new[] { "Lucide", "ISC", "LICENSE-Lucide.txt" },
            new[] { "Andika", "OFL", "OFL-Andika.txt" },
            new[] { "Atkinson Hyperlegible", "OFL", "OFL-AtkinsonHyperlegible.txt" },
            new[] { "Lexend", "OFL", "OFL-Lexend.txt" },
            new[] { "Nunito", "OFL", "OFL-Nunito.txt" },
            new[] { "Patrick Hand", "OFL", "OFL-PatrickHand.txt" },
            new[] { "ElevenLabs", "", "HERKOMST.txt" },
        };

        public static string LicenseText(string file)
        {
            using (Stream st = typeof(About).Assembly.GetManifestResourceStream(file))
            {
                if (st == null) return null;
                using (StreamReader r = new StreamReader(st, System.Text.Encoding.UTF8)) return r.ReadToEnd().Replace("\r\n", "\n");
            }
        }

        // Een pagina of een mail openen. Lukt dat niet (geen browser of mailprogramma), dan false.
        public static bool Open(string url)
        {
            try { System.Diagnostics.Process.Start(url); return true; }
            catch (Exception ex) { Log.Error("Openen", ex); return false; }
        }
        public static bool WriteMail() { return Open("mailto:" + Mail); }

        // ---- akkoord
        public static bool NeedsConsent(Settings s) { return s.TermsAccepted != TermsVersion; }

        public static void Accept(Settings s, bool stats)
        {
            s.TermsAccepted = TermsVersion;
            s.TermsAcceptedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
            s.Usage = stats;
        }

        // Bij het starten, voor er iets anders gebeurt. false = niet akkoord: NexusPen start dan niet.
        public static Settings Started;   // de instellingen waar je akkoord op gaf: daar gaat NexusPen mee verder

        public static bool AskConsent()
        {
            Settings s = Settings.Load();
            if (s.LoadFailed || !NeedsConsent(s)) return true;   // er zijn instellingen, maar even op slot: niet vragen en niets overschrijven
            // net bijgewerkt: dat briefje is maar een half uur geldig, en dit scherm kan lang open staan
            int updated = Updates.ReadFlag();
            L.Set(s.Language);
            try
            {
                using (ConsentForm f = new ConsentForm(s))
                {
                    if (f.ShowDialog() != DialogResult.OK) return false;
                    Accept(s, f.Stats);
                    s.Save();      // lukt bewaren niet, dan gelden je keuzes nu wel en vraagt NexusPen het de volgende keer weer
                    Started = s;
                }
            }
            finally { if (updated != 0) try { Updates.WriteFlag(updated == 1 ? Program.Version : "0"); } catch { } }
            return true;
        }
    }

    // ------------------------------------------------------------------ Klein venster met een logo, een paar regels en knoppen
    // Zelfde kleuren, knoppen en schakelaar als Instellingen. Werkt ook met het toetsenbord: Tab, spatie of Enter, en Esc.
    abstract class CardForm : Form
    {
        protected class Part { public RectangleF R; public Action Click; public Action<Graphics, Part, bool> Paint; }

        protected readonly Theme t;
        protected readonly List<Part> parts = new List<Part>();
        protected readonly List<Action<Graphics>> texts = new List<Action<Graphics>>();
        protected float S;
        Part hover, focus;
        bool dwmCorners;

        protected const float WidePx = 540, Pad = 32;

        protected CardForm(Settings s, string title)
        {
            t = Theme.Get(s);
            Text = title;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            TopMost = true;
            KeyPreview = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            BackColor = t.Bar;
        }

        // Opbouwen en midden op het scherm van de muis zetten (aan het einde van de constructor van het venster zelf)
        protected void Arrange()
        {
            Rectangle wa = Screen.FromPoint(Control.MousePosition).WorkingArea;
            S = W.UiScaleAt(new Point(wa.X + wa.Width / 2, wa.Y + wa.Height / 2));
            float h = Fresh();
            float fit = Math.Min((wa.Height - 20) / h, (wa.Width - 20) / (WidePx * S));
            if (fit < 1) { S *= fit; h = Fresh(); }   // klein scherm: alles iets kleiner, dan blijven de knoppen in beeld
            ClientSize = new Size((int)Math.Round(WidePx * S), (int)Math.Ceiling(h));
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + Math.Max(0, (wa.Height - Height) / 2));
            using (GraphicsPath gp = Svg.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14 * S)) Region = new Region(gp);
            try { Icon = Logo.MakeIcon(32, t.Accent, Logo.LetterColor(t.Accent, t.OnAccent)); } catch { }
        }

        // Dezelfde plek, andere inhoud
        protected void Again()
        {
            int had = parts.IndexOf(focus);
            ClientSize = new Size(ClientSize.Width, (int)Math.Ceiling(Fresh()));
            if (had >= 0 && had < parts.Count) focus = parts[had];
            if (!dwmCorners) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14 * S)) Region = new Region(gp);
            Invalidate();
        }

        float Fresh() { parts.Clear(); texts.Clear(); hover = null; focus = null; pressed = null; return Build(); }

        protected virtual bool Typing { get { return false; } }
        protected virtual void Submit() { }

        // geeft de hoogte terug
        protected abstract float Build();

        // Logo en titel; geeft terug waar de inhoud begint
        protected float Top0(string title)
        {
            float x = Pad * S, y = Pad * S;
            texts.Add(delegate(Graphics g) { Logo.Draw(g, new RectangleF(x, y, 44 * S, 44 * S), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent)); });
            Words(title, x + 60 * S, y, (WidePx - 2 * Pad - 60) * S, 44 * S, 22, true, t.Text, false);
            return y + 64 * S;
        }

        // Twee knoppen rechtsonder; geeft de hoogte van het venster terug
        protected float Buttons(float y, string no, Action onNo, string yes, Action onYes)
        {
            float right = (WidePx - Pad) * S, yw = Wide(yes, 13, true) + 48 * S, nw = Wide(no, 13, true) + 32 * S;
            Button(new RectangleF(right - yw - 10 * S - nw, y, nw, 38 * S), no, false, onNo);
            Button(new RectangleF(right - yw, y, yw, 38 * S), yes, true, onYes);
            return y + 38 * S + 26 * S;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (W.RoundCorners(Handle, t.Border)) { dwmCorners = true; Region = null; }
        }

        // op een lege plek vastpakken: het venster verschuiven
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xA3) return;   // dubbelklik op een lege plek: niet het hele scherm vullen
            base.WndProc(ref m);
            if (m.Msg != 0x84 || (int)m.Result != 1) return;   // WM_NCHITTEST, in het venster
            Point p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
            if (At(p) == null) m.Result = (IntPtr)2;           // HTCAPTION
        }

        protected float Point1(float x, float y, float w, string icon, string text)
        {
            float h = Math.Max(22 * S, High(text, 14, false, w - 34 * S));
            texts.Add(delegate(Graphics g) { Icons.Draw(g, icon, new RectangleF(x, y, 22 * S, 22 * S), 19 * S, t.Accent, 2f); });
            Words(text, x + 34 * S, y + 1 * S, w - 34 * S, h + 2 * S, 14, false, t.Text, true);
            return y + h + 10 * S;
        }

        protected float Link(float x, float y, float w, string label, string url)
        {
            Add(new RectangleF(x, y, w, 42 * S), delegate
            {
                TopMost = false;   // de browser mag ervoor komen
                if (!About.Open(url)) MessageBox.Show(this, url, "NexusPen");
            }, delegate(Graphics g, Part p, bool h)
            {
                Fill(g, p.R, h ? Raised : t.Chip, 9);
                Icons.Draw(g, "document", new RectangleF(p.R.X + 12 * S, p.R.Y, 20 * S, p.R.Height), 17 * S, t.Icon, 2f);
                Txt(g, label, new RectangleF(p.R.X + 42 * S, p.R.Y, p.R.Width - 84 * S, p.R.Height), t.Text, 13, true, false);
                Icons.Draw(g, "extern", new RectangleF(p.R.Right - 32 * S, p.R.Y, 20 * S, p.R.Height), 15 * S, t.Muted, 2f);
            });
            return y + 50 * S;
        }

        protected void Button(RectangleF r, string label, bool primary, Action click)
        {
            Add(r, click, delegate(Graphics g, Part p, bool h)
            {
                Fill(g, p.R, primary ? t.Accent : h ? Raised : t.Chip, 9);
                if (primary && h) Fill(g, p.R, Color.FromArgb(30, 255, 255, 255), 9);
                float lw = Wide(label, 13, true);
                Txt(g, label, new RectangleF(p.R.X + (p.R.Width - lw) / 2, p.R.Y, lw + 8 * S, p.R.Height), primary ? t.OnAccent : t.Text, 13, true, false);
            });
        }

        protected void Add(RectangleF r, Action click, Action<Graphics, Part, bool> paint) { Part p = new Part(); p.R = r; p.Click = click; p.Paint = paint; parts.Add(p); }

        // ---- tekenen
        protected Color Raised { get { return t.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#2E2E33"); } }

        protected void Words(string s, float x, float y, float w, float h, float px, bool bold, Color c, bool wrap)
        {
            texts.Add(delegate(Graphics g) { Txt(g, s, new RectangleF(x, y, w, h), c, px, bold, wrap); });
        }

        static TextFormatFlags Flags(bool wrap)
        {
            TextFormatFlags f = TextFormatFlags.NoPrefix | TextFormatFlags.Left | (wrap ? TextFormatFlags.WordBreak | TextFormatFlags.Top : TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return L.RightToLeft ? f | TextFormatFlags.RightToLeft : f;
        }
        protected void Txt(Graphics g, string s, RectangleF r, Color c, float px, bool bold, bool wrap)
        {
            using (Font f = UiFont.Make(px * S, bold)) TextRenderer.DrawText(g, s, f, Rectangle.Round(r), c, Flags(wrap));
        }
        protected float High(string s, float px, bool bold, float w)
        {
            using (Font f = UiFont.Make(px * S, bold)) return TextRenderer.MeasureText(s, f, new Size(Math.Max(1, (int)w), int.MaxValue), Flags(true)).Height;
        }
        protected float Wide(string s, float px, bool bold)
        {
            using (Font f = UiFont.Make(px * S, bold)) return TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), Flags(false)).Width;
        }
        protected void Fill(Graphics g, RectangleF r, Color c, float rad)
        {
            using (SolidBrush b = new SolidBrush(c)) using (GraphicsPath gp = Svg.RoundRect(Rectangle.Round(r), rad * S)) g.FillPath(b, gp);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(t.Bar);
            if (!dwmCorners)
                using (Pen p = new Pen(t.Border, Math.Max(1, S))) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(0.5f, 0.5f, ClientSize.Width - 1, ClientSize.Height - 1), 14 * S)) g.DrawPath(p, gp);
            foreach (Action<Graphics> a in texts) a(g);
            foreach (Part p in parts)
            {
                p.Paint(g, p, p == hover);
                if (p == focus)   // gekozen met Tab
                    using (Pen pen = new Pen(p.R.Height < 40 * S && p == parts[parts.Count - 1] ? t.Text : t.Accent, Math.Max(2, 2 * S))) using (GraphicsPath gp = Svg.RoundRect(RectangleF.Inflate(p.R, 2 * S, 2 * S), 10 * S)) g.DrawPath(pen, gp);
            }
        }

        // ---- muis en toetsenbord
        Part At(Point p) { foreach (Part x in parts) if (x.R.Contains(p)) return x; return null; }

        void Hover(Part p)
        {
            if (p == hover) return;
            hover = p; Cursor = p != null ? Cursors.Hand : Cursors.Default; Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Hover(At(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover(null); }

        Part pressed;
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left ? At(e.Location) : null; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Part p = pressed; pressed = null;
            if (p != null && p == At(e.Location)) { focus = null; p.Click(); }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
            if (Typing)
            {
                // je typt in een vakje: Enter is klaar, Tab gaat naar de knoppen, de rest is voor het vakje
                if (k == Keys.Enter) { Submit(); return true; }
                if (k != Keys.Tab && k != (Keys.Tab | Keys.Shift)) return base.ProcessCmdKey(ref msg, k);
                ActiveControl = null;
            }
            if (k == Keys.Tab || k == (Keys.Tab | Keys.Shift))
            {
                int i = parts.IndexOf(focus), n = parts.Count;
                focus = parts[k == Keys.Tab ? (i + 1) % n : (i <= 0 ? n - 1 : i - 1)];
                Invalidate();
                return true;
            }
            // alleen wat je met Tab koos: Enter geeft nooit zomaar akkoord
            if (k == Keys.Space || k == Keys.Enter) { if (focus != null) focus.Click(); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        // voor de zelftest: alles binnen het venster?
        public bool FitsForTest
        {
            get { foreach (Part p in parts) if (p.R.Bottom > ClientSize.Height || p.R.Right > ClientSize.Width || p.R.X < 0) return false; return true; }
        }
    }

    // ------------------------------------------------------------------ Het akkoordscherm
    class ConsentForm : CardForm
    {
        readonly bool again;      // eerder al akkoord met een oudere versie
        public bool Stats;
        const string Title = "NexusPen (start)";

        // NexusPen nog een keer gestart terwijl dit scherm open staat (misschien achter je browser): naar voren halen
        public static bool ShowExisting()
        {
            IntPtr h = W.FindWindow(null, Title);
            if (h == IntPtr.Zero) return false;
            W.SetForegroundWindow(h);
            return true;
        }

        public ConsentForm(Settings s) : base(s, Title)
        {
            again = !string.IsNullOrEmpty(s.TermsAccepted);
            Stats = s.Usage;      // nieuw: uit. Had je NexusPen al, dan zoals je het had
            Arrange();
        }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0(again ? L.T("De voorwaarden zijn veranderd") : L.T("Welkom bij NexusPen"));
            y = Point1(x, y, w, "schild", L.T("Wat je tekent, typt en opneemt blijft op je eigen computer."));
            y = Point1(x, y, w, "oog", L.T("Je gebruik wordt niet bijgehouden, tenzij je dat zelf aanzet."));
            y += 10 * S;
            y = Link(x, y, w, L.T("Licentievoorwaarden"), About.TermsUrl);
            y = Link(x, y, w, L.T("Privacyverklaring"), About.PrivacyUrl);
            y += 8 * S;
            // het vinkje voor de statistieken: dezelfde schakelaar als in Instellingen
            string st = L.T("Help NexusPen beter maken met anonieme gebruiksstatistieken");
            float tw = w - 74 * S, th = High(st, 14, true, tw), rh = Math.Max(52 * S, th + 20 * S);
            Add(new RectangleF(x, y, w, rh), delegate { Stats = !Stats; Invalidate(); }, delegate(Graphics g, Part p, bool h)
            {
                if (h) Fill(g, p.R, t.Hover, 8);
                Txt(g, st, new RectangleF(p.R.X + 10 * S, p.R.Y + (rh - th) / 2, tw, th + 2 * S), t.Text, 14, true, true);
                RectangleF sw = new RectangleF(p.R.Right - 54 * S, p.R.Y + (rh - 24 * S) / 2, 44 * S, 24 * S);
                Fill(g, sw, Stats ? t.Accent : (t.IsLight ? ColorTranslator.FromHtml("#D4D4D8") : ColorTranslator.FromHtml("#3F3F46")), 12);
                float d = sw.Height - 6 * S;
                using (SolidBrush b = new SolidBrush(Stats ? t.OnAccent : (t.IsLight ? Color.White : ColorTranslator.FromHtml("#A1A1AA"))))
                    g.FillEllipse(b, Stats ? sw.Right - d - 3 * S : sw.X + 3 * S, sw.Y + 3 * S, d, d);
            });
            y += rh + 14 * S;
            string agree = L.T("Met Akkoord ga je akkoord met de licentievoorwaarden en de privacyverklaring.");
            float ah = High(agree, 13, false, w);
            Words(agree, x, y, w, ah + 2 * S, 13, false, t.Muted, true);
            y += ah + 18 * S;
            return Buttons(y, L.T("Afsluiten"), delegate { DialogResult = DialogResult.Cancel; }, L.T("Akkoord"), delegate { DialogResult = DialogResult.OK; });
        }

    }
}
