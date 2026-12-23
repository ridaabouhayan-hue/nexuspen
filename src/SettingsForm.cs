using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NexusPen
{
    // ------------------------------------------------------------------ Instellingen (eigen tekenwerk, volgt het thema, alle teksten vertaald)
    class SettingsForm : Form
    {
        public static readonly string[] PageIds = { "Algemeen", "Uiterlijk", "Werkbalk", "Pen", "Tekst", "Stempels", "Bord", "Opslaan", "Schermdelen", "Sneltoetsen", "Hulp", "Over", "Gebruik" };
        static readonly string[] PageNames = { "Algemeen", "Uiterlijk", "Werkbalk", "Pen en kleuren", "Tekst", "Stempels", "Bord en hulpmiddelen", "Opslaan en opnemen", "Schermen en delen", "Sneltoetsen", "Hulp en ideeën", "Over en bijwerken", "Gebruik" }; // vertaal
        static readonly string[] PageIcons = { "huis", "kleuren", "rechthoek", "pen", "tekst", "stempel", "bord", "opslaan", "schermdelen", "toetsen", "info", "over", "grafiek" };
        // deze pagina's gaan helemaal over iets van Pro: een slotje in de zijbalk als Pro er niet is
        static readonly string[] ProPages = { "Tekst", "Stempels" };
        // na deze pagina's een dun streepje in de zijbalk: basis, tekenen, bewaren en delen, hulp
        static readonly string[] GroupEnds = { "Werkbalk", "Bord", "Sneltoetsen" };
        // de pagina Gebruik is alleen voor de maker: klanten zien hem niet
        bool Hidden(string id) { return id == "Gebruik" && !Cfg.MakerView; }
        public static readonly string[] FontChoices = { "Segoe UI", "Andika", "Atkinson Hyperlegible", "Lexend", "Nunito", "Patrick Hand", "Arial", "Calibri", "Verdana" };
        static readonly string[] FontDescs = { "Standaard van Windows", "Gemaakt voor beginnende lezers en Alfa", "Extra goed leesbaar, ook voor slechtzienden", "Rustig en ruim, prettig bij lange zinnen", "Rond en vriendelijk, de huisstijl van Nexus", "Handschrift, toch goed te lezen", "Bekend en strak", "Standaard van Word, rustig", "Breed en duidelijk, ook op afstand" }; // vertaal

        Overlay ov;
        List<Item> items = new List<Item>();
        Item hover;
        ToolTip tip = new ToolTip();
        float S;
        int page;
        string notice;
        DateTime noticeAt;
        List<Action<Graphics>> painters = new List<Action<Graphics>>();
        float contentX, contentW, contentTop;

        // sneltoets opnemen
        string recording;      // id van de sneltoets die je aan het wijzigen bent

        // slepen in Werkbalk
        string dragKey; int dragFrom = -1; Point dragPos; bool dragActive;
        List<RectangleF> barSlots = new List<RectangleF>();
        RectangleF barArea, trayArea;

        public SettingsForm(Overlay o)
        {
            ov = o;
            Text = L.T("NexusPen instellingen");
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Rectangle wa = Screen.FromPoint(Control.MousePosition).WorkingArea;
            S = W.UiScaleAt(new Point(wa.X + wa.Width / 2, wa.Y + wa.Height / 2));   // groeit mee op een groot scherm
            // past altijd op het scherm, ook op een kleine laptop
            float fit = Math.Min((wa.Width - 40) / 1040f, (wa.Height - 40) / 700f);
            if (fit < S) S = Math.Max(0.75f, fit);
            // je eigen maat van de vorige keer (zolang die op dit scherm past)
            int ww = o.Cfg.SettingsW >= MinW ? o.Cfg.SettingsW : 1040, hh = o.Cfg.SettingsH >= MinH ? o.Cfg.SettingsH : 700;
            ClientSize = new Size((int)Math.Min(ww * S, wa.Width - 20), (int)Math.Min(hh * S, wa.Height - 20));
            MinimumSize = new Size((int)(MinW * S), (int)(MinH * S));
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
            try { Theme t = ov.Theme; Icon = Logo.MakeIcon(32, t.Accent, Logo.LetterColor(t.Accent, t.OnAccent)); } catch { }
            using (GraphicsPath gp = Svg.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14 * S)) Region = new Region(gp);
            KeyDown += OnKey;
            L.Changed += LangChanged;
            FormClosed += delegate { L.Changed -= LangChanged; };
        }

        // kleinste maat (bij 100%): smaller past de inhoud van de pagina's niet meer goed
        public const int MinW = 900, MinH = 520;

        // voor de zelftest: zo klein mogelijk, en de lijst links helemaal naar beneden; geeft terug of de onderste pagina te zien is
        public bool SmallestForTest(bool navToEnd)
        {
            ClientSize = MinimumSize;
            BuildItems();
            if (navToEnd) { navScroll = MaxNavScroll; BuildItems(); }
            Invalidate(); Update();
            RectangleF last = items[Math.Min(fixedItems, items.Count) - 1].R;
            return last.Bottom <= ClientSize.Height - 2 && last.Y >= NavTop;
        }

        // groter en kleiner maken: aan de randen en hoeken slepen (het venster heeft geen gewone rand van Windows)
        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                Point p = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
                int g = (int)Math.Max(4, 5 * S);   // smal: het schuifbalkje rechts blijft gewoon te pakken
                bool l = p.X < g, r = p.X >= ClientSize.Width - g, t = p.Y < g, b = p.Y >= ClientSize.Height - g;
                if (t && l) m.Result = (IntPtr)13; else if (t && r) m.Result = (IntPtr)14;
                else if (b && l) m.Result = (IntPtr)16; else if (b && r) m.Result = (IntPtr)17;
                else if (l) m.Result = (IntPtr)10; else if (r) m.Result = (IntPtr)11;
                else if (t) m.Result = (IntPtr)12; else if (b) m.Result = (IntPtr)15;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (!IsHandleCreated || WindowState == FormWindowState.Minimized || ClientSize.Width < 200 || ClientSize.Height < 200) return;
            if (!dwmCorners) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14 * S)) Region = new Region(gp);
            BuildItems(); Invalidate();
            // onthouden (bij 100%), even later bewaren
            ov.Cfg.SettingsW = (int)(ClientSize.Width / S); ov.Cfg.SettingsH = (int)(ClientSize.Height / S);
            sizeSaveAt = DateTime.Now;
            if (sizeSave == null) { sizeSave = new System.Windows.Forms.Timer(); sizeSave.Interval = 600; sizeSave.Tick += delegate { if ((DateTime.Now - sizeSaveAt).TotalMilliseconds > 500) { sizeSave.Stop(); ov.Cfg.Save(); } }; }
            sizeSave.Start();
        }
        System.Windows.Forms.Timer sizeSave; DateTime sizeSaveAt;

        void LangChanged() { if (IsDisposed) return; Text = L.T("NexusPen instellingen"); fits.Clear(); talls.Clear(); BuildItems(); Invalidate(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            W.HideFromCapture(Handle, ov.Cfg.HideFromCapture);
            // Windows 11 maakt de hoeken zelf glad rond; op Windows 10 blijft de oude vorm
            if (W.RoundCorners(Handle, ov.Theme.Border)) { dwmCorners = true; Region = null; }
        }

        bool dwmCorners;

        public void Rebuild() { fits.Clear(); talls.Clear(); if (dwmCorners && IsHandleCreated) W.RoundCorners(Handle, ov.Theme.Border); BuildItems(); Invalidate(); }

        // id: een pagina, of een kopje op een pagina (bijvoorbeeld "Opnemen"): dan schuift hij daar meteen naartoe
        public void ShowPage(string id)
        {
            string part = null;
            switch (id)
            {
                case "Opnemen": id = "Opslaan"; part = "Opname"; break;
                case "Timer": id = "Bord"; part = "Timer"; break;
                case "Knoppen": id = "Hulp"; part = "Wat doet elke knop"; break;
            }
            int i = Array.IndexOf(PageIds, id);
            if (i < 0 || Hidden(id)) return;
            page = i; recording = null; scroll = 0; license = null; showNews = false;
            BuildItems();
            float at;
            if (part != null && sectionAt.TryGetValue(L.T(part), out at)) { scroll = Math.Min(MaxScroll, Math.Max(0, at - 70 * S)); BuildItems(); }
            Invalidate();
        }

        // ---- ontwerpmaten op een plek (in punten, keer S)
        const float RowH = 52;                   // regel met een regel uitleg (elke regel uitleg meer: 18 erbij)
        const float RowPad = 10;                 // tekst en knoppen staan 10 van de rand van een regel
        const float TitlePx = 14, SubPx = 12;    // titel en uitleg van een regel
        const float SegW = 340;                  // keuzeknoppen: allemaal even breed en rechts uitgelijnd
        const float SegH = 34;
        const float SwitchW = 44, SwitchH = 24;
        const float SectionGap = 14;             // ruimte boven een kopje (niet direct onder de paginatitel)
        const float KeyChipW = 34;               // laatste toets bij Sneltoetsen: vaste kolom

        Theme T { get { return ov.Theme; } }
        Settings Cfg { get { return ov.Cfg; } }
        Color Card { get { return T.IsLight ? ColorTranslator.FromHtml("#F4F4F5") : ColorTranslator.FromHtml("#1F1F23"); } }
        Color Field { get { return T.Chip; } }
        Color Raised { get { return T.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#2E2E33"); } }
        Color Side { get { return T.IsLight ? ColorTranslator.FromHtml("#F4F4F5") : ColorTranslator.FromHtml("#131316"); } }

        void Changed()
        {
            ov.ApplySettings();
            try { Theme t = T; Icon old = Icon; Icon = Logo.MakeIcon(32, t.Accent, Logo.LetterColor(t.Accent, t.OnAccent)); if (old != null) old.Dispose(); } catch { }
            // rustig laten zien dat het bewaard is: een vinkje en "Opgeslagen" rechtsonder, even
            savedAt = DateTime.Now;
            if (savedTimer == null)
            {
                savedTimer = new System.Windows.Forms.Timer(); savedTimer.Interval = 1600;
                savedTimer.Tick += delegate { savedTimer.Stop(); if (!IsDisposed) Invalidate(); };
            }
            savedTimer.Stop(); savedTimer.Start();
            Invalidate();
        }

        DateTime savedAt = DateTime.MinValue;
        System.Windows.Forms.Timer savedTimer;

        void PaintSaved(Graphics g, float W0, float H0)
        {
            if ((DateTime.Now - savedAt).TotalMilliseconds > 1500) return;
            if (notice != null && (DateTime.Now - noticeAt).TotalMilliseconds < 3000) return;   // een echte melding gaat voor
            Theme t = T;
            string text = L.T("Opgeslagen");
            float tw = Measure(text, 12, true);
            RectangleF r = new RectangleF(W0 - tw - 54 * S, H0 - 46 * S, tw + 40 * S, 30 * S);
            RoundFill(g, r, Raised, 15);
            using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml("#16A34A"))) g.FillEllipse(b, r.X + 8 * S, r.Y + 7 * S, 16 * S, 16 * S);
            Icons.Draw(g, "vink", new RectangleF(r.X + 8 * S, r.Y + 7 * S, 16 * S, 16 * S), 11 * S, Color.White, 2.6f);
            Txt(g, text, new RectangleF(r.X + 30 * S, r.Y, tw + 4 * S, r.Height), t.Text, 12, true, StringAlignment.Near, false, Raised);
        }

        void Notice(string text)
        {
            notice = text; noticeAt = DateTime.Now; Invalidate();
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 3200;
            t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed) Invalidate(); };
            t.Start();
        }

        // ---- tekenhulpjes
        Font F(float px, bool bold) { return UiFont.Make(px * S, bold); }

        // Tekst via Windows zelf (ClearType): scherp en met de normale letterafstand
        void Txt(Graphics g, string text, RectangleF r, Color c, float px, bool bold, StringAlignment align, bool wrap)
        {
            Txt(g, text, r, c, px, bold, align, wrap, T.Bar);
        }

        // bg: de kleur waar de tekst echt op staat, zodat de randjes van de letters goed mengen
        void Txt(Graphics g, string text, RectangleF r, Color c, float px, bool bold, StringAlignment align, bool wrap, Color bg)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (c.A < 255)
            {
                // Windows tekent tekst altijd dekkend: doorzichtige kleur zelf mengen met de achtergrond
                c = Mix(bg, c);
            }
            TextFormatFlags fl = TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsClipping;   // ook tekst blijft binnen zijn vak (de lijst links kan scrollen)
            if (L.RightToLeft) fl |= TextFormatFlags.RightToLeft;   // Arabisch: de woorden in de goede volgorde
            fl |= align == StringAlignment.Center ? TextFormatFlags.HorizontalCenter : align == StringAlignment.Far ? TextFormatFlags.Right : TextFormatFlags.Left;
            if (wrap) fl |= TextFormatFlags.WordBreak | TextFormatFlags.Top | TextFormatFlags.EndEllipsis;
            else fl |= TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            Rectangle ri = Rectangle.FromLTRB((int)Math.Round(r.Left), (int)Math.Round(r.Top), (int)Math.Round(r.Right), (int)Math.Round(r.Bottom));
            // past het niet op een regel: iets kleiner, en anders over twee regels als daar plek voor is
            float use = px; bool two = false;
            if (!wrap && ri.Width > 8)
            {
                string key = px + "|" + bold + "|" + ri.Width + "|" + ri.Height + "|" + S + "|" + text;
                KeyValuePair<float, bool> known;
                if (!fits.TryGetValue(key, out known))
                {
                    // een klein beetje kleiner valt niet op; daarna liever twee regels dan heel kleine letters
                    bool may = text.IndexOf(' ') > 0 && text.IndexOf(":\\", StringComparison.Ordinal) < 0, found = false;
                    for (float u = px; u >= px * (px > 12 ? 0.93f : 1f) && !found; u -= 0.5f) if (Wide1(g, text, u, bold) <= ri.Width) { use = u; found = true; }
                    for (float u = px; u >= px * 0.74f && !found; u -= 0.5f)
                    {
                        use = u;
                        if (Wide1(g, text, u, bold) <= ri.Width) found = true;
                        else if (may) using (Font f = F(u, bold))
                        {
                            Size z = TextRenderer.MeasureText(g, text, f, new Size(ri.Width, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
                            if (z.Height <= ri.Height + 4 * S && z.Width <= ri.Width) { two = true; found = true; }
                        }
                    }
                    if (fits.Count > 4000) fits.Clear();
                    fits[key] = known = new KeyValuePair<float, bool>(use, two);
                }
                use = known.Key; two = known.Value;
                if (two) fl = (fl & ~(TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter)) | TextFormatFlags.WordBreak;
            }
            using (Font f = F(use, bold))
            {
                Size need = Size.Empty;
                if (two || cutForTest != null)
                    need = TextRenderer.MeasureText(g, text, f, new Size(wrap || two ? Math.Max(1, ri.Width) : int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | (wrap || two ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine));
                if (cutForTest != null && (wrap || two ? need.Height > ri.Height + 4 * S : need.Width > ri.Width) && text.IndexOf(":\\", StringComparison.Ordinal) < 0)
                    cutForTest.Add(text + "  (" + need.Width + "x" + need.Height + " in " + ri.Width + "x" + ri.Height + ")");
                if (two) { int dy = (ri.Height - need.Height) / 2; ri = new Rectangle(ri.X, ri.Y + Math.Max(-2, dy), ri.Width, Math.Max(ri.Height, need.Height)); }
                TextRenderer.DrawText(g, text, f, ri, c, fl);
            }
        }

        // onthouden wat past: anders wordt bij elke beweging van de muis alles opnieuw gemeten
        readonly Dictionary<string, KeyValuePair<float, bool>> fits = new Dictionary<string, KeyValuePair<float, bool>>();
        readonly Dictionary<string, float> talls = new Dictionary<string, float>();

        int Wide1(Graphics g, string text, float px, bool bold)
        {
            using (Font f = F(px, bold)) return TextRenderer.MeasureText(g, text, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        // Hoe hoog wordt deze tekst als hij in deze breedte over meer regels mag?
        float Tall(string text, float px, float width)
        {
            string key = px + "|" + (int)width + "|" + S + "|" + text; float h;
            if (talls.TryGetValue(key, out h)) return h;
            if (talls.Count > 2000) talls.Clear();
            using (Font f = F(px, false)) h = TextRenderer.MeasureText(text, f, new Size(Math.Max(1, (int)width), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;
            talls[key] = h;
            return h;
        }

        // Voor de zelftest: welke teksten passen niet in hun vak (in deze taal, op alle pagina's)?
        static List<string> cutForTest;
        public List<string> CutTextsForTest()
        {
            List<string> l = new List<string>(), all = new List<string>();
            Rebuild();
            foreach (string id in PageIds)
            {
                cutForTest = new List<string>();
                try { ShowPage(id); Refresh(); l = cutForTest; } finally { cutForTest = null; }
                foreach (string x in l) if (!all.Contains(id + ": " + x)) all.Add(id + ": " + x);
            }
            // de bladzijde achter Over
            cutForTest = new List<string>();
            try { ShowPage("Over"); showNews = true; BuildItems(); Refresh(); l = cutForTest; } finally { cutForTest = null; showNews = false; }
            foreach (string x in l) if (!all.Contains("Nieuws: " + x)) all.Add("Nieuws: " + x);
            return all;
        }

        // een doorzichtige kleur over een dekkende: wat je echt ziet
        static Color Mix(Color under, Color over)
        {
            float a = over.A / 255f;
            return Color.FromArgb((int)(over.R * a + under.R * (1 - a)), (int)(over.G * a + under.G * (1 - a)), (int)(over.B * a + under.B * (1 - a)));
        }

        float Measure(string text, float px, bool bold)
        {
            using (Font f = F(px, bold)) return TextRenderer.MeasureText(text ?? "", f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        // Hoeveel regels heeft de uitleg nodig in deze breedte (hoogstens drie), en hoe hoog wordt de regel dan
        int SubLines(string text, float width)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            using (Font f = F(SubPx, false))
            {
                int h = TextRenderer.MeasureText(text, f, new Size(Math.Max(1, (int)width), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;
                int one = TextRenderer.MeasureText("Ag", f).Height;
                return Math.Max(1, Math.Min(3, (int)Math.Round(h / (float)Math.Max(1, one))));
            }
        }
        float RowHeight(int lines) { return (lines <= 1 ? RowH : RowH + (lines - 1) * 18) * S; }

        Item Add(RectangleF r, string tipText, Action click, Action<Graphics, Item, bool> paint)
        {
            Item it = new Item(); it.R = r; it.Tip = tipText; it.Click = click; it.Paint = paint;
            string pro = pagePro ?? sectionPro;
            if (buildingContent && pro != null && click != null && Locked) it.Click = delegate { ov.NeedPro(pro); };
            items.Add(it);
            if (buildingContent) Mark(r.Bottom);
            return it;
        }

        void Later(Action<Graphics> p) { painters.Add(p); }

        // ---- wat bij Pro hoort krijgt vooraf een slotje (alleen als Pro er niet is). Klik je erop, dan komt het Pro-venster.
        bool Locked { get { return !Pro.Active; } }
        string pagePro, sectionPro;   // alles op deze pagina of onder dit kopje hoort bij deze Pro-knop
        Dictionary<string, float> sectionAt = new Dictionary<string, float>();   // waar elk kopje staat
        void PaintLock(Graphics g, float cx, float cy) { PaintLock(g, cx, cy, T.Muted); }
        void PaintLock(Graphics g, float cx, float cy, Color c) { float d = 14 * S; Icons.Draw(g, "slot", new RectangleF(cx - d / 2, cy - d / 2, d, d), d, c, 2.4f); }
        // op een knop of een kleur: rechtsonder, met een rondje eronder
        void PaintLockBadge(Graphics g, RectangleF r, float d, Color under)
        {
            RectangleF b = new RectangleF(r.Right - d * 0.8f, r.Bottom - d * 0.8f, d, d);
            using (SolidBrush br = new SolidBrush(under)) g.FillEllipse(br, b);
            Icons.Draw(g, "slot", b, d * 0.76f, T.Icon, 2.6f);
        }

        // ---- scrollen: een pagina mag langer zijn dan het venster
        List<float> navSeps = new List<float>();
        float scroll, contentEnd;      // hoe ver je naar beneden bent gescrold, en waar de pagina ophoudt
        int fixedItems;                // de eerste items (zijbalk en kruisje) scrollen niet mee
        bool buildingContent;
        void Mark(float y) { if (y > contentEnd) contentEnd = y; }
        float MaxScroll { get { return Math.Max(0, contentEnd + scroll + 30 * S - ClientSize.Height); } }

        // voor de zelftest: helemaal naar beneden
        public void ScrollToEnd() { BuildItems(); scroll = MaxScroll; BuildItems(); Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (dragActive || pressed != null) return;
            // boven de lijst links: die lijst scrollen (als hij niet in het venster past)
            if (e.X < 236 * S && MaxNavScroll > 0)
            {
                float v = Math.Max(0, Math.Min(MaxNavScroll, navScroll - e.Delta / 120f * 56 * S));
                if (Math.Abs(v - navScroll) > 0.5f) { navScroll = v; BuildItems(); Invalidate(); }
                return;
            }
            ScrollTo(scroll - e.Delta / 120f * 56 * S);
        }

        // de lijst links (de pagina's): eigen scroll als het venster te laag is
        float navScroll, navEnd;
        float NavTop { get { return 56 * S; } }
        float MaxNavScroll { get { return Math.Max(0, navEnd + 12 * S - ClientSize.Height); } }

        // Tijdens het slepen bij de boven- of onderkant: de pagina schuift mee (een lange staande balk past niet altijd in beeld)
        System.Windows.Forms.Timer dragScroll;
        void StartDragScroll()
        {
            if (dragScroll == null)
            {
                dragScroll = new System.Windows.Forms.Timer(); dragScroll.Interval = 30;
                dragScroll.Tick += delegate
                {
                    if (!dragActive || IsDisposed) { dragScroll.Stop(); return; }
                    Point mp = PointToClient(Control.MousePosition);
                    float step = 0;
                    if (mp.Y < 80 * S) step = -Math.Max(4 * S, (80 * S - mp.Y) / 3);
                    else if (mp.Y > ClientSize.Height - 50 * S) step = Math.Max(4 * S, (mp.Y - (ClientSize.Height - 50 * S)) / 3);
                    if (step == 0) return;
                    ScrollTo(scroll + step);
                    dragPos = mp; Invalidate();
                };
            }
            if (!dragScroll.Enabled) dragScroll.Start();
        }

        // Naar een plek scrollen; daarna weer weten waar de muis boven staat (en de oude tip weg)
        void ScrollTo(float v)
        {
            float before = scroll;
            scroll = Math.Max(0, Math.Min(MaxScroll, v));
            if (Math.Abs(scroll - before) < 0.5f) return;
            BuildItems();
            tip.Hide(this);
            hover = ItemAt(PointToClient(Control.MousePosition)); labelHover = null;
            Invalidate();
        }

        // ook zonder muiswiel: slepen op een lege plek (vinger of pen), het schuifbalkje slepen, of de toetsen
        bool panning, barDragging;
        float panFromY, panFromScroll;

        RectangleF ScrollBarRect()
        {
            float H0 = ClientSize.Height, ms = MaxScroll;
            if (ms <= 0) return RectangleF.Empty;
            float total = H0 + ms, barH = Math.Max(40 * S, H0 * H0 / total), barY = (H0 - barH) * (scroll / ms);
            return new RectangleF(ClientSize.Width - 12 * S, barY, 12 * S, barH);
        }

        void RoundFill(Graphics g, RectangleF r, Color c, float rad)
        {
            RectangleF rr = RectangleF.FromLTRB((float)Math.Round(r.Left), (float)Math.Round(r.Top), (float)Math.Round(r.Right), (float)Math.Round(r.Bottom));
            using (SolidBrush b = new SolidBrush(c)) using (GraphicsPath gp = Svg.RoundRect(rr, rad * S)) g.FillPath(b, gp);
        }
        // Randen van hele pixels, precies op de pixels: strak in plaats van rafelig
        void RoundLine(Graphics g, RectangleF r, Color c, float w, float rad)
        {
            float pw = Math.Max(1, (float)Math.Round(w * S));
            RectangleF rr = RectangleF.FromLTRB((float)Math.Round(r.Left), (float)Math.Round(r.Top), (float)Math.Round(r.Right), (float)Math.Round(r.Bottom));
            rr.Inflate(-pw / 2, -pw / 2);
            using (Pen p = new Pen(c, pw)) using (GraphicsPath gp = Svg.RoundRect(rr, rad * S - pw / 2)) g.DrawPath(p, gp);
        }

        float Heading(float y, string title, string sub) { return Heading(y, title, sub, null); }
        float Heading(float y, string title, string sub, string pro)
        {
            float x = contentX, w = contentW;
            pagePro = pro;
            bool locked = pro != null && Locked;
            float lockX = locked ? x + Measure(title, 22, true) + 18 * S : 0;
            Mark(y + (sub != null ? 70 * S : 44 * S));
            Later(delegate(Graphics g)
            {
                Txt(g, title, new RectangleF(x, y, w, 30 * S), T.Text, 22, true, StringAlignment.Near, false);
                if (locked) PaintLock(g, lockX, y + 16 * S);
                if (sub != null) Txt(g, sub, new RectangleF(x, y + 34 * S, w, 40 * S), T.Muted, 13, false, StringAlignment.Near, true);
            });
            headingEnd = y + (sub != null ? 70 * S : 44 * S);
            return headingEnd;
        }
        float headingEnd;

        float Section(float y, string title) { return Section(y, title, null); }

        // pro: alles onder dit kopje hoort bij deze Pro-knop
        float Section(float y, string title, string pro)
        {
            if (Math.Abs(y - headingEnd) > 1) y += SectionGap * S;
            float x = contentX, w = contentW;
            sectionPro = pro; sectionAt[title] = y + scroll;
            bool locked = pro != null && pagePro == null && Locked;
            float tw = locked ? Measure(title, 12, true) : 0;
            Later(delegate(Graphics g)
            {
                Txt(g, title, new RectangleF(x, y, w, 18 * S), T.Accent, 12, true, StringAlignment.Near, false);
                if (locked) PaintLock(g, x + tw + 12 * S, y + 9 * S);
            });
            Mark(y + 24 * S);
            return y + 24 * S;
        }

        float Para(float y, string text, float h)
        {
            float x = contentX, w = contentW;
            Later(delegate(Graphics g) { Txt(g, text, new RectangleF(x, y, w, h), T.Muted, 13, false, StringAlignment.Near, true); });
            Mark(y + h);
            return y + h;
        }

        // Regel met titel, uitleg en rechts een schakelaar
        float Toggle(float y, string title, string sub, Func<bool> get, Action<bool> set, bool pro = false)
        {
            float x = contentX, w = contentW;
            float textW = w - (2 * RowPad + SwitchW + 30 + (pro ? 20 : 0)) * S;
            int lines = SubLines(sub, textW);
            float h = RowHeight(lines);
            Item it = Add(new RectangleF(x, y, w, h), null, delegate { set(!get()); Changed(); }, delegate(Graphics g, Item item, bool hv)
            {
                Theme t = T;
                if (hv) RoundFill(g, item.R, t.Hover, 8);
                Txt(g, title, new RectangleF(item.R.X + RowPad * S, item.R.Y + (sub != null ? 7 : 16) * S, textW, 20 * S), t.Text, TitlePx, true, StringAlignment.Near, false);
                if (sub != null) Txt(g, sub, new RectangleF(item.R.X + RowPad * S, item.R.Y + 27 * S, textW, lines * 18 * S), t.Muted, SubPx, false, StringAlignment.Near, lines > 1);
                DrawSwitch(g, new RectangleF(item.R.Right - (RowPad + SwitchW) * S, item.R.Y + (h - SwitchH * S) / 2, SwitchW * S, SwitchH * S), get());
                if (pro && Locked) PaintLock(g, item.R.Right - (RowPad + SwitchW + 18) * S, item.R.Y + h / 2);
            });
            Later(delegate(Graphics g) { using (SolidBrush b = new SolidBrush(T.Sep)) g.FillRectangle(b, x, y + h, w, 1 * S); });
            Mark(y + h);
            return y + h + 2 * S;
        }

        void DrawSwitch(Graphics g, RectangleF r, bool on)
        {
            Theme t = T;
            RoundFill(g, r, on ? t.Accent : (t.IsLight ? ColorTranslator.FromHtml("#D4D4D8") : ColorTranslator.FromHtml("#3F3F46")), 12);
            float d = r.Height - 6 * S;
            using (SolidBrush b = new SolidBrush(on ? t.OnAccent : (t.IsLight ? Color.White : ColorTranslator.FromHtml("#A1A1AA"))))
                g.FillEllipse(b, on ? r.Right - d - 3 * S : r.X + 3 * S, r.Y + 3 * S, d, d);
        }

        // Rij keuzeknoppen, met een titel links
        float Segments(float y, string title, string sub, string[] options, Func<int> get, Action<int> set, int proFrom = 99)
        {
            float x = contentX, w = contentW, h = RowH * S;
            if (!Locked) proFrom = 99;   // vanaf deze keuze hoort het bij Pro: een slotje ervoor
            // alle rijen even breed, dan staan ze onder elkaar netjes in een kolom
            float[] need = new float[options.Length];
            float maxW = 0, sum = 0;
            for (int i = 0; i < options.Length; i++) { need[i] = Measure(options[i], 12, true) + (i >= proFrom ? 42 : 24) * S; maxW = Math.Max(maxW, need[i]); sum += need[i]; }
            float inner = SegW * S - 6 * S;
            float[] optWs = new float[options.Length];
            if (maxW * options.Length <= inner) for (int i = 0; i < options.Length; i++) optWs[i] = inner / options.Length;   // past: allemaal even breed
            else
            {
                // lange woorden: elke knop zo breed als zijn woord, de rest van de ruimte eerlijk verdeeld
                inner = Math.Max(inner, sum);
                for (int i = 0; i < options.Length; i++) optWs[i] = need[i] + (inner - sum) / options.Length;
            }
            float boxW = inner + 6 * S;
            float boxX = x + w - boxW - RowPad * S;
            // te weinig plek voor de titel ernaast: dan staan de knoppen eronder
            float textW = boxX - x - 20 * S;
            bool below = textW < Measure(title, TitlePx, true) * 0.86f || (sub != null && textW < 180 * S);
            if (below) { boxX = x + RowPad * S; textW = w - 2 * RowPad * S; }
            int lines = SubLines(sub, textW - 4 * S);
            h = RowHeight(lines);
            float boxY = y + (h - SegH * S) / 2;
            if (below) { boxY = y + (sub != null ? 27 + lines * 18 + 6 : 34) * S; h = boxY - y + (SegH + 10) * S; }
            Later(delegate(Graphics g)
            {
                Txt(g, title, new RectangleF(x + RowPad * S, y + (sub != null || below ? 7 : 16) * S, textW, 20 * S), T.Text, TitlePx, true, StringAlignment.Near, false);
                if (sub != null) Txt(g, sub, new RectangleF(x + RowPad * S, y + 27 * S, textW, lines * 18 * S), T.Muted, SubPx, false, StringAlignment.Near, lines > 1);
                RoundFill(g, new RectangleF(boxX, boxY, boxW, SegH * S), Field, 9);
                using (SolidBrush b = new SolidBrush(T.Sep)) g.FillRectangle(b, x, y + h, w, 1 * S);
            });
            Mark(y + h);
            float ox = boxX + 3 * S;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                float optW = optWs[i];
                RectangleF orr = new RectangleF(ox, boxY + 3 * S, optW, 28 * S);
                ox += optW;
                Item seg = Add(orr, null, delegate { set(idx); Changed(); }, delegate(Graphics g, Item it, bool hv)
                {
                    Theme t = T;
                    bool on = get() == idx;
                    if (on) { RoundFill(g, it.R, t.IsLight ? Color.White : ColorTranslator.FromHtml("#3F3F46"), 7); RoundLine(g, RectangleF.Inflate(it.R, -0.75f * S, -0.75f * S), t.Accent, 1.5f, 7); }
                    else if (hv) RoundFill(g, it.R, t.Hover, 7);
                    // op een licht thema is grijs op lichtgrijs te zwak en ziet er rafelig uit: iets donkerder
                    Color fg = on ? t.Text : t.IsLight ? ColorTranslator.FromHtml("#52525B") : t.Muted;
                    Color under = on ? (t.IsLight ? Color.White : ColorTranslator.FromHtml("#3F3F46")) : hv ? Mix(Field, t.Hover) : Field;
                    if (idx >= proFrom)
                    {
                        float mw = need[idx] - 42 * S, x0 = it.R.X + (it.R.Width - mw - 18 * S) / 2;
                        PaintLock(g, x0 + 6 * S, it.R.Y + it.R.Height / 2, fg);
                        Txt(g, options[idx], new RectangleF(x0 + 16 * S, it.R.Y, it.R.Right - x0 - 16 * S, it.R.Height), fg, 12, true, StringAlignment.Near, false, under);
                        return;
                    }
                    Txt(g, options[idx], it.R, fg, 12, true, StringAlignment.Center, false, under);
                });
                seg.TestName = title + ":" + idx;
            }
            return y + h + 2 * S;
        }

        float Button(float x, float y, string label, string icon, Action click, bool primary)
        {
            float w = Measure(label, 13, true) + (icon != null ? 50 : 30) * S;
            Add(new RectangleF(x, y, w, 36 * S), null, click, delegate(Graphics g, Item it, bool h)
            {
                Theme t = T;
                RoundFill(g, it.R, primary ? t.Accent : h ? Raised : Field, 9);
                if (primary && h) RoundFill(g, it.R, Color.FromArgb(30, 255, 255, 255), 9);
                Color fg = primary ? t.OnAccent : t.Text;
                float tx = it.R.X + 15 * S;
                if (icon != null) { Icons.Draw(g, icon, new RectangleF(it.R.X + 10 * S, it.R.Y, 20 * S, it.R.Height), 17 * S, fg, 2f); tx = it.R.X + 36 * S; }
                Txt(g, label, new RectangleF(tx, it.R.Y, it.R.Right - tx - 8 * S, it.R.Height), fg, 13, true, StringAlignment.Near, false);
            });
            return w;
        }

        // ---- opbouw
        void BuildItems()
        {
            items.Clear(); painters.Clear(); barSlots.Clear(); sectionAt.Clear(); pagePro = sectionPro = null;
            hover = null;
            float W0 = ClientSize.Width, H0 = ClientSize.Height;
            float navW = 236 * S;
            Add(new RectangleF(W0 - 48 * S, 14 * S, 34 * S, 34 * S), L.T("Sluiten") + " (Esc)", delegate { Close(); }, delegate(Graphics g, Item it, bool h)
            {
                RoundFill(g, it.R, h ? Raised : Field, 8);
                Icons.Draw(g, "kruis", it.R, 18 * S, T.Icon, 2f);
            });
            // zijbalk: overal 12 ruimte links en rechts, regels van 34 hoog, een streepje tussen de groepen
            float ny = 62 * S - navScroll;   // de lijst links kan zelf scrollen (een klein venster)
            navSeps.Clear();
            for (int i = 0; i < PageIds.Length; i++)
            {
                int idx = i;
                if (Hidden(PageIds[idx])) continue;
                Add(new RectangleF(12 * S, ny, navW - 24 * S, 34 * S), null, delegate { page = idx; recording = null; scroll = 0; license = null; showNews = false; BuildItems(); Invalidate(); }, delegate(Graphics g, Item it, bool h)
                {
                    Theme t = T;
                    bool on = page == idx;
                    if (on || h) RoundFill(g, it.R, on ? Raised : t.Hover, 8);
                    Icons.Draw(g, PageIcons[idx], new RectangleF(it.R.X + 12 * S, it.R.Y, 18 * S, it.R.Height), 17 * S, on ? t.Accent : t.Muted, 2f);
                    Txt(g, L.T(PageNames[idx]), new RectangleF(it.R.X + 42 * S, it.R.Y, it.R.Width - 50 * S, it.R.Height), on ? t.Text : (t.IsLight ? ColorTranslator.FromHtml("#3F3F46") : ColorTranslator.FromHtml("#D4D4D8")), 14, on, StringAlignment.Near, false);
                    if (PageIds[idx] == "Over" && ov.PendingUpdate != null)
                        using (SolidBrush b = new SolidBrush(t.Accent)) g.FillEllipse(b, it.R.Right - 18 * S, it.R.Y + it.R.Height / 2 - 4 * S, 8 * S, 8 * S);   // er staat een nieuwe versie klaar
                    if (Locked && Array.IndexOf(ProPages, PageIds[idx]) >= 0) PaintLock(g, it.R.Right - 24 * S, it.R.Y + it.R.Height / 2);
                });
                ny += 36 * S;
                if (Array.IndexOf(GroupEnds, PageIds[idx]) >= 0) { navSeps.Add(ny + 3 * S); ny += 8 * S; }
            }
            navEnd = ny + navScroll;
            if (navScroll > MaxNavScroll + 0.5f) { navScroll = MaxNavScroll; BuildItems(); return; }
            contentX = navW + 30 * S; contentW = W0 - contentX - 30 * S; contentTop = 22 * S - scroll;
            fixedItems = items.Count; contentEnd = 0; buildingContent = true;
            try { BuildPage(); } finally { buildingContent = false; pagePro = sectionPro = null; }
            // na een andere pagina of grootte: niet verder scrollen dan de pagina lang is
            if (scroll > MaxScroll + 0.5f) { scroll = MaxScroll; BuildItems(); }
        }

        void BuildPage()
        {
            switch (PageIds[page])
            {
                case "Algemeen": BuildGeneral(); break;
                case "Uiterlijk": BuildLook(); break;
                case "Werkbalk": BuildBar(); break;
                case "Pen": BuildPen(); break;
                case "Tekst": BuildText(); break;
                case "Stempels": BuildStamps(); break;
                case "Bord": BuildBoard(); break;
                case "Opslaan": BuildSave(); break;
                case "Schermdelen": BuildShare(); break;
                case "Sneltoetsen": BuildKeys(); break;
                case "Hulp": BuildHelp(); break;
                case "Over": BuildAbout(); break;
                case "Gebruik": BuildUsage(); break;
            }
        }

        // ---- Algemeen
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        // In het Store-pakket regelt Windows het starten. Vragen kan even duren: naast het venster
        bool startsWithWindows, startAsked;
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (StorePackage.Active && startAsked) { startAsked = false; AskAutostart(); } }   // misschien net in Windows zelf veranderd
        void AskAutostart()
        {
            if (startAsked) return;
            startAsked = true;
            if (Viewing.On) return;   // kijken als een klant: hier verandert niets aan Windows
            StartWork(delegate { return StorePackage.StartsWithWindows(); }, null);
        }
        void SetAutostart(bool on)
        {
            startsWithWindows = on;
            if (Viewing.On) return;
            StartWork(delegate { return StorePackage.SetStartsWithWindows(on); }, delegate { if (on && !startsWithWindows) Notice(L.T("Zet NexusPen aan bij Windows-instellingen > Apps > Opstarten.")); });
        }
        void StartWork(Func<bool> ask, Action after)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                bool now = false;
                try { now = ask(); } catch (Exception ex) { Log.Error("Starten met Windows", ex); }
                try { BeginInvoke((MethodInvoker)delegate { startsWithWindows = now; if (IsDisposed) return; if (after != null) after(); Invalidate(); }); } catch { }
            });
        }

        static bool Autostart
        {
            get { try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(App.Name) != null; } catch { return false; } }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (value) k.SetValue(App.Name, "\"" + Application.ExecutablePath + "\" --opstarten");
                        else k.DeleteValue(App.Name, false);
                    }
                }
                catch (Exception ex) { Log.Error("Starten met Windows instellen", ex); }
            }
        }

        void BuildGeneral()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Algemeen"), null);
            y = Section(y, L.T("Taal"));
            float cw = (contentW - 2 * 8 * S) / 3, ch = 40 * S;
            for (int i = 0; i < L.Codes.Length; i++)
            {
                int idx = i;
                RectangleF r = new RectangleF(contentX + (i % 3) * (cw + 8 * S), y + (i / 3) * (ch + 8 * S), cw, ch);
                Add(r, null, delegate { c.Language = L.Codes[idx]; Changed(); Usage.Log("instelling", "taal", L.Codes[idx]); }, delegate(Graphics g, Item it, bool h)
                {
                    bool on = c.Language == L.Codes[idx];
                    RoundFill(g, it.R, on ? Raised : h ? T.Hover : Card, 9);
                    if (on) RoundLine(g, RectangleF.Inflate(it.R, -1 * S, -1 * S), T.Accent, 2, 9);
                    Txt(g, L.Names[idx], new RectangleF(it.R.X + 14 * S, it.R.Y, it.R.Width - 22 * S, it.R.Height), T.Text, TitlePx, true, StringAlignment.Near, false);
                });
            }
            y += (L.Codes.Length + 2) / 3 * (ch + 8 * S);
            y = Section(y, "Windows");
            if (StorePackage.Active) AskAutostart();
            y = Toggle(y, L.T("Starten met Windows"), null, delegate { return StorePackage.Active ? startsWithWindows : Autostart; }, delegate(bool v) { if (StorePackage.Active) SetAutostart(v); else Autostart = v; });
            y = Toggle(y, L.T("Tonen in de taakbalk"), null, delegate { return c.InTaakbalk; }, delegate(bool v) { c.InTaakbalk = v; });
            y = Toggle(y, L.T("Uitleg bij de knoppen"), null, delegate { return c.ShowTips; }, delegate(bool v) { c.ShowTips = v; });
            // naar een andere computer: een bestandje met je instellingen
            y = Section(y, L.T("Naar een andere computer")) + 4 * S;
            string[] names = { L.T("Instellingen exporteren"), L.T("Instellingen importeren"), L.T("Tekeningen en instellingen") }, icons = { "aftekenen", "map", "map" };
            Action[] run = { delegate { ExportSettings(); }, delegate { ImportSettings(); }, delegate { OpenFolder(StrokeStore.Dir); } };
            y = ButtonRow(y, names, icons, run) + 4 * S;
            y = Section(y, L.T("Terugzetten"));
            y = ResetRow(y, L.T("Alleen de werkbalk"), null, L.T("Knoppen terugzetten"), delegate
            {
                if (MessageBox.Show(this, L.T("De knoppen in de balk terugzetten naar de standaard? Je eigen volgorde en verborgen knoppen gaan dan verloren."), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                c.BarLayout = ""; c.ShortenAt = 0; Changed(); BuildItems(); Notice(L.T("De werkbalk heeft weer de standaardknoppen."));
            });
            y = ResetRow(y, L.T("Alle instellingen"), L.T("Thema, kleuren, sneltoetsen en de rest. Je tekeningen blijven staan."), L.T("Alles terugzetten"), ResetAll);
        }

        // Een paar knoppen naast elkaar; past er een niet meer, dan op een nieuwe regel
        float ButtonRow(float y, string[] names, string[] icons, Action[] run)
        {
            float bx = contentX;
            for (int i = 0; i < names.Length; i++)
            {
                if (bx > contentX && bx + Measure(names[i], 13, true) + 50 * S > contentX + contentW) { bx = contentX; y += 46 * S; }
                bx += Button(bx, y, names[i], icons[i], run[i], false) + 10 * S;
            }
            return y + 46 * S;
        }

        // De map waar iets bewaard wordt: openen, een andere kiezen, of terug naar de gewone map
        float FolderRow(float y, string dir, bool own, string backTip, Action open, Action choose, Action back)
        {
            Add(new RectangleF(contentX, y, contentW - 96 * S, 40 * S), L.T("Map openen"), open, delegate(Graphics g, Item it, bool h)
            {
                RoundFill(g, it.R, h ? Raised : Card, 9);
                Icons.Draw(g, "map", new RectangleF(it.R.X + 8 * S, it.R.Y, 24 * S, it.R.Height), 16 * S, T.Icon, 2f);
                Txt(g, dir, new RectangleF(it.R.X + 38 * S, it.R.Y, it.R.Width - 46 * S, it.R.Height), T.Text, 12, false, StringAlignment.Near, false);
            });
            Add(new RectangleF(contentX + contentW - 88 * S, y, 40 * S, 40 * S), L.T("Andere map kiezen"), choose, delegate(Graphics g, Item it, bool h)
            {
                RoundFill(g, it.R, h ? Raised : Field, 9);
                Icons.Draw(g, "pen", it.R, 16 * S, T.Icon, 2f);
            });
            Add(new RectangleF(contentX + contentW - 42 * S, y, 40 * S, 40 * S), backTip, back, delegate(Graphics g, Item it, bool h)
            {
                RoundFill(g, it.R, h ? Raised : Field, 9);
                Icons.Draw(g, "terugzetten", it.R, 16 * S, own ? T.Icon : T.Muted, 2f);
            });
            return y + 48 * S;
        }

        // ---- Uiterlijk
        void BuildLook()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Uiterlijk"), null);
            float tw = (contentW - 10 * S) / 2, th = (tw < 330 * S ? 60 : 48) * S;
            for (int i = 0; i < Theme.Order.Length; i++)
            {
                int idx = Theme.Order[i];
                RectangleF r = new RectangleF(contentX + (i % 2) * (tw + 10 * S), y + (i / 2) * (th + 6 * S), tw, th);
                Add(r, idx == Theme.Custom ? L.T("Klik om je eigen accentkleur te kiezen") : null, delegate
                {
                    if (idx != 0 && ov.NeedPro(L.T("Een ander uiterlijk"))) return;   // terug naar gewoon kan altijd
                    if (idx == Theme.Custom)
                        using (ColorDialog cd = new ColorDialog())
                        {
                            cd.Color = c.CustomAccent; cd.FullOpen = true;
                            if (cd.ShowDialog(this) != DialogResult.OK) return;
                            c.CustomAccent = cd.Color;
                        }
                    c.ThemeIndex = idx; Changed();
                }, PaintTheme(idx));
            }
            y += (Theme.Order.Length + 1) / 2 * (th + 6 * S) + 8 * S;
            // effect van de balk: dicht of glas, met een voorbeeldje op een bureaublad
            y = Section(y, L.T("Effect"));
            {
                string[] names = { "Dicht", "Mat glas", "Helder glas", "Mica" }; // vertaal
                float ew = (contentW - 3 * 10 * S) / 4, eh = 110 * S;
                for (int i = 0; i < 4; i++)
                {
                    int idx = i;
                    RectangleF r = new RectangleF(contentX + i * (ew + 10 * S), y, ew, eh);
                    Add(r, null, delegate { if (idx != 0 && ov.NeedPro(L.T("Een ander uiterlijk"))) return; bool was = c.GlassMode != 0; c.GlassMode = idx; Changed(); Usage.Log("instelling", "effect", names[idx]); if (was != (idx != 0)) { BuildItems(); Invalidate(); } }, delegate(Graphics g, Item it, bool h)
                    {
                        Theme t = T;
                        bool on = c.GlassMode == idx;
                        RoundFill(g, it.R, on ? Raised : h ? t.Hover : Card, 10);
                        if (on) RoundLine(g, RectangleF.Inflate(it.R, -1 * S, -1 * S), t.Accent, 2, 10);
                        PaintGlassPreview(g, new RectangleF(it.R.X + 8 * S, it.R.Y + 8 * S, it.R.Width - 16 * S, 70 * S), idx);
                        Txt(g, L.T(names[idx]), new RectangleF(it.R.X + 10 * S, it.R.Y + 82 * S, it.R.Width - 20 * S, 20 * S), t.Text, 13, true, StringAlignment.Near, false);
                        if (idx != 0 && Locked) PaintLock(g, it.R.Right - 16 * S, it.R.Y + 92 * S);
                    });
                }
                y += eh + 8 * S;
                if (c.GlassMode != 0)
                    y = Segments(y, L.T("Sterkte"), null, new string[] { L.T("Weinig"), L.T("Normaal"), L.T("Sterk"), L.T("Extra sterk") }, delegate { return c.GlassStrength; }, delegate(int i) { if (!ov.NeedPro(L.T("Een ander uiterlijk"))) c.GlassStrength = i; }, 0);
            }
            y = Section(y, L.T("Werkbalk"));
            y = Segments(y, L.T("Gekozen knop"), null, new string[] { L.T("Rustig"), L.T("Accentkleur") }, delegate { return c.ActiveStyle; }, delegate(int i) { c.ActiveStyle = i; });
            y = Segments(y, L.T("Doorzichtigheid"), null, new string[] { L.T("Dekkend"), "90%", "80%" }, delegate { return c.OpacityIndex; }, delegate(int i) { c.OpacityIndex = i; });
        }

        Action<Graphics, Item, bool> PaintTheme(int idx)
        {
            return delegate(Graphics g, Item it, bool h)
            {
                Theme cur = T;
                Theme t = idx == Theme.Custom ? CustomPreview() : Theme.All[idx];
                bool on = Cfg.ThemeIndex == idx;
                RoundFill(g, it.R, h && !on ? Raised : Card, 10);
                if (on) RoundLine(g, RectangleF.Inflate(it.R, -1 * S, -1 * S), t.Accent, 2, 10);
                // een klein stukje werkbalk: logo, gekozen knop in de accentkleur, en een paar echte icoontjes
                string[] ics = { "pen", "tekst", "gum" };
                float cell = 20 * S;
                RectangleF bar = new RectangleF(it.R.X + 10 * S, it.R.Y + (it.R.Height - 30 * S) / 2, 8 * S + cell * (2 + ics.Length) + 4 * S, 30 * S);
                RoundFill(g, bar, t.Bar, 8);
                using (Pen p = new Pen(t.Border, t.Thick ? 2 : 1)) using (GraphicsPath gp = Svg.RoundRect(bar, 8 * S)) g.DrawPath(p, gp);
                float bx = bar.X + 5 * S, by = bar.Y + (bar.Height - cell) / 2;
                Logo.Draw(g, new RectangleF(bx + 1 * S, by + 1 * S, cell - 2 * S, cell - 2 * S), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
                bx += cell + 2 * S;
                // zoals in de echte balk: rustig (ingedrukt) of in de accentkleur
                bool quiet = Cfg.ActiveStyle == 0 && !t.Thick;
                RectangleF sel = new RectangleF(bx, by, cell, cell);
                RoundFill(g, sel, quiet ? t.Pressed : t.Accent, 5);
                if (quiet) RoundLine(g, RectangleF.Inflate(sel, -0.5f * S, -0.5f * S), t.PressedEdge, 1, 5);
                Icons.Draw(g, "muis", sel, 13 * S, quiet ? t.Accent : t.OnAccent, 2f);
                bx += cell;
                foreach (string ic in ics) { Icons.Draw(g, ic, new RectangleF(bx, by, cell, cell), 13 * S, t.Icon, 2f); bx += cell; }
                float tx = bar.Right + 12 * S;
                Txt(g, L.T(t.Name), new RectangleF(tx, it.R.Y + 5 * S, it.R.Right - tx - 8 * S, 20 * S), cur.Text, 14, true, StringAlignment.Near, false);
                Txt(g, L.T(t.Desc), new RectangleF(tx, it.R.Y + 24 * S, it.R.Right - tx - 8 * S, it.R.Height - 28 * S), cur.Muted, 12, false, StringAlignment.Near, false);
                if (idx != 0 && Locked) PaintLock(g, it.R.Right - 18 * S, it.R.Y + 15 * S);
            };
        }

        // Voorbeeldje van een effect: een stukje bureaublad (een witte dia en een kleurige achtergrond) met de balk erover
        void PaintGlassPreview(Graphics g, RectangleF r, int mode)
        {
            Theme t = T;
            int w = Math.Max(8, (int)r.Width), h = Math.Max(8, (int)r.Height);
            using (Bitmap scene = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics sg = Graphics.FromImage(scene))
                {
                    sg.SmoothingMode = SmoothingMode.AntiAlias;
                    using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, w, h), ColorTranslator.FromHtml("#1D4ED8"), ColorTranslator.FromHtml("#7C3AED"), 30f)) sg.FillRectangle(lb, 0, 0, w, h);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(220, 249, 115, 22))) sg.FillEllipse(b, w * 0.72f, h * 0.45f, w * 0.45f, h * 0.9f);
                    using (SolidBrush b = new SolidBrush(Color.White)) sg.FillRectangle(b, w * 0.06f, h * 0.30f, w * 0.52f, h * 0.75f);
                    using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml("#111827"))) sg.FillRectangle(b, w * 0.12f, h * 0.62f, w * 0.30f, Math.Max(2, h * 0.07f));
                    using (Pen p = new Pen(Color.FromArgb(255, 255, 128, 0), Math.Max(1.5f, 2 * S))) sg.DrawEllipse(p, w * 0.10f, h * 0.55f, w * 0.36f, h * 0.22f);
                }
                GraphicsState st = g.Save();
                using (GraphicsPath clip = Svg.RoundRect(r, 8 * S)) g.SetClip(clip);
                g.DrawImage(scene, r);
                // de balk, half over de dia en half over de achtergrond
                RectangleF bar = new RectangleF(r.X + r.Width * 0.18f, r.Y + r.Height * 0.12f, r.Width * 0.72f, Math.Max(14 * S, r.Height * 0.36f));
                float rad = (Cfg.Square ? 3 : 7) * S;
                using (GraphicsPath bp = Svg.RoundRect(bar, rad))
                {
                    if (mode != 0)
                    {
                        // zoals de echte balk: wat erachter staat wazig (bij mica: het hele plaatje heel wazig, als bureaubladachtergrond)
                        // het voorbeeld is klein: het waas schaalt mee met een balk van ongeveer 48 punten hoog
                        float k = bar.Height / (48 * S);
                        int factor = Math.Max(1, (int)Math.Round(Glas.BlurFactor(mode, Cfg.GlassStrength, S) * k));
                        using (Bitmap soft = Glas.Blur(scene, factor, Glas.ColorBoost(mode, Cfg.GlassStrength)))
                        {
                            GraphicsState bs = g.Save();
                            g.SetClip(bp, CombineMode.Intersect);
                            using (ImageAttributes ia = new ImageAttributes())
                            {
                                ia.SetColorMatrix(Glas.Tone(mode, Cfg.GlassStrength, t.IsLight));
                                g.DrawImage(soft, new Rectangle((int)r.X, (int)r.Y, soft.Width, soft.Height), 0, 0, soft.Width, soft.Height, GraphicsUnit.Pixel, ia);
                            }
                            g.Restore(bs);
                        }
                    }
                    int a = mode == 0 ? 255 : BarForm.GlassAlpha(mode, Cfg.GlassStrength, t.IsLight);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(a, t.Bar))) g.FillPath(b, bp);
                    if (mode == 2)
                        using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(bar.X, bar.Y, bar.Width, bar.Height / 2 + 1), Color.FromArgb(t.IsLight ? 90 : 60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                        { GraphicsState bs = g.Save(); g.SetClip(bp, CombineMode.Intersect); g.FillRectangle(lb, bar.X, bar.Y, bar.Width, bar.Height / 2); g.Restore(bs); }
                    Color edge = mode == 0 ? t.Border : (t.IsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(mode == 2 ? 90 : 60, 255, 255, 255));
                    using (Pen p = new Pen(edge, 1)) g.DrawPath(p, bp);
                    // logo en een paar knoppen
                    float cell = bar.Height * 0.62f, cy = bar.Y + (bar.Height - cell) / 2, bx = bar.X + bar.Height * 0.2f;
                    using (GraphicsPath lp = Svg.RoundRect(new RectangleF(bx, cy, cell, cell), cell * 0.25f)) using (SolidBrush b = new SolidBrush(t.Accent)) g.FillPath(b, lp);
                    bx += cell + bar.Height * 0.25f;
                    foreach (string ic in new[] { "pen", "markeer", "tekst", "gum", "bord" })
                    {
                        if (bx + cell > bar.Right - 2 * S) break;
                        Icons.Draw(g, ic, new RectangleF(bx, cy, cell, cell), cell * 0.78f, t.Icon, 1.8f);
                        bx += cell + bar.Height * 0.12f;
                    }
                }
                g.Restore(st);
            }
        }

        Theme CustomPreview()
        {
            int keep = Cfg.ThemeIndex;
            Cfg.ThemeIndex = Theme.Custom;
            Theme t = Theme.Get(Cfg);
            Cfg.ThemeIndex = keep;
            return t;
        }

        // ---- Werkbalk: je balk zoals hij is, en de bak met wat er niet in staat. Aanpassen gaat altijd liggend:
        // een staande balk is te lang voor dit venster.
        void BuildBar()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Werkbalk"), null);
            y = Segments(y, L.T("Stand"), null, new string[] { L.T("Liggend"), L.T("Staand") }, delegate { return c.Vertical ? 1 : 0; }, delegate(int i) { if (ov.Bar != null) ov.Bar.Turn(i == 1); else c.Vertical = i == 1; });
            bool locked = Locked;
            string barPro = L.T("Werkbalk aanpassen");
            y = Section(y, L.T("Knoppen"), barPro);
            sectionPro = null;   // (slepen en klikken hebben hun eigen slot)
            List<string> layout = Toolbar.Layout(c);
            float cell = 46 * S, maxX = contentX + contentW - 12 * S, rowH = cell + 22 * S;
            // de maten van de echte balk (op jouw scherm, met jouw grootte); te breed voor deze pagina: dan iets kleiner
            float bw0 = c.SizeIndex == 0 ? 31 : c.SizeIndex == 2 ? 44 : 36, ts = ov.Bar != null ? ov.Bar.S : S;
            int total = 0; foreach (string k in layout) if (k != "|") total++;
            int limit = c.ShortenAt <= 0 || c.ShortenAt >= total ? total : c.ShortenAt;
            int quickCells = c.QuickStyle == 0 ? (Math.Max(1, c.QuickColors) + 3) / 4 : Math.Max(1, (int)Math.Ceiling(Math.Max(1, c.QuickColors) * 0.6f));
            bool moreAtAll = total < Toolbar.Catalog.Length;   // net als de echte balk
            { int pc = 0; foreach (string k in layout) { if (k == "|") continue; if (pc >= limit && k != "instellingen") moreAtAll = true; else pc++; } }
            Func<float, float> lengthOf = delegate(float sc)
            {
                float cellW = bw0 * sc + 2 * sc, sepW = 11 * sc, len = 6 * sc + (bw0 - 4) * sc + sepW;
                foreach (string k in layout) len += k == "|" ? sepW : cellW * (k == "snel" ? quickCells : 1);
                bool mid = layout.Contains("weg") || layout.Contains("afsluiten") || layout.Contains("instellingen");
                return len + (moreAtAll ? sepW * (mid ? 2 : 1) + cellW : 0) + 12 * sc + 6 * sc;
            };
            float natural = lengthOf(ts);
            if (natural > contentW - 24 * S) ts *= (contentW - 24 * S) / natural;
            float bw = bw0 * ts, gap = 2 * ts, sepLen = 11 * ts;
            RectangleF strip = new RectangleF(contentX + 8 * S, y + 8 * S, lengthOf(ts), bw + 8 * ts);
            Func<float, float, RectangleF> along = delegate(float pos, float len) { return new RectangleF(strip.X + pos, strip.Y + 4 * ts, len, bw); };
            // de ingekorte plek (het oranje randje): wat daarna komt staat achter de drie puntjes
            float pos0 = 6 * ts;
            RectangleF logoR = along(pos0, bw - 4 * ts); pos0 += bw - 4 * ts;
            RectangleF firstSep = along(pos0, sepLen); pos0 += sepLen;
            List<RectangleF> slots = new List<RectangleF>();
            bool[] cut = new bool[layout.Count];
            int placed = 0, firstCut = -1;
            RectangleF moreSep = RectangleF.Empty, moreSep2 = RectangleF.Empty, moreR = RectangleF.Empty;
            for (int i = 0; i < layout.Count; i++)
            {
                string k = layout[i];
                if (k == "|") { slots.Add(along(pos0, sepLen)); pos0 += sepLen; continue; }
                if (placed >= limit && k != "instellingen") { cut[i] = true; if (firstCut < 0) firstCut = i; }
                else
                {
                    // de drie puntjes staan, net als in de echte balk, voor Wegschuiven, Afsluiten en Instellingen
                    if (moreAtAll && moreR.IsEmpty && (k == "weg" || k == "afsluiten" || k == "instellingen"))
                    {
                        bool sepBefore = i > 0 && layout[i - 1] == "|";   // er staat al een streepje: niet nog een
                        if (!sepBefore) { moreSep = along(pos0, sepLen); pos0 += sepLen; }
                        moreR = along(pos0, bw); pos0 += bw + gap;
                        moreSep2 = along(pos0, sepLen); pos0 += sepLen;
                    }
                    placed++;
                }
                float len = bw * (k == "snel" ? quickCells : 1) + (k == "snel" ? gap * (quickCells - 1) : 0);
                slots.Add(along(pos0, len)); pos0 += len + gap;
            }
            if (moreAtAll && moreR.IsEmpty) { moreSep = along(pos0, sepLen); pos0 += sepLen; moreR = along(pos0, bw); pos0 += bw + gap; }
            RectangleF handleR = along(pos0, 12 * ts);
            barArea = RectangleF.Inflate(strip, 10 * S, 30 * S);
            barSlots = slots;
            float radius = (c.Square ? 6 : 14) * ts;   // zoals de echte balk
            float iconP = (c.SizeIndex == 0 ? 18 : c.SizeIndex == 2 ? 24 : 20) * ts, k0 = ts;
            // de balk zelf: achtergrond, logo, streepjes, de drie puntjes en het randje (zoals de echte)
            painters.Add(delegate(Graphics g)
            {
                Theme t = T;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(strip.X + 2 * S, strip.Y + 6 * S, strip.Width, strip.Height), radius)) g.FillPath(b, gp);
                using (SolidBrush b = new SolidBrush(t.Bar)) using (GraphicsPath gp = Svg.RoundRect(strip, radius)) g.FillPath(b, gp);
                using (Pen pn = new Pen(t.Border, Math.Max(1f, (t.Thick ? 2 : 1) * k0))) using (GraphicsPath gp = Svg.RoundRect(strip, radius)) g.DrawPath(pn, gp);
                float ls = (float)Math.Round(bw * 26f / 38f);
                Logo.Draw(g, new RectangleF(logoR.X + (logoR.Width - ls) / 2, logoR.Y + (logoR.Height - ls) / 2, ls, ls), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
                PaintBarSep(g, firstSep, k0);
                if (!moreR.IsEmpty)
                {
                    if (!moreSep.IsEmpty) PaintBarSep(g, moreSep, k0);
                    if (!moreSep2.IsEmpty) PaintBarSep(g, moreSep2, k0);
                    Icons.Draw(g, "puntjes", moreR, iconP, t.Icon, t.Thick ? 2.4f : 2f);
                }
                using (SolidBrush b = new SolidBrush(firstCut >= 0 ? t.Accent : t.Muted))
                    g.FillRectangle(b, handleR.X + (handleR.Width - 3 * k0) / 2, handleR.Y + handleR.Height * 0.25f, 3 * k0, handleR.Height * 0.5f);
            });
            for (int i = 0; i < layout.Count; i++)
            {
                int idx = i; string k = layout[i]; bool hidden = cut[i];
                Item it = Add(slots[i], Toolbar.NameOf(k), null, delegate(Graphics g, Item item, bool hv)
                {
                    PaintBarKey(g, item.R, k, hv, dragActive && dragFrom == idx, iconP, k0);
                    if (hidden) using (SolidBrush b = new SolidBrush(Color.FromArgb(160, T.Bar))) g.FillRectangle(b, item.R);   // achter de drie puntjes: lichter
                    if (locked && Pro.IsPro(k)) PaintLockBadge(g, RectangleF.Inflate(item.R, -4 * k0, -4 * k0), 12 * k0, T.Bar);
                    if (hv && !dragActive && !locked && k != "instellingen" && k != "|") PaintBadge(g, item.R, "kruis");
                });
                it.Key = "bar:" + idx + ":" + k;
            }
            if (firstCut >= 0)
            {
                // het oranje randje, op de plek waar de balk stopt
                RectangleF fc = slots[firstCut];
                Item edge = Add(new RectangleF(fc.X - 3 * S, fc.Y - 2 * S, 3 * S, fc.Height + 4 * S), null, null, delegate(Graphics g, Item item, bool hv)
                {
                    using (SolidBrush b = new SolidBrush(T.Accent)) using (GraphicsPath gp = Svg.RoundRect(item.R, 1.5f * S)) g.FillPath(b, gp);
                });
                edge.Inert = true;
            }
            y = strip.Bottom + 22 * S;
            if (firstCut >= 0)
            {
                Button(contentX, y, L.T("Alles weer tonen"), "oogopen", delegate { if (ov.Bar != null) ov.Bar.ShowAllButtons(); BuildItems(); Invalidate(); }, false);
                y += 52 * S;
            }
            y = Section(y, L.T("Achter de drie puntjes"), barPro);
            sectionPro = null;
            List<string> tray = new List<string>();
            foreach (string k in Toolbar.Catalog) if (!layout.Contains(k)) tray.Add(k);
            tray.Add("|");
            float tx = contentX + 12 * S, ty = y + 10 * S;
            int trows = 1;
            foreach (string k in tray)
            {
                if (tx + 74 * S > maxX) { tx = contentX + 12 * S; ty += rowH; trows++; }
                string kk = k;
                Item it = Add(new RectangleF(tx + 14 * S, ty, cell, cell), Toolbar.NameOf(k), null, delegate(Graphics g, Item item, bool hv)
                {
                    PaintKey(g, item.R, kk, hv, false);
                    if (locked && Pro.IsPro(kk)) PaintLockBadge(g, RectangleF.Inflate(item.R, -5 * S, -5 * S), 15 * S, hv ? Raised : Field);
                    if (hv && !dragActive && !locked) PaintBadge(g, item.R, "plus");
                });
                it.Key = "tray:" + k;
                tx += 74 * S;
            }
            trayArea = new RectangleF(contentX, y, contentW, trows * rowH + 14 * S);
            RectangleF ta = trayArea;
            painters.Insert(0, delegate(Graphics g)
            {
                RoundFill(g, ta, T.IsLight ? ColorTranslator.FromHtml("#FAFAFA") : ColorTranslator.FromHtml("#101013"), 12);
                using (Pen p = new Pen(T.IsLight ? ColorTranslator.FromHtml("#D4D4D8") : ColorTranslator.FromHtml("#3F3F46"), 1.5f * S) { DashPattern = new float[] { 4, 3 } })
                using (GraphicsPath gp = Svg.RoundRect(ta, 12 * S)) g.DrawPath(p, gp);
            });
            y += trayArea.Height + 6 * S;
            y = Section(y, L.T("Vorm"));
            y = Segments(y, L.T("Grootte van de knoppen"), null, new string[] { L.T("Klein"), L.T("Normaal"), L.T("Groot") }, delegate { return c.SizeIndex; }, delegate(int i) { c.SizeIndex = i; BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) { BuildItems(); Invalidate(); } }); });   // na het aanpassen van de echte balk
            {
                float bx = contentX;
                bx += Button(bx, y + 4 * S, L.T("Grootte aanpassen"), "groter", delegate { if (ov.Bar != null) ov.Bar.StartSizing(); }, false) + 8 * S;
                if (Math.Abs(c.BarZoom - 1f) > 0.01f) Button(bx, y + 4 * S, L.T("Terug naar normaal"), "terugzetten", delegate { if (ov.Bar != null) ov.Bar.ResetBarZoom(); BuildItems(); Invalidate(); }, false);
                y += 50 * S;
            }
            y = Segments(y, L.T("Hoeken"), null, new string[] { L.T("Rond"), L.T("Strak") }, delegate { return c.Square ? 1 : 0; }, delegate(int i) { c.Square = i == 1; BuildItems(); });
            y = Toggle(y, L.T("Werkbalk en logo vervagen als je muis weggaat"), null, delegate { return c.FadeBar; }, delegate(bool v) { c.FadeBar = v; });
        }

        // een streepje in de balk (zoals in de echte balk)
        void PaintBarSep(Graphics g, RectangleF r, float k)
        {
            using (SolidBrush b = new SolidBrush(T.Sep)) g.FillRectangle(b, r.X + r.Width / 2, r.Y + r.Height / 2 - 11 * k, Math.Max(1, k), 22 * k);
        }

        // een knop zoals in de echte balk (geen vakje en geen naam: de naam zie je als je je muis erop houdt)
        void PaintBarKey(Graphics g, RectangleF r, string k, bool hv, bool ghost, float iconPx, float kk)
        {
            Theme t = T;
            if (k == "|")
            {
                if (ghost) return;
                using (SolidBrush b = new SolidBrush(hv ? t.Accent : t.Sep))
                    g.FillRectangle(b, r.X + r.Width / 2 - (hv ? 1 : 0.5f) * kk, r.Y + r.Height / 2 - 11 * kk, Math.Max(1, (hv ? 2 : 1) * kk), 22 * kk);
                return;
            }
            RectangleF hl = RectangleF.Inflate(r, -2 * kk, -1 * kk);
            if (ghost) { using (Pen p = new Pen(t.Accent, 1.5f * S) { DashPattern = new float[] { 3, 3 } }) using (GraphicsPath gp = Svg.RoundRect(hl, 7 * kk)) g.DrawPath(p, gp); return; }
            if (hv) using (SolidBrush b = new SolidBrush(t.Hover)) using (GraphicsPath gp = Svg.RoundRect(hl, 7 * kk)) g.FillPath(b, gp);
            if (k == "kleur") { float d = iconPx * 0.9f; using (SolidBrush b = new SolidBrush(ov.CurrentColor)) g.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d); }
            else if (Toolbar.IsQuickColor(k)) QuickDots(g, new PointF(r.X + r.Width / 2, r.Y + r.Height / 2), iconPx * 0.36f);
            else Icons.Draw(g, Toolbar.IconOf(k), r, iconPx, t.Icon, t.Thick ? 2.4f : 2f);
        }

        // de naam onder een knop op de Werkbalk-pagina (het vlakje onder het icoontje)
        Item labelHover;
        Item KeyLabelAt(Point p)
        {
            if (p.X <= 236 * S || (scroll > 1 && p.Y < 60 * S)) return null;   // zijbalk en vaste kop: daar staan geen namen
            foreach (Item it in items)
                if (it.Key != null && it.Key.StartsWith("tray:") && !it.Key.EndsWith(":|"))
                    if (new RectangleF(it.R.X - 9 * S, it.R.Bottom, it.R.Width + 18 * S, 20 * S).Contains(p)) return it;   // precies waar de naam staat
            return null;
        }

        // klein rondje rechtsboven op een knop: kruisje (weghalen) of plusje (erbij)
        RectangleF KeyBadge(RectangleF r)
        {
            float d = Math.Min(18 * S, Math.Max(9 * S, Math.Min(r.Width, r.Height) * 0.38f));
            float o = d * 0.28f;
            return new RectangleF(r.Right - d + o, r.Y - o, d, d);
        }

        void PaintBadge(Graphics g, RectangleF r, string icon)
        {
            RectangleF b = KeyBadge(r);
            Color bg = icon == "plus" ? T.Accent : (T.IsLight ? Color.FromArgb(240, 60, 60, 66) : Color.FromArgb(240, 228, 228, 231));
            Color fg = icon == "plus" ? T.OnAccent : (T.IsLight ? Color.White : ColorTranslator.FromHtml("#18181B"));
            using (SolidBrush br = new SolidBrush(bg)) g.FillEllipse(br, b);
            Icons.Draw(g, icon, b, b.Width * 0.6f, fg, 2.4f);
        }

        // Een knop uit de bak met een klik achteraan in je balk zetten (voor Instellingen)
        void AddKeyToBar(string k)
        {
            List<string> layout = Toolbar.Layout(Cfg);
            int at = layout.IndexOf("instellingen");
            if (k == "|")
            {
                int pos = at < 0 ? layout.Count : at;
                if (pos == 0 || layout[pos - 1] == "|") return;   // daar staat al een streep
                layout.Insert(pos, "|");
            }
            else if (!layout.Contains(k)) { if (at < 0) layout.Add(k); else layout.Insert(at, k); }
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            Cfg.BarLayout = Toolbar.LayoutString(layout);
            Usage.Log("instelling", "erbij", k);
            Changed(); BuildItems(); Invalidate();
        }

        void RemoveKeyFromBar(int idx)
        {
            List<string> layout = Toolbar.Layout(Cfg);
            if (idx < 0 || idx >= layout.Count || layout[idx] == "instellingen") return;
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            Usage.Log("instelling", "verberg", layout[idx]);
            layout.RemoveAt(idx);
            List<string> clean = new List<string>();
            foreach (string k in layout) { if (k == "|" && (clean.Count == 0 || clean[clean.Count - 1] == "|")) continue; clean.Add(k); }
            while (clean.Count > 0 && clean[clean.Count - 1] == "|") clean.RemoveAt(clean.Count - 1);
            Cfg.BarLayout = Toolbar.LayoutString(clean);
            Changed(); BuildItems(); Invalidate();
        }

        void PaintKey(Graphics g, RectangleF r, string k, bool hv, bool ghost)
        {
            Theme t = T;
            if (k == "|")
            {
                using (SolidBrush b = new SolidBrush(hv ? t.Accent : t.Muted)) g.FillRectangle(b, r.X + r.Width / 2 - 1 * S, r.Y + 8 * S, 2 * S, r.Height - 16 * S);
                return;
            }
            if (ghost) { using (Pen p = new Pen(t.Accent, 1.5f * S) { DashPattern = new float[] { 3, 3 } }) using (GraphicsPath gp = Svg.RoundRect(r, 10 * S)) g.DrawPath(p, gp); return; }
            RoundFill(g, r, hv ? Raised : Field, 10);
            if (k == "kleur") using (SolidBrush b = new SolidBrush(ov.CurrentColor)) g.FillEllipse(b, r.X + r.Width / 2 - 9 * S, r.Y + r.Height / 2 - 9 * S, 18 * S, 18 * S);
            else if (Toolbar.IsQuickColor(k)) QuickDots(g, new PointF(r.X + r.Width / 2, r.Y + r.Height / 2), 7 * S);
            else Icons.Draw(g, Toolbar.IconOf(k), r, 21 * S, t.Icon, 2f);
            Txt(g, k == "afsluiten" ? L.T("Afsluiten") : Toolbar.NameOf(k), new RectangleF(r.X - 13 * S, r.Bottom + 2 * S, r.Width + 26 * S, 16 * S), t.Muted, 10, false, StringAlignment.Center, false);
        }

        int InsertIndex(Point p)
        {
            if (!barArea.Contains(p)) return -1;
            for (int i = 0; i < barSlots.Count; i++)
            {
                RectangleF r = barSlots[i];
                if (p.X < r.X + r.Width / 2) return i;
            }
            return barSlots.Count;
        }

        void DropKey(Point p)
        {
            if (scroll > 1 && p.Y < 60 * S) return;   // losgelaten op de vaste kop: niets doen
            List<string> layout = Toolbar.Layout(Cfg);
            int ins = InsertIndex(p);
            if (dragFrom >= 0)
            {
                if (ins < 0 && trayArea.Contains(p) && dragKey == "instellingen") { Notice(L.T("Instellingen blijft altijd in de balk.")); return; }
                if (ins < 0 && trayArea.Contains(p)) { layout.RemoveAt(dragFrom); Usage.Log("instelling", "verberg", dragKey); }
                else if (ins >= 0) { layout.RemoveAt(dragFrom); if (ins > dragFrom) ins--; layout.Insert(ins, dragKey); }
                else return;
            }
            else if (ins >= 0) { layout.Insert(ins, dragKey); Usage.Log("instelling", "erbij", dragKey); }
            else return;
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            // geen dubbele of losse strepen
            List<string> clean = new List<string>();
            foreach (string k in layout)
            {
                if (k == "|" && (clean.Count == 0 || clean[clean.Count - 1] == "|")) continue;
                clean.Add(k);
            }
            while (clean.Count > 0 && clean[clean.Count - 1] == "|") clean.RemoveAt(clean.Count - 1);
            Cfg.BarLayout = Toolbar.LayoutString(clean);   // inkorten blijft staan, net als bij verbergen met rechtsklik
            Changed();
            BuildItems();
        }

        // ---- Pen en kleuren
        void BuildPen()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Pen en kleuren"), null);
            y = Section(y, L.T("Kleuren"));
            // gratis: beide sets zijn te bekijken, vijf kleuren zijn te gebruiken en de rest heeft een slotje
            bool locked = Locked;
            y = Segments(y, L.T("Kleurenset"), null, new string[] { L.T("Fel"), L.T("Zacht") }, delegate { return locked ? lookSet : ov.PaletteIndex; }, delegate(int i) { if (locked) lookSet = i; else ov.SetPalette(i); BuildItems(); });
            // je eigen kleurenlijst: klik = kiezen, dan met de knoppen eronder verplaatsen of weghalen
            float sx = contentX + 10 * S, cell = 40 * S;
            int perRow = Math.Max(8, (int)((contentW - 20 * S) / cell));
            // klik = kiezen, slepen = verplaatsen, kruisje (als je erop staat) = weghalen, plusje = erbij
            int set = locked ? lookSet : ov.PaletteIndex;
            Color[] cols = locked ? Palette.Sets[set] : ov.Colors;
            colorSlots.Clear();
            int total = cols.Length + (locked ? 1 : 2);   // plus de knoppen "erbij" en "standaard"
            for (int i = 0; i < cols.Length; i++)
            {
                int idx = i;
                Color col = cols[i];
                bool shut = locked && !Pro.IsFreeColor(set, i);
                RectangleF r = new RectangleF(sx + (i % perRow) * cell, y + 6 * S + (i / perRow) * cell, 34 * S, 34 * S);
                colorSlots.Add(r);
                Item sw = Add(r, Palette.NameOf(set, col), delegate { if (shut) { ov.NeedPro(L.T("Meer kleuren")); return; } ov.ChooseColorQuietly(idx); Invalidate(); }, delegate(Graphics g, Item it, bool h)
                {
                    if (dragActive && dragKey == "col" && dragFrom == idx) { using (Pen p = new Pen(T.Muted, 1.2f * S) { DashPattern = new float[] { 2, 2 } }) g.DrawEllipse(p, RectangleF.Inflate(it.R, -4 * S, -4 * S)); return; }
                    if (ov.ColorIndex == idx && !shut && set == ov.PaletteIndex) using (SolidBrush b = new SolidBrush(T.Accent)) g.FillEllipse(b, it.R);
                    using (SolidBrush b = new SolidBrush(col)) g.FillEllipse(b, RectangleF.Inflate(it.R, -4 * S, -4 * S));
                    using (Pen p = new Pen(Color.FromArgb(90, 128, 128, 128), 1)) g.DrawEllipse(p, RectangleF.Inflate(it.R, -4 * S, -4 * S));
                    if (shut) PaintLockBadge(g, RectangleF.Inflate(it.R, -3 * S, -3 * S), 14 * S, T.Bar);
                    if (h && !dragActive && !locked && cols.Length > 1)
                    {
                        // klein kruisje rechtsboven: weghalen
                        RectangleF x = ColorBadge(it.R);
                        using (SolidBrush b = new SolidBrush(T.IsLight ? Color.FromArgb(240, 60, 60, 66) : Color.FromArgb(240, 228, 228, 231))) g.FillEllipse(b, x);
                        Icons.Draw(g, "kruis", x, 10 * S, T.IsLight ? Color.White : ColorTranslator.FromHtml("#18181B"), 2.4f);
                    }
                });
                if (!locked) sw.Key = "col:" + i;
            }
            int n = cols.Length;
            RectangleF addR = new RectangleF(sx + (n % perRow) * cell, y + 6 * S + (n / perRow) * cell, 34 * S, 34 * S);
            Add(addR, L.T("Kleur toevoegen"), delegate { AddColor(); }, delegate(Graphics g, Item it, bool h)
            {
                RectangleF c0 = RectangleF.Inflate(it.R, -4 * S, -4 * S);
                if (h) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillEllipse(b, c0);
                using (Pen p = new Pen(T.Muted, 1.2f * S) { DashPattern = new float[] { 2, 2 } }) g.DrawEllipse(p, c0);
                Icons.Draw(g, "plus", c0, 14 * S, T.Muted, 2.2f);
                if (locked) PaintLockBadge(g, RectangleF.Inflate(it.R, -3 * S, -3 * S), 14 * S, T.Bar);
            });
            n++;
            if (!locked)
            {
            RectangleF resetR = new RectangleF(sx + (n % perRow) * cell, y + 6 * S + (n / perRow) * cell, 34 * S, 34 * S);
            Add(resetR, L.T("Standaardkleuren terugzetten"), delegate { ResetColors(); }, delegate(Graphics g, Item it, bool h)
            {
                RectangleF c0 = RectangleF.Inflate(it.R, -4 * S, -4 * S);
                if (h) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillEllipse(b, c0);
                Icons.Draw(g, "terugzetten", c0, 14 * S, T.Muted, 2f);
            });
            }
            y += ((total + perRow - 1) / perRow) * cell + 6 * S;
            // snelle kleuren in de werkbalk: de rondjes die er nu staan, met een plusje erachter (klik op een rondje = een minder)
            cols = ov.Colors;
            y = Section(y, L.T("In de werkbalk"), L.T("Werkbalk aanpassen"));
            {
                bool onBar = ov.Bar != null && ov.Bar.HasQuickColors;
                int qn = onBar ? Math.Min(c.QuickColors, cols.Length) : 0;
                for (int i = 0; i < qn; i++)
                {
                    Color col = cols[i];
                    RectangleF r = new RectangleF(sx + i * cell, y + 6 * S, 34 * S, 34 * S);
                    bool last = i == qn - 1;   // de snelle kleuren zijn je eerste kleuren: alleen de laatste kan eraf
                    Add(r, Palette.NameOf(ov.PaletteIndex, col), last ? (Action)delegate { if (ov.Bar != null) ov.Bar.SetQuickColors(qn - 1); BuildItems(); Invalidate(); } : null, delegate(Graphics g, Item it, bool h)
                    {
                        RectangleF c0 = RectangleF.Inflate(it.R, -7 * S, -7 * S);
                        using (SolidBrush b = new SolidBrush(col)) g.FillEllipse(b, c0);
                        using (Pen p = new Pen(Color.FromArgb(90, 128, 128, 128), 1)) g.DrawEllipse(p, c0);
                        if (h && last)
                        {
                            RectangleF x = ColorBadge(it.R);
                            using (SolidBrush b = new SolidBrush(T.IsLight ? Color.FromArgb(240, 60, 60, 66) : Color.FromArgb(240, 228, 228, 231))) g.FillEllipse(b, x);
                            Icons.Draw(g, "kruis", x, 10 * S, T.IsLight ? Color.White : ColorTranslator.FromHtml("#18181B"), 2.4f);
                        }
                    });
                }
                if (qn < Settings.MaxQuickColors && qn < cols.Length)
                {
                    RectangleF pr = new RectangleF(sx + qn * cell, y + 6 * S, 34 * S, 34 * S);
                    Add(pr, L.T("Een kleur erbij"), delegate { if (ov.Bar != null) ov.Bar.SetQuickColors(qn + 1); BuildItems(); Invalidate(); }, delegate(Graphics g, Item it, bool h)
                    {
                        RectangleF c0 = RectangleF.Inflate(it.R, -4 * S, -4 * S);
                        if (h) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillEllipse(b, c0);
                        using (Pen p = new Pen(T.Muted, 1.2f * S) { DashPattern = new float[] { 2, 2 } }) g.DrawEllipse(p, c0);
                        Icons.Draw(g, "plus", c0, 14 * S, T.Muted, 2.2f);
                    });
                }
                y += cell + 10 * S;
                if (qn > 0)
                    y = Segments(y, L.T("Vorm"), null, new string[] { L.T("Vierkant"), L.T("Op een rij") }, delegate { return c.QuickStyle; }, delegate(int i) { c.QuickStyle = i; });
            }
            Mark(y);
            y = Section(y, L.T("Pen"));
            y = Toggle(y, L.T("Muiswiel en touchpad veranderen de dikte"), null, delegate { return c.WheelWidth; }, delegate(bool v) { c.WheelWidth = v; });
            y = Toggle(y, L.T("Elk gereedschap onthoudt zijn eigen dikte"), null, delegate { return c.PerToolWidth; }, delegate(bool v) { c.PerToolWidth = v; });
            y = Segments(y, L.T("Soort pen"), null, new string[] { L.T("Gewone pen"), L.T("Kalligrafiepen"), L.T("Krijt") },
                delegate { return c.Chalk ? 2 : c.PenStyle == 1 ? 1 : 0; }, delegate(int i) { if (i > 0 && ov.NeedPro(Toolbar.NameOf(i == 2 ? "krijt" : "kalligrafie"))) return; c.Chalk = i == 2; c.PenStyle = i == 1 ? 1 : 0; }, 1);
            y = Toggle(y, L.T("Vloeiende lijn (rustiger hand)"), null, delegate { return c.Smooth; }, delegate(bool v) { c.Smooth = v; });
            y = Toggle(y, L.T("Drukgevoeligheid (tabletpen)"), null, delegate { return c.Pressure; }, delegate(bool v) { c.Pressure = v; });
            // voorbeeld: dezelfde lijn gewoon, met de kalligrafiepen en als krijt, op een bord
            float py = y + 6 * S, ph = 64 * S;
            Later(delegate(Graphics g)
            {
                Theme t = T;
                RectangleF box = new RectangleF(contentX, py, contentW, ph);
                using (SolidBrush b = new SolidBrush(Overlay.ChalkGreen)) using (GraphicsPath gp = Svg.RoundRect(box, 10 * S)) g.FillPath(b, gp);
                float half = box.Width / 3;   // drie stukken: gewoon, kalligrafie en krijt
                for (int side = 0; side < 3; side++)
                {
                    float x0 = box.X + side * half + 20 * S, x1 = box.X + (side + 1) * half - 100 * S;
                    Stroke st = new Stroke(); st.Tool = Tool.Pen; st.Width = 5 * S; st.Color = Color.White;
                    if (side == 1) st.Style |= Stroke.Callig;
                    if (side == 2) st.Style |= Stroke.Chalk;
                    for (int i = 0; i <= 40; i++)
                    {
                        float f = i / 40f;
                        st.Pts.Add(new PointF(x0 + (x1 - x0) * f, box.Y + ph / 2 + (float)Math.Sin(f * Math.PI * 2.4) * 12 * S));
                    }
                    GraphicsState gs = g.Save();
                    Render.Setup(g); Render.Draw(g, st, 1f);
                    g.Restore(gs);
                    Txt(g, side == 0 ? L.T("Gewoon") : side == 1 ? L.T("Kalligrafie") : L.T("Krijt"), new RectangleF(x1 + 10 * S, box.Y, box.X + (side + 1) * half - x1 - 14 * S, ph), Color.FromArgb(220, 255, 255, 255), 12, true, StringAlignment.Near, false, Overlay.ChalkGreen);
                }
            });
            Mark(py + ph);
            y = py + ph + 10 * S;
            y = Toggle(y, L.T("Vervagen"), null, delegate { return c.Fade; }, delegate(bool v) { if (v && ov.NeedPro(L.T("Vervagen"))) return; c.Fade = v; BuildItems(); }, true);
            if (c.Fade) y = Segments(y, L.T("Hoe lang blijft het staan?"), null, new string[] { "3 s", "5 s", "7 s", "12 s" }, delegate { return Array.IndexOf(Settings.FadeChoices, c.FadeSeconds); }, delegate(int i) { c.FadeSeconds = Settings.FadeChoices[i]; });
            {
                // hoe lang de laserlijn te zien is: in seconden, of blijven staan tot je een nieuwe lijn trekt
                string[] ls = new string[Settings.LaserChoices.Length + 1];
                for (int i = 0; i < Settings.LaserChoices.Length; i++) ls[i] = Settings.LaserChoices[i] + " s";
                ls[ls.Length - 1] = L.T("Blijft");
                y = Section(y, L.T("Laserpen"), Toolbar.NameOf("laser"));
                y = Segments(y, L.T("Laserpen zichtbaar"), null, ls,
                    delegate { if (c.LaserMode == 2) return ls.Length - 1; for (int i = 0; i < Settings.LaserChoices.Length; i++) if (Math.Abs(Settings.LaserChoices[i] - c.LaserSeconds) < 0.05f) return i; return -1; },
                    delegate(int i) { if (i == ls.Length - 1) c.LaserMode = 2; else { c.LaserMode = 0; c.LaserSeconds = Settings.LaserChoices[i]; } });
            }
        }

        // ---- je eigen kleurenlijst aanpassen (voor de set die nu aan staat: fel of zacht)
        List<RectangleF> colorSlots = new List<RectangleF>();
        int lookSet;   // gratis versie: welke set je bekijkt (Zacht hoort bij Pro)
        RectangleF ColorBadge(RectangleF r) { float d = 14 * S; return new RectangleF(r.Right - d + 5 * S, r.Y - 5 * S, d, d); }

        // Waar komt een gesleepte kleur terecht? (de plek waar je hem loslaat)
        int ColorInsertIndex(Point p)
        {
            for (int i = 0; i < colorSlots.Count; i++)
            {
                RectangleF r = colorSlots[i];
                if (p.Y >= r.Y - 6 * S && p.Y <= r.Bottom + 6 * S && p.X < r.X + r.Width / 2) return i;
            }
            for (int i = colorSlots.Count - 1; i >= 0; i--) if (p.Y >= colorSlots[i].Y - 6 * S) return i + 1;
            return 0;
        }

        void DropColor(Point p)
        {
            if (scroll > 1 && p.Y < 60 * S) return;   // losgelaten op de vaste kop: niets doen
            List<Color> list = OwnColors();
            if (dragFrom < 0 || dragFrom >= list.Count) return;
            int ins = ColorInsertIndex(p);
            Color c = list[dragFrom];
            list.RemoveAt(dragFrom);
            if (ins > dragFrom) ins--;
            ins = Math.Max(0, Math.Min(list.Count, ins));
            list.Insert(ins, c);
            SaveColors(list, ins);
        }

        void RemoveColorAt(int i)
        {
            List<Color> list = OwnColors();
            if (list.Count <= 1 || i < 0 || i >= list.Count) return;
            list.RemoveAt(i);
            SaveColors(list, Math.Min(ov.ColorIndex > i ? ov.ColorIndex - 1 : ov.ColorIndex, list.Count - 1));
        }
        List<Color> OwnColors() { return new List<Color>(ov.Colors); }

        void SaveColors(List<Color> list, int select)
        {
            if (ov.NeedPro(L.T("Eigen kleuren"))) return;   // (gratis zie je alleen de vijf vaste kleuren: je eigen lijst blijft bewaard)
            string text = Palette.ToText(list);
            if (text == Palette.ToText(Palette.Sets[ov.PaletteIndex])) text = "";   // weer gelijk aan de standaard
            if (ov.PaletteIndex == 0) Cfg.ColorsFel = text; else Cfg.ColorsZacht = text;
            ov.ChooseColorQuietly(Math.Max(0, Math.Min(list.Count - 1, select)));
            Changed();
            BuildItems(); Invalidate();
        }

        void AddColor()
        {
            if (ov.NeedPro(L.T("Eigen kleuren"))) return;
            List<Color> list = OwnColors();
            if (list.Count >= Palette.MaxColors) { Notice(L.F("Hoogstens {0} kleuren.", Palette.MaxColors)); return; }
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true; cd.Color = ov.CurrentColor;
                if (cd.ShowDialog(this) != DialogResult.OK) return;
                Color c = Color.FromArgb(255, cd.Color);
                foreach (Color k in list) if (k.ToArgb() == c.ToArgb()) { Notice(L.T("Deze kleur staat er al.")); return; }
                list.Add(c);
                SaveColors(list, list.Count - 1);
            }
        }

        void ResetColors()
        {
            if (ov.NeedPro(L.T("Eigen kleuren"))) return;
            if (ov.PaletteIndex == 0) Cfg.ColorsFel = ""; else Cfg.ColorsZacht = "";
            ov.ChooseColorQuietly(2);
            Changed();
            BuildItems(); Invalidate();
        }

        // ---- Tekst
        void BuildText()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Tekst"), null, Toolbar.NameOf("tekst"));
            y = Section(y, L.T("Lettertype"));
            float cw = (contentW - 20 * S) / 3, ch = 98 * S;
            int shown = 0;
            for (int i = 0; i < FontChoices.Length; i++)
            {
                int idx = i;
                string fn = FontChoices[i];
                if (fn != "Segoe UI" && !Fonts.Has(fn)) continue;   // lettertype kon niet geladen worden: niet aanbieden
                int pos = shown++;
                RectangleF r = new RectangleF(contentX + (pos % 3) * (cw + 10 * S), y + (pos / 3) * (ch + 10 * S), cw, ch);
                Add(r, null, delegate { c.FontName = fn; Changed(); }, delegate(Graphics g, Item it, bool h)
                {
                    Theme t = T;
                    bool on = Render.FontOrDefault(c.FontName) == fn || (fn == "Segoe UI" && string.IsNullOrEmpty(c.FontName));
                    RoundFill(g, it.R, on ? Raised : h ? t.Hover : Card, 10);
                    if (on) RoundLine(g, RectangleF.Inflate(it.R, -1 * S, -1 * S), t.Accent, 2, 10);
                    Txt(g, fn + (fn == "Andika" ? "  ·  " + L.T("Aanbevolen") : ""), new RectangleF(it.R.X + 12 * S, it.R.Y + 8 * S, it.R.Width - 20 * S, 18 * S), t.Text, 13, true, StringAlignment.Near, false);
                    Txt(g, L.T(FontDescs[idx]), new RectangleF(it.R.X + 12 * S, it.R.Y + 26 * S, it.R.Width - 20 * S, 31 * S), t.Muted, 11, false, StringAlignment.Near, false);
                    // de voorbeeldzin past altijd in het kaartje (bij een smal venster iets kleiner)
                    string sample = L.T("Ik ga met de trein.");
                    float fs = 20 * S;
                    using (Font f0 = Fonts.Make(fn, fs, FontStyle.Bold)) { float tw = g.MeasureString(sample, f0).Width; if (tw > it.R.Width - 20 * S) fs = Math.Max(10 * S, fs * (it.R.Width - 20 * S) / tw); }
                    GraphicsState cs0 = g.Save(); g.IntersectClip(it.R);
                    using (Font f = Fonts.Make(fn, fs, FontStyle.Bold)) using (SolidBrush b = new SolidBrush(t.Text))
                        g.DrawString(sample, f, b, it.R.X + 10 * S, it.R.Y + 60 * S + (20 * S - fs) * 0.6f);
                    g.Restore(cs0);
                });
            }
            y += ((shown + 2) / 3) * (ch + 10 * S) + 10 * S;
            y = Toggle(y, L.T("Rand om tekst"), null, delegate { return c.TextOutline; }, delegate(bool v) { c.TextOutline = v; });
            y = Toggle(y, L.T("Rand om lijnen en vormen"), null, delegate { return c.LineOutline; }, delegate(bool v) { if (v && ov.NeedPro(L.T("Rand om lijnen en vormen"))) return; c.LineOutline = v; });
            y = Segments(y, L.T("Dikte van de rand"), null, new string[] { L.T("Dun"), L.T("Middel"), L.T("Dik") }, delegate { return c.OutlineWidth; }, delegate(int i) { c.OutlineWidth = i; });
            y = Segments(y, L.T("Randkleur"), null, new string[] { L.T("Zwart"), L.T("Wit"), L.T("Automatisch") }, delegate { return c.OutlineColor; }, delegate(int i) { c.OutlineColor = i; });
            y = Segments(y, L.T("Standaardgrootte"), null, new string[] { "24", "36", "48", "64" }, delegate { int[] v = { 24, 36, 48, 64 }; int b = 1; for (int i = 0; i < 4; i++) if (Math.Abs(v[i] - c.TextSize) < 1) b = i; return b; },
                delegate(int i) { int[] v = { 24, 36, 48, 64 }; c.TextSize = v[i]; });
            // voorbeeld met een vaste hoogte: dan telt het mee voor scrollen en valt het nooit onder de rand
            RectangleF prev = new RectangleF(contentX, y + 10 * S, contentW, 110 * S);
            Later(delegate(Graphics g) { PaintPreview(g, prev); });
            Mark(prev.Bottom);
        }

        // Voorbeeld op drie achtergronden, in het gekozen lettertype en met de gekozen rand
        void PaintPreview(Graphics g, RectangleF r)
        {
            Color[] bgs = { Color.White, Overlay.ChalkGreen, ColorTranslator.FromHtml("#E8590C") };
            Color[] fills = { ColorTranslator.FromHtml("#FACC15"), Color.White, Color.White };
            float w = r.Width / 3;
            GraphicsState st = g.Save();
            using (GraphicsPath gp = Svg.RoundRect(r, 10 * S)) g.SetClip(gp);
            for (int i = 0; i < 3; i++)
            {
                RectangleF cell = new RectangleF(r.X + i * w, r.Y, w, r.Height);
                using (SolidBrush b = new SolidBrush(bgs[i])) g.FillRectangle(b, cell);
                Stroke s = new Stroke();
                s.Tool = Tool.Text; s.Text = L.T("Goed zo!"); s.FontSize = Math.Min(34 * S, r.Height * 0.5f);
                s.Color = fills[i]; s.FontName = Cfg.FontName; s.Outline = Cfg.TextOutline; s.OutlineWidth = Cfg.OutlineWidth; s.OutlineColor = Cfg.OutlineColor;
                s.Pts.Add(PointF.Empty);
                RectangleF tb = Render.TextBounds(s);
                s.Pts[0] = new PointF(cell.X + (cell.Width - tb.Width) / 2, cell.Y + (cell.Height - tb.Height) / 2);
                Render.Setup(g);
                Render.Draw(g, s, 1);
            }
            g.Restore(st);
        }

        // ---- Stempels
        void BuildStamps()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Stempels"), null, Toolbar.NameOf("stempel"));
            int nk = Render.StampOrder.Length;
            float cw = (contentW - 10 * S * (nk - 1)) / nk, ch = 96 * S;
            for (int i = 0; i < nk; i++)
            {
                int idx = Render.StampOrder[i];
                RectangleF r = new RectangleF(contentX + i * (cw + 10 * S), y, cw, ch);
                Add(r, null, delegate { c.StampKind = idx; Changed(); }, delegate(Graphics g, Item it, bool h)
                {
                    Theme t = T;
                    bool on = c.StampKind == idx;
                    RoundFill(g, it.R, on ? Raised : h ? t.Hover : Card, 10);
                    if (on) RoundLine(g, RectangleF.Inflate(it.R, -1 * S, -1 * S), t.Accent, 2, 10);
                    Stroke s = new Stroke(); s.Tool = Tool.Stamp; s.FontSize = 40 * S;
                    string kind = Render.StampKinds[idx];
                    s.Text = kind == "nummer" ? "#" + c.StampNext : kind; s.Color = Render.StampColor(kind);
                    s.Pts.Add(new PointF(it.R.X + it.R.Width / 2, it.R.Y + 38 * S));
                    Render.Setup(g); Render.Draw(g, s, 1);
                    Txt(g, L.T(Render.StampName(kind)), new RectangleF(it.R.X + 2 * S, it.R.Bottom - 34 * S, it.R.Width - 4 * S, 32 * S), t.Text, 13, true, StringAlignment.Center, false);
                });
            }
            y += ch + 16 * S;
            y = Segments(y, L.T("Grootte"), null, new string[] { "S", "M", "L" }, delegate { return c.StampPx > 0 ? -1 : c.StampSize; }, delegate(int i) { c.StampSize = i; c.StampPx = 0; });
            // volgende nummer: het getal zelf, en een knopje om weer bij 1 te beginnen
            float ny = y;
            Later(delegate(Graphics g)
            {
                Txt(g, L.T("Volgende nummer"), new RectangleF(contentX + 10 * S, ny + 16 * S, contentW - 140 * S, 20 * S), T.Text, 14, true, StringAlignment.Near, false);
                RectangleF nb = new RectangleF(contentX + contentW - 96 * S, ny + 10 * S, 34 * S, 34 * S);
                using (SolidBrush b = new SolidBrush(T.IsLight ? Color.Black : Color.White)) g.FillEllipse(b, nb);
                Txt(g, c.StampNext.ToString(), nb, T.IsLight ? Color.White : Color.Black, 13, true, StringAlignment.Center, false);
                using (SolidBrush b = new SolidBrush(T.Sep)) g.FillRectangle(b, contentX, ny + 54 * S, contentW, 1 * S);
            });
            Add(new RectangleF(contentX + contentW - 52 * S, ny + 10 * S, 34 * S, 34 * S), L.T("Weer bij 1 beginnen"), delegate { c.StampNext = 1; Changed(); BuildItems(); }, delegate(Graphics g, Item it, bool h)
            {
                RoundFill(g, it.R, h ? Raised : Field, 9);
                Icons.Draw(g, "terugzetten", it.R, 16 * S, T.Icon, 2f);
            });
            y += 56 * S;
        }

        // ---- Bord
        void BuildBoard()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Bord en hulpmiddelen"), null);
            y = Section(y, L.T("Bord"), Toolbar.NameOf("bord"));
            y = Segments(y, L.T("Achtergrond"), null, new string[] { L.T("Leeg"), L.T("Schrijflijnen"), L.T("Ruitjes"), L.T("Lijntjes") }, delegate { return c.BoardBg; }, delegate(int i) { c.BoardBg = i; });
            float[] zs = { 0.6f, 1f, 2f, 4f };
            y = Segments(y, L.T("Grootte van lijnen en ruitjes"), null, new string[] { L.T("Klein"), L.T("Normaal"), L.T("Groot"), L.T("Extra groot") },
                delegate { int b = -1; for (int i = 0; i < zs.Length; i++) if (Math.Abs(zs[i] - c.BoardZoom) < 0.05f) b = i; return b; }, delegate(int i) { c.BoardZoom = zs[i]; });
            y = Segments(y, L.T("De bordknop opent"), null, new string[] { L.T("Zoals de vorige keer"), L.T("Whiteboard"), L.T("Krijtbord"), L.T("Zwart bord") }, delegate { return c.BoardOpenAs; }, delegate(int i) { c.BoardOpenAs = i; });
            y = Toggle(y, L.T("Je tekening blijft staan als het bord aan of uit gaat"), null, delegate { return c.BoardShared; }, delegate(bool v) { ov.SetBoardShared(v); BuildItems(); Invalidate(); });
            if (!c.BoardShared)
                y = Segments(y, L.T("Wat er op het bord staat als je het sluit"), null, new string[] { L.T("Bewaren"), L.T("Wissen") }, delegate { return c.BoardClearOnClose ? 1 : 0; }, delegate(int i) { c.BoardClearOnClose = i == 1; });
            y = Section(y, L.T("Spotlicht en vergrootglas"), Toolbar.NameOf("focus"));
            y = Segments(y, L.T("Vorm van het spotlicht"), null, new string[] { L.T("Cirkel"), L.T("Rechthoek"), L.T("Vierkant") }, delegate { return c.FocusShape; }, delegate(int i) { c.FocusShape = i; });
            y = Toggle(y, L.T("Muisaanwijzer bij het vergrootglas"), null, delegate { return c.LoupeCursor; }, delegate(bool v) { c.LoupeCursor = v; });
            y = Section(y, L.T("Timer"), Toolbar.NameOf("timer"));
            string[] names = new string[TimerSound.Names.Length];
            for (int i = 0; i < names.Length; i++) names[i] = L.T(TimerSound.Names[i]);
            y = Segments(y, L.T("Geluid als de tijd om is"), null, names, delegate { return c.TimerSound; }, delegate(int i) { c.TimerSound = i; TimerSound.Play(i, true); });
            string[] reps = new string[TimerSound.RepeatNames.Length];
            for (int i = 0; i < reps.Length; i++) reps[i] = L.T(TimerSound.RepeatNames[i]);
            y = Segments(y, L.T("Hoe vaak"), null, reps, delegate { return c.TimerRepeat; }, delegate(int i) { c.TimerRepeat = i; });
            y = Toggle(y, L.T("Geen geluid"), null, delegate { return c.TimerMute; }, delegate(bool v) { c.TimerMute = v; if (v) TimerSound.Stop(); });
        }

        // ---- Sneltoetsen
        void BuildKeys()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Sneltoetsen"), null);
            y = Segments(y, L.T("Sneltoetsen voor gereedschap"), null,
                new string[] { Shortcuts.Show("Ctrl+Shift") + " + " + L.T("letter"), L.T("Alleen een letter"), L.T("Uit") }, delegate { return c.ShortcutMode; }, delegate(int i) { c.ShortcutMode = i; ov.ApplyKeyHook(); BuildItems(); });
            if (c.ShortcutMode == 0)
                y = Toggle(y, L.T("Ook in andere programma's"), L.T("Deze toetsen werken dan niet meer in dat programma zelf."), delegate { return c.ShortcutsEverywhere; }, delegate(bool v) { c.ShortcutsEverywhere = v; });
            y = Section(y, L.T("Werken overal, ook als je niet tekent"));
            bool one = contentW < 740 * S;   // smal venster: alles onder elkaar
            float cw = one ? contentW : (contentW - 14 * S) / 2, rh = 38 * S;
            KeyRow(contentX, y, cw, "global:draw", "pen", L.T("Tekenen aan of uit"), delegate { return c.HotkeyDraw; });
            if (one) y += rh + 4 * S;
            KeyRow(one ? contentX : contentX + cw + 14 * S, y, cw, "global:hide", "oog", L.T("Alles in- of uitklappen"), delegate { return c.HotkeyHide; });
            y += rh + 4 * S;
            KeyRow(contentX, y, cw, "global:record", "opnemen", L.T("Opname starten of stoppen"), delegate { return c.HotkeyRecord; });
            y += rh;
            y = Section(y, L.T("Tijdens het tekenen"));
            int n = Shortcuts.All.Length, half = one ? n : (n + 1) / 2;
            for (int i = 0; i < n; i++)
            {
                Shortcut sc = Shortcuts.All[i];
                float x = i < half ? contentX : contentX + cw + 14 * S;
                float yy = y + (i < half ? i : i - half) * (rh + 4 * S);
                string id = sc.Id;
                KeyRow(x, yy, cw, id, sc.Icon, L.T(sc.Label), delegate { return Shortcuts.Combo(id); });
            }
            foreach (Action a in laterItems) a();
            laterItems.Clear();
            y += half * (rh + 4 * S) + 8 * S;
            Button(contentX, y, L.T("Standaard terugzetten"), "undo", delegate { c.ShortcutOverrides = ""; c.HotkeyDraw = "Ctrl+Shift+D"; c.HotkeyHide = "Ctrl+Shift+H"; c.HotkeyRecord = "Ctrl+Shift+U"; ov.RegisterGlobalHotkeys(); Changed(); BuildItems(); }, false);
        }

        List<Action> laterItems = new List<Action>();

        void KeyRow(float x, float y, float w, string id, string icon, string label, Func<string> combo)
        {
            if (!id.StartsWith("global:"))
            {
                // klikvak voor het prullenbakje (uitzetten), over het icoontje heen (later toegevoegd = gaat voor de hele regel)
                RectangleF offR = new RectangleF(x + w - 10 * S - 18 * S - 10 * S - 24 * S, y + 7 * S, 24 * S, 24 * S);
                string rid = id;
                laterItems.Add(delegate
                {
                    Add(offR, L.T("Deze sneltoets uitzetten"), delegate
                    {
                        // tijdens het opnemen staat hier "Annuleren": dan alleen stoppen met opnemen
                        if (recording == rid) { recording = null; Invalidate(); return; }
                        recording = null; Shortcuts.SetOverride(rid, ""); Changed(); Invalidate();
                    }, delegate(Graphics g, Item it, bool h) { if (h && recording != rid && !string.IsNullOrEmpty(combo())) RoundFill(g, it.R, T.Hover, 6); });
                });
            }
            Add(new RectangleF(x, y, w, 38 * S), L.T("Klik en druk je toetsen in. Backspace = geen sneltoets"), delegate { recording = recording == id ? null : id; Invalidate(); }, delegate(Graphics g, Item it, bool h)
            {
                Theme t = T;
                bool rec = recording == id;
                RoundFill(g, it.R, rec ? Raised : Card, 8);
                Icons.Draw(g, icon, new RectangleF(it.R.X + 8 * S, it.R.Y, 22 * S, it.R.Height), 17 * S, t.Icon, 2f);
                float right = it.R.Right - 10 * S;
                float labelX = it.R.X + 38 * S;
                // potloodje = wijzigen (tijdens het opnemen: kruisje = annuleren), prullenbakje = uitzetten
                Icons.Draw(g, rec ? "kruis" : "pen", new RectangleF(right - 18 * S, it.R.Y, 18 * S, it.R.Height), 15 * S, h || rec ? t.Icon : t.Muted, 2f);
                right -= 18 * S + 10 * S;
                if (!id.StartsWith("global:") && !rec)
                {
                    bool none = string.IsNullOrEmpty(combo());
                    Icons.Draw(g, "prullenbak", new RectangleF(right - 24 * S, it.R.Y, 24 * S, it.R.Height), 15 * S, none ? Color.FromArgb(70, t.Muted) : t.Muted, 2f);
                    right -= 24 * S + 10 * S;
                }
                if (rec)
                {
                    string msg = L.T("Druk nu je toetsen in");
                    float mw = Measure(msg, 12, true) + 26 * S;
                    RectangleF b = new RectangleF(right - mw, it.R.Y + 6 * S, mw, 26 * S);
                    RoundFill(g, b, t.Bar, 7); RoundLine(g, b, t.Accent, 1.5f, 7);
                    using (SolidBrush br = new SolidBrush(t.Accent)) g.FillEllipse(br, b.X + 9 * S, b.Y + 10 * S, 7 * S, 7 * S);
                    Txt(g, msg, new RectangleF(b.X + 20 * S, b.Y, b.Width - 22 * S, b.Height), t.Accent, 12, true, StringAlignment.Near, false);
                    Txt(g, label, new RectangleF(labelX, it.R.Y, Math.Max(10, b.X - labelX - 8 * S), it.R.Height), t.Text, 13, true, StringAlignment.Near, false);
                    return;
                }
                string cmb = combo();
                if (string.IsNullOrEmpty(cmb))
                {
                    Txt(g, L.T("geen"), new RectangleF(right - 80 * S, it.R.Y, 80 * S, it.R.Height), t.Muted, 12, false, StringAlignment.Far, false);
                    Txt(g, label, new RectangleF(labelX, it.R.Y, Math.Max(10, right - 80 * S - labelX), it.R.Height), t.Text, 13, true, StringAlignment.Near, false);
                    return;
                }
                string[] keys = Shortcuts.Show(cmb).Split('+');
                for (int i = keys.Length - 1; i >= 0; i--)
                {
                    // de laatste toets (meestal een letter) heeft een vaste breedte: dan staan alle letters netjes in een kolom
                    float kw = Math.Max((i == keys.Length - 1 ? KeyChipW : 24) * S, Measure(keys[i], 12, true) + 14 * S);
                    RectangleF kr = new RectangleF(right - kw, it.R.Y + 6 * S, kw, 26 * S);
                    RoundFill(g, kr, Field, 6);
                    using (SolidBrush b = new SolidBrush(t.IsLight ? ColorTranslator.FromHtml("#D4D4D8") : ColorTranslator.FromHtml("#3F3F46"))) g.FillRectangle(b, kr.X + 3 * S, kr.Bottom - 2 * S, kr.Width - 6 * S, 2 * S);
                    Txt(g, keys[i], kr, t.Text, 12, true, StringAlignment.Center, false);
                    right -= kw + 4 * S;
                }
                Txt(g, label, new RectangleF(labelX, it.R.Y, Math.Max(10, right - labelX - 4 * S), it.R.Height), t.Text, 13, true, StringAlignment.Near, false);
            });
        }

        // Esc sluit de instellingen, ook als het toetsenbord net ergens anders in het venster zat
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && recording == null) { Close(); return true; }
            // scrollen met de toetsen (niet tijdens het opnemen van een sneltoets)
            if (recording == null && MaxScroll > 0)
            {
                float page = ClientSize.Height - 100 * S;
                switch (keyData)
                {
                    case Keys.PageDown: ScrollTo(scroll + page); return true;
                    case Keys.PageUp: ScrollTo(scroll - page); return true;
                    case Keys.Down: ScrollTo(scroll + 56 * S); return true;
                    case Keys.Up: ScrollTo(scroll - 56 * S); return true;
                    case Keys.Home: ScrollTo(0); return true;
                    case Keys.End: ScrollTo(MaxScroll); return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (recording == null) return;   // Esc om te sluiten: zie ProcessCmdKey
            e.Handled = true; e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape) { recording = null; Invalidate(); return; }
            Keys code = e.KeyCode;
            if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu || code == Keys.LWin || code == Keys.RWin) return;  // wacht op de echte toets
            string combo = code == Keys.Back ? "" : Shortcuts.FromKeys(e.KeyData);
            if (combo == null || (combo.Length > 0 && combo.EndsWith("+"))) return;
            if (combo.Length > 0 && !combo.Contains("+") && recording.StartsWith("global:")) { Notice(L.T("Kies voor deze sneltoets een combinatie met Ctrl, Shift of Alt.")); return; }
            if (recording.StartsWith("global:"))
            {
                if (combo.Length == 0) { Notice(L.T("Deze sneltoets kan niet leeg zijn.")); return; }
                string clash = Shortcuts.ConflictGlobal(combo);
                if (clash != null) { Notice(clash); return; }
                string oldDraw = Cfg.HotkeyDraw, oldHide = Cfg.HotkeyHide, oldRec = Cfg.HotkeyRecord;
                if ((recording != "global:draw" && combo == Cfg.HotkeyDraw) || (recording != "global:hide" && combo == Cfg.HotkeyHide) || (recording != "global:record" && combo == Cfg.HotkeyRecord)) { Notice(L.F("{0} is al in gebruik door een ander programma.", Shortcuts.Show(combo))); return; }
                if (recording == "global:draw") Cfg.HotkeyDraw = combo; else if (recording == "global:record") Cfg.HotkeyRecord = combo; else Cfg.HotkeyHide = combo;
                string err = ov.RegisterGlobalHotkeys();
                if (err != null) { Cfg.HotkeyDraw = oldDraw; Cfg.HotkeyHide = oldHide; Cfg.HotkeyRecord = oldRec; ov.RegisterGlobalHotkeys(); Notice(err); }
                else Notice(L.T("Opgeslagen."));
            }
            else
            {
                string conflict = Shortcuts.Conflict(recording, combo);
                if (conflict != null) { Notice(conflict); return; }
                Shortcuts.SetOverride(recording, combo);
                Notice(L.T("Opgeslagen."));
            }
            recording = null;
            Changed();
        }

        // ---- Opslaan
        void BuildSave()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Opslaan en opnemen"), null);
            y = Section(y, L.T("Tekening"));
            float bx = contentX;
            bx += Button(bx, y + 4 * S, L.T("Nu opslaan"), "opslaan", delegate { if (ov.SaveExplicit()) Notice(L.T("Opgeslagen. Je tekening en instellingen staan er de volgende keer weer.")); }, true) + 10 * S;
            Button(bx, y + 4 * S, L.T("Vorige tekening terughalen"), "undo", delegate { ov.RestorePrevious(); Notice(L.T("Klaar. Kijk op je scherm.")); }, false);
            y += 48 * S;
            y = Segments(y, L.T("Tekening bewaren na afsluiten"), null, new string[] { L.T("Nooit"), L.T("Na Opslaan"), L.T("Altijd") },
                delegate { return c.KeepDrawing; }, delegate(int i) { c.KeepDrawing = i; });
            y = Section(y, L.T("Schermafbeelding"));
            y = FolderRow(y, Overlay.ScreenshotDir, !string.IsNullOrEmpty(c.ShotFolder), L.T("Terug naar Afbeeldingen\\NexusPen"), delegate { OpenFolder(Overlay.ScreenshotDir); }, ChooseShotFolder,
                delegate { c.ShotFolder = ""; Changed(); BuildItems(); Invalidate(); });
            y = Toggle(y, L.T("Elke keer vragen waar"), null, delegate { return c.ShotAsk; }, delegate(bool v) { c.ShotAsk = v; });
            string rec = Toolbar.NameOf("opnemen");
            y = Section(y, L.T("Opname"), rec);
            sectionPro = null;   // de map met je opnames kun je altijd openen
            y = FolderRow(y, ov.RecordDir, !string.IsNullOrEmpty(c.RecordFolder), L.T("Terug naar Video's\\NexusPen"), delegate { try { Directory.CreateDirectory(ov.RecordDir); } catch { } OpenFolder(ov.RecordDir); }, ChooseRecordFolder,
                delegate { c.RecordFolder = ""; Changed(); BuildItems(); Invalidate(); });
            sectionPro = rec;
            BuildRecord(y);
        }

        void ChooseShotFolder()
        {
            using (FolderBrowserDialog fb = new FolderBrowserDialog())
            {
                fb.Description = L.T("Waar wil je je schermafbeeldingen bewaren?");
                fb.SelectedPath = Overlay.ScreenshotDir;
                fb.ShowNewFolderButton = true;
                if (fb.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(fb.SelectedPath)) return;
                Cfg.ShotFolder = fb.SelectedPath;
                Changed(); BuildItems(); Invalidate();
                Notice(L.T("Nieuwe schermafbeeldingen komen nu in deze map."));
            }
        }

        // Dingen die bij deze computer horen (plek van de balk, opstarten): niet meenemen naar een andere computer
        // (en je keuzes over privacy: gebruiksgegevens en de check op een nieuwe versie blijven zoals ze hier staan)
        // keuzes die bij Pro horen: zonder Pro komen ze ook niet mee met importeren
        static readonly string[] ProChoices = { "ThemeIndex", "CustomAccent", "GlassMode", "GlassStrength", "BarLayout", "QuickColors", "QuickStyle", "Chalk", "PenStyle", "Fade", "LineOutline", "ClickRings", "PaletteIndex", "ColorIndex", "ColorsFel", "ColorsZacht" };
        static readonly string[] ProFields = { "TrialStart", "TrialSeen", "TrialNote", "TrialJump", "ProKeep", "ProKnown", "ProPlan", "ProUntil", "ProOver", "ProMissed", "ProMissedDay", "ProCode", "ProCodeAt", "ProCodesDone" };
        static readonly string[] PerComputer = { "ToolbarX", "ToolbarY", "TileX", "TileY", "ShotFolder", "RecordFolder", "RecordMicName", "Vertical", "Usage", "UsageCats", "UpdateCheck", "TermsAccepted", "TermsAcceptedAt", "MakerView", "TrialStart", "TrialSeen", "TrialNote", "TrialJump", "ProKeep", "ProKnown", "ProPlan", "ProUntil", "ProOver", "ProMissed", "ProMissedDay", "ProCode", "ProCodeAt", "ProCodesDone" };

        void ExportSettings()
        {
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = L.T("Instellingen exporteren");
                sd.Filter = L.T("NexusPen-instellingen") + " (*.nexuspen)|*.nexuspen";
                sd.FileName = "NexusPen-instellingen.nexuspen";
                sd.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (sd.ShowDialog(this) != DialogResult.OK) return;
                // een kopie zonder wat bij deze computer hoort (plek van de balk, je eigen map met je Windows-naam erin)
                Settings copy = new Settings(), fresh = new Settings();
                foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields())
                    if (!f.IsStatic && !f.IsInitOnly) f.SetValue(copy, Array.IndexOf(PerComputer, f.Name) < 0 ? f.GetValue(Cfg) : f.GetValue(fresh));
                if (copy.TrySave(sd.FileName)) { Usage.Log("instelling", "exporteren", ""); Notice(L.T("Klaar. Zet dit bestandje op je andere computer en kies daar Instellingen importeren.")); }
                else Notice(L.T("Exporteren lukte niet."));
            }
        }

        void ImportSettings()
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = L.T("Instellingen importeren");
                od.Filter = L.T("NexusPen-instellingen") + " (*.nexuspen)|*.nexuspen";
                od.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (od.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (new FileInfo(od.FileName).Length > 256 * 1024 || !Settings.LooksLikeSettings(od.FileName)) { Notice(L.T("Dit is geen bestand met NexusPen-instellingen.")); return; }
                    if (MessageBox.Show(this, L.T("Je instellingen op deze computer vervangen door die uit het bestand? Je tekeningen blijven staan."), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    if (!Viewing.On) try { File.Copy(Settings.FilePath, Settings.FilePath + ".voor-import", true); } catch { }   // voor de zekerheid: de oude bewaren
                    Settings other = Settings.Load(od.FileName);   // leest alleen bekende instellingen, met de gewone controles
                    foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields())
                        if (!f.IsStatic && !f.IsInitOnly && Array.IndexOf(PerComputer, f.Name) < 0 && (Pro.Active || Array.IndexOf(ProChoices, f.Name) < 0)) f.SetValue(Cfg, f.GetValue(other));
                    Cfg.Clamp();
                    ov.RegisterGlobalHotkeys();
                    Usage.Log("instelling", "importeren", "");
                    Changed(); BuildItems(); Invalidate();
                    Notice(L.T("Je instellingen zijn overgezet."));
                }
                catch (Exception ex) { Log.Error("Instellingen importeren", ex); Notice(L.T("Importeren lukte niet.")); }
            }
        }

        static void OpenFolder(string dir)
        {
            try { Directory.CreateDirectory(dir); Process.Start(Explorer, "\"" + StorePackage.RealPath(dir) + "\""); } catch (Exception ex) { Log.Error("Map openen", ex); }
        }

        public static string Explorer { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); } }

        // ---- Opnemen: waar het filmpje heen gaat, hoe scherp, aftellen, geluid en wat er in beeld komt
        void BuildRecord(float y)
        {
            Settings c = Cfg;
            y = Toggle(y, L.T("Elke keer vragen waar"), null, delegate { return c.RecordAsk; }, delegate(bool v) { c.RecordAsk = v; });
            y = Segments(y, L.T("Kwaliteit"), null, new string[] { "720p", "1080p", L.T("Ware grootte") }, delegate { return c.RecordQuality; }, delegate(int i) { c.RecordQuality = i; });
            y = Segments(y, L.T("Beelden per seconde"), null, new string[] { "30", "60" }, delegate { return c.RecordFps >= 60 ? 1 : 0; }, delegate(int i) { c.RecordFps = i == 1 ? 60 : 30; });
            y = Segments(y, L.T("Aftellen"), null, new string[] { L.T("Uit"), "3 s", "5 s" }, delegate { return c.RecordCountdown; }, delegate(int i) { c.RecordCountdown = i; });
            y = Toggle(y, L.T("Microfoon"), string.IsNullOrEmpty(c.RecordMicName) ? L.T("Standaard van Windows") : c.RecordMicName, delegate { return c.RecordMic; }, delegate(bool v) { c.RecordMic = v; });
            {
                // welke microfoon: een knop met de keuzes
                float bx = contentX;
                Button(bx, y + 4 * S, L.T("Andere microfoon"), "microfoon", delegate
                {
                    ContextMenuStrip menu = new ContextMenuStrip();
                    ToolStripMenuItem def = new ToolStripMenuItem(L.T("Standaard van Windows")); def.Checked = string.IsNullOrEmpty(c.RecordMicName);
                    def.Click += delegate { c.RecordMicName = ""; c.RecordMic = true; Changed(); BuildItems(); Invalidate(); };
                    menu.Items.Add(def);
                    foreach (string n0 in Mic.Names())
                    {
                        string n = n0;
                        ToolStripMenuItem mi = new ToolStripMenuItem(n); mi.Checked = c.RecordMicName == n;
                        mi.Click += delegate { c.RecordMicName = n; c.RecordMic = true; Changed(); BuildItems(); Invalidate(); };
                        menu.Items.Add(mi);
                    }
                    menu.Show(Control.MousePosition);
                }, false);
                Mark(y + 44 * S);
                y += 52 * S;
            }
            y = Segments(y, L.T("Werkbalk in de opname"), null, new string[] { L.T("Verbergen"), L.T("Tonen") }, delegate { return c.RecordShowBar ? 1 : 0; }, delegate(int i) { c.RecordShowBar = i == 1; });
            y = Toggle(y, L.T("Klikken laten zien (rode kring)"), null, delegate { return c.ClickRings; }, delegate(bool v) { if (v && ov.NeedPro(L.T("Klikken laten zien (rode kring)"))) return; c.ClickRings = v; ov.ApplyKeyHook(); });
            y = Toggle(y, L.T("Ik deel ook mijn scherm (Teams, Zoom)"), null, delegate { return c.RecordWhileSharing; }, delegate(bool v) { c.RecordWhileSharing = v; });
        }

        void ChooseRecordFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.SelectedPath = ov.RecordDir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                Cfg.RecordFolder = d.SelectedPath; Changed(); BuildItems(); Invalidate();
            }
        }

        void BuildShare()
        {
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Schermen en delen"), null);
            y = Toggle(y, L.T("Werkbalk verbergen bij schermdelen"), null, delegate { return c.HideFromCapture; }, delegate(bool v) { c.HideFromCapture = v; });
            // met een beamer of tweede scherm: tekenen en het bord alleen op een scherm, de andere schermen blijven vrij
            int n = Math.Max(1, Overlay.OrderedMonitors().Count);
            List<string> opts = new List<string>(); opts.Add(L.T("Alle schermen")); opts.Add(L.T("Hoofdscherm"));
            if (n >= 2) opts.Add(n == 2 ? L.T("Ander scherm") : L.F("Scherm {0}", 2));
            for (int i = 3; i <= Math.Min(4, n); i++) opts.Add(L.F("Scherm {0}", i));
            y = Segments(y, L.T("Tekenen en bord op"), n > 1 ? null : L.T("Sluit een beamer of tweede scherm aan om te kiezen"),
                opts.ToArray(), delegate { return c.DrawScreen > n || c.DrawScreen >= opts.Count ? 0 : c.DrawScreen; }, delegate(int i) { c.DrawScreen = i; });
            if (n > 1) { Button(contentX, y + 6 * S, L.T("Tekening naar het andere scherm"), "naarscherm", delegate { ov.MoveDrawingToOtherScreen(); }, false); y += 56 * S; }
        }

        // ---- Gebruik
        Usage.Summary summary;

        void BuildUsage()
        {
            Settings c = Cfg;
            // staat bijhouden uit en is er niets bewaard: dan alleen de schakelaar (geen lijst en geen leeg overzicht)
            bool overview = c.Usage || Usage.HasData;
            if (overview) summary = Usage.Make(7);
            float colW = overview ? contentW * 0.52f : contentW;
            float y = Heading(contentTop, L.T("Gebruik"), L.T("Alleen op deze pc.")), top = y;
            if (!StorePackage.Managed)
                y = Segments(y, L.T("Bekijk als"), L.T("Zo ziet een klant NexusPen. Je eigen instellingen en tekeningen komen daarna gewoon terug."), new[] { L.T("Mijn versie"), L.T("Proef"), L.T("Gratis"), "Pro" },
                    delegate { return Viewing.On ? Overlay.ViewNow + 1 : 0; }, delegate(int i)
                    {
                        // dit venster gaat daarbij dicht: dus net na deze klik
                        try { ov.BeginInvoke((MethodInvoker)delegate { if (i == 0) ov.ViewOwn(false); else ov.ViewAs(i - 1); }); } catch { }
                    }) + 8 * S;
            float keepW = contentW, y0 = y; contentW = colW;
            y = Toggle(y, L.T("Gebruik bijhouden"), L.T("Er gaat niets naar internet"), delegate { return c.Usage; }, delegate(bool v) { if (v) Usage.TurnedOn(); c.Usage = v; Changed(); BuildItems(); Invalidate(); });
            string[] names = { "Klikken op knoppen", "Gereedschap en tijd", "Kleuren en dikte", "Menu's en instellingen", "Twijfel en fouten", "Lessen", "Scherm en snelheid", "Strepen (alleen getallen, geen inhoud)" }; // vertaal
            for (int i = 0; i < names.Length && c.Usage; i++)
            {
                int bit = Usage.Categories[i];
                y = Toggle(y, L.T(names[i]), null, delegate { return (c.UsageCats & bit) != 0; }, delegate(bool v) { if (v) c.UsageCats |= bit; else c.UsageCats &= ~bit; });
            }
            y = Para(y + 8 * S, L.T("Nooit: wat je schrijft of tekent, wat er op je scherm staat, namen of bestanden."), 40 * S);
            contentW = keepW;
            if (!overview) return;
            float rx = contentX + colW + 24 * S, rw = contentW - colW - 24 * S, ry = contentTop + 70 * S + (y0 - top);
            Usage.Summary sm = summary;
            Later(delegate(Graphics g)
            {
                Theme t = T;
                RectangleF card = new RectangleF(rx, ry, rw, 360 * S);
                RoundFill(g, card, Card, 12);
                Txt(g, L.T("Deze week"), new RectangleF(rx + 16 * S, ry + 14 * S, rw, 20 * S), t.Text, 14, true, StringAlignment.Near, false);
                string[] vals = { sm.Lessons.ToString(), Math.Round(sm.DrawMinutes).ToString(), sm.Screenshots.ToString() };
                string[] labs = { L.T("keer gestart"), L.T("minuten getekend"), L.T("foto's van je scherm") };
                float bw = (rw - 32 * S - 16 * S) / 3;
                for (int i = 0; i < 3; i++)
                {
                    RectangleF b = new RectangleF(rx + 16 * S + i * (bw + 8 * S), ry + 44 * S, bw, 64 * S);
                    RoundFill(g, b, Field, 8);
                    Txt(g, vals[i], new RectangleF(b.X + 10 * S, b.Y + 6 * S, b.Width, 26 * S), t.Text, 20, true, StringAlignment.Near, false);
                    Txt(g, labs[i], new RectangleF(b.X + 10 * S, b.Y + 31 * S, b.Width - 12 * S, 30 * S), t.Muted, 10, false, StringAlignment.Near, true);
                }
                Txt(g, L.T("Meest gebruikt"), new RectangleF(rx + 16 * S, ry + 118 * S, rw, 18 * S), t.Text, 12, true, StringAlignment.Near, false);
                int max = sm.TopClicks.Count > 0 ? sm.TopClicks[0].Value : 1;
                float yy = ry + 142 * S;
                for (int i = 0; i < Math.Min(6, sm.TopClicks.Count); i++)
                {
                    KeyValuePair<string, int> kv = sm.TopClicks[i];
                    Txt(g, Toolbar.NameOf(kv.Key), new RectangleF(rx + 16 * S, yy, 110 * S, 16 * S), t.Muted, 12, false, StringAlignment.Near, false);
                    RectangleF track = new RectangleF(rx + 130 * S, yy + 5 * S, rw - 190 * S, 7 * S);
                    RoundFill(g, track, Field, 3);
                    RoundFill(g, new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * kv.Value / max), track.Height), t.Accent, 3);
                    Txt(g, kv.Value.ToString(), new RectangleF(rx + rw - 54 * S, yy, 40 * S, 16 * S), t.Muted, 12, false, StringAlignment.Far, false);
                    yy += 22 * S;
                }
                if (sm.TopClicks.Count == 0) Txt(g, L.T("Nog niets bijgehouden. Gebruik NexusPen gewoon, dan verschijnt het hier."), new RectangleF(rx + 16 * S, yy, rw - 32 * S, 40 * S), t.Muted, 12, false, StringAlignment.Near, true);
                List<string> never = sm.NeverUsed.ConvertAll(delegate(string k) { return Toolbar.NameOf(k); });
                if (never.Count > 0 && sm.TopClicks.Count > 0)
                    Txt(g, L.T("Nog nooit gebruikt") + ": " + string.Join(", ", never.ToArray()), new RectangleF(rx + 16 * S, ry + 284 * S, rw - 32 * S, 70 * S), t.Muted, 11, false, StringAlignment.Near, true);
            });
            float by = ry + 376 * S, bx = rx;
            bx += Button(bx, by, L.T("Exporteren voor Claude"), "map", delegate
            {
                try { string f = Usage.Export(); Notice(L.T("Klaar: het bestand staat op je bureaublad.")); try { Process.Start(Explorer, "/select,\"" + f + "\""); } catch { } }
                catch (Exception ex) { Log.Error("Gebruik exporteren", ex); Notice(L.T("Exporteren is niet gelukt.")); }
            }, true) + 8 * S;
            if (bx + Measure(L.T("Wissen"), 13, true) + 50 * S > rx + rw) { bx = rx; by += 46 * S; }   // smal venster: op een nieuwe regel
            Mark(by + 50 * S);
            Button(bx, by, L.T("Wissen"), "prullenbak", delegate
            {
                if (MessageBox.Show(this, L.T("Alle bijgehouden gebruiksgegevens wissen?"), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { Usage.Clear(); BuildItems(); Invalidate(); }
            }, false);
        }

        // vier kleine rondjes in een vierkantje (het teken voor snelle kleuren)
        void QuickDots(Graphics g, PointF mid, float d)
        {
            Color[] cols = ov.Colors;
            for (int qi = 0; qi < 4 && qi < cols.Length; qi++)
                using (SolidBrush b = new SolidBrush(cols[qi]))
                    g.FillEllipse(b, mid.X + (qi % 2 == 0 ? -d * 1.2f : d * 0.2f), mid.Y + (qi < 2 ? -d * 1.2f : d * 0.2f), d, d);
        }

        // Uitleg bij elke knop van de werkbalk (in plaats van een tekstje als je erover beweegt)
        void BuildButtons(float y)
        {
            y = Section(y, L.T("Wat doet elke knop")) + 6 * S;
            List<string> kl = new List<string>(Toolbar.Catalog);
            string[] keys = kl.ToArray();
            int rows = (keys.Length + 1) / 2;
            float colW = (contentW - 24 * S) / 2, rowH = 66 * S;   // ruimte voor drie regels uitleg, of meer als een tekst dat nodig heeft
            foreach (string k0 in keys) if (ov.Bar != null) rowH = Math.Max(rowH, 28 * S + Tall(ov.Bar.TipFor(k0), 12, colW - 34 * S));
            Mark(y + rows * rowH + 10 * S);
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                float x = contentX + (i / rows) * (colW + 24 * S), yy = y + (i % rows) * rowH;
                string name = Toolbar.NameOf(k);
                string tipText = k == "snel" ? L.T("Je eerste kleuren als kleine rondjes: een klik en je tekent in die kleur. Aanzetten in het kleurvenster.") : ov.Bar != null ? ov.Bar.TipFor(k) : "";
                // de naam staat er al boven: niet nog een keer aan het begin van de uitleg
                if (tipText.StartsWith(name, StringComparison.OrdinalIgnoreCase))
                {
                    tipText = tipText.Substring(name.Length).TrimStart(' ', '\u00A0', ':', ',', '.', '：', '，', '。', '،');
                    if (tipText.Length > 0) tipText = char.ToUpper(tipText[0]) + tipText.Substring(1);
                }
                Later(delegate(Graphics g)
                {
                    Theme t = T;
                    if (k == "kleur")
                        using (SolidBrush b = new SolidBrush(ov.CurrentColor)) g.FillEllipse(b, x + 2 * S, yy + 4 * S, 16 * S, 16 * S);
                    else if (k == "snel") QuickDots(g, new PointF(x + 10 * S, yy + 12 * S), 7 * S);
                    else Icons.Draw(g, Toolbar.IconOf(k), new RectangleF(x, yy + 2 * S, 20 * S, 20 * S), 18 * S, t.Icon, 2f);
                    Txt(g, name, new RectangleF(x + 32 * S, yy, colW - 32 * S, 20 * S), t.Text, 13, true, StringAlignment.Near, false);
                    if (tipText.Length > 0) Txt(g, tipText, new RectangleF(x + 32 * S, yy + 20 * S, colW - 32 * S, rowH - 20 * S), t.Muted, 12, false, StringAlignment.Near, true);
                });
            }
        }

        // ---- Bijwerken: een kaart met hoe het ervoor staat, en een knop die past bij die stand
        int updState;          // 0 nog niet gekeken, 1 bezig, 2 nieuwste, 3 kon niet kijken
        DateTime updCheckedAt;

        void CheckNow()
        {
            updState = 1; BuildItems(); Invalidate();
            ov.CheckForUpdateNow(delegate(int r)
            {
                if (IsDisposed) return;
                updState = r == 1 ? 0 : r == 0 ? 2 : 3;
                updCheckedAt = DateTime.Now;
                if (r < 0 && Updates.PageOnly) { updState = 0; Updates.OpenPage(); }
                BuildItems(); Invalidate();
            });
        }

        float BuildUpdate(float y)
        {
            Settings c = Cfg;
            bool store = StorePackage.Active;   // uit de Microsoft Store: die zorgt voor nieuwe versies
            Updates.Info pu = store ? null : ov.PendingUpdate;
            bool page = !store && pu == null && updState != 1 && Updates.PageOnly;   // GitHub op privé: downloaden in de browser
            float cardH = 84 * S;
            RectangleF card = new RectangleF(contentX, y, contentW, cardH);
            string title, sub, icon; bool good = false, warn = false;
            if (store) { title = L.T("Bijwerken"); sub = L.T("Nieuwe versies komen vanzelf via de Microsoft Store."); icon = "vink"; good = true; }
            else if (pu != null) { title = L.F("Versie {0} staat klaar", pu.Version); sub = L.T("Je tekening en instellingen blijven staan. NexusPen start daarna vanzelf weer."); icon = "download"; }
            else if (page) { title = L.T("Bijwerken"); sub = L.T("Log in bij GitHub om de nieuwste versie te zien."); icon = "download"; }
            else if (updState == 1) { title = L.T("Even kijken..."); sub = L.T("NexusPen vraagt GitHub of er een nieuwe versie is."); icon = "terugzetten"; }
            else if (updState == 2) { title = L.T("Je hebt de nieuwste versie"); sub = L.F("NexusPen {0}, gekeken om {1}", App.Version, updCheckedAt.ToString("HH:mm")); icon = "vink"; good = true; }
            else if (updState == 3) { title = L.T("Kijken lukte niet"); sub = L.T("Geen internet? Probeer het straks nog eens."); icon = "info"; warn = true; }
            else { title = L.T("Bijwerken"); sub = L.T("Kijk of er een nieuwe versie is."); icon = "info"; }
            bool busy = ov.Updating;
            string bl = store ? L.T("Store openen") : busy ? L.T("Bezig...") : pu != null ? L.T("Nu bijwerken") : page ? L.T("Downloadpagina openen") : L.T("Nu kijken");
            float bw = Measure(bl, 13, true) + 50 * S;
            float bwCard = bw;
            Later(delegate(Graphics g)
            {
                Theme t = T;
                RoundFill(g, card, Card, 12);
                if (pu != null) RoundLine(g, card, t.Accent, 1.5f, 12);
                // rondje met een icoon: groen vinkje als alles goed is, oranje bij een nieuwe versie
                RectangleF dot = new RectangleF(card.X + 20 * S, card.Y + (cardH - 44 * S) / 2, 44 * S, 44 * S);
                Color dc = good ? ColorTranslator.FromHtml("#16A34A") : pu != null ? t.Accent : warn ? ColorTranslator.FromHtml("#DC2626") : Field;
                using (SolidBrush b = new SolidBrush(dc)) g.FillEllipse(b, dot);
                Icons.Draw(g, icon, dot, 20 * S, good || pu != null || warn ? Color.White : t.Icon, 2.4f);
                float tx = dot.Right + 16 * S, tw = Math.Max(60 * S, card.Right - 20 * S - bwCard - 12 * S - tx);
                Txt(g, title, new RectangleF(tx, card.Y + 18 * S, tw, 24 * S), t.Text, 16, true, StringAlignment.Near, false);
                Txt(g, sub, new RectangleF(tx, card.Y + 44 * S, tw, 22 * S), t.Muted, 12, false, StringAlignment.Near, false);
            });
            // knop rechts in de kaart
            Item b0 = Add(new RectangleF(card.Right - bw - 20 * S, card.Y + (cardH - 38 * S) / 2, bw, 38 * S), null, delegate
            {
                if (store) { StorePackage.OpenUpdates(); return; }
                if (ov.Updating) return;
                if (ov.PendingUpdate != null) { ov.InstallUpdate(); BuildItems(); Invalidate(); }
                else if (updState != 1) CheckNow();   // (staat GitHub op privé, dan opent die de downloadpagina)
            }, delegate(Graphics g, Item it, bool h)
            {
                Theme t = T;
                bool primary = pu != null;
                RoundFill(g, it.R, primary ? t.Accent : h ? Raised : Field, 9);
                if (primary && h) RoundFill(g, it.R, Color.FromArgb(30, 255, 255, 255), 9);
                Icons.Draw(g, primary ? "download" : store ? "mapopen" : page ? "download" : "terugzetten", new RectangleF(it.R.X + 12 * S, it.R.Y, 18 * S, it.R.Height), 16 * S, primary ? t.OnAccent : t.Icon, 2f);
                Txt(g, bl, new RectangleF(it.R.X + 36 * S, it.R.Y, it.R.Width - 44 * S, it.R.Height), primary ? t.OnAccent : t.Text, 13, true, StringAlignment.Near, false);
            });
            y += cardH + 10 * S;
            if (pu != null && pu.PageUrl != null && pu.PageUrl.StartsWith("https://github.com/"))
            {
                // wat de nieuwe versie brengt (die staat nog niet in de lijst hieronder)
                string url = pu.PageUrl;
                Button(contentX, y, L.F("Wat is er nieuw in {0}?", pu.Version), "info", delegate { try { Process.Start(url); } catch (Exception ex) { Log.Error("Downloadpagina openen", ex); } }, false);
                y += 50 * S;
            }
            if (!store) y = Toggle(y, L.T("Melding als er een nieuwe versie is"), null, delegate { return c.UpdateCheck; }, delegate(bool v) { c.UpdateCheck = v; });
            return y;
        }

        // Wat is er nieuw: per versie een paar regels met een icoontje (zit in NexusPen zelf)
        bool showNews;
        void BuildNews()
        {
            float y = Heading(contentTop, L.T("Wat is er nieuw"), null);
            Button(contentX, y, L.T("Terug"), "links", delegate { showNews = false; scroll = 0; BuildItems(); Invalidate(); }, false);
            y += 50 * S;
            foreach (Changelog.Version v0 in Changelog.All)
            {
                Changelog.Version v = v0;
                bool current = v.Number == Program.Version;
                float[] tall = new float[v.Lines.Length]; float sumH = 0;
                for (int i = 0; i < tall.Length; i++) { tall[i] = Math.Max(26 * S, Tall(v.Lines[i][1], 13, contentW - 62 * S) + 9 * S); sumH += tall[i]; }
                float vy = y, blockH = 34 * S + sumH + 10 * S;
                Later(delegate(Graphics g)
                {
                    Theme t = T;
                    RectangleF box = new RectangleF(contentX, vy, contentW, blockH);
                    RoundFill(g, box, Card, 10);
                    float hx = box.X + 16 * S;
                    float vw = Measure(v.Number, 14, true);
                    Txt(g, v.Number, new RectangleF(hx, vy + 8 * S, vw + 4 * S, 22 * S), t.Text, 14, true, StringAlignment.Near, false);
                    hx += vw + 10 * S;
                    if (current)
                    {
                        // jouw versie: een klein label
                        string lab = L.T("jouw versie");
                        float lw = Measure(lab, 11, true) + 16 * S;
                        RectangleF lr = new RectangleF(hx, vy + 9 * S, lw, 20 * S);
                        RoundFill(g, lr, t.Accent, 10);
                        Txt(g, lab, lr, t.OnAccent, 11, true, StringAlignment.Center, false);
                        hx += lw + 10 * S;
                    }
                    Txt(g, v.Date, new RectangleF(hx, vy + 8 * S, box.Right - hx - 16 * S, 22 * S), t.Muted, 12, false, StringAlignment.Near, false);
                    float ly = vy + 36 * S;
                    for (int i = 0; i < tall.Length; i++)
                    {
                        string[] line = v.Lines[i];
                        Icons.Draw(g, line[0], new RectangleF(box.X + 16 * S, ly, 18 * S, 22 * S), 15 * S, t.Accent, 2f);
                        Txt(g, line[1], new RectangleF(box.X + 44 * S, ly + 2 * S, box.Width - 60 * S, tall[i] - 4 * S), t.Text, 13, false, StringAlignment.Near, true);
                        ly += tall[i];
                    }
                });
                y += blockH + 10 * S;
                Mark(y);
            }
        }

        // Terugzetten: twee duidelijk verschillende regels, allebei met een vraag vooraf
        float ResetRow(float y, string title, string sub, string button, Action run)
        {
            float x = contentX, w = contentW;
            float bw = Measure(button, 13, true) + 30 * S;
            int lines = SubLines(sub, w - bw - 40 * S);
            float h = RowHeight(lines);
            Later(delegate(Graphics g)
            {
                Txt(g, title, new RectangleF(x + RowPad * S, y + (sub == null ? 16 : 7) * S, w - bw - 40 * S, 20 * S), T.Text, TitlePx, true, StringAlignment.Near, false);
                if (sub != null) Txt(g, sub, new RectangleF(x + RowPad * S, y + 27 * S, w - bw - 40 * S, lines * 18 * S), T.Muted, SubPx, false, StringAlignment.Near, lines > 1);
                using (SolidBrush b = new SolidBrush(T.Sep)) g.FillRectangle(b, x, y + h, w, 1 * S);
            });
            Mark(y + h);
            Add(new RectangleF(x + w - bw - RowPad * S, y + (h - SegH * S) / 2, bw, SegH * S), null, run, delegate(Graphics g, Item it, bool hv)
            {
                RoundFill(g, it.R, hv ? Raised : Field, 9);
                Txt(g, button, it.R, T.Text, 13, true, StringAlignment.Center, false);
            });
            return y + h + 2 * S;
        }

        void BuildHelp()
        {
            float y = Heading(contentTop, L.T("Hulp en ideeën"), null);
            float bx = contentX;
            bx += Button(bx, y, L.T("Probleem melden"), "mail", delegate { ReportForm.Show(ov, this); }, true) + 10 * S;
            bx += Button(bx, y, L.T("Idee delen"), "lamp", ShareIdea, false) + 10 * S;
            if (bx + Measure(L.T("Foutlog openen"), 13, true) + 50 * S > contentX + contentW) { bx = contentX; y += 46 * S; }
            Button(bx, y, L.T("Foutlog openen"), "info", delegate
            {
                if (!File.Exists(Log.FilePath)) { Notice(L.T("Er zijn nog geen fouten gelogd.")); return; }
                try { Process.Start(StorePackage.RealPath(Log.FilePath)); }
                catch { try { Process.Start(Explorer, "/select,\"" + StorePackage.RealPath(Log.FilePath) + "\""); } catch (Exception ex) { Log.Error("Foutlog openen", ex); } }
            }, false);
            y += 50 * S;
            y = Para(y, L.T("Loopt er iets vast? Druk op Esc."), 26 * S);
            BuildButtons(y);
        }

        // Een idee: een lege mail met alleen de vraag erin
        void ShareIdea()
        {
            if (Report.HasMail() && About.Open(Report.IdeaTo())) { Close(); ov.StepAside(); return; }
            try { Clipboard.SetText(About.Mail); } catch { }
            Notice(L.F("Mail naar {0}", About.Mail));
        }

        void ResetAll()
        {
            Settings c = Cfg;
            if (MessageBox.Show(this, L.T("Alle instellingen terugzetten naar standaard? Je tekeningen blijven staan."), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Settings fresh = new Settings();
            Settings before = new Settings();
            foreach (string n in ProFields) { System.Reflection.FieldInfo pf = typeof(Settings).GetField(n); pf.SetValue(before, pf.GetValue(c)); }
            bool keepUsage = c.Usage, keepMaker = c.MakerView; int keepCats = c.UsageCats; string keepLang = c.Language, keepTerms = c.TermsAccepted, keepTermsAt = c.TermsAcceptedAt;
            foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields()) if (!f.IsStatic && !f.IsInitOnly) f.SetValue(c, f.GetValue(fresh));
            c.Usage = keepUsage; c.UsageCats = keepCats; c.Language = keepLang;   // jouw keuze over gebruik en taal blijft
            c.TermsAccepted = keepTerms; c.TermsAcceptedAt = keepTermsAt; c.MakerView = keepMaker;   // je akkoord ook
            foreach (string n in ProFields) { System.Reflection.FieldInfo pf = typeof(Settings).GetField(n); pf.SetValue(c, pf.GetValue(before)); }   // en Pro en de proef
            c.TimerBigger = true;   // de timer heeft al de nieuwe maat
            Pro.Recheck();
            ov.RegisterGlobalHotkeys();
            Changed(); BuildItems(); Notice(L.T("Alles staat weer op standaard."));
        }

        // ---- Over NexusPen: van wie het is, waar je hulp krijgt, de voorwaarden en alle licenties
        string[] license;      // deze licentie staat open (anders de pagina zelf)
        int versionTaps; DateTime versionTapAt;

        void BuildAbout()
        {
            if (license != null) { BuildLicense(license); return; }
            if (showNews) { BuildNews(); return; }
            Settings c = Cfg;
            float y = Heading(contentTop, L.T("Over NexusPen en bijwerken"), null), cardH = 84 * S;
            RectangleF card = new RectangleF(contentX, y, contentW, cardH);
            Later(delegate(Graphics g)
            {
                Theme t = T;
                RoundFill(g, card, Card, 12);
                Logo.Draw(g, new RectangleF(card.X + 20 * S, card.Y + 20 * S, 44 * S, 44 * S), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
                float tx = card.X + 80 * S, tw = card.Width - 96 * S;
                Txt(g, App.Full, new RectangleF(tx, card.Y + 18 * S, tw, 24 * S), t.Text, 16, true, StringAlignment.Near, false, Card);
                Txt(g, "\u00A9 2026 " + About.Company + ", KVK " + About.Kvk, new RectangleF(tx, card.Y + 44 * S, tw, 22 * S), t.Muted, 12, false, StringAlignment.Near, false, Card);
            });
            Mark(card.Bottom);
            // zeven keer snel op het logo: de pagina Gebruik aan of uit (alleen voor de maker, daarom nergens uitgelegd)
            items.Add(new Item { R = new RectangleF(card.X + 20 * S, card.Y + 20 * S, 44 * S, 44 * S), PlainCursor = true, Paint = delegate { }, Click = delegate
            {
                versionTaps = (DateTime.Now - versionTapAt).TotalSeconds < 1.5 ? versionTaps + 1 : 1; versionTapAt = DateTime.Now;
                if (versionTaps < 7) return;
                versionTaps = 0; c.MakerView = !c.MakerView; Changed(); BuildItems(); Invalidate();
            } });
            y = BuildUpdate(card.Bottom + 10 * S);
            y = LinkRow(y, L.T("Wat is er nieuw"), null, delegate { showNews = true; scroll = 0; BuildItems(); Invalidate(); }) + 12 * S;
            float bx = contentX;
            string[] labels = { About.Mail, L.T("Hulp op de website"), L.T("Licentievoorwaarden"), L.T("Privacyverklaring") }, icons = { "mail", "vraag", "document", "schild" };
            string[] urls = { null, About.SupportUrl, About.TermsUrl, About.PrivacyUrl };
            for (int i = 0; i < labels.Length; i++)
            {
                string url = urls[i];
                if (bx > contentX && bx + Measure(labels[i], 13, true) + 50 * S > contentX + contentW) { bx = contentX; y += 46 * S; }
                bx += Button(bx, y, labels[i], icons[i], delegate
                {
                    if (url != null) { if (!About.Open(url)) Notice(url); return; }
                    if (!About.WriteMail()) { try { Clipboard.SetText(About.Mail); } catch { } Notice(About.Mail); }
                }, false) + 10 * S;
            }
            y += 50 * S;
            if (StorePackage.Active)
            {
                // gratis, proef of Pro; en een code invullen
                y = Section(y, "NexusPen Pro");
                bool bought = Pro.State == Pro.Why.Bought;
                float sy = y;
                Later(delegate(Graphics g) { Txt(g, Overlay.ProText(), new RectangleF(contentX + RowPad * S, sy, contentW - RowPad * S, 30 * S), T.Text, TitlePx, true, StringAlignment.Near, false); });
                y += 38 * S;
                float px = contentX;
                if (Pro.Subscribed)
                {
                    px += Button(px, y, L.T("Abonnement beheren"), "extern", delegate { if (!About.Open(About.SubscriptionUrl)) Notice(About.SubscriptionUrl); }, false) + 10 * S;
                    Button(px, y, L.T("Voor altijd kopen"), "ster", delegate { ov.ShowPro(null); }, false);
                    y += 46 * S;
                }
                if (!bought)
                {
                    px += Button(px, y, L.T("Koop Pro"), "ster", delegate { ov.ShowPro(null); }, true) + 10 * S;
                    Button(px, y, L.T("Code invullen"), "toetsen", delegate { ov.ShowCode(); }, false);
                    y += 46 * S;
                }
            }
            if (!c.MakerView)
            {
                // klanten zien de pagina Gebruik niet; hun keuze van het akkoordscherm kunnen ze hier veranderen. Uit = ook weg.
                y = Section(y, L.T("Privacy"));
                y = Toggle(y, L.T("Anonieme gebruiksstatistieken"), null, delegate { return c.Usage; }, delegate(bool v) { if (v) Usage.TurnedOn(); c.Usage = v; if (!v) Usage.Clear(); });
            }
            y = Section(y, L.T("Licenties"));
            string[] kinds = { L.T("Icoontjes"), L.T("Lettertype"), L.T("Lettertype"), L.T("Lettertype"), L.T("Lettertype"), L.T("Lettertype"), L.T("Geluiden van de timer") };
            for (int i = 0; i < About.Licenses.Length; i++)
            {
                string[] li = About.Licenses[i];
                string sub = kinds[i] + (li[1].Length > 0 ? ", " + (li[1] == "OFL" ? "SIL Open Font License" : "ISC License") : "");
                y = LinkRow(y, li[0], sub, delegate { license = li; scroll = 0; BuildItems(); Invalidate(); });
            }
        }

        // Een regel die een andere bladzijde opent
        float LinkRow(float y, string title, string sub, Action open)
        {
            Add(new RectangleF(contentX, y, contentW, 44 * S), null, open, delegate(Graphics g, Item it, bool h)
            {
                Theme t = T;
                if (h) RoundFill(g, it.R, t.Hover, 8);
                float half = sub == null ? it.R.Width - 40 * S : it.R.Width * 0.42f;
                Txt(g, title, new RectangleF(it.R.X + RowPad * S, it.R.Y, half, it.R.Height), t.Text, TitlePx, true, StringAlignment.Near, false);
                if (sub != null) Txt(g, sub, new RectangleF(it.R.X + half, it.R.Y, it.R.Width - half - 40 * S, it.R.Height), t.Muted, SubPx, false, StringAlignment.Near, false);
                Icons.Draw(g, "rechts", new RectangleF(it.R.Right - 32 * S, it.R.Y, 20 * S, it.R.Height), 15 * S, t.Muted, 2f);
            });
            return y + 46 * S;
        }

        // De tekst van een licentie, met een knop terug
        void BuildLicense(string[] li)
        {
            float y = Heading(contentTop, li[0], null);
            Button(contentX, y, L.T("Terug"), "links", delegate { license = null; scroll = 0; BuildItems(); Invalidate(); }, false);
            y += 50 * S;
            string text = About.LicenseText(li[2]) ?? "";
            float h;
            using (Font f = F(12, false)) h = TextRenderer.MeasureText(text, f, new Size(Math.Max(1, (int)contentW), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height + 8 * S;
            float x = contentX, w = contentW, y0 = y;
            Later(delegate(Graphics g) { Txt(g, text, new RectangleF(x, y0, w, h), T.Muted, 12, false, StringAlignment.Near, true); });
            Mark(y + h + 20 * S);
        }

        // voor de zelftest: naar Zacht en terug, en wat er op deze plek staat
        public bool PaletteSwitchForTest()
        {
            ShowPage("Pen");
            Func<string> names = delegate { string s = ""; foreach (Item i in items) if (i.Key != null && i.Key.StartsWith("col:")) s += i.Tip + ","; return s; };
            int keep = ov.PaletteIndex; string a = names();
            ClickForTest(L.T("Kleurenset"), 1 - keep);
            string b = names(); int now = ov.PaletteIndex;
            ov.SetPalette(keep); BuildItems();
            return now == 1 - keep && a.Length > 0 && b.Length > 0 && a != b;
        }
        // een echte muisklik op een keuzeknop (via dezelfde weg als jouw muis)
        public bool ClickForTest(string title, int option)
        {
            foreach (Item i in items)
                if (i.TestName == title + ":" + option)
                {
                    MouseEventArgs m = new MouseEventArgs(MouseButtons.Left, 1, (int)(i.R.X + i.R.Width / 2), (int)(i.R.Y + i.R.Height / 2), 0);
                    OnMouseDown(m); OnMouseUp(m);
                    return true;
                }
            return false;
        }
        public void LookForTest(int set) { ShowPage("Pen"); lookSet = set; BuildItems(); Refresh(); }
        public void NewsForTest() { ShowPage("Over"); showNews = true; BuildItems(); Refresh(); }

        // voor de zelftest: een licentie openen
        public void ShowLicenseForTest(int i) { ShowPage("Over"); license = About.Licenses[i]; BuildItems(); Invalidate(); }

        // ---- tekenen
        protected override void OnPaint(PaintEventArgs e)
        {
            if (items.Count == 0) BuildItems();
            Graphics g = e.Graphics;
            Theme t = T;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;   // ClearType en GridFit geven hier rare letterafstand
            g.Clear(t.Bar);
            float W0 = ClientSize.Width, H0 = ClientSize.Height, navW = 236 * S;
            using (SolidBrush b = new SolidBrush(Side)) g.FillRectangle(b, 0, 0, navW, H0);
            using (SolidBrush b = new SolidBrush(t.Sep)) g.FillRectangle(b, (float)Math.Round(navW), 0, Math.Max(1, (float)Math.Round(S)), H0);
            if (!dwmCorners)
            {
                float bw = Math.Max(1, (float)Math.Round((t.Thick ? 2 : 1) * S));
                using (Pen p = new Pen(t.Border, bw)) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(bw / 2, bw / 2, W0 - bw, H0 - bw), 14 * S - bw / 2)) g.DrawPath(p, gp);
            }
            Logo.Draw(g, new RectangleF(22 * S, 18 * S, 28 * S, 28 * S), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
            Txt(g, L.T("Instellingen"), new RectangleF(58 * S, 16 * S, navW - 64 * S, 32 * S), t.Text, 16, true, StringAlignment.Near, false);
            // de lijst links: onder de kop, en alleen zover het venster gaat (hij kan scrollen)
            GraphicsState ns = g.Save();
            g.SetClip(new RectangleF(0, NavTop, navW, H0 - NavTop - 2));
            using (SolidBrush b = new SolidBrush(t.Sep)) foreach (float sy in navSeps) g.FillRectangle(b, 24 * S, (float)Math.Round(sy), navW - 48 * S, Math.Max(1, (float)Math.Round(S)));
            for (int i = 1; i < fixedItems && i < items.Count; i++) items[i].Paint(g, items[i], items[i] == hover && !dragActive);
            if (MaxNavScroll > 0)
            {
                // dun schuifbalkje, zodat je ziet dat er meer is
                float vh = H0 - NavTop, total = navEnd + 12 * S - NavTop;
                float th = Math.Max(30 * S, vh * vh / Math.Max(vh, total)), ty = NavTop + (vh - th) * (navScroll / MaxNavScroll);
                RoundFill(g, new RectangleF(navW - 7 * S, ty + 4 * S, 3 * S, th - 8 * S), T.IsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255), 2);
            }
            g.Restore(ns);
            // de pagina zelf (kan scrollen): alleen binnen het vak rechts van de zijbalk
            float edge = dwmCorners ? 0 : Math.Max(1, (float)Math.Round((t.Thick ? 2 : 1) * S));
            RectangleF view = new RectangleF(navW + 1, edge, W0 - navW - 1 - edge, H0 - edge * 2);
            GraphicsState gs = g.Save();
            g.SetClip(view);
            foreach (Action<Graphics> p in painters) p(g);
            for (int i = fixedItems; i < items.Count; i++) items[i].Paint(g, items[i], items[i] == hover && !dragActive);
            // gescrold: bovenin een vaste strook met de naam van de pagina, dan schuift er niets onder het kruisje door
            if (scroll > 1)
            {
                float bandH = 60 * S;
                using (SolidBrush b = new SolidBrush(t.Bar)) g.FillRectangle(b, view.X, view.Y, view.Width, bandH - view.Y);
                using (SolidBrush b = new SolidBrush(t.Sep)) g.FillRectangle(b, navW + 1, bandH, W0 - navW - 1, Math.Max(1, (float)Math.Round(S)));
                Txt(g, L.T(PageNames[page]), new RectangleF(navW + 30 * S, 0, W0 - navW - 110 * S, bandH), t.Text, 16, true, StringAlignment.Near, false);
            }
            g.Restore(gs);
            if (fixedItems > 0 && items.Count > 0) items[0].Paint(g, items[0], items[0] == hover && !dragActive);   // het kruisje (de lijst links is hierboven al getekend)
            // dun schuifbalkje rechts als de pagina langer is dan het venster
            RectangleF sb = ScrollBarRect();
            if (!sb.IsEmpty)
            {
                bool big = barDragging || sb.Contains(PointToClient(Control.MousePosition));
                float bw = big ? 6 * S : 4 * S;
                RoundFill(g, new RectangleF(W0 - 4 * S - bw, sb.Y + 4 * S, bw, sb.Height - 8 * S), T.IsLight ? Color.FromArgb(big ? 110 : 70, 0, 0, 0) : Color.FromArgb(big ? 110 : 70, 255, 255, 255), 3);
            }
            if (dragActive) PaintDrag(g);   // het gesleepte knopje bovenop alles (ook boven de vaste kop)
            PaintSaved(g, W0, H0);
            if (notice != null && (DateTime.Now - noticeAt).TotalMilliseconds < 3000)
            {
                float nw = Measure(notice, 13, true) + 40 * S;
                RectangleF nr = new RectangleF(W0 - nw - 24 * S, H0 - 56 * S, nw, 38 * S);
                RoundFill(g, nr, Raised, 10); RoundLine(g, nr, t.Accent, 1.5f, 10);
                Txt(g, notice, nr, t.Text, 13, true, StringAlignment.Center, false);
            }
        }

        void PaintDrag(Graphics g)
        {
            if (dragKey == "col")
            {
                // streepje waar de kleur komt, en de kleur zelf onder je muis
                int ci = ColorInsertIndex(dragPos);
                if (colorSlots.Count > 0)
                {
                    RectangleF r = ci < colorSlots.Count ? colorSlots[ci] : colorSlots[colorSlots.Count - 1];
                    float x = ci < colorSlots.Count ? r.X - 4 * S : r.Right + 2 * S;
                    using (SolidBrush b = new SolidBrush(T.Accent)) g.FillRectangle(b, x, r.Y, 3 * S, r.Height);
                }
                Color[] cs = ov.Colors;
                if (dragFrom >= 0 && dragFrom < cs.Length)
                    using (SolidBrush b = new SolidBrush(cs[dragFrom])) g.FillEllipse(b, dragPos.X - 14 * S, dragPos.Y - 14 * S, 28 * S, 28 * S);
                return;
            }
            int ins = InsertIndex(dragPos);
            if (ins >= 0)
            {
                // een oranje streepje waar de knop komt (dwars op de balk)
                RectangleF last = barSlots.Count > 0 ? barSlots[barSlots.Count - 1] : new RectangleF(barArea.X + 30 * S, barArea.Y + 30 * S, 36 * S, 36 * S);
                RectangleF r = ins < barSlots.Count ? barSlots[ins] : new RectangleF(last.Right + 2 * S, last.Y, 1, last.Height);
                using (SolidBrush b = new SolidBrush(T.Accent))
                    g.FillRectangle(b, r.X - 2 * S, r.Y - 2 * S, 3 * S, r.Height + 4 * S);
            }
            RectangleF ghost = new RectangleF(dragPos.X - 23 * S, dragPos.Y - 23 * S, 46 * S, 46 * S);
            GraphicsState st = g.Save();
            g.TranslateTransform(ghost.X + ghost.Width / 2, ghost.Y + ghost.Height / 2); g.RotateTransform(-4); g.TranslateTransform(-(ghost.X + ghost.Width / 2), -(ghost.Y + ghost.Height / 2));
            using (SolidBrush b = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(ghost.X + 3 * S, ghost.Y + 6 * S, ghost.Width, ghost.Height), 11 * S)) g.FillPath(b, gp);
            RoundFill(g, ghost, Raised, 11);
            RoundLine(g, ghost, (dragFrom >= 0 && trayArea.Contains(dragPos)) ? ColorTranslator.FromHtml("#EF4444") : T.Accent, 1.5f, 11);
            if (dragKey == "|") using (SolidBrush b = new SolidBrush(T.Muted)) g.FillRectangle(b, ghost.X + ghost.Width / 2 - 1 * S, ghost.Y + 10 * S, 2 * S, ghost.Height - 20 * S);
            else Icons.Draw(g, Toolbar.IconOf(dragKey), ghost, 22 * S, T.Text, 2f);
            g.Restore(st);
        }

        // ---- muis
        // eerst de zijbalk en het kruisje (die liggen bovenop), dan de pagina (alleen wat te zien is)
        Item ItemAt(Point p)
        {
            for (int i = Math.Min(fixedItems, items.Count) - 1; i >= 0; i--)
                if (!items[i].Inert && items[i].R.Contains(p) && (i == 0 || (p.Y >= NavTop && p.Y < ClientSize.Height - 2))) return items[i];   // de lijst links: niet onder de kop
            if (p.X <= 236 * S) return null;
            if (scroll > 1 && p.Y < 60 * S) return null;   // onder de vaste kop: niets klikbaar
            for (int i = items.Count - 1; i >= fixedItems; i--) if (!items[i].Inert && items[i].R.Contains(p)) return items[i];
            return null;
        }
        Point pressAt; Item pressed;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Item it = ItemAt(e.Location);
            if (it != null && it.Key != null && it.Key.StartsWith("col:"))
            {
                int ci = int.Parse(it.Key.Substring(4));
                // kruisje rechtsboven: meteen weghalen
                if (hover == it && ColorBadge(it.R).Contains(e.Location) && ov.ColorCount > 1) { RemoveColorAt(ci); return; }   // alleen als het kruisje al te zien was
                pressed = it; pressAt = e.Location; dragActive = false; dragFrom = ci; dragKey = "col"; Capture = true;
                return;
            }
            if (it != null && hover == it && it.Key != null && it.Key.StartsWith("bar:") && !it.Key.EndsWith(":|") && KeyBadge(it.R).Contains(e.Location))
            {
                string[] bp = it.Key.Split(new char[] { ':' }, 3);
                int bi;
                if (bp.Length == 3 && bp[2] != "instellingen" && int.TryParse(bp[1], out bi)) { RemoveKeyFromBar(bi); return; }
            }
            if (it != null && it.Key != null)
            {
                // knop in Werkbalk: slepen begint pas als je beweegt
                pressed = it; pressAt = e.Location; dragActive = false;
                List<string> layout = Toolbar.Layout(Cfg);
                if (it.Key.StartsWith("bar:"))
                {
                    string[] parts = it.Key.Split(new char[] { ':' }, 3);
                    int idx;
                    if (parts.Length < 3 || !int.TryParse(parts[1], out idx) || idx >= layout.Count || layout[idx] != parts[2]) { pressed = null; BuildItems(); Invalidate(); return; }  // balk is intussen veranderd
                    dragFrom = idx; dragKey = parts[2];
                }
                else { dragFrom = -1; dragKey = it.Key.Substring(5); }
                Capture = true;
                return;
            }
            if (it != null) { if (it.Click != null) it.Click(); if (!IsDisposed) Invalidate(); return; }
            RectangleF sbr = ScrollBarRect();
            if (!sbr.IsEmpty && e.X >= ClientSize.Width - 14 * S)
            {
                // schuifbalkje vastpakken (of ernaast klikken: daarheen springen)
                if (!sbr.Contains(e.Location)) ScrollTo(scroll + (e.Y < sbr.Y ? -1 : 1) * (ClientSize.Height - 80 * S));
                barDragging = true; panFromY = e.Y; panFromScroll = scroll; Capture = true; Invalidate();
                return;
            }
            if (MaxScroll > 0 && e.X > 236 * S && e.Y >= 60 * S)
            {
                // op een lege plek slepen = scrollen (handig met een vinger of pen)
                panning = true; panFromY = e.Y; panFromScroll = scroll; Capture = true;
                return;
            }
            if (e.X > 236 * S && e.Y < 60 * S || e.X < 236 * S && e.Y < 56 * S)
            {
                W.ReleaseCapture();
                W.SendMessage(Handle, W.WM_NCLBUTTONDOWN, new IntPtr(W.HTCAPTION), IntPtr.Zero);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (panning) { ScrollTo(panFromScroll - (e.Y - panFromY)); return; }
            if (barDragging)
            {
                RectangleF sb = ScrollBarRect();
                float room = Math.Max(1, ClientSize.Height - sb.Height);
                ScrollTo(panFromScroll + (e.Y - panFromY) * MaxScroll / room);
                return;
            }
            if (pressed != null)
            {
                if (!dragActive && (Math.Abs(e.X - pressAt.X) > 4 || Math.Abs(e.Y - pressAt.Y) > 4)) dragActive = true;
                if (dragActive) { dragPos = e.Location; Cursor = Cursors.Default; Invalidate(); StartDragScroll(); }   // gewone muiswijzer, ook tijdens het slepen
                return;
            }
            Item it = ItemAt(e.Location);
            // knoppen op de Werkbalk-pagina: de naam staat er al onder. Alleen als je over die naam gaat (die kan te lang zijn
            // en afgekapt), komt de hele naam in een tipje.
            Item label = it == null ? KeyLabelAt(e.Location) : null;
            if (it != hover || label != labelHover)
            {
                if (it != hover) Invalidate();
                hover = it; labelHover = label;
                bool keyTile = it != null && it.Key != null && it.Key.StartsWith("tray:");   // in de bak staat de naam er al onder
                bool barKey = it != null && it.Key != null && it.Key.StartsWith("bar:") && !it.Key.EndsWith(":|");
                // alleen bij kleine knopjes met alleen een icoontje: bij al het andere staat de uitleg er al
                bool small = it != null && it.R.Width <= 56 * S && it.R.Height <= 56 * S;
                // alleen als de naam niet helemaal past (afgekapt): anders staat hij er al
                if (label != null && label.Tip != null && Measure(label.Tip, 10, false) > label.R.Width + 18 * S) tip.Show(label.Tip, this, (int)(label.R.X - 9 * S), (int)(label.R.Bottom + 20 * S), 2500);
                else if (barKey && it.Tip != null) { tip.Show(it.Tip, this, (int)it.R.X, (int)(it.R.Bottom + 8 * S), 2500); }   // de naam, net als in de echte balk
                else if (it != null && it.Tip != null && small && !keyTile) tip.Show(it.Tip, this, (int)it.R.X, (int)(it.R.Bottom + 6 * S), 2500);
                else tip.Hide(this);
            }
            Cursor = it != null ? (it.Key != null || it.PlainCursor ? Cursors.Default : Cursors.Hand) : Cursors.Default;   // slepen kan gewoon met de muiswijzer
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (panning || barDragging) { panning = barDragging = false; Capture = false; Invalidate(); return; }
            if (pressed == null) return;
            bool was = dragActive;
            Item wasItem = pressed;
            pressed = null; dragActive = false;   // eerst opruimen, dan loslaten (anders ruimt CaptureChanged het al op)
            Capture = false;
            if (dragKey == "col") { dragKey = null; if (was) DropColor(e.Location); else if (wasItem.Click != null) wasItem.Click(); Invalidate(); return; }
            if (was) DropKey(e.Location);
            else if (wasItem.Key != null && wasItem.Key.StartsWith("tray:")) { AddKeyToBar(wasItem.Key.Substring(5)); return; }   // klik op een knop in de bak: erbij
            Invalidate();
        }

        // muis kwijt tijdens slepen (Alt+Tab): geen spookknop laten hangen
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && pressed != null) { pressed = null; dragActive = false; Invalidate(); }
            if (!Capture && (panning || barDragging)) { panning = barDragging = false; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = null; labelHover = null; tip.Hide(this); Invalidate(); }
    }
}
