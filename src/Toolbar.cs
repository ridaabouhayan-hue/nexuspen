using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ De werkbalk (Studio-balk, liggend of staand)
    // De knoppen staan in een catalogus. De volgorde (en welke erin staan) komt uit Settings.BarLayout,
    // zodat je ze in Instellingen kunt slepen en met rechtsklik kunt verbergen.
    class Toolbar : BarForm
    {
        // vervagen als je muis weggaat (Uiterlijk), maar niet met een open venstertje of tijdens groter maken
        protected override bool CanFade { get { return true; } }
        protected override bool StayAwake { get { return AnyPopupOpen || sizing; } }
        public const string DefaultLayout = "muis|pen,markeer,laser,vormen,tekst,gum,kleur|focus,loep|undo,wis|bord,timer,foto,opnemen|instellingen,weg";

        // alle knoppen die in de balk kunnen; wat niet in de standaardbalk staat, zit achter de drie puntjes (Meer)
        public static readonly string[] Catalog = { "muis", "selecteer", "pen", "krijt", "kalligrafie", "markeer", "laser", "vormen", "lijn", "pijl", "rechthoek", "cirkel",
            "tekst", "gum", "kleur", "snel", "stempel", "focus", "loep", "pixel", "timer", "undo", "redo", "wis", "bord", "foto", "opnemen", "afbeelding", "opslaan", "instellingen", "afsluiten", "weg" };

        public static string NameOf(string key)
        {
            switch (key)
            {
                case "muis": return L.T("Muis");
                case "selecteer": return L.T("Selecteren");
                case "pen": return L.T("Pen");
                case "krijt": return L.T("Krijt");
                case "kalligrafie": return L.T("Kalligrafie");
                case "markeer": return L.T("Markeerstift");
                case "laser": return L.T("Laserpen");
                case "vormen": return L.T("Vormen");
                case "lijn": return L.T("Lijn");
                case "pijl": return L.T("Pijl");
                case "rechthoek": return L.T("Rechthoek");
                case "cirkel": return L.T("Cirkel");
                case "tekst": return L.T("Tekst");
                case "gum": return L.T("Gum");
                case "kleur": return L.T("Kleur en dikte");
                case "stempel": return L.T("Stempel");
                case "focus": return L.T("Spotlicht");
                case "loep": return L.T("Vergrootglas");
                case "timer": return L.T("Timer");
                case "undo": return L.T("Ongedaan maken");
                case "redo": return L.T("Opnieuw");
                case "wis": return L.T("Alles wissen");
                case "bord": return L.T("Bord");
                case "foto": return L.T("Schermafbeelding");
                case "afbeelding": return L.T("Afbeelding");
                case "opnemen": return L.T("Opnemen");
                case "pixel": return L.T("Verpixelen");
                case "snel": return L.T("Snelle kleuren");
                case "opslaan": return L.T("Opslaan");
                case "instellingen": return L.T("Instellingen");
                case "afsluiten": return L.T("NexusPen afsluiten");
                case "weg": return L.T("Wegschuiven");
                case "|": return L.T("Streep");
            }
            return key;
        }

        public static bool IsQuickColor(string k) { return k == "snel"; }
        // oude namen (1.10): kleur1 tot en met kleur4 waren vier losse knoppen, nu een blokje "snel"
        static bool OldQuick(string k) { return k.Length == 6 && k.StartsWith("kleur") && k[5] >= '1' && k[5] <= '4'; }

        public static string IconOf(string key)
        {
            switch (key)
            {
                case "weg": return "op";
                case "kleur": case "snel": return "kleuren";
                case "wis": return "prullenbak";
                case "loep": return "zoom";
                default: return key;
            }
        }

        public static List<string> Layout(Settings c)
        {
            string src = string.IsNullOrEmpty(c.BarLayout) ? DefaultLayout : c.BarLayout;
            List<string> list = new List<string>();
            foreach (string group in src.Split('|'))
            {
                if (list.Count > 0) list.Add("|");
                foreach (string k0 in group.Split(','))
                {
                    string k = k0.Trim();
                    if (OldQuick(k)) k = "snel";
                    if (Array.IndexOf(Catalog, k) >= 0 && !list.Contains(k)) list.Add(k);
                }
            }
            // Instellingen kan nooit verdwijnen: anders kom je er niet meer bij
            if (!list.Contains("instellingen")) { if (list.Count > 0) list.Add("|"); list.Add("instellingen"); }
            return list;
        }

        public static string LayoutString(List<string> keys)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            bool first = true;
            foreach (string k in keys)
            {
                if (k == "|") { sb.Append('|'); first = true; continue; }
                if (!first) sb.Append(',');
                sb.Append(k); first = false;
            }
            return sb.ToString();
        }

        ColorPopup colorPopup;
        EraserPopup eraserPopup;
        RecordPopup recordPopup;
        ShapePopup shapePopup;
        StampPopup stampPopup;
        ProPopup proPopup; string proKey;
        BoardPopup boardPopup;
        OverflowPopup overflowPopup;
        MiniBar miniBar;
        Lipje lipje;
        LogoTile tile;
        WidthTip widthTip;
        Toast toast;
        Dictionary<string, Item> byKey = new Dictionary<string, Item>();
        List<Item> seps = new List<Item>();
        List<string> overflow = new List<string>();
        Item gripItem, handleItem, logoItem;
        bool docked, collapsed, hiddenShot;
        bool shortening;
        int shortenPreview;
        List<Item> buttonOrder = new List<Item>();
        System.Windows.Forms.Timer flash;

        public bool Docked { get { return docked; } }
        public bool Collapsed { get { return collapsed; } }

        public Toolbar(Overlay o) : base(o)
        {
            draggable = true;
            Text = App.Name;
            Point start = (ov.Cfg.ToolbarX != -1 || ov.Cfg.ToolbarY != -1)
                ? new Point(ov.Cfg.ToolbarX + 20, ov.Cfg.ToolbarY + 20)
                : new Point(Screen.PrimaryScreen.WorkingArea.Left + 40, Screen.PrimaryScreen.WorkingArea.Top + 40);
            S = W.UiScaleAt(start) * ov.Cfg.BarZoom;
            vertical = ov.Cfg.Vertical;
            BarAlpha = OpacityValue;
            // vanaf 1.2.6 staat krijt niet meer standaard in de balk: stond krijt nog aan van de krijtknop, dan weer gewone pen
            // vanaf 1.3.0: timer en vergrootglas ook in een eigen (aangepaste) balk zetten, een keer
            if (!ov.Cfg.Buttons130)
            {
                ov.Cfg.Buttons130 = true;
                if (!string.IsNullOrEmpty(ov.Cfg.BarLayout))
                {
                    List<string> keys = Layout(ov.Cfg);
                    if (!keys.Contains("loep")) { int fi = keys.IndexOf("focus"); keys.Insert(fi >= 0 ? fi + 1 : BeforeEnd(keys), "loep"); }
                    if (!keys.Contains("timer")) { int bi = keys.IndexOf("bord"); keys.Insert(bi >= 0 ? bi + 1 : BeforeEnd(keys), "timer"); }
                    ov.Cfg.BarLayout = LayoutString(keys);
                }
                ov.Cfg.Save();
            }
            // vanaf 1.4.0: de knop Afbeelding een keer in een eigen balk zetten (naast de schermafbeelding, anders achter het bord)
            if (!ov.Cfg.ImageButtonAdded)
            {
                ov.Cfg.ImageButtonAdded = true;
                if (!string.IsNullOrEmpty(ov.Cfg.BarLayout))
                {
                    List<string> keys = Layout(ov.Cfg);
                    if (!keys.Contains("afbeelding"))
                    {
                        int fi = keys.IndexOf("foto"); if (fi < 0) fi = keys.IndexOf("timer"); if (fi < 0) fi = keys.IndexOf("bord");
                        keys.Insert(fi >= 0 ? fi + 1 : BeforeEnd(keys), "afbeelding");
                        ov.Cfg.BarLayout = LayoutString(keys);
                    }
                }
                ov.Cfg.Save();
            }
            // vanaf 1.10.0: de knop Verpixelen een keer in je balk zetten (bij Spotlicht en Vergrootglas)
            if (!ov.Cfg.PixelButtonAdded)
            {
                ov.Cfg.PixelButtonAdded = true;
                if (!string.IsNullOrEmpty(ov.Cfg.BarLayout))
                {
                    List<string> keys = Layout(ov.Cfg);
                    if (!keys.Contains("pixel"))
                    {
                        int fi = keys.IndexOf("loep"); if (fi < 0) fi = keys.IndexOf("focus"); if (fi < 0) fi = keys.IndexOf("stempel");
                        keys.Insert(fi >= 0 ? fi + 1 : BeforeEnd(keys), "pixel");
                        ov.Cfg.BarLayout = LayoutString(keys);
                    }
                }
                ov.Cfg.Save();
            }
            // vanaf 1.9.0: de knop Opnemen een keer in een eigen balk zetten (naast de schermafbeelding)
            if (!ov.Cfg.RecordButtonAdded)
            {
                ov.Cfg.RecordButtonAdded = true;
                if (!string.IsNullOrEmpty(ov.Cfg.BarLayout))
                {
                    List<string> keys = Layout(ov.Cfg);
                    if (!keys.Contains("opnemen"))
                    {
                        int fi = keys.IndexOf("foto"); if (fi < 0) fi = keys.IndexOf("afbeelding"); if (fi < 0) fi = keys.IndexOf("timer");
                        keys.Insert(fi >= 0 ? fi + 1 : BeforeEnd(keys), "opnemen");
                        ov.Cfg.BarLayout = LayoutString(keys);
                    }
                }
                ov.Cfg.Save();
            }
            if (!ov.Cfg.ChalkChecked) { ov.Cfg.ChalkChecked = true; if (!Layout(ov.Cfg).Contains("krijt")) ov.Cfg.Chalk = false; ov.Cfg.Save(); }
            flash = new System.Windows.Forms.Timer();
            flash.Interval = 1700;
            flash.Tick += delegate { flash.Stop(); Invalidate(); };
            Rebuild();
            if (ov.Cfg.ToolbarX != -1 || ov.Cfg.ToolbarY != -1) Location = new Point(ov.Cfg.ToolbarX, ov.Cfg.ToolbarY);
            else ResetPosition();
            EnsureOnScreen();
            FitBarToScreen();
            LocationChanged += delegate { if (Visible) { ov.Cfg.ToolbarX = Left; ov.Cfg.ToolbarY = Top; } ClosePopups(); };
        }

        // In de taakbalk tonen (instelbaar). Klik op het icoon in de taakbalk = in- of uitklappen.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                madeInTaskbar = ov != null && ov.Cfg.InTaakbalk;
                if (madeInTaskbar) { cp.ExStyle &= ~W.WS_EX_TOOLWINDOW; cp.ExStyle |= 0x40000; }
                return cp;
            }
        }

        byte OpacityValue { get { int i = ov.Cfg.OpacityIndex; return (byte)(i == 1 ? 230 : i == 2 ? 204 : 255); } }

        // expand: ingeklapt weer openklappen (niet bij een schermwissel: dan blijft ingeklapt ingeklapt, alleen op een plek die er nog is)
        public void ResetPosition() { ResetPosition(true); }
        public void ResetPosition(bool expand)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (vertical) Location = new Point(wa.Left + (int)(12 * S), wa.Top + (wa.Height - Height) / 2);
            else Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (int)(12 * S));
            if (docked) Undock();
            if (collapsed && expand) ov.ExpandAll();
        }

        public void EnsureOnScreen() { EnsureOnScreen(true); }
        public void EnsureOnScreen(bool expand)
        {
            Rectangle me = Bounds;
            foreach (Screen sc in Screen.AllScreens)
                if (sc.WorkingArea.IntersectsWith(new Rectangle(me.X + 10, me.Y + 10, 20, 20))) return;
            ResetPosition(expand);
        }

        // Thema, grootte, stand, hoeken, volgorde of taal veranderd
        bool madeInTaskbar;
        public void Restyle()
        {
            Point keep = Location;
            vertical = ov.Cfg.Vertical;
            BarAlpha = OpacityValue;
            ClosePopups();
            HideMiniBar();
            // het venster alleen opnieuw maken als de taakbalk-keuze verandert (dat zit in CreateParams)
            if (IsHandleCreated && madeInTaskbar != ov.Cfg.InTaakbalk) RecreateHandle();
            madeInTaskbar = ov.Cfg.InTaakbalk;
            Rebuild();
            Location = keep;
            EnsureOnScreen();
            FitBarToScreen();
            ApplyCaptureSetting();
            foreach (BarForm f in new BarForm[] { lipje, tile, miniBar, widthTip, toast, colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                if (f != null && !f.IsDisposed) { f.ApplyCaptureSetting(); f.S = S; }
            if (lipje != null && lipje.Visible) lipje.Restyle();
            if (tile != null && tile.Visible) tile.RebuildKeepCenter();   // andere grootte of thema: het logo blijft op zijn plek
        }

        public void Refresh2()
        {
            Invalidate();
            foreach (Form f in new Form[] { colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, miniBar, overflowPopup })
                if (f != null && f.Visible) f.Invalidate();
        }

        // verbergen bij schermdelen of opnemen: opnieuw toepassen op de balk en al zijn venstertjes
        public void ApplyCaptureToAll()
        {
            ApplyCaptureSetting();
            foreach (BarForm f in new BarForm[] { lipje, tile, miniBar, widthTip, toast, colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                if (f != null && !f.IsDisposed) f.ApplyCaptureSetting();
        }

        // Snelle kleuren in de balk aan of uit (vier rondjes met je eerste vier kleuren, achter de kleurknop)
        public bool HasQuickColors { get { return Layout(ov.Cfg).Contains("snel"); } }
        public void ToggleQuickColors() { SetQuickColors(HasQuickColors ? 0 : Math.Max(1, ov.Cfg.QuickColors)); }
        // hoeveel snelle kleuren in de balk (0 = geen); ze komen achter de kleurknop
        public void SetQuickColors(int n)
        {
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            n = Math.Max(0, Math.Min(Settings.MaxQuickColors, n));
            List<string> keys = Layout(ov.Cfg);
            if (n == 0) keys.Remove("snel");
            else
            {
                ov.Cfg.QuickColors = n;
                if (!keys.Contains("snel")) { int at = keys.IndexOf("kleur"); keys.Insert(at >= 0 ? at + 1 : keys.Count, "snel"); }
            }
            ov.Cfg.BarLayout = LayoutString(keys);
            ov.Cfg.Save();
            ov.ApplySettings();
            ov.RefreshSettingsWindow();
            Usage.Log("instelling", "snelle kleuren", n.ToString());
        }

        public void KeepAllOnTop()
        {
            ov.KeepRecordingOnTop();
            foreach (Form f in new Form[] { this, colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup, miniBar, lipje, tile, toast })
                if (f != null && f.Visible && f.IsHandleCreated) W.KeepOnTop(f.Handle);
        }

        // ---- opbouw
        public float BW { get { int i = ov.Cfg.SizeIndex; return (i == 0 ? 31 : i == 2 ? 44 : 36) * S; } }

        // ruimte langs de balk en dwars erop; het logo krijgt rondom dezelfde afstand tot de rand
        float PadMain { get { return (vertical ? 5 : 6) * S; } }
        float PadCross { get { return (vertical ? 6 : 4) * S; } }
        float LogoLen { get { return BW + 2 * (PadCross - PadMain); } }

        float Long(float bw, float bh) { return vertical ? bh : bw; }
        float Cross(float bw, float bh) { return vertical ? bw : bh; }
        RectangleF Rect(float pos, float cross, float len, float thick) { return vertical ? new RectangleF(cross, pos, thick, len) : new RectangleF(pos, cross, len, thick); }

        public override void Rebuild() { seps.Clear(); byKey.Clear(); buttonOrder.Clear(); gripItem = null; handleItem = null; base.Rebuild(); }

        protected override void Build()
        {
            float bw = BW, bh = vertical ? bw - 6 * S : bw, gap = 2 * S;
            float padMain = PadMain, padCross = PadCross;
            float pos = padMain, cross = padCross;
            float thick = vertical ? bw : bh;

            // geen greep meer: met het logo versleep je de balk, en een klik op het logo klapt alles in
            float lb = LogoLen;
            logoItem = Add(Rect(pos, cross, lb, thick), L.T("Klik = alles inklappen, slepen = de balk verplaatsen") + "  (" + Shortcuts.Show(ov.Cfg.HotkeyHide) + ")", null);
            gripItem = logoItem;
            logoItem.Paint = PaintLogo;
            logoItem.RightClick = delegate { ShowLogoMenu(PointToScreen(new Point((int)logoItem.R.X, (int)logoItem.R.Bottom))); };
            pos += lb;

            List<string> layout = Layout(ov.Cfg);
            int total = 0;
            foreach (string k in layout) if (k != "|") total++;
            int limit = shortening ? Math.Max(1, Math.Min(total, shortenPreview)) : ov.Cfg.ShortenAt <= 0 || ov.Cfg.ShortenAt >= total ? total : ov.Cfg.ShortenAt;
            if (!shortening && fitLimit > 0) limit = Math.Min(limit, fitLimit);
            extras = Extras(layout);
            overflow.Clear();
            // eerst weten wat er achter Meer gaat: dan kan Meer op een logische plek, voor Wegschuiven, Afsluiten en Instellingen
            int pc = 0; bool anyOver = false;
            foreach (string k in layout) { if (k == "|") continue; if (pc >= limit && k != "instellingen") anyOver = true; else pc++; }
            bool wantMore = anyOver || extras.Count > 0, morePlaced = false;
            int placed = 0;
            bool needSep = true;
            foreach (string k in layout)
            {
                if (k == "|") { needSep = true; continue; }
                if (placed >= limit && k != "instellingen") { overflow.Add(k); continue; }   // Instellingen blijft altijd staan
                if (wantMore && !morePlaced && (k == "weg" || k == "afsluiten" || k == "instellingen"))
                {
                    // Meer, in zijn eigen groepje, net voor de knoppen om weg te gaan
                    AddSep(ref pos, cross, thick); needSep = false;
                    AddMore(ref pos, cross, bw, bh, gap);
                    morePlaced = true;
                    AddSep(ref pos, cross, thick);
                }
                if (needSep) { AddSep(ref pos, cross, thick); needSep = false; }
                if (k == "snel")
                {
                    float ql = QuickLen(bw, bh, gap);
                    buttonOrder.Add(AddQuickColors(pos, cross, Cross(bw, bh), Long(bw, bh), gap, ql));
                    pos += ql + gap;
                    placed++;
                    continue;
                }
                Item it = AddButton(k, Rect(pos, cross, Long(bw, bh), Cross(bw, bh)));
                buttonOrder.Add(it);
                pos += Long(bw, bh) + gap;
                placed++;
            }
            if (wantMore && !morePlaced)
            {
                AddSep(ref pos, cross, thick);
                AddMore(ref pos, cross, bw, bh, gap);
            }
            // sleeprandje om de balk in te korten
            float hl = 12 * S;
            handleItem = new Item(); handleItem.R = Px(Rect(pos, cross, hl, thick)); handleItem.Paint = PaintHandle;
            handleItem.Tip = L.T("Sleep om de balk in te korten");
            pos += hl + padMain - 2 * S;

            float tot = thick + padCross * 2;
            ClientSize = vertical ? new Size((int)Math.Ceiling(tot), (int)Math.Ceiling(pos)) : new Size((int)Math.Ceiling(pos), (int)Math.Ceiling(tot));
        }

        // Meer: de knoppen achter het randje en alle knoppen die niet in je balk staan (een klik en je gebruikt ze)
        void AddMore(ref float pos, float cross, float bw, float bh, float gap)
        {
            float ow = vertical ? bh : bw;
            Item more = Add(Rect(pos, cross, ow, Cross(bw, bh)), L.T("Meer knoppen"), delegate { ToggleOverflow(); });
            more.Paint = PaintOverflow;
            byKey["meer"] = more;
            pos += ow + gap;
        }

        void AddSep(ref float pos, float cross, float thick)
        {
            float m = (vertical ? 4 : 5) * S;
            Item sep = new Item();
            float one = Math.Max(1, Px(S));   // streepje van hele pixels: scherp
            sep.R = vertical ? new RectangleF(Px(cross + thick / 2 - 11 * S), Px(pos + m), Px(22 * S), one) : new RectangleF(Px(pos + m), Px(cross + thick / 2 - 11 * S), one, Px(22 * S));
            seps.Add(sep);
            pos += m * 2 + 1 * S;
        }

        // ---- snelle kleuren: kleine rondjes met je eerste kleuren, in vierkantjes van vier of op een rij
        int QuickCount { get { return Math.Max(1, Math.Min(Math.Min(Settings.MaxQuickColors, ov.Cfg.QuickColors), Math.Max(1, ov.Colors.Length))); } }

        float QuickLen(float bw, float bh, float gap)
        {
            int n = QuickCount; float cell = Long(bw, bh);
            if (ov.Cfg.QuickStyle == 0) { int slots = (n + 3) / 4; return slots * cell + (slots - 1) * gap; }
            float d = Math.Min(cell, Cross(bw, bh)) * 0.44f;
            return Math.Max(cell * 0.75f, n * d * 1.32f + d * 0.5f);
        }

        Item AddQuickColors(float pos, float cross, float thick, float cell, float gap, float len)
        {
            Overlay o = ov;
            int n = QuickCount;
            bool square = o.Cfg.QuickStyle == 0;
            float small = Math.Min(cell, thick);
            float d = small * (square ? 0.33f : 0.44f);
            Item first = null;
            for (int i = 0; i < n; i++)
            {
                int ci = i;
                float along, across, hl, hc;   // middelpunt langs en dwars op de balk, en de klikruimte
                if (square)
                {
                    int slot = i / 4, q = i % 4;
                    float off = d * 0.66f;
                    // vierkantje: linksboven, rechtsboven, linksonder, rechtsonder (ook in een staande balk)
                    float qx = (q % 2 == 0 ? -off : off), qy = (q < 2 ? -off : off);
                    along = pos + slot * (cell + gap) + cell / 2 + (vertical ? qy : qx);
                    across = cross + thick / 2 + (vertical ? qx : qy);
                    hl = cell / 2; hc = thick / 2;
                }
                else
                {
                    float step = d * 1.32f, total = n * step;
                    along = pos + (len - total) / 2 + step * i + step / 2;
                    across = cross + thick / 2;
                    hl = step; hc = thick;
                }
                RectangleF hit = vertical ? new RectangleF(across - hc / 2, along - hl / 2, hc, hl) : new RectangleF(along - hl / 2, across - hc / 2, hl, hc);
                PointF mid = vertical ? new PointF(across, along) : new PointF(along, across);
                Item it = Add(hit, null, delegate { Use("snel"); ClosePopups(); if (ci >= o.Colors.Length) return; o.UseColorTool(); o.SetColor(ci); Invalidate(); });
                it.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    Color[] cols = o.Colors;
                    if (ci >= cols.Length) return;
                    Color col = cols[ci];
                    bool on = o.ColorIndex == ci && o.DrawMode;
                    float dd = d * (hv ? 1.12f : 1f);
                    if (on) using (Pen p = new Pen(T.IsLight ? Color.Black : Color.White, 1.4f * S)) g.DrawEllipse(p, mid.X - dd / 2 - 2.5f * S, mid.Y - dd / 2 - 2.5f * S, dd + 5 * S, dd + 5 * S);
                    using (SolidBrush b = new SolidBrush(col)) g.FillEllipse(b, mid.X - dd / 2, mid.Y - dd / 2, dd, dd);
                    if (Theme.Luma(col) > 0.9 || Theme.Luma(col) < 0.12) using (Pen p = new Pen(T.IsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(90, 255, 255, 255), 1)) g.DrawEllipse(p, mid.X - dd / 2, mid.Y - dd / 2, dd, dd);
                };
                it.Tip = ci < o.Colors.Length ? Palette.NameOf(o.PaletteIndex, o.Colors[ci]) : null;
                it.Key = "snel";
                Item me = it;
                it.RightClick = delegate { ShowButtonMenu(me); };
                if (first == null) { first = it; byKey["snel"] = it; }
            }
            return first;
        }

        // Eén knop uit de catalogus maken
        Item AddButton(string key, RectangleF r)
        {
            Overlay o = ov;
            Item it = null;
            switch (key)
            {
                case "muis": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Muis: gewoon klikken op je scherm"), "") + "  (Esc)", Tool.Mouse); break;
                case "selecteer": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Selecteren en verplaatsen"), "selecteer"), Tool.Select); break;
                case "pen":
                    it = Button(r, "pen", Shortcuts.Tip(L.T("Pen"), "pen"), delegate
                        {
                            Use(key); ClosePopups();
                            // staan krijt of kalligrafie als eigen knop in de balk, dan is deze knop de gewone pen
                            List<string> lay = Layout(o.Cfg);
                            if (lay.Contains("krijt")) o.Cfg.Chalk = false;
                            if (lay.Contains("kalligrafie")) o.Cfg.PenStyle = 0;
                            o.Cfg.Save(); o.SetTool(Tool.Pen); o.RefreshSettingsWindow();
                        },
                        delegate
                        {
                            List<string> lay = Layout(o.Cfg);
                            return o.DrawMode && o.CurrentTool == Tool.Pen && !(o.Cfg.Chalk && lay.Contains("krijt")) && !(!o.Cfg.Chalk && o.Cfg.PenStyle == 1 && lay.Contains("kalligrafie"));
                        }, null);
                    break;
                case "kalligrafie":
                    it = Button(r, "kalligrafie", L.T("Kalligrafiepen: dik en dun, zoals een schuine penpunt"), delegate { Use(key); ClosePopups(); o.Cfg.Chalk = false; o.Cfg.PenStyle = 1; o.Cfg.Save(); o.SetTool(Tool.Pen); o.RefreshSettingsWindow(); },
                        delegate { return o.DrawMode && o.CurrentTool == Tool.Pen && !o.Cfg.Chalk && o.Cfg.PenStyle == 1; }, null);
                    break;
                case "krijt":
                    it = Button(r, "krijt", L.T("Krijt: een pen met een korrelige streep, zoals krijt op een bord"), delegate { Use(key); ClosePopups(); o.Cfg.Chalk = true; o.Cfg.Save(); o.SetTool(Tool.Pen); o.RefreshSettingsWindow(); },
                        delegate { return o.DrawMode && o.CurrentTool == Tool.Pen && o.Cfg.Chalk; }, null);
                    break;
                case "markeer": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Markeerstift"), "markeer"), Tool.Marker); break;
                case "laser": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Laserpen, verdwijnt vanzelf"), "laser"), Tool.Laser); break;
                case "lijn": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Lijn"), "lijn"), Tool.Line); break;
                case "pijl": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Pijl"), "pijl"), Tool.Arrow); break;
                case "rechthoek": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Rechthoek"), "rechthoek"), Tool.Rect); break;
                case "cirkel": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Cirkel"), "cirkel"), Tool.Ellipse); break;
                case "tekst": it = ToolBtn(r, key, Shortcuts.Tip(L.T("Tekst"), "tekst"), Tool.Text); break;
                case "gum":
                    it = Button(r, "gum", Shortcuts.Tip(L.T("Gum, of rechtermuisknop ingedrukt. Muiswiel of knijpen = groter of kleiner"), "gum"),
                        delegate { Use(key); ClosePopups(); o.SetTool(Tool.Eraser); }, delegate { return o.DrawMode && o.CurrentTool == Tool.Eraser; }, null);
                    break;
                case "vormen":
                    it = Button(r, "vormen", L.T("Vormen: lijn, pijl, rechthoek, cirkel"), delegate { Use(key); TogglePopup(ref shapePopup, key); },
                        delegate { return o.DrawMode && Overlay.IsShape(o.CurrentTool); }, delegate { return IsOpen(shapePopup); });
                    it.Paint = PaintShapeButton;
                    break;
                case "kleur":
                    it = Add(r, L.T("Kleur en dikte (muiswiel of knijpen op het touchpad)"), delegate { Use(key); if (!IsOpen(colorPopup)) o.UseColorTool(); TogglePopup(ref colorPopup, key); });   // alleen bij openen: dichtdoen verandert niets
                    it.Paint = PaintColorButton;
                    break;
                case "stempel":
                    it = Button(r, "stempel", Shortcuts.Tip(L.T("Stempel: vinkje, kruis, ster, vraagteken of nummer"), "stempel"),
                        delegate { Use(key); o.SetTool(Tool.Stamp); TogglePopup(ref stampPopup, key); },
                        delegate { return o.DrawMode && o.CurrentTool == Tool.Stamp; }, null);
                    break;
                case "focus":
                    it = Button(r, "focus", Shortcuts.Tip(L.T("Spotlicht: alleen rond je muis is het licht. Muiswiel = groter of kleiner. Rechtsklik = rond of rechthoek"), "focus"),
                        delegate { Use(key); ClosePopups(); o.ToggleFocus(); }, delegate { return o.DrawMode && o.CurrentTool == Tool.Focus; }, null);
                    break;
                case "loep":
                    it = Button(r, "zoom", Shortcuts.Tip(L.T("Vergrootglas: gaat met je muis mee. Klik = vastzetten op die plek. Muiswiel = meer of minder groot. Rechtsklik = vorm en vergroting"), "loep"),
                        delegate { Use(key); ClosePopups(); o.ToggleLoupe(); }, delegate { return o.DrawMode && o.CurrentTool == Tool.Loupe; }, null);
                    break;
                case "timer":
                    it = Button(r, "timer", L.T("Timer: kies een tijd en start. Je cursisten zien hem ook bij schermdelen"),
                        delegate { Use(key); ClosePopups(); o.ToggleTimer(); }, delegate { return o.TimerVisible; }, delegate { return o.TimerRunningHidden; });
                    break;
                case "undo":
                    it = Button(r, "undo", Shortcuts.Tip(L.T("Ongedaan maken"), "undo") + ". " + Shortcuts.Tip(L.T("Rechtsklik = opnieuw"), "redo"), delegate { Use(key); o.Undo(); }, null, null);
                    break;
                case "wis":
                    it = Button(r, "prullenbak", L.T("Alles wissen") + ". " + L.T("Terug met Ctrl+Z"), delegate { Use(key); o.ClearAll(); }, null, null);
                    break;
                case "redo":
                    it = Button(r, "redo", Shortcuts.Tip(L.T("Opnieuw"), "redo"), delegate { Use(key); o.Redo(); }, null, null);
                    break;
                case "bord":
                    it = Button(r, "bord", Shortcuts.Tip(L.T("Bord: whiteboard of krijtbord, met lijnen en pagina's"), "bord"),
                        delegate { Use(key); ClosePopups(); StopHoverOpen(); hoverKey = key; o.ToggleBoard(); }, delegate { return o.BoardMode != Board.None && o.DrawMode; }, null);
                    break;
                case "afbeelding":
                    it = Button(r, "afbeelding", L.T("Afbeelding toevoegen (of plak er een met Ctrl+V)"),
                        delegate { Use(key); ClosePopups(); o.BeginInvoke((MethodInvoker)delegate { o.ChooseImage(); }); }, null, null);
                    break;
                case "pixel":
                    it = ToolBtn(r, "pixel", L.T("Verpixelen: sleep over wat niemand mag zien"), Tool.Pixel);
                    break;
                case "snel":
                    // vanuit het menu met verborgen knoppen: het kleurvenster
                    it = Add(r, L.T("Snelle kleuren"), delegate { Use(key); if (!IsOpen(colorPopup)) o.UseColorTool(); TogglePopup(ref colorPopup, "kleur"); });
                    break;
                case "opnemen":
                    // opnemen: een venstertje met de keuzes; tijdens het opnemen is dit de rode stopknop
                    it = Button(r, "opnemen", L.T("Opnemen") + "  (" + Shortcuts.Show(o.Cfg.HotkeyRecord) + ")",
                        delegate { Use(key); if (o.Recording) { ClosePopups(); o.StopRecording(true); } else TogglePopup(ref recordPopup, key); }, null, null);
                    it.Paint = delegate(Graphics g, Item item, bool hv)
                    {
                        RectangleF hl = Highlight(item.R);
                        if (o.Recording || ShowRecordingForTest)
                        {
                            using (GraphicsPath gp = Svg.RoundRect(hl, 7 * S)) using (SolidBrush b = new SolidBrush(Color.FromArgb(hv ? 220 : 239, hv ? 38 : 68, hv ? 38 : 68))) g.FillPath(b, gp);
                            float d = IconSize * 0.46f;
                            using (GraphicsPath sq = Svg.RoundRect(new RectangleF(item.R.X + (item.R.Width - d) / 2, item.R.Y + (item.R.Height - d) / 2, d, d), 2 * S)) g.FillPath(Brushes.White, sq);
                            return;
                        }
                        if (hv || IsOpen(recordPopup)) using (GraphicsPath gp = Svg.RoundRect(hl, 7 * S)) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillPath(b, gp);
                        Icons.Draw(g, "opnemen", item.R, IconSize, T.Icon, StrokeW);
                    };
                    break;
                case "foto":
                    it = Button(r, "foto", Shortcuts.Tip(L.T("Schermafbeelding, naar Afbeeldingen\\NexusPen en het klembord"), "foto"),
                        delegate { Use(key); ClosePopups(); o.Screenshot(); }, null, null);
                    break;
                case "opslaan":
                    it = Button(r, "opslaan", Shortcuts.Tip(L.T("Opslaan: je tekening staat er de volgende keer weer"), "opslaan"),
                        delegate
                        {
                            Use(key); ClosePopups();
                            if (o.SaveExplicit()) SavedFeedback();
                        }, null, null);
                    it.Paint = PaintSave;
                    break;
                case "instellingen":
                    it = Button(r, "instellingen", L.T("Instellingen"), delegate { Use(key); ClosePopups(); o.ShowSettings(null); }, null, null);
                    break;
                case "afsluiten":
                    it = Button(r, "afsluiten", L.T("NexusPen afsluiten. Je tekening wordt eerst bewaard"), delegate { Use(key); ClosePopups(); ov.AskQuit(); }, null, null);
                    it.Muted = true;
                    break;
                case "weg":
                    it = Button(r, vertical ? "links" : "op", L.T("Wegschuiven naar de rand. Je tekeningen blijven staan"), delegate { Use(key); DockAway(); }, null, null);
                    it.Muted = true;
                    break;
            }
            if (it == null) it = Add(r, key, null);
            it.Key = key;
            if (Pro.IsPro(key) && it.Click != null)
            {
                // na de proef: een Pro-knop laat het Pro-venster zien (stoppen met opnemen en de timer wegdoen kan altijd)
                Action real = it.Click;
                it.Click = delegate
                {
                    bool closing = (key == "opnemen" && o.Recording) || (key == "timer" && o.TimerVisible);
                    if (!closing && !Pro.Active) { o.NeedPro(NameOf(key)); return; }
                    real();
                };
            }
            if (key == "undo") it.RightClick = delegate { o.Redo(); };
            else it.RightClick = delegate { ShowButtonMenu(it); };
            byKey[key] = it;
            return it;
        }

        Item ToolBtn(RectangleF r, string icon, string tipText, Tool t)
        {
            Overlay o = ov;
            string key = icon;
            return Button(r, icon, tipText, delegate { Use(key); ClosePopups(); o.SetTool(t); },
                delegate { return t == Tool.Mouse ? (!o.DrawMode || o.CurrentTool == Tool.Mouse) : o.DrawMode && o.CurrentTool == t; }, null);
        }

        void Use(string key) { Usage.Log("klik", key, "balk"); }

        // een klein slotje op de knoppen van Pro (alleen als Pro er niet is)
        protected override void PaintOverlay(Graphics g)
        {
            // het Pro-kaartje staat open: de knop waar het over gaat krijgt een oranje rand (en een oranje slotje)
            string open = IsOpen(proPopup) ? proKey : null;
            foreach (Item it in items)
            {
                if (it.Key == null) continue;
                bool me = it.Key == open;
                if (me)
                    using (GraphicsPath gp = Svg.RoundRect(RectangleF.Inflate(Highlight(it.R), -1 * S, -1 * S), 7 * S))
                    {
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(56, T.Accent))) g.FillPath(b, gp);
                        using (Pen p = new Pen(T.Accent, 2f * S)) g.DrawPath(p, gp);
                    }
                if (!Pro.Active && Pro.IsPro(it.Key)) PaintLock(g, it.R, it == hover, me);
            }
        }

        protected override void PaintExtra(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(T.Sep)) foreach (Item s in seps) g.FillRectangle(b, s.R);
            if (handleItem != null) PaintHandle(g, handleItem, hoverHandle || shortening);
            if (sizing)
            {
                // grootte aanpassen: een rand in de accentkleur en een hoekje om aan te slepen
                using (Pen p = new Pen(T.Accent, 2.5f * S)) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(1.5f * S, 1.5f * S, ClientSize.Width - 3 * S, ClientSize.Height - 3 * S), 10 * S)) g.DrawPath(p, gp);
                float x = ClientSize.Width - 6 * S, y = ClientSize.Height - 6 * S;
                using (Pen p = new Pen(T.Accent, 2f * S)) { g.DrawLine(p, x - 12 * S, y, x, y - 12 * S); g.DrawLine(p, x - 6 * S, y, x, y - 6 * S); }
            }
        }

        // ---- Grootte aanpassen: alleen als je het zelf aanzet (logo-menu of Instellingen), dan kan het niet per ongeluk
        protected override float ExtraScale { get { return ov.Cfg.BarZoom; } }
        Action sizingDone;
        bool sizing, sizingDrag; float sizingFrom, sizingLen; Point sizingAt;
        public bool Sizing { get { return sizing; } }

        public void StartSizing()
        {
            if (collapsed || docked || !Visible) return;
            ClosePopups(); HideMiniBar(); StopHoverOpen();
            sizing = true; sizingFrom = ov.Cfg.BarZoom;
            clickWasDown = true;   // de klik waarmee je dit aanzette (in een menu of Instellingen) telt niet als "ergens anders"
            Invalidate();
            sizingDone = delegate { StopSizing(true); };
            ShowToastAction(L.T("Sleep aan de balk of draai aan het muiswiel. Esc = terug."), L.T("Klaar"), "vink", sizingDone);
            if (toast != null && !toast.IsDisposed) toast.KeepOpen();
            Usage.Log("menu", "grootte-aanpassen", "");
        }

        public void StopSizing(bool keep)
        {
            if (!sizing) return;
            sizing = false; sizingDrag = false; Capture = false;
            if (!keep) SetBarZoom(sizingFrom);
            if (!IsDisposed) FitBarToScreen();   // nu mogen er weer knoppen bij of af
            ov.Cfg.Save();
            if (toast != null && !toast.IsDisposed && toast.HasAction(sizingDone)) toast.Hide();   // alleen onze eigen melding
            sizingDone = null;
            Invalidate();
            ov.RefreshSettingsWindow();
        }

        public void ResetBarZoom() { SetBarZoom(1f); ov.Cfg.Save(); }

        void SetBarZoom(float z)
        {
            Point keep = Location;
            z = Math.Max(0.6f, Math.Min(2.5f, z));
            float baseS = W.UiScaleAt(new Point(keep.X + 10, keep.Y + 10));
            if (Math.Abs(baseS * z - S) < S * 0.004f) return;   // te klein verschil: niet opnieuw tekenen
            ov.Cfg.BarZoom = z; S = baseS * z;
            Rebuild();
            Location = keep;
            FitBarToScreen();
            if (S < baseS * z * 0.995f) ov.Cfg.BarZoom = Math.Max(0.6f, S / baseS);   // groter past niet op dit scherm: dan ook niet groter onthouden
        }

        // De balk past altijd op het scherm: zo nodig kleiner, en helemaal binnen de rand.
        // Jouw eigen grootte blijft bewaard: is een scherm te klein (bijvoorbeeld bij dupliceren naar een beamer),
        // dan wordt de balk alleen tijdelijk kleiner. Komt je gewone scherm terug, dan heeft hij weer jouw maat.
        public void FitBarToScreen() { FitBarToScreen(new Point(Left + 10, Top + 10)); }
        void FitBarToScreen(Point c)
        {
            if (collapsed || docked) return;
            Rectangle wa = Screen.FromPoint(c).WorkingArea;
            float want = W.UiScaleAt(c) * ov.Cfg.BarZoom;
            float wasS = S; int wasLimit = fitLimit;
            FitLength(want, (vertical ? wa.Height : wa.Width) * 0.98f);
            if (Math.Abs(S - wasS) > want * 0.004f || fitLimit != wasLimit) { Point k = Location; Rebuild(); Location = k; }
            else S = wasS;
            int x = Math.Max(wa.Left, Math.Min(wa.Right - Width, Left)), y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, Top));
            if (x != Left || y != Top) Location = new Point(x, y);
        }

        // Te lang voor dit scherm? Een beetje te lang: iets kleiner. Veel te lang (staand op een laag scherm):
        // even groot, en de laatste knoppen gaan achter de drie puntjes. Dat is tijdelijk, je eigen balk verandert niet.
        int fitLimit;   // 0 = alles past
        void FitLength(float want, float room)
        {
            int total = 0;
            foreach (string k in Layout(ov.Cfg)) if (k != "|") total++;
            int n = ov.Cfg.ShortenAt > 0 ? Math.Min(ov.Cfg.ShortenAt, total) : total;
            int wasLimit = fitLimit;
            S = want; fitLimit = 0;
            // tijdens Grootte aanpassen blijven dezelfde knoppen staan: alleen de maat verandert
            if (sizing && wasLimit > 0) { n = Math.Min(n, wasLimit); fitLimit = n; }
            float len = LengthWith(n);
            if (len <= room) return;
            if (!sizing && room / len < 0.85f)
            {
                while (n > 5 && len > room) len = LengthWith(--n);
                fitLimit = n;
            }
            if (len > room) S = Math.Max(want * 0.25f, want * room / len);
        }
        float LengthWith(int n) { return HandleStart(n) + 12 * S + PadMain - 2 * S; }
        public int FitLimitForTest { get { return fitLimit; } }

        protected override void AfterDpiChange() { FitBarToScreen(); }

        // Liggend of staand gekozen in Instellingen: meteen draaien, en netjes langs de rand van dit scherm
        public void Turn(bool standing)
        {
            if (ov.Cfg.Vertical == standing) return;
            Rectangle wa = Screen.FromPoint(new Point(Left + 10, Top + 10)).WorkingArea;
            ov.Cfg.Vertical = standing;
            ov.ApplySettings();
            if (vertical) Location = new Point(wa.Left + (int)(12 * S), Math.Max(wa.Top, wa.Top + (wa.Height - Height) / 2));
            else Location = new Point(Math.Max(wa.Left, wa.Left + (wa.Width - Width) / 2), wa.Top + (int)(12 * S));
            ov.Cfg.ToolbarX = Left; ov.Cfg.ToolbarY = Top; ov.Cfg.Save();
            Usage.Log("stand", standing ? "staand" : "liggend", "instellingen");
        }

        // Schermen veranderd (uitbreiden, dupliceren, beamer eraf, andere schaal): alles opnieuw passend en scherp
        public void ScreensChanged()
        {
            ClosePopups();
            HideMiniBar();
            EnsureOnScreen(false);   // beamer eraf terwijl je ingeklapt bent: ingeklapt blijven (anders ging de tekenmodus vanzelf weer aan)
            if (collapsed || docked)
            {
                float want = W.UiScaleAt(new Point(Left + 10, Top + 10)) * ov.Cfg.BarZoom;
                if (Math.Abs(S - want) > want * 0.004f) { S = want; Point k = Location; Rebuild(); Location = k; }
            }
            else FitBarToScreen();
            foreach (BarForm f in new BarForm[] { lipje, miniBar, widthTip, toast, colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                if (f != null && !f.IsDisposed) f.S = S;
            if (tile != null && tile.Visible) tile.FitScreen();   // ingeklapt: het logo in de juiste maat voor dit scherm, en in beeld
            if (lipje != null && lipje.Visible) lipje.Restyle();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (sizing) { SetBarZoom(ov.Cfg.BarZoom * (e.Delta > 0 ? 1.06f : 1 / 1.06f)); return; }
            base.OnMouseWheel(e);
        }


        void PaintHandle(Graphics g, Item it, bool h)
        {
            Color c = h ? T.Accent : (T.IsLight ? ColorTranslator.FromHtml("#C4C4CC") : ColorTranslator.FromHtml("#52525B"));
            RectangleF r = vertical ? new RectangleF(it.R.X + it.R.Width / 2 - 10 * S, it.R.Y + it.R.Height / 2 - 2 * S, 20 * S, 4 * S)
                                    : new RectangleF(it.R.X + it.R.Width / 2 - 2 * S, it.R.Y + it.R.Height / 2 - 10 * S, 4 * S, 20 * S);
            using (SolidBrush b = new SolidBrush(c)) using (GraphicsPath gp = Svg.RoundRect(r, 2 * S)) g.FillPath(b, gp);
        }

        void PaintLogo(Graphics g, Item it, bool h)
        {
            Theme t = T;
            if (h) using (SolidBrush b = new SolidBrush(t.Hover)) using (GraphicsPath gp = Svg.RoundRect(Highlight(it.R), 7 * S)) g.FillPath(b, gp);
            float size = (float)Math.Round(BW * 26f / 38f);
            RectangleF r = new RectangleF(it.R.X + (it.R.Width - size) / 2, it.R.Y + (it.R.Height - size) / 2, size, size);
            Logo.Draw(g, r, t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
        }

        void PaintColorButton(Graphics g, Item it, bool h)
        {
            Theme t = T;
            bool open = IsOpen(colorPopup);
            // net als de andere knoppen: alleen een achtergrond als je erover beweegt of als het venster open is
            if (h || open)
                using (SolidBrush b = new SolidBrush(t.Hover)) using (GraphicsPath gp = Svg.RoundRect(Highlight(it.R), 7 * S)) g.FillPath(b, gp);
            // alleen een gekleurd rondje, ongeveer even groot als een icoontje (zonder witte ring)
            float d = Px(IconSize * 0.85f);
            float cx = Px(it.R.X + it.R.Width / 2), cy = Px(it.R.Y + it.R.Height / 2);
            using (SolidBrush b = new SolidBrush(ov.CurrentColor)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
            if (Theme.Luma(ov.CurrentColor) < 0.15 || Theme.Luma(ov.CurrentColor) > 0.9)   // zwart of wit: een dun randje om hem te zien
                using (Pen p = new Pen(Color.FromArgb(120, t.Icon), 1)) g.DrawEllipse(p, cx - d / 2, cy - d / 2, d, d);
        }

        void PaintShapeButton(Graphics g, Item it, bool h)
        {
            Tool s = ov.LastShape;
            string ic = s == Tool.Line ? "lijn" : s == Tool.Rect ? "rechthoek" : s == Tool.Ellipse ? "cirkel" : "pijl";
            it.Icon = it.Active() ? ic : "vormen";
            it.Paint = null; PaintItem(g, it); it.Paint = PaintShapeButton;
        }

        void PaintSave(Graphics g, Item it, bool h)
        {
            bool justSaved = flash.Enabled;
            it.Icon = justSaved ? "vink" : "opslaan";
            it.Lit = justSaved ? (Func<bool>)delegate { return true; } : null;
            it.Paint = null; PaintItem(g, it); it.Paint = PaintSave;
        }


        void PaintOverflow(Graphics g, Item it, bool h)
        {
            // gewoon een knop met drie puntjes ("meer"), zoals de andere knoppen (zonder rand en zonder getal)
            Theme t = T;
            bool open = IsOpen(overflowPopup);
            // het gereedschap dat je nu gebruikt zit hierachter: dan is dit de gekozen knop
            string now = ov.DrawMode ? Pro.ToolKey(ov.CurrentTool) : null;
            if (now != null && !byKey.ContainsKey(now) && Array.IndexOf(Catalog, now) >= 0)
            {
                it.Icon = vertical ? "puntjesstaand" : "puntjes"; it.Active = delegate { return true; };
                it.Paint = null; PaintItem(g, it); it.Paint = PaintOverflow; it.Icon = null; it.Active = null;
                return;
            }
            if (h || open)
                using (SolidBrush b = new SolidBrush(t.Hover)) using (GraphicsPath gp = Svg.RoundRect(Highlight(it.R), 7 * S)) g.FillPath(b, gp);
            Icons.Draw(g, vertical ? "puntjesstaand" : "puntjes", it.R, IconSize, t.Icon, StrokeW);
        }

        // ---- inkorten met het sleeprandje
        bool hoverHandle;
        Rectangle shortenArea;              // het scherm waar de balk stond bij het vastpakken
        int shortenTotal, shortenAnchor;   // shortenAnchor: waar de balk begon (links of boven) bij het vastpakken
        float shortenOffset;   // afstand tussen de muis en het begin van het randje bij het vastpakken
        System.Windows.Forms.Timer edgeGrow;

        // Muis op het scherm, gemeten vanaf het begin van de balk bij het vastpakken
        float ShortenPos()
        {
            Point m = Control.MousePosition;
            return (vertical ? m.Y : m.X) - shortenAnchor - shortenOffset;
        }

        void ApplyShorten(int n)
        {
            if (n == shortenPreview) return;
            shortenPreview = n;
            Rebuild();
            // past de balk niet meer op het scherm, dan schuift hij op (nooit verder dan waar hij begon)
            Rectangle wa = shortenArea;
            if (vertical) Top = Math.Max(wa.Top, Math.Min(shortenAnchor, wa.Bottom - Height));
            else Left = Math.Max(wa.Left, Math.Min(shortenAnchor, wa.Right - Width));
        }

        // Houd je de muis tegen de rand van het scherm, dan komt er steeds een knop bij
        void EdgeGrowTick()
        {
            if (!shortening || shortenPreview >= shortenTotal) return;
            Point m = Control.MousePosition;
            Rectangle wa = shortenArea;
            bool atEdge = vertical ? m.Y >= wa.Bottom - 3 : m.X >= wa.Right - 3;
            if (!atEdge) return;
            ApplyShorten(shortenPreview + 1);
            shortenOffset = (vertical ? m.Y : m.X) - shortenAnchor - HandleStart(shortenPreview);   // de muis hoort nu bij deze stand
        }

        // Waar zou het randje beginnen met n knoppen? Zelfde rekensom als Build, maar zonder iets te tekenen.
        float HandleStart(int n)
        {
            float bw = BW, bh = vertical ? bw - 6 * S : bw, gap = 2 * S;
            float m = (vertical ? 4 : 5) * S, sepW = m * 2 + 1 * S;
            float pos = PadMain + LogoLen;
            List<string> lay = Layout(ov.Cfg);
            // dezelfde rekensom als Build: Meer staat voor Wegschuiven, Afsluiten of Instellingen (met een streepje ervoor en erna)
            int pc = 0; bool anyOver = false;
            foreach (string k in lay) { if (k == "|") continue; if (pc >= n && k != "instellingen") anyOver = true; else pc++; }
            bool wantMore = anyOver || Extras(lay).Count > 0, morePlaced = false;
            int placed = 0;
            bool needSep = true;
            foreach (string k in lay)
            {
                if (k == "|") { needSep = true; continue; }
                if (placed >= n && k != "instellingen") continue;
                if (wantMore && !morePlaced && (k == "weg" || k == "afsluiten" || k == "instellingen"))
                {
                    pos += sepW + (vertical ? bh : bw) + gap + sepW;
                    needSep = false; morePlaced = true;
                }
                if (needSep) { pos += sepW; needSep = false; }
                pos += (k == "snel" ? QuickLen(bw, bh, gap) : Long(bw, bh)) + gap;
                placed++;
            }
            if (wantMore && !morePlaced) pos += sepW + (vertical ? bh : bw) + gap;
            return pos;
        }

        // Een nieuwe knop zonder vaste buurman: voor Afsluiten, Wegschuiven en Instellingen (niet helemaal achteraan)
        static int BeforeEnd(List<string> keys)
        {
            for (int i = 0; i < keys.Count; i++) if (keys[i] == "afsluiten" || keys[i] == "weg" || keys[i] == "instellingen") return i;
            return keys.Count;
        }

        // De knoppen uit de catalogus die niet in je balk staan
        List<string> extras = new List<string>();
        static List<string> Extras(List<string> layout)
        {
            List<string> l = new List<string>();
            foreach (string k in Catalog) if (k != "|" && !layout.Contains(k)) l.Add(k);
            return l;
        }

        // Een knop uit Meer in je balk zetten: achteraan het zichtbare deel (dus meteen te zien), voor Afsluiten en Instellingen
        public void AddToBar(string key)
        {
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            List<string> keys = Layout(ov.Cfg);
            if (keys.Contains(key)) return;
            int total = 0; foreach (string k in keys) if (k != "|") total++;
            int limit = ov.Cfg.ShortenAt <= 0 || ov.Cfg.ShortenAt >= total ? total : ov.Cfg.ShortenAt;
            if (fitLimit > 0 && fitLimit <= limit) limit = Math.Max(1, fitLimit - 1);   // op een te klein scherm: voor de laatste knop die je ziet
            int at = keys.Count, placed = 0;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] == "|") continue;
                if (placed == limit || keys[i] == "afsluiten" || keys[i] == "instellingen" || keys[i] == "weg") { at = i; break; }
                placed++;
            }
            keys.Insert(at, key);
            if (ov.Cfg.ShortenAt > 0) ov.Cfg.ShortenAt++;
            ov.Cfg.BarLayout = LayoutString(keys);
            ov.Cfg.Save();
            ClosePopups();
            Point loc = Location; Rebuild(); Location = loc; FitBarToScreen();
            ov.RefreshSettingsWindow();
            Usage.Log("werkbalk", "erbij vanuit meer", key);
        }

        bool logoDown;
        Point logoDownAt;

        protected override bool OnPress(MouseEventArgs e)
        {
            // een klik op de balk sluit een open menu; met rechts op een knop met een eigen menu sluit het pas als het nieuwe er staat (geen flits)
            Item under = e.Button == MouseButtons.Right ? ItemAt(e.Location) : null;
            if (under == null || under.RightClick == null || under.Key == "undo") MenuPopup.CloseOpen();
            // grootte aanpassen: overal op de balk slepen maakt hem groter of kleiner (knoppen doen dan even niets)
            if (sizing)
            {
                if (e.Button == MouseButtons.Left) { sizingDrag = true; sizingAt = Control.MousePosition; sizingLen = vertical ? Height : Width; sizingFrom2 = ov.Cfg.BarZoom; Capture = true; }
                return true;
            }
            // het logo: klikken = inklappen, slepen = de balk verplaatsen
            if (e.Button == MouseButtons.Left && logoItem != null && logoItem.R.Contains(e.Location))
            {
                logoDown = true; logoDownAt = e.Location; Capture = true;
                return true;
            }
            if (e.Button == MouseButtons.Left && handleItem != null && RectangleF.Inflate(handleItem.R, 4 * S, 4 * S).Contains(e.Location))
            {
                // eerst de hele balk opmeten (waar zou elke knop staan), dan laten we hem live groeien of krimpen
                // het randje volgt de muis; de balk groeit of krimpt per knop, zonder eerst de hele balk te tonen
                Capture = true;
                ClosePopups();
                shortenTotal = 0;
                foreach (string k in Layout(ov.Cfg)) if (k != "|") shortenTotal++;
                shortenPreview = ov.Cfg.ShortenAt > 0 ? Math.Min(ov.Cfg.ShortenAt, shortenTotal) : shortenTotal;
                if (fitLimit > 0) shortenPreview = Math.Min(shortenPreview, fitLimit);
                shortenAnchor = vertical ? Top : Left;
                shortenArea = Screen.FromRectangle(Bounds).WorkingArea;
                shortenOffset = (vertical ? e.Y : e.X) - HandleStart(shortenPreview);
                shortening = true;
                if (edgeGrow == null) { edgeGrow = new System.Windows.Forms.Timer(); edgeGrow.Interval = 220; edgeGrow.Tick += delegate { EdgeGrowTick(); }; }
                edgeGrow.Start();
                return true;
            }
            return false;
        }

        // ---- zelf slepen: tegen de zijkant wordt de balk meteen staand, tegen boven of onder meteen liggend
        bool dragging;
        Point grab;

        protected override bool BeginCustomDrag(MouseEventArgs e)
        {
            dragging = true; grab = e.Location; Capture = true;
            ClosePopups(); HideMiniBar();
            return true;
        }

        void DragMove()
        {
            Point m = Control.MousePosition;
            Rectangle wa = Screen.FromPoint(m).WorkingArea;
            int edge = (int)(28 * S);
            // alleen aan een echte buitenrand (niet de naad tussen twee schermen). Past hij in de andere stand niet, dan maakt FitBarToScreen hem passend.
            bool full = !vertical && Width > wa.Width - 120;   // van rand tot rand: dan is hij altijd dicht bij de zijkant
            bool nl = m.X - wa.Left < edge && Outer(new Point(wa.Left - 4, m.Y)), nr = wa.Right - m.X < edge && Outer(new Point(wa.Right + 4, m.Y));
            bool nt = m.Y - wa.Top < edge && Outer(new Point(m.X, wa.Top - 4)), nb = wa.Bottom - m.Y < edge && Outer(new Point(m.X, wa.Bottom + 4));
            bool want = vertical;
            if (full) { }
            else if (!vertical && (nl || nr) && !nt && !nb) want = true;
            else if (vertical && (nt || nb) && !nl && !nr) want = false;
            if (want != vertical)
            {
                vertical = want; ov.Cfg.Vertical = want;
                Rebuild();
                FitBarToScreen(m);
                // de muis houdt de balk op ongeveer dezelfde plek vast (bij de greep)
                grab = gripItem != null ? new Point((int)(gripItem.R.X + gripItem.R.Width / 2), (int)(gripItem.R.Y + gripItem.R.Height / 2)) : new Point(Width / 2, Height / 2);
                Usage.Log("stand", want ? "staand" : "liggend", "slepen naar de rand");
            }
            int x = m.X - grab.X, y = m.Y - grab.Y;
            int th = (int)(12 * S);
            if (Math.Abs(x - wa.Left) < th) x = wa.Left; else if (Math.Abs(wa.Right - (x + Width)) < th) x = wa.Right - Width;
            if (Math.Abs(y - wa.Top) < th) y = wa.Top; else if (Math.Abs(wa.Bottom - (y + Height)) < th) y = wa.Bottom - Height;
            x = Math.Max(wa.Left, Math.Min(wa.Right - Width, x));
            y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y));
            Location = new Point(x, y);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (dragging && !Capture) EndDrag();
            if (logoDown && !Capture) logoDown = false;
            if (shortening && !Capture)
            {
                shortening = false; if (edgeGrow != null) edgeGrow.Stop();
                Rebuild();
                if (vertical) Top = shortenAnchor; else Left = shortenAnchor;   // terug waar hij stond
                EnsureOnScreen();
                ov.Cfg.ToolbarX = Left; ov.Cfg.ToolbarY = Top;
            }   // muis kwijt (Alt+Tab): terug naar de bewaarde stand
        }

        // Ligt hier geen ander scherm? Dan is dit een echte rand.
        static bool Outer(Point p)
        {
            foreach (Screen sc in Screen.AllScreens) if (sc.Bounds.Contains(p)) return false;
            return true;
        }

        void EndDrag()
        {
            dragging = false;
            FitBarToScreen();   // een ander scherm kan hoger of lager zijn
            if (ov.BoardMode != Board.None) ov.Rebuild();   // de lijnen op het bord houden rekening met waar de balk staat
            ov.Cfg.ToolbarX = Left; ov.Cfg.ToolbarY = Top; ov.Cfg.Save();
            ov.RefreshSettingsWindow();
        }

        float sizingFrom2;
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (sizing)
            {
                Cursor = Cursors.SizeNWSE;
                if (sizingDrag && (Control.MouseButtons & MouseButtons.Left) == 0) { sizingDrag = false; Capture = false; }
                if (sizingDrag)
                {
                    Point m = Control.MousePosition;
                    float d = vertical ? m.Y - sizingAt.Y : m.X - sizingAt.X;
                    SetBarZoom(sizingFrom2 * Math.Max(40, sizingLen + d) / sizingLen);
                }
                return;
            }
            if (dragging) { DragMove(); Cursor = Cursors.SizeAll; return; }
            if (logoDown)
            {
                if (Math.Abs(e.X - logoDownAt.X) + Math.Abs(e.Y - logoDownAt.Y) > 4)
                {
                    logoDown = false;
                    BeginCustomDrag(new MouseEventArgs(MouseButtons.Left, 1, logoDownAt.X, logoDownAt.Y, 0));
                    DragMove();
                }
                return;
            }
            if (shortening)
            {
                // een knop erbij of eraf zodra je de muis voorbij het midden van die knop sleept
                float p = ShortenPos();
                int n = shortenPreview;
                float best = float.MaxValue;
                for (int i = 1; i <= shortenTotal; i++)
                {
                    float d = Math.Abs(HandleStart(i) - p);
                    if (d < best - 0.5f) { best = d; n = i; }
                }
                ApplyShorten(n);
                return;
            }
            bool hh = handleItem != null && RectangleF.Inflate(handleItem.R, 4 * S, 4 * S).Contains(e.Location);
            if (hh != hoverHandle) { hoverHandle = hh; Invalidate(); if (hh && ov.Cfg.ShowTips) tip.Show(TipLines(handleItem.Tip), this, TipPoint(handleItem), 2500); }
            base.OnMouseMove(e);
            HoverCheck();   // na base: dan weten we over welke knop je nu bent
            if (hh) Cursor = vertical ? Cursors.SizeNS : Cursors.SizeWE;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (sizing) { sizingDrag = false; Capture = false; return; }
            base.OnMouseUp(e);
            if (dragging) { Capture = false; if (dragging) EndDrag(); return; }
            if (logoDown) { logoDown = false; Capture = false; if (logoItem != null && logoItem.R.Contains(e.Location)) ov.CollapseAll(); return; }
            if (!shortening) return;
            shortening = false;
            if (edgeGrow != null) edgeGrow.Stop();
            Capture = false;
            // was hij al korter omdat het scherm te klein is, en liet je hem zo? Dan blijft je eigen keuze staan
            if (fitLimit <= 0 || shortenPreview != fitLimit) ov.Cfg.ShortenAt = shortenPreview >= shortenTotal ? 0 : shortenPreview;
            ov.Cfg.Save();
            Usage.Log("inkorten", ov.Cfg.ShortenAt.ToString(), "balk");
            Point k = Location;
            Rebuild();
            Location = k;
            FitBarToScreen();
            EnsureOnScreen();
            ov.Cfg.ToolbarX = Left; ov.Cfg.ToolbarY = Top; ov.Cfg.Save();
        }

        Point TipPoint(Item it)
        {
            return vertical ? new Point((int)(it.R.Right + 10 * S), (int)(it.R.Y + 6 * S)) : new Point((int)it.R.X, (int)(it.R.Bottom + 8 * S));
        }

        // ---- rechtsklik-menu's
        void ShowButtonMenu(Item it)
        {
            Rectangle anchor = RectangleToScreen(Rectangle.Round(it.R));
            Point at = vertical ? PointToScreen(new Point((int)it.R.Right + (int)(4 * S), (int)it.R.Y)) : PointToScreen(new Point((int)it.R.X, (int)(it.R.Bottom + 4 * S)));
            ShowKeyMenu(it.Key, anchor, at);
        }

        // Rechtermuisknop op een knop in Meer: hetzelfde menu als in de balk
        public void ShowKeyMenu(string key, Rectangle anchor, Point at)
        {
            Item it = new Item(); it.Key = key;
            StopHoverOpen(); ClosePopups();   // geen venstertje dat nog even openklapt of blijft staan
            hoverKey = it.Key;                // na het menu niet vanzelf openklappen: pas als je de knop opnieuw aanwijst
            MenuPopup m = new MenuPopup(ov);
            m.Title = NameOf(it.Key);   // kopje: bij welke knop dit menu hoort
            if (it.Key == "loep")
            {
                m.AddCheck(L.T("Rechthoek (om te lezen)"), "rechthoek", ov.Cfg.LoupeShape == 0, delegate { ov.SetLoupeShape(0); });
                m.AddCheck(L.T("Cirkel"), "cirkel", ov.Cfg.LoupeShape == 1, delegate { ov.SetLoupeShape(1); });
                m.AddSeparator();
                foreach (float z0 in new float[] { 2f, 3f, 4f, 6f, 10f })
                {
                    float z = z0;
                    m.AddCheck(L.F("{0} keer zo groot", z), Math.Abs(ov.Cfg.LoupeZoom - z) < 0.01f, delegate { ov.SetLoupeZoom(z); });
                }
                m.AddSeparator();
                m.AddCheck(L.T("Tekenen in het vergrootglas"), ov.Cfg.LoupeDraw, delegate { ov.Cfg.LoupeDraw = !ov.Cfg.LoupeDraw; ov.Cfg.Save(); });
                m.AddCheck(L.T("Muisaanwijzer tonen"), ov.Cfg.LoupeCursor, delegate { ov.Cfg.LoupeCursor = !ov.Cfg.LoupeCursor; ov.Cfg.Save(); ov.ApplySettings(); });
                m.AddSeparator();
            }
            if (it.Key == "muis")
            {
                // klikken laten zien: handig bij uitleg en opnames (ook voor wie meekijkt via Zoom of Teams)
                m.AddCheck(L.T("Klikken laten zien (rode kring)"), ov.Cfg.ClickRings, delegate
                {
                    if (!ov.Cfg.ClickRings && ov.NeedPro(L.T("Klikken laten zien (rode kring)"))) return;
                    ov.Cfg.ClickRings = !ov.Cfg.ClickRings; ov.Cfg.Save(); ov.ApplyKeyHook();
                    Usage.Log("instelling", "klikken laten zien", ov.Cfg.ClickRings ? "aan" : "uit");
                });
                m.AddSeparator();
            }
            if (it.Key == "focus")
            {
                m.AddCheck(L.T("Cirkel"), "cirkel", ov.Cfg.FocusShape == 0, delegate { ov.SetFocusShape(0); });
                m.AddCheck(L.T("Rechthoek (om te lezen)"), "rechthoek", ov.Cfg.FocusShape == 1, delegate { ov.SetFocusShape(1); });
                m.AddCheck(L.T("Vierkant"), "leeg", ov.Cfg.FocusShape == 2, delegate { ov.SetFocusShape(2); });
                m.AddSeparator();
            }
            bool inBar = Layout(ov.Cfg).Contains(it.Key);
            bool locked = !Pro.Active && Pro.IsPro(it.Key);   // geen keuzes van een knop die op slot zit
            if (locked) { m.AddIcon(L.T("Koop Pro"), "ster", delegate { ov.ShowPro(NameOf(it.Key)); }); m.AddSeparator(); }
            // snelle kleuren die niet in je balk staan: geen keuzes die ze er juist in zetten
            if (!locked && !(it.Key == "snel" && !inBar) && AddToolMenu(m, it.Key)) m.AddSeparator();
            if (it.Key != "instellingen" && inBar) m.AddIcon(L.T("Verbergen uit de balk"), "oog", delegate { HideKey(it.Key); });
            m.AddIcon(L.T("Werkbalk aanpassen..."), "instellingen", delegate { ov.ShowSettings("Werkbalk"); });
            m.Anchor = anchor;
            m.ShowAt(at);
        }

        // Rechtermuisknop op een knop: de keuzes die bij die knop horen, meteen te zetten
        bool AddToolMenu(MenuPopup m, string key)
        {
            Overlay o = ov; Settings c = o.Cfg;
            Action save = delegate { c.Save(); o.ApplySettings(); Refresh2(); o.RefreshSettingsWindow(); };
            switch (key)
            {
                case "pen": case "krijt": case "kalligrafie":
                    // soort pen: gewoon, kalligrafie (dik en dun zoals een schuine penpunt) of krijt
                    m.AddCheck(L.T("Gewone pen"), "pen", !c.Chalk && c.PenStyle == 0, delegate { c.Chalk = false; c.PenStyle = 0; save(); o.SetTool(Tool.Pen); });
                    m.AddCheck(L.T("Kalligrafiepen"), "kalligrafie", !c.Chalk && c.PenStyle == 1, delegate { if (o.NeedPro(NameOf("kalligrafie"))) return; c.Chalk = false; c.PenStyle = 1; save(); o.SetTool(Tool.Pen); });
                    m.AddCheck(L.T("Krijt"), "krijt", c.Chalk, delegate { if (o.NeedPro(NameOf("krijt"))) return; c.Chalk = true; c.PenStyle = 0; save(); o.SetTool(Tool.Pen); });
                    m.AddSeparator();
                    m.AddCheck(L.T("Vloeiende lijn (rustiger hand)"), c.Smooth, delegate { c.Smooth = !c.Smooth; save(); });
                    m.AddCheck(L.T("Drukgevoeligheid (tabletpen)"), c.Pressure, delegate { c.Pressure = !c.Pressure; save(); });
                    m.AddCheck(L.T("Rand om lijnen en vormen"), c.LineOutline, delegate { if (!c.LineOutline && o.NeedPro(L.T("Rand om lijnen en vormen"))) return; c.LineOutline = !c.LineOutline; save(); });
                    m.AddSeparator();
                    AddWidths(m, Tool.Pen, new float[] { 2, 4, 8, 14 });
                    m.AddSeparator();
                    m.AddIcon(L.T("Peninstellingen openen..."), "instellingen", delegate { o.ShowSettings("Pen"); });
                    return true;
                case "pixel":
                    m.AddCheck(L.T("Blokjes"), "blokjes", c.PixelStyle == 0, delegate { c.PixelStyle = 0; save(); o.SetTool(Tool.Pixel); });
                    m.AddCheck(L.T("Wazig"), "wazig", c.PixelStyle == 1, delegate { c.PixelStyle = 1; save(); o.SetTool(Tool.Pixel); });
                    return true;
                case "snel":
                    m.AddCheck(L.T("Vierkant"), "blokjes", c.QuickStyle == 0, delegate { c.QuickStyle = 0; save(); });
                    m.AddCheck(L.T("Op een rij"), "puntjes", c.QuickStyle == 1, delegate { c.QuickStyle = 1; save(); });
                    if (c.QuickColors < Settings.MaxQuickColors && c.QuickColors < o.Colors.Length) m.AddIcon(L.T("Een kleur erbij"), "plus", delegate { SetQuickColors(c.QuickColors + 1); });
                    if (c.QuickColors > 1) m.AddIcon(L.T("Een kleur minder"), "min", delegate { SetQuickColors(c.QuickColors - 1); });
                    m.AddIcon(L.T("Snelle kleuren uit de balk halen"), "kruis", delegate { ToggleQuickColors(); });
                    m.AddIcon(L.T("Volgorde van je kleuren aanpassen..."), "kleuren", delegate { o.ShowSettings("Pen"); });
                    return true;
                case "markeer":
                    // de punt: plat (zoals een echte markeerstift) of rond
                    m.AddCheck(L.T("Platte punt"), "rechthoek", c.MarkerFlat, delegate { c.MarkerFlat = true; save(); o.SetTool(Tool.Marker); });
                    m.AddCheck(L.T("Ronde punt"), "cirkel", !c.MarkerFlat, delegate { c.MarkerFlat = false; save(); o.SetTool(Tool.Marker); });
                    m.AddSeparator();
                    AddWidths(m, Tool.Marker, new float[] { 3, 6, 10, 16 });
                    return true;
                case "laser":
                {
                    // hoe lang de lijn te zien is, in seconden (of tot je een nieuwe lijn trekt)
                    foreach (float sec0 in Settings.LaserChoices)
                    {
                        float sec = sec0;
                        string label = sec == 1 ? L.T("1 seconde") : L.F("{0} seconden", sec.ToString(System.Globalization.CultureInfo.CurrentCulture));
                        m.AddCheck(label, c.LaserMode != 2 && Math.Abs(c.LaserSeconds - sec) < 0.05f, delegate { c.LaserMode = 0; c.LaserSeconds = sec; save(); o.SetTool(Tool.Laser); });
                    }
                    m.AddCheck(L.T("Blijft staan (tot een nieuwe lijn)"), c.LaserMode == 2, delegate { c.LaserMode = 2; save(); o.SetTool(Tool.Laser); });
                    return true;
                }
                case "vormen": case "lijn": case "pijl": case "rechthoek": case "cirkel":
                {
                    m.AddCheck(L.T("Rand om lijnen en vormen"), c.LineOutline, delegate { if (!c.LineOutline && o.NeedPro(L.T("Rand om lijnen en vormen"))) return; c.LineOutline = !c.LineOutline; save(); });
                    m.AddSeparator();
                    // dikte van de lijn van de vorm (net als bij de pen); hoe groot de vorm wordt, bepaal je met slepen
                    Tool st = key == "lijn" ? Tool.Line : key == "pijl" ? Tool.Arrow : key == "rechthoek" ? Tool.Rect : key == "cirkel" ? Tool.Ellipse
                        : (Overlay.IsShape(o.CurrentTool) ? o.CurrentTool : o.LastShape);
                    AddWidths(m, st, new float[] { 2, 4, 8, 14 });
                    return true;
                }
                case "tekst":
                    foreach (string fn0 in SettingsForm.FontChoices)
                    {
                        string fn = fn0;
                        if (fn != "Segoe UI" && !Fonts.Has(fn)) continue;
                        m.AddCheckFont(fn, fn, Render.FontOrDefault(c.FontName) == fn || (fn == "Segoe UI" && string.IsNullOrEmpty(c.FontName)), delegate { c.FontName = fn; save(); o.SetTool(Tool.Text); });
                    }
                    m.AddSeparator();
                    m.AddCheck(L.T("Rand om tekst"), c.TextOutline, delegate { c.TextOutline = !c.TextOutline; save(); });
                    m.AddSeparator();
                    foreach (int sz0 in new int[] { 24, 36, 48, 64 })
                    {
                        int sz = sz0;
                        m.AddCheck(L.T("Standaardgrootte") + " " + sz, Math.Abs(c.TextSize - sz) < 1, delegate { c.TextSize = sz; save(); o.SetTool(Tool.Text); });
                    }
                    return true;
                case "gum":
                {
                    m.AddCheck(L.T("Hele lijn"), "lijn", c.EraserMode == 0, delegate { o.SetEraserMode(0); });
                    m.AddCheck(L.T("Stukje"), "stuk", c.EraserMode == 1, delegate { o.SetEraserMode(1); });
                    m.AddSeparator();
                    string[] names = { L.T("Klein"), L.T("Normaal"), L.T("Groot"), L.T("Extra groot") };
                    for (int i = 0; i < EraserPopup.Widths.Length; i++)
                    {
                        float w = EraserPopup.Widths[i];
                        m.AddCheck(names[i], o.CurrentTool == Tool.Eraser && Math.Abs(o.PenWidth - w) < 0.5f, delegate { o.SetTool(Tool.Eraser); o.SetWidth(w); });
                    }
                    return true;
                }
                case "kleur":
                    m.AddCheck(L.T("Fel"), o.PaletteIndex == 0, delegate { o.SetPalette(0); c.Save(); Refresh2(); o.RefreshSettingsWindow(); });
                    m.AddCheck(L.T("Zacht"), o.PaletteIndex == 1, delegate { o.SetPalette(1); c.Save(); Refresh2(); o.RefreshSettingsWindow(); });
                    return true;
                case "stempel":
                    for (int i = 0; i < Render.StampKinds.Length; i++)
                    {
                        int idx = i;
                        m.AddCheck(L.T(Render.StampName(Render.StampKinds[i])), c.StampKind == idx, delegate { c.StampKind = idx; c.Save(); o.SetTool(Tool.Stamp); o.RefreshSettingsWindow(); });
                    }
                    return true;
                case "bord":
                {
                    m.AddCheck(L.T("Scherm"), "scherm", o.BoardMode == Board.None, delegate { o.SetBoard(Board.None); });
                    m.AddCheck(L.T("Whiteboard"), "bord", o.BoardMode == Board.White, delegate { o.SetBoard(Board.White); });
                    m.AddCheck(L.T("Krijtbord"), "krijt", o.BoardMode == Board.Black, delegate { o.SetBoard(Board.Black); });
                    m.AddCheck(L.T("Zwart bord"), "bord", o.BoardMode == Board.Dark, delegate { o.SetBoard(Board.Dark); });
                    m.AddSeparator();
                    string[] bgs = { L.T("Leeg"), L.T("Schrijflijnen"), L.T("Ruitjes"), L.T("Lijntjes") };
                    for (int i = 0; i < bgs.Length; i++)
                    {
                        int idx = i;
                        m.AddCheck(bgs[i], new string[] { "leeg", "schrijflijnen", "ruitjes", "lijnen" }[Math.Min(3, idx)], c.BoardBg == idx, delegate { c.BoardBg = idx; c.Save(); if (o.BoardMode == Board.None) o.SetBoard(Board.White); else o.Rebuild(); o.RefreshSettingsWindow(); });
                    }
                    if (Overlay.OrderedMonitors().Count > 1)
                    {
                        m.AddSeparator();
                        m.AddCheck(L.T("Alleen op ander scherm"), o.OneScreenOn, delegate { o.ToggleOneScreen(); });
                    }
                    return true;
                }
                case "timer":
                    for (int i = 0; i < TimerSound.Names.Length; i++)
                    {
                        int idx = i;
                        m.AddCheck(L.T(TimerSound.Names[i]), c.TimerSound == idx && !c.TimerMute, delegate { c.TimerSound = idx; c.TimerMute = false; c.Save(); TimerSound.Play(idx, true); o.RefreshSettingsWindow(); o.RefreshTimer(); });
                    }
                    m.AddCheck(L.T("Geen geluid"), c.TimerMute, delegate { c.TimerMute = !c.TimerMute; if (c.TimerMute) TimerSound.Stop(); c.Save(); o.RefreshSettingsWindow(); o.RefreshTimer(); });
                    return true;
                case "foto":
                    m.AddIcon(L.T("Map openen"), "mapopen", delegate
                    {
                        try { System.IO.Directory.CreateDirectory(Overlay.ScreenshotDir); System.Diagnostics.Process.Start(SettingsForm.Explorer, "\"" + Overlay.ScreenshotDir + "\""); } catch (Exception ex) { Log.Error("Map openen", ex); }
                    });
                    return true;
            }
            return false;
        }

        // vier vaste diktes voor een gereedschap (zelfde als het schuifje in het kleurvenster)
        void AddWidths(MenuPopup m, Tool t, float[] ws)
        {
            Overlay o = ov;
            string[] names = { L.T("Dun"), L.T("Normaal"), L.T("Dik"), L.T("Extra dik") };
            for (int i = 0; i < ws.Length; i++)
            {
                float w = ws[i];
                bool on = Math.Abs((o.CurrentTool == t || !o.Cfg.PerToolWidth ? o.PenWidth : o.Cfg.WidthFor(t, o.PenWidth)) - w) < 0.5f;   // zonder dikte per gereedschap telt de gewone dikte
                m.AddCheck(names[i], on, delegate { o.SetTool(t); o.SetWidth(w); });
            }
        }

        public void ShowLogoMenu(Point at)
        {
            MenuPopup m = new MenuPopup(ov);
            if (logoItem != null && Visible) m.Anchor = RectangleToScreen(Rectangle.Round(logoItem.R));
            else if (collapsed && tile != null && tile.Visible) m.Anchor = tile.Bounds;   // ingeklapt: het logo-tegeltje
            m.AddIcon(collapsed ? L.T("Uitklappen") : L.T("Inklappen"), collapsed ? "vol" : "volterug", delegate { if (collapsed) ov.ExpandAll(); else ov.CollapseAll(); });
            m.AddIcon(L.T("Instellingen"), "instellingen", delegate { ov.ShowSettings(null); });
            if (!collapsed) m.AddIcon(L.T("Grootte aanpassen"), "groter", delegate { StartSizing(); });
            if (Overlay.OrderedMonitors().Count > 1) m.AddIcon(L.T("Tekening naar het andere scherm"), "naarscherm", delegate { ov.MoveDrawingToOtherScreen(); });
            m.AddSeparator();
            m.AddIcon(L.T("NexusPen afsluiten"), "afsluiten", delegate { ov.AskQuit(); });
            m.ShowAt(at);
        }

        public void HideKey(string key)
        {
            if (key == "instellingen") return;   // blijft altijd in de balk
            if (ov.NeedPro(L.T("Werkbalk aanpassen"))) return;
            List<string> keys = Layout(ov.Cfg);
            keys.Remove(key);
            ov.Cfg.BarLayout = LayoutString(keys);
            ov.Cfg.Save();
            Usage.Log("verberg", key, "rechtsklik");
            Point k = Location; Rebuild(); Location = k; FitBarToScreen();
            ov.RefreshSettingsWindow();
        }

        // ---- kleine vensters naast de balk
        bool IsOpen(Form f) { return f != null && !f.IsDisposed && f.Visible; }

        Rectangle ScreenRect(string key)
        {
            Item it;
            if (!byKey.TryGetValue(key, out it)) it = logoItem;
            Point p = PointToScreen(new Point((int)it.R.X, (int)it.R.Y));
            return new Rectangle(p, new Size((int)it.R.Width, (int)it.R.Height));
        }

        // Waar hoort een los venster (de timer) bij? Bij zijn knop, anders bij Meer, het logo of het randje
        public Rectangle AnchorFor(string key, out bool standing)
        {
            standing = vertical;
            if (IsOpen(tile)) return tile.Bounds;
            if (IsOpen(lipje)) { standing = lipje.Vertical; return lipje.Bounds; }
            return ScreenRect(byKey.ContainsKey(key) ? key : byKey.ContainsKey("meer") ? "meer" : "logo");
        }

        void TogglePopup<T2>(ref T2 popup, string key) where T2 : BarForm
        {
            bool open = IsOpen(popup);
            StopHoverOpen();   // een klik telt, niet meer het wachtende 'erover bewegen'
            // Net open door erover te bewegen, en je klikt meteen: dan wilde je hem openen, hij blijft open
            // (en sluit niet meer vanzelf). Was hij al even open, dan is een klik op de knop gewoon: dicht.
            if (open && popup != null && (object)popup == (object)hoverPopup && (DateTime.Now - hoverOpenedAt).TotalMilliseconds < 900) { hoverPopup = null; return; }
            ClosePopups();
            // dichtgeklikt: niet meteen weer openen doordat de muis nog een pixel op de knop beweegt
            // (pas als je de knop verlaat en er weer op komt, opent erover bewegen hem opnieuw)
            if (open) { hoverKey = key; return; }
            if (popup == null || popup.IsDisposed)
            {
                popup = (T2)Activator.CreateInstance(typeof(T2), new object[] { ov });
                popup.Owner = this;
            }
            popup.S = S; popup.SetVertical(vertical); popup.Rebuild();
            Rectangle anchor = byKey.ContainsKey(key) ? ScreenRect(key) : ScreenRect("meer");
            popup.PlaceNear(anchor, true);
            popup.Show();
            Invalidate();
        }

        // Het kaartje van Pro bij de knop waar je op klikte (staat die niet in de balk: bij Meer of bij het logo)
        public bool ShowProCard(string name)
        {
            if (collapsed || docked || !Visible || hiddenShot) return false;
            string key = null;
            foreach (string k in Catalog) if (name != null && NameOf(k) == name) key = k;
            if (key == null) key = name == L.T("Vervagen") || name == L.T("Meer kleuren") ? "kleur" : name == L.T("Rand om lijnen en vormen") ? "vormen" : name == L.T("Werkbalk aanpassen") ? "meer" : "logo";
            if (!byKey.ContainsKey(key) && byKey.ContainsKey("meer") && key != "logo") key = "meer";
            bool same = IsOpen(proPopup) && proKey == key && proPopup.Name0 == name;
            if (IsOpen(proPopup) && proPopup.Busy) return true;
            if (same && (DateTime.Now - proPopup.OpenedAt).TotalMilliseconds < SystemInformation.DoubleClickTime) return true;   // dubbelklik: gewoon open laten
            clickWasDown = true;   // de klik waarmee je hem opende telt niet als "ergens anders"
            ClosePopups();
            if (same) return true;   // nog een keer op dezelfde knop: dicht
            if (proPopup == null || proPopup.IsDisposed) { proPopup = new ProPopup(ov); proPopup.Owner = this; }
            proKey = key;
            proPopup.S = S; proPopup.SetVertical(vertical);
            proPopup.Open(name, ScreenRect(key));
            return true;
        }
        public void HideProCard() { if (IsOpen(proPopup)) proPopup.Stop(); }
        public ProPopup ProCardForTest { get { return IsOpen(proPopup) ? proPopup : null; } }

        void ToggleOverflow()
        {
            bool open = IsOpen(overflowPopup);
            ClosePopups();
            if (open) return;
            if (overflowPopup == null || overflowPopup.IsDisposed) { overflowPopup = new OverflowPopup(ov); overflowPopup.Owner = this; }
            overflowPopup.Keys = new List<string>(overflow);
            overflowPopup.Extra = new List<string>(extras);
            overflowPopup.S = S; overflowPopup.SetVertical(vertical); overflowPopup.Rebuild();
            overflowPopup.PlaceNear(ScreenRect("meer"), true);
            overflowPopup.Show();
            Invalidate();
        }

        // voor de zelftest: waar staat het ingeklapte logo?
        public Rectangle TileBoundsForTest { get { return tile != null && !tile.IsDisposed && tile.Visible ? tile.Bounds : Rectangle.Empty; } }

        // voor de zelftest: Meer openen en zeggen hoe groot het is
        public Rectangle OpenMoreForTest() { if (!IsOpen(overflowPopup)) ToggleOverflow(); return IsOpen(overflowPopup) ? overflowPopup.Bounds : Rectangle.Empty; }

        // Knop uit het menu met het getal: doen alsof hij in de balk zat
        public void PressFromOverflow(string key)
        {
            ClosePopups();
            Item it = AddButton(key, new RectangleF(0, 0, 1, 1));
            items.Remove(it);
            byKey.Remove(key);        // dan komt een menuutje bij het knopje met het getal
            Usage.Log("klik", key, "menu met getal");
            if (it.Click != null) it.Click();
            Invalidate();
        }

        public void ShowAllButtons()
        {
            ov.Cfg.ShortenAt = 0; ov.Cfg.Save();
            ClosePopups();
            Point k = Location; Rebuild(); Location = k; FitBarToScreen();
            ov.RefreshSettingsWindow();
        }

        // ---- vensters openen door er alleen over te bewegen (vormen, kleur, stempel, bord)
        System.Windows.Forms.Timer hoverOpen, hoverClose;
        string hoverKey;
        BarForm hoverPopup;
        string hoverPopupKey;
        DateTime hoverOpenedAt;

        // Een venstertje (kleur, vormen, stempel, bord...) blijft open zolang je met de balk bezig bent.
        // Klik je ergens anders (in een ander programma), dan gaat het dicht, zodat het nooit voor je werk blijft staan.
        // Op de tekenlaag zelf regelt de tekenlaag dat al (die sluit ze bij elke klik).
        bool clickWasDown;
        static readonly uint MyPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        public void WatchClickElsewhere()
        {
            bool down = (W.GetAsyncKeyState(0x01) & 0x8000) != 0 || (W.GetAsyncKeyState(0x02) & 0x8000) != 0;
            if (down && !clickWasDown && sizing)
            {
                Point m = Control.MousePosition;
                bool onToast = toast != null && !toast.IsDisposed && toast.Visible && toast.Bounds.Contains(m);
                if (!Bounds.Contains(m) && !onToast) StopSizing(true);   // ergens anders geklikt: klaar
            }
            if (down && !clickWasDown && AnyPopupOpen)
            {
                try
                {
                    Point m = Control.MousePosition;
                    IntPtr h = W.GetAncestor(W.WindowFromPoint(new W.POINT(m.X, m.Y)), 2);   // GA_ROOT
                    uint pid; W.GetWindowThreadProcessId(h, out pid);
                    if (h == IntPtr.Zero || pid != MyPid) ClosePopups();
                }
                catch { }
            }
            clickWasDown = down;
        }
        int leaveTicks;

        void StopHoverOpen() { if (hoverOpen != null) hoverOpen.Stop(); hoverKey = null; }

        static bool HasPopup(string k) { return (Pro.Active || !Pro.IsPro(k)) && (k == "vormen" || k == "kleur" || k == "stempel" || k == "bord"); }

        void HoverCheck()
        {
            string k = hover != null ? hover.Key : null;
            if (MenuPopup.IsOpen) { hoverKey = k; if (hoverOpen != null) hoverOpen.Stop(); return; }   // een menu staat open: niets ertussendoor laten flitsen (en daarna pas weer als je de knop opnieuw aanwijst)
            if (k != null && HasPopup(k))
            {
                if (k == hoverKey) return;
                hoverKey = k;
                if (Shielded(Control.MousePosition)) { if (hoverOpen != null) hoverOpen.Stop(); return; }   // net een venster weggesprongen: pas openen als je de knop weer verlaat en terugkomt
                if (hoverOpen == null)
                {
                    hoverOpen = new System.Windows.Forms.Timer(); hoverOpen.Interval = 280;
                    hoverOpen.Tick += delegate { hoverOpen.Stop(); if (hover != null && hover.Key == hoverKey) OpenByHover(hoverKey); };
                }
                hoverOpen.Stop(); hoverOpen.Start();
            }
            else { hoverKey = null; if (hoverOpen != null) hoverOpen.Stop(); }
        }

        void OpenByHover(string k)
        {
            BarForm f = k == "vormen" ? (BarForm)shapePopup : k == "kleur" ? (BarForm)colorPopup : k == "stempel" ? (BarForm)stampPopup : k == "gum" ? (BarForm)eraserPopup : boardPopup;
            if (IsOpen(f)) return;
            switch (k)
            {
                case "vormen": TogglePopup(ref shapePopup, k); f = shapePopup; break;
                case "kleur": TogglePopup(ref colorPopup, k); f = colorPopup; break;
                case "stempel": TogglePopup(ref stampPopup, k); f = stampPopup; break;
                case "gum": TogglePopup(ref eraserPopup, k); f = eraserPopup; break;
                default: TogglePopup(ref boardPopup, k); f = boardPopup; break;
            }
            hoverPopup = f; hoverPopupKey = k; leaveTicks = 0; hoverOpenedAt = DateTime.Now;
            if (hoverClose == null)
            {
                hoverClose = new System.Windows.Forms.Timer(); hoverClose.Interval = 150;
                hoverClose.Tick += delegate { HoverCloseTick(); };
            }
            hoverClose.Start();
        }

        // Ben je met de muis weg van de knop en het venster, dan gaat het venster na een halve seconde dicht
        void HoverCloseTick()
        {
            if (hoverPopup == null || hoverPopup.IsDisposed || !hoverPopup.Visible) { hoverPopup = null; hoverClose.Stop(); return; }
            if (Control.MouseButtons != MouseButtons.None) { leaveTicks = 0; return; }   // je sleept nog (bijvoorbeeld het schuifje)
            Point m = Control.MousePosition;
            // het venster, de knop, en de strook ertussen
            Rectangle pr = hoverPopup.Bounds, br = byKey.ContainsKey(hoverPopupKey) ? ScreenRect(hoverPopupKey) : Bounds;
            pr.Inflate((int)(10 * S), (int)(10 * S)); br.Inflate((int)(4 * S), (int)(4 * S));
            bool over = pr.Contains(m) || br.Contains(m);
            // de strook tussen knop en venster (zo breed als de knop), zodat je er rustig naartoe kunt
            Rectangle bridge = vertical ? Rectangle.FromLTRB(Math.Min(br.Right, pr.Left), br.Top, Math.Max(br.Right, pr.Left), br.Bottom)
                                        : Rectangle.FromLTRB(br.Left, Math.Min(br.Bottom, pr.Top), br.Right, Math.Max(br.Bottom, pr.Top));
            if (over || bridge.Contains(m)) { leaveTicks = 0; return; }
            if (++leaveTicks >= 4) { hoverPopup.Hide(); hoverPopup = null; hoverClose.Stop(); Invalidate(); }
        }

        // De uitleg van een knop (voor de pagina "Wat doet elke knop" in Instellingen)
        public string TipFor(string key)
        {
            Item old;
            bool had = byKey.TryGetValue(key, out old);
            Item it = AddButton(key, new RectangleF(0, 0, 1, 1));
            items.Remove(it);
            if (had) byKey[key] = old; else byKey.Remove(key);
            return it.Tip ?? "";
        }

        // Kleine vensters alvast klaarzetten (onzichtbaar), zodat ze bij de eerste klik meteen openen
        public void Prewarm()
        {
            try
            {
                if (colorPopup == null) { colorPopup = new ColorPopup(ov); colorPopup.Owner = this; }
                if (shapePopup == null) { shapePopup = new ShapePopup(ov); shapePopup.Owner = this; }
                if (stampPopup == null) { stampPopup = new StampPopup(ov); stampPopup.Owner = this; }
                if (boardPopup == null) { boardPopup = new BoardPopup(ov); boardPopup.Owner = this; }
                foreach (BarForm f in new BarForm[] { colorPopup, shapePopup, stampPopup, boardPopup })
                {
                    f.S = S; f.SetVertical(vertical);
                    IntPtr h = f.Handle;   // venster aanmaken zonder te tonen
                    f.Rebuild();
                    using (Bitmap b = f.RenderBitmap()) { }
                }
            }
            catch (Exception ex) { Log.Error("Vensters klaarzetten", ex); }
        }

        public bool ShowRecordingForTest;   // alleen voor de beelden: de opnameknop zoals hij er tijdens het opnemen uitziet

        // Voor de beelden op GitHub (--reclame): de balk scherp tekenen op een eigen schaal (los van het scherm)
        public Bitmap RenderAtForTest(float scale)
        {
            float keep = S; Point k = Location;
            S = scale; Rebuild();
            Bitmap b = RenderBitmap();
            S = keep; Rebuild(); Location = k;
            return b;
        }

        // Voor de filmpjes op GitHub (--reclame): het midden van een knop op het scherm, of leeg als hij er niet is
        public Point ButtonCenterForTest(string key)
        {
            Item it = null;
            if (key == "logo") it = logoItem; else byKey.TryGetValue(key, out it);
            if (it == null || it.R.Width <= 0) return Point.Empty;
            return PointToScreen(new Point((int)Math.Round(it.R.X + it.R.Width / 2), (int)Math.Round(it.R.Y + it.R.Height / 2)));
        }

        public ColorPopup ColorsForTest { get { return colorPopup; } }

        // Voor de zelftest op GitHub
        public void OpenForTest(string key)
        {
            Item it;
            if (byKey.TryGetValue(key, out it) && it.Click != null) it.Click();
        }

        public void SnapPopupsForTest(Action<Control, string> snap, string name)
        {
            foreach (Form f in new Form[] { colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                if (IsOpen(f)) snap(f, name);
        }

        // Staat er een klein venster van de balk open (kleur, vormen, stempel, bord, verborgen knoppen)?
        public bool AnyPopupOpen
        {
            get
            {
                foreach (Form f in new Form[] { colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                    if (IsOpen(f)) return true;
                return false;
            }
        }

        // het bordvenster laat het zoompercentage zien: bijwerken als je met de toetsen zoomt
        public void RefreshBoardPopup() { if (IsOpen(boardPopup)) boardPopup.Rebuild(); }

        public void ClosePopups()
        {
            StopHoverOpen();
            bool any = false;
            foreach (Form f in new Form[] { colorPopup, shapePopup, stampPopup, boardPopup, eraserPopup, recordPopup, proPopup, overflowPopup })
                if (IsOpen(f) && !(f == proPopup && proPopup.Busy)) { f.Hide(); any = true; }   // tijdens het betalen blijft het kaartje staan
            if (any) Invalidate();   // bij slepen van de balk niet elke beweging opnieuw tekenen
        }

        public void ShowMiniBar(Rectangle sel) { ShowMiniBar(sel, false); }
        public bool MiniBarVisible { get { return miniBar != null && !miniBar.IsDisposed && miniBar.Visible; } }
        public bool MouseOverMiniBar { get { return MiniBarVisible && miniBar.Bounds.Contains(Control.MousePosition); } }

        // keepPlace: het balkje blijft staan waar het staat (bij groter of kleiner maken), zodat je knop onder je muis blijft
        public void ShowMiniBar(Rectangle sel, bool keepPlace)
        {
            if (collapsed || hiddenShot) return;
            if (keepPlace && IsOpen(miniBar)) { Point keep = miniBar.Location; miniBar.Rebuild(); miniBar.Location = keep; return; }
            if (miniBar == null || miniBar.IsDisposed) { miniBar = new MiniBar(ov); miniBar.Owner = this; }
            miniBar.S = W.UiScaleAt(sel.Location);
            miniBar.Rebuild();
            Rectangle wa = Screen.FromRectangle(sel).WorkingArea;
            int x = sel.Right - miniBar.Width, y = sel.Top - miniBar.Height - (int)(8 * miniBar.S);
            if (y < wa.Top + 4) y = sel.Bottom + (int)(8 * miniBar.S);
            x = Math.Max(wa.Left + 4, Math.Min(wa.Right - miniBar.Width - 4, x));
            y = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - miniBar.Height - 4, y));
            miniBar.Location = new Point(x, y);
            if (!miniBar.Visible) miniBar.Show();
            W.KeepOnTop(miniBar.Handle);
        }

        public void HideMiniBar() { if (IsOpen(miniBar)) miniBar.Hide(); }

        public void ShowWidthTip(Point screenPt, float width, float min, float max, string label)
        {
            if (collapsed) return;
            if (widthTip == null || widthTip.IsDisposed) widthTip = new WidthTip(ov);
            widthTip.S = W.UiScaleAt(screenPt);
            widthTip.Show(screenPt, width, min, max, label);
        }

        // icon: wat er gebeurt (foto bij een schermafbeelding, anders een rustig info-icoontje)
        public void ShowToast(string text, string bold, string folder) { ShowToast(text, bold, folder, folder != null ? "foto" : "info"); }

        // Opgeslagen: het knopje wordt even een vinkje, en onderin een melding met een groen vinkje
        public void SavedFeedback()
        {
            flash.Stop(); flash.Start(); Invalidate();
            // alleen beloven dat de tekening terugkomt als dat ook zo is
            bool back = ov.Cfg.KeepDrawing != 0 && ov.HasDrawing;
            ShowToast(back ? L.T("Opgeslagen. Je tekening en instellingen staan er de volgende keer weer.") : L.T("Opgeslagen."), "", null, "vink");
        }

        public void HideToast() { if (toast != null && !toast.IsDisposed && toast.Visible) toast.Hide(); }

        public void ShowToastAction(string text, string label, string icon, Action click)
        {
            if (collapsed) return;
            if (toast == null || toast.IsDisposed) toast = new Toast(ov);
            toast.S = W.UiScaleAt(Control.MousePosition);   // de melding komt bij je muis: die schaal
            toast.ShowAction(text, "", label, icon, click);
        }

        public void ShowToast(string text, string bold, string folder, string icon)
        {
            if (collapsed) return;
            if (toast == null || toast.IsDisposed) toast = new Toast(ov);
            toast.S = W.UiScaleAt(Control.MousePosition);   // de melding komt bij je muis: die schaal
            toast.ShowMessage(text, bold, folder, icon);
        }

        // ---- wegschuiven naar de rand: de tekeningen blijven staan
        public void DockForTest() { DockAway(); }
        void DockAway()
        {
            StopSizing(true);
            ClosePopups();
            HideMiniBar();
            docked = true;
            if (lipje == null || lipje.IsDisposed) lipje = new Lipje(ov, this);
            lipje.Place(Bounds, vertical);
            lipje.Show();
            Hide();
            Usage.Log("wegschuiven", "", "balk");
        }

        // Balk op deze plek zetten, maar helemaal binnen het scherm, en de plek onthouden
        void PlaceInside(Point p, Point onScreen)
        {
            Rectangle wa = Screen.FromPoint(onScreen).WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(wa.Right - Width, p.X)), y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, p.Y));
            Location = new Point(x, y);
            ov.Cfg.ToolbarX = x; ov.Cfg.ToolbarY = y;
        }

        public void Undock()
        {
            docked = false;
            if (lipje != null && lipje.Visible && lipjeMoved)
            {
                // het lipje is versleept: de balk komt terug bij het lipje, staand aan een zijkant en liggend boven of onder
                Point c = lipje.Center;
                if (lipje.Vertical != vertical) { ov.Cfg.Vertical = lipje.Vertical; ov.ApplySettings(); }
                PlaceInside(new Point(c.X - Width / 2, c.Y - Height / 2), c);
            }
            lipjeMoved = false;
            if (lipje != null) lipje.Hide();
            if (!collapsed) { FitBarToScreen(); Show(); W.KeepOnTop(Handle); }   // in de tussentijd gedraaid, of een ander scherm
        }

        // ---- inklappen: alles weg, alleen het logo blijft
        public void ShowCollapsed()
        {
            StopSizing(true);
            collapsed = true;
            ClosePopups(); HideMiniBar();
            if (widthTip != null) widthTip.Hide();
            if (lipje != null) lipje.Hide();
            if (tile == null || tile.IsDisposed) tile = new LogoTile(ov, this);
            int logoSize = (int)Math.Round(BW * 26f / 38f);
            int tileSide = vertical ? Width : Height;
            Point c;
            if (Visible && logoItem != null) c = PointToScreen(new Point((int)(logoItem.R.X + logoItem.R.Width / 2), (int)(logoItem.R.Y + logoItem.R.Height / 2)));   // het logo blijft precies staan
            else if (docked && lipje != null) c = new Point(lipje.Left + lipje.Width / 2, lipje.Top + lipje.Height / 2);
            else if (ov.Cfg.TileX != -1 || ov.Cfg.TileY != -1) c = new Point(ov.Cfg.TileX + tileSide / 2, ov.Cfg.TileY + tileSide / 2);
            else c = new Point(Left + tileSide / 2, Top + tileSide / 2);
            // het tegeltje precies zo breed als de balk, rand op rand, met het logo op exact dezelfde plek
            if (Visible && logoItem != null)
            {
                Point origin = Location;   // het logo is de eerste knop: linksboven van de balk is ook linksboven van het tegeltje
                tile.PlaceAt(c, S, tileSide, logoSize, origin);
            }
            else tile.PlaceAt(c, S, tileSide, logoSize);
            tile.Show();
            Hide();
        }

        public void ShowExpanded()
        {
            collapsed = false;
            FitBarToScreen();   // in de tussentijd gedraaid, of een ander scherm
            if (tile != null && tile.Visible && logoItem != null && !docked)
            {
                // de balk komt terug met zijn logo precies op de plek van het logo (ook als je het logo hebt versleept),
                // maar altijd helemaal op het scherm
                Point c = tile.LogoCenter;
                PlaceInside(new Point(c.X - (int)(logoItem.R.X + logoItem.R.Width / 2), c.Y - (int)(logoItem.R.Y + logoItem.R.Height / 2)), c);
            }
            if (docked && lipje != null) { lipje.Show(); if (tile != null) tile.Hide(); return; }
            RenderNow();          // het nieuwe beeld klaarzetten voordat de balk verschijnt (geen oud beeldje)
            Show();
            W.KeepOnTop(Handle);
            if (tile != null) tile.Hide();
        }

        // Na het slepen: tegen de zijkant = staand, tegen boven of onder = liggend
        void AutoOrientation()
        {
            if (IsDisposed || !Visible || collapsed || docked) return;
            Point mouse = Control.MousePosition;
            Rectangle wa = Screen.FromRectangle(Bounds).WorkingArea, b = Bounds;
            // alleen als je de balk echt hebt versleept
            if (Math.Abs(b.X - moveStart.X) + Math.Abs(b.Y - moveStart.Y) < 8) return;
            if (!vertical && b.Width > wa.Width - 120) return;
            bool left = b.Left <= wa.Left, right = b.Right >= wa.Right, top = b.Top <= wa.Top, bottom = b.Bottom >= wa.Bottom;
            bool wantVertical = vertical;
            if (!vertical && (left || right) && !top && !bottom) wantVertical = true;
            else if (vertical && (top || bottom) && !left && !right) wantVertical = false;
            if (wantVertical == vertical) return;
            ov.Cfg.Vertical = wantVertical;
            ov.ApplySettings();   // balk opnieuw opbouwen in de andere stand
            Rectangle nb = Bounds;
            int x, y;
            if (wantVertical) { x = left ? wa.Left : wa.Right - nb.Width; y = Math.Max(wa.Top, Math.Min(wa.Bottom - nb.Height, mouse.Y - nb.Height / 2)); }
            else { y = top ? wa.Top : wa.Bottom - nb.Height; x = Math.Max(wa.Left, Math.Min(wa.Right - nb.Width, mouse.X - nb.Width / 2)); }
            Location = new Point(x, y);
            Usage.Log("stand", wantVertical ? "staand" : "liggend", "slepen naar de rand");
            ov.RefreshSettingsWindow();
        }

        bool lipjeMoved;
        public void LipjeMoved() { lipjeMoved = true; }

        bool shotWasVisible, shotLipje, shotTile;

        public void HideForShot()
        {
            hiddenShot = true;
            shotWasVisible = Visible;
            shotLipje = IsOpen(lipje);
            shotTile = IsOpen(tile);
            ClosePopups(); HideMiniBar();
            if (toast != null && !toast.IsDisposed && toast.Visible) toast.Hide();   // een oude melding niet op de foto
            if (Visible) Hide();
            if (shotLipje) lipje.Hide();
            if (shotTile) tile.Hide();
        }

        public void ShowAfterShot()
        {
            hiddenShot = false;
            if (shotWasVisible) Show();
            if (shotLipje) lipje.Show();
            if (shotTile) tile.Show();
        }

        // Klik op het icoon in de taakbalk: in- of uitklappen
        protected override void WndProc(ref Message m)
        {
            const int WM_SYSCOMMAND = 0x0112, SC_MINIMIZE = 0xF020, WM_EXITSIZEMOVE = 0x0232;
            if (m.Msg == WM_SYSCOMMAND && (m.WParam.ToInt32() & 0xFFF0) == SC_MINIMIZE) { ov.CollapseAll(); m.Result = IntPtr.Zero; return; }
            if (m.Msg == WM_EXITSIZEMOVE) { base.WndProc(ref m); try { BeginInvoke((MethodInvoker)AutoOrientation); } catch { } return; }
            base.WndProc(ref m);
        }
    }
}
