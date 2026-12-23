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

namespace NexusPen
{
    // ------------------------------------------------------------------ Kleur en dikte (pen-paneel)
    class ColorPopup : BarForm
    {
        RectangleF track;
        bool sliding;
        public const float MaxW = Settings.MaxWidth;

        public ColorPopup(Overlay o) : base(o) { Text = "NexusPen kleur"; }

        protected override void Build()
        {
            Overlay o = ov;
            tipFor.Clear();
            float pad = 14 * S, sw = 28 * S, gapX = 12 * S, rowGap = 12 * S;
            // gratis: beide sets zijn te bekijken, vijf kleuren zijn te gebruiken en de rest heeft een slotje
            bool locked = !Pro.Active;
            int set = locked ? lookSet : o.PaletteIndex;
            Color[] cols = locked ? Palette.Sets[set] : o.Colors;
            int perRow = 8, rows = (cols.Length + 1 + perRow - 1) / perRow;   // plus het knopje met de plus
            gapX = 10 * S; rowGap = 10 * S;
            float w = pad * 2 + sw * perRow + gapX * (perRow - 1);
            string[] penNames = { L.T("Pen"), L.T("Kalligrafie"), L.T("Krijt") };
            float penSeg = 0; foreach (string pn in penNames) penSeg = Math.Max(penSeg, TextWidth(pn, 12) + (locked ? 36 : 20) * S);
            w = Math.Max(w, pad * 2 + 6 * S + penSeg * 3);
            float y = pad;
            titleRow = new RectangleF(pad, y, w - pad * 2, 16 * S);
            // rechts naast het kopje: je eerste vier kleuren als snelle rondjes in de balk (aan of uit)
            if (o.Bar != null)
            {
                bool pinned = o.Bar.HasQuickColors;
                string lab = L.T("In de balk");
                float pinW = TextWidth(lab, 11) + (locked ? 62 : 46) * S;
                Item pin = Add(new RectangleF(w - pad - pinW, y - 5 * S, pinW, 24 * S), L.T("Je eerste kleuren als kleine rondjes in de werkbalk"), delegate { if (o.Bar != null) { o.Bar.ToggleQuickColors(); Rebuild(); } });
                pin.Paint = delegate(Graphics g, Item it, bool hv)
                {
                    bool on = o.Bar != null && o.Bar.HasQuickColors;
                    PaintChip(g, it.R, on, hv, null, null, Color.Empty);
                    Color[] qc = o.Colors;
                    for (int qi = 0; qi < 4 && qi < qc.Length; qi++) using (SolidBrush b = new SolidBrush(qc[qi])) g.FillEllipse(b, it.R.X + 8 * S + qi * 5 * S, it.R.Y + it.R.Height / 2 - 4 * S, 8 * S, 8 * S);
                    Label(g, lab, new RectangleF(it.R.X + 37 * S, it.R.Y, it.R.Width - 41 * S, it.R.Height), on ? T.Text : T.Muted, 11, true, StringAlignment.Near);
                    if (locked) Icons.Draw(g, "slot", new RectangleF(it.R.Right - 20 * S, it.R.Y, 12 * S, it.R.Height), 12 * S, T.Muted, 2.4f);
                };
            }
            y += 24 * S;
            // Fel / Zacht
            float segW = (w - pad * 2 - 6 * S) / 2;
            for (int i = 0; i < Palette.Names.Length; i++)
            {
                int idx = i;
                Item it = Add(new RectangleF(pad + 3 * S + i * segW, y + 3 * S, segW, 28 * S), i == 0 ? L.T("Felle kleuren") : L.T("Zachte kleuren"), delegate
                {
                    // andere set: opnieuw opbouwen; stond het venster boven de balk, dan blijft de onderkant op zijn plek
                    int bottom = Bottom; bool above = o.Bar != null && Bottom <= o.Bar.Top + 2;
                    if (locked) lookSet = idx; else o.SetPalette(idx);
                    Rebuild();
                    if (above) Top = bottom - Height;
                });
                it.Paint = delegate(Graphics g, Item item, bool h) { PaintSegment(g, item.R, set == idx, h, L.T(Palette.Names[idx])); };
            }
            segBox = new RectangleF(pad, y, w - pad * 2, 34 * S);
            y += 34 * S + 14 * S;
            for (int i = 0; i < cols.Length; i++)
            {
                int idx = i;
                Color col = cols[i];
                bool shut = locked && !Pro.IsFreeColor(set, i);
                float gx = (w - pad * 2 - sw * perRow) / (perRow - 1);  // kleuren gelijk verdeeld over de breedte
                RectangleF r = new RectangleF(pad + (i % perRow) * (sw + gx), y + (i / perRow) * (sw + rowGap), sw, sw);
                Item it = Add(RectangleF.Inflate(r, 4 * S, 4 * S), "", delegate { if (shut) { o.NeedPro(L.T("Meer kleuren")); return; } o.SetColor(idx); Invalidate(); });
                it.Paint = delegate(Graphics g, Item item, bool h)
                {
                    RectangleF rr = RectangleF.Inflate(item.R, -4 * S, -4 * S);
                    Swatch(g, rr, col, o.ColorIndex == idx && !shut && set == o.PaletteIndex, sw * (h ? 1.06f : 1f));
                    if (shut) PaintLockBadge(g, rr, 13 * S);
                };
                it.Tip = null;
                tipFor[it] = idx;   // tipFor wordt aan het begin van Build leeggemaakt
            }
            {
                // een eigen kleur erbij: dat gaat in Instellingen
                float gx = (w - pad * 2 - sw * perRow) / (perRow - 1);
                RectangleF r = new RectangleF(pad + (cols.Length % perRow) * (sw + gx), y + (cols.Length / perRow) * (sw + rowGap), sw, sw);
                Item plus = Add(RectangleF.Inflate(r, 4 * S, 4 * S), L.T("Kleur toevoegen"), delegate { if (o.NeedPro(L.T("Eigen kleuren"))) return; if (o.Bar != null) o.Bar.ClosePopups(); o.ShowSettings("Pen"); });
                plus.Paint = delegate(Graphics g, Item item, bool h)
                {
                    RectangleF rr = RectangleF.Inflate(item.R, -5 * S, -5 * S);
                    using (SolidBrush b = new SolidBrush(h ? T.Hover : ChipFill)) g.FillEllipse(b, rr);
                    using (Pen p = new Pen(T.Muted, 1.2f * S)) g.DrawEllipse(p, rr);
                    Icons.Draw(g, "plus", rr, 14 * S, T.Icon, 2.2f);
                    if (locked) PaintLockBadge(g, RectangleF.Inflate(item.R, -4 * S, -4 * S), 13 * S);
                };
            }
            y += sw * rows + rowGap * (rows - 1) + 16 * S;
            // dikte
            labelRow = new RectangleF(pad, y, w - pad * 2, 20 * S);
            track = new RectangleF(pad + 46 * S, y + 8 * S, w - pad * 2 - 46 * S - 34 * S, 4 * S);
            y += 20 * S + 14 * S;
            // soort pen: dezelfde keuze als in het menu van de penknop en in Instellingen (gewoon, kalligrafie of krijt)
            penBox = new RectangleF(pad, y, w - pad * 2, 34 * S);
            float pw = (w - pad * 2 - 6 * S) / 3;
            string[] penTips = { L.T("Gewone pen"), L.T("Kalligrafie: dik en dun, zoals een schuine penpunt"), L.T("Lijnen zien eruit als krijt op een bord") };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Item it = Add(new RectangleF(pad + 3 * S + i * pw, y + 3 * S, pw, 28 * S), penTips[i], delegate
                {
                    if (idx > 0 && o.NeedPro(Toolbar.NameOf(idx == 2 ? "krijt" : "kalligrafie"))) return;
                    o.Cfg.Chalk = idx == 2; o.Cfg.PenStyle = idx == 1 ? 1 : 0; o.Cfg.Save();
                    if (!o.HasSelection) o.SetTool(Tool.Pen);   // iets geselecteerd (om te kleuren)? Dan blijft de selectie staan
                    Invalidate(); if (o.Bar != null) o.Bar.Refresh2(); o.RefreshSettingsWindow();
                });
                it.Paint = delegate(Graphics g, Item item, bool h)
                {
                    int cur = o.Cfg.Chalk ? 2 : o.Cfg.PenStyle == 1 ? 1 : 0;
                    PaintSegment(g, item.R, cur == idx, h, penNames[idx], locked && idx > 0);
                };
            }
            y += 34 * S + 10 * S;
            // vervagen: gewoon aan of uit; hoe lang het blijft staan kies je in Instellingen > Pen en kleuren
            Item fade = Add(new RectangleF(pad, y, w - pad * 2, 32 * S), L.F("Wat je tekent verdwijnt vanzelf na {0} seconden. De tijd kies je in Instellingen", o.Cfg.FadeSeconds), delegate
            {
                if (!o.Cfg.Fade && o.NeedPro(L.T("Vervagen"))) return;
                o.Cfg.Fade = !o.Cfg.Fade; o.Cfg.Save(); Invalidate();
            });
            fade.Paint = delegate(Graphics g, Item item, bool h) { PaintChip(g, item.R, o.Cfg.Fade, h, L.T("Vervagen"), "zandloper", o.Cfg.Fade ? T.Text : T.Icon); if (locked) Icons.Draw(g, "slot", new RectangleF(item.R.Right - 26 * S, item.R.Y, 14 * S, item.R.Height), 14 * S, T.Muted, 2.4f); };
            y += 32 * S + pad;
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(y));
        }

        RectangleF segBox, labelRow, titleRow, penBox;
        int lookSet;   // gratis versie: welke set je bekijkt (Zacht hoort bij Pro)
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) lookSet = 0; }   // de volgende keer weer je eigen kleuren
        public void LookForTest(int set) { lookSet = set; Rebuild(); }

        void PaintLockBadge(Graphics g, RectangleF r, float d)
        {
            RectangleF b = new RectangleF(r.Right - d * 0.8f, r.Bottom - d * 0.8f, d, d);
            using (SolidBrush br = new SolidBrush(Color.FromArgb(255, T.Bar))) g.FillEllipse(br, b);
            Icons.Draw(g, "slot", b, d * 0.76f, T.Icon, 2.6f);
        }

        // een keuze in een rij (Fel / Zacht, of Pen / Kalligrafie / Krijt): de gekozen staat op een licht vlakje met een accentrand
        void PaintSegment(Graphics g, RectangleF r, bool on, bool hover, string text) { PaintSegment(g, r, on, hover, text, false); }
        void PaintSegment(Graphics g, RectangleF r, bool on, bool hover, string text, bool locked)
        {
            Theme t = T;
            if (on)
            {
                using (SolidBrush b = new SolidBrush(t.IsLight ? Color.White : ColorTranslator.FromHtml("#3F3F46")))
                using (GraphicsPath gp = Svg.RoundRect(r, 8 * S)) g.FillPath(b, gp);
                using (Pen p = new Pen(t.Accent, 1.5f * S))
                using (GraphicsPath gp = Svg.RoundRect(RectangleF.Inflate(r, -0.75f * S, -0.75f * S), 8 * S)) g.DrawPath(p, gp);
            }
            else if (hover) using (SolidBrush b = new SolidBrush(t.Hover)) using (GraphicsPath gp = Svg.RoundRect(r, 8 * S)) g.FillPath(b, gp);
            if (locked)
            {
                // een slotje voor de naam
                float tw = TextWidth(text, 12), x0 = r.X + (r.Width - tw - 16 * S) / 2;
                Icons.Draw(g, "slot", new RectangleF(x0, r.Y, 12 * S, r.Height), 12 * S, t.Muted, 2.4f);
                Label(g, text, new RectangleF(x0 + 16 * S, r.Y, r.Right - x0 - 16 * S, r.Height), t.Muted, 12, true, StringAlignment.Near);
                return;
            }
            Label(g, text, r, on ? t.Text : t.Muted, 12, true, StringAlignment.Center);
        }
        string TipName(int i)
        {
            bool locked = !Pro.Active;
            int set = locked ? lookSet : ov.PaletteIndex;
            Color[] cols = locked ? Palette.Sets[set] : ov.Colors;
            return Palette.NameOf(set, cols[Math.Min(i, cols.Length - 1)]);
        }
        Dictionary<Item, int> tipFor = new Dictionary<Item, int>();

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (sliding) { Slide(e.X); return; }
            Item before = hover;
            base.OnMouseMove(e);
            int idx;
            if (hover != before && hover != null && tipFor.TryGetValue(hover, out idx))
                if (ov.Cfg.ShowTips) tip.Show(TipName(idx) + (Shortcuts.ColorCombo(idx).Length > 0 ? "  (" + Shortcuts.Show(Shortcuts.ColorCombo(idx)) + ")" : ""), this, new Point((int)hover.R.X, (int)(hover.R.Bottom + 4 * S)), 2500);
        }

        protected override bool OnPress(MouseEventArgs e)
        {
            RectangleF hit = RectangleF.Inflate(track, 10 * S, 10 * S);
            if (e.Button == MouseButtons.Left && hit.Contains(e.Location)) { sliding = true; Capture = true; Slide(e.X); return true; }
            return false;
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (sliding) { sliding = false; Capture = false; } }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) sliding = false; }

        void Slide(int x)
        {
            float f = Math.Max(0, Math.Min(1, (x - track.X) / track.Width));
            ov.SetWidth((float)Math.Round(1 + f * (MaxW - 1)));
            Invalidate();
        }

        protected override void PaintExtra(Graphics g)
        {
            Theme t = T;
            using (SolidBrush b = new SolidBrush(ChipFill))
            {
                using (GraphicsPath gp = Svg.RoundRect(segBox, 10 * S)) g.FillPath(b, gp);
                if (penBox.Width > 0) using (GraphicsPath gp = Svg.RoundRect(penBox, 10 * S)) g.FillPath(b, gp);
            }
            // kopje in dezelfde stijl als in de rechtermuisknopmenu's: gewone letters, grijs
            Label(g, L.T("Kleur en dikte"), titleRow, t.Muted, 13, false, StringAlignment.Near);
            Label(g, L.T("Dikte"), new RectangleF(labelRow.X, labelRow.Y, 46 * S, labelRow.Height), t.Muted, 12, true, StringAlignment.Near);
            Label(g, ((int)ov.PenWidth).ToString(), new RectangleF(labelRow.Right - 30 * S, labelRow.Y, 30 * S, labelRow.Height), t.Text, 13, true, StringAlignment.Far);
            float f = Math.Max(0, Math.Min(1, (ov.PenWidth - 1) / (MaxW - 1)));
            using (SolidBrush b = new SolidBrush(t.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#3F3F46")))
            using (GraphicsPath gp = Svg.RoundRect(track, 2 * S)) g.FillPath(b, gp);
            using (SolidBrush b = new SolidBrush(t.Accent))
            using (GraphicsPath gp = Svg.RoundRect(new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * f), track.Height), 2 * S)) g.FillPath(b, gp);
            float kx = track.X + track.Width * f, ky = track.Y + track.Height / 2;
            using (SolidBrush b = new SolidBrush(t.IsLight ? Color.White : Color.White)) g.FillEllipse(b, kx - 8 * S, ky - 8 * S, 16 * S, 16 * S);
            if (t.IsLight) using (Pen p = new Pen(ColorTranslator.FromHtml("#D4D4D8"), 1)) g.DrawEllipse(p, kx - 8 * S, ky - 8 * S, 16 * S, 16 * S);
        }
    }


    // ------------------------------------------------------------------ Rij met opties onder een knop (vormen, stempels, bord)
    class RowPopup : BarForm
    {
        protected float x, pad = 6 * 1, h;

        public RowPopup(Overlay o) : base(o) { }

        // Geen titel en geen tekst op de knoppen: de naam van de knop onder je muis staat klein onderin
        protected void Start(string title)
        {
            pad = 6 * S; h = 32 * S;
            x = 8 * S;
        }

        List<RectangleF> rowSeps = new List<RectangleF>();

        public override void Rebuild() { rowSeps.Clear(); base.Rebuild(); }

        protected Item Chip(string text, string icon, Color iconColor, string tipText, Func<bool> on, Action click)
        {
            float w = (text == null ? 0 : TextWidth(text, 13) + 20 * S) + (icon != null ? (text == null ? 32 * S : 22 * S) : 0);
            if (text == null && icon == null) w = 32 * S;   // zelf getekend (rondje, golf, getal): even breed als een icoonknop
            Item it = Add(new RectangleF(x, pad, w, h), tipText, click);
            it.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, on != null && on(), hv, text, icon, iconColor); };
            it.Name = text ?? tipText; it.On = on;
            x += w + 6 * S;
            return it;
        }

        // Knop met alleen een plaatje (geen tekst): de naam komt onderin als je erover gaat
        protected Item Icon(string name, string icon, Color iconColor, string tipText, Func<bool> on, Action click)
        {
            Item it = Chip(null, icon, iconColor, tipText, on, click);
            it.Name = name;
            return it;
        }

        const float CaptionH = 18;

        protected void Sep() { rowSeps.Add(Px(new RectangleF(x + 2 * S, pad + (h - 22 * S) / 2, Math.Max(1, Px(S)), 22 * S))); x += 11 * S; }

        protected void Finish() { ClientSize = new Size((int)Math.Ceiling(x + 2 * S), (int)Math.Ceiling(h + pad * 2 + CaptionH * S)); }

        protected override void PaintExtra(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(T.Sep)) foreach (RectangleF r in rowSeps) g.FillRectangle(b, r);
            // de naam van de knop onder je muis, anders van wat er aan staat
            string name = hover != null ? hover.Name : null;
            if (name == null) foreach (Item it in items) if (it.On != null && it.Name != null && it.On()) { name = it.Name; break; }
            if (name != null)
            {
                int cut = name.IndexOf(". ");
                if (cut > 0) name = name.Substring(0, cut);
                cut = name.IndexOf("  (");
                if (cut > 0) name = name.Substring(0, cut);
                Label(g, name, new RectangleF(10 * S, pad + h, ClientSize.Width - 20 * S, CaptionH * S), hover != null ? T.Text : T.Muted, 11, false, StringAlignment.Center);
            }
        }

    }

    // ------------------------------------------------------------------ Vormen: lijn, pijl, rechthoek, cirkel
    // ------------------------------------------------------------------ Gum: groottes en alles wissen
    class EraserPopup : RowPopup
    {
        public EraserPopup(Overlay o) : base(o) { Text = "NexusPen gum"; }

        public static readonly float[] Widths = { 3, 8, 18, 40 };   // de gum is twee keer zo breed als dit getal

        protected override void Build()
        {
            Overlay o = ov;
            Start(L.T("Gum"));
            // hele lijn weg, of alleen het stukje dat de gum raakt
            Chip(L.T("Hele lijn"), null, Color.Empty, L.T("Hele lijn: alles wat de gum raakt gaat in een keer weg"), delegate { return o.Cfg.EraserMode == 0; },
                delegate { o.SetEraserMode(0); Invalidate(); });
            Chip(L.T("Stukje"), null, Color.Empty, L.T("Stukje: alleen wat de gum raakt gaat weg, de rest blijft staan"), delegate { return o.Cfg.EraserMode == 1; },
                delegate { o.SetEraserMode(1); Invalidate(); });
            Sep();
            string[] names = { L.T("Klein"), L.T("Normaal"), L.T("Groot"), L.T("Extra groot") };
            float[] dots = { 6, 10, 15, 21 };
            for (int i = 0; i < Widths.Length; i++)
            {
                float w = Widths[i], dot = dots[i];
                Func<bool> on = delegate { return o.CurrentTool == Tool.Eraser && Math.Abs(o.PenWidth - w) < 0.5f; };
                Item it = Icon(names[i], null, Color.Empty, L.T("Grootte van de gum. Muiswiel = groter of kleiner"), on,
                    delegate { o.SetTool(Tool.Eraser); o.SetWidth(w); Invalidate(); });
                // een rondje zo groot als de gum (geen woord nodig)
                it.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    PaintChip(g, item.R, on(), hv, null, null, Color.Empty);
                    float d = dot * S;
                    using (Pen p = new Pen(T.Icon, 1.6f * S)) g.DrawEllipse(p, item.R.X + (item.R.Width - d) / 2, item.R.Y + (item.R.Height - d) / 2, d, d);
                };
            }
            Sep();
            Icon(L.T("Alles wissen"), "prullenbak", Color.Empty, L.T("Alles wissen") + "  (Delete). " + L.T("Terug met Ctrl+Z"), null,
                delegate { o.ClearAll(); if (o.Bar != null) o.Bar.ClosePopups(); });
            Finish();
        }
    }

    class ShapePopup : RowPopup
    {
        public ShapePopup(Overlay o) : base(o) { Text = "NexusPen vormen"; }

        protected override void Build()
        {
            Overlay o = ov;
            Start(null);
            string[] icons = { "lijn", "pijl", "rechthoek", "cirkel" };
            string[] tips = { L.T("Lijn. Shift = recht"), L.T("Pijl. Shift = recht"), L.T("Rechthoek. Shift = vierkant"), L.T("Cirkel. Shift = rond") };
            Tool[] tools = { Tool.Line, Tool.Arrow, Tool.Rect, Tool.Ellipse };
            string[] ids = { "lijn", "pijl", "rechthoek", "cirkel" };
            for (int i = 0; i < 4; i++)
            {
                Tool t = tools[i];
                Chip(null, icons[i], Color.Empty, Shortcuts.Tip(tips[i], ids[i]), delegate { return o.DrawMode && o.CurrentTool == t; },
                    delegate { o.SetTool(t); if (o.Bar != null) o.Bar.ClosePopups(); });
            }
            Finish();
        }
    }

    // ------------------------------------------------------------------ Stempels
    class StampPopup : RowPopup
    {
        public StampPopup(Overlay o) : base(o) { Text = "NexusPen stempels"; }

        protected override void Build()
        {
            Overlay o = ov;
            Start(L.T("Stempel"));
            foreach (int i0 in Render.StampOrder)
            {
                int idx = i0;
                string kind = Render.StampKinds[idx];
                if (kind == "nummer")
                {
                    // nummer: een rondje met het volgende getal; rechtsklik = weer bij 1
                    Item num = Icon(L.T("Nummer"), null, Color.Empty, L.T("Telt vanzelf op: 1, 2, 3. Rechtsklik = weer bij 1 beginnen"),
                        delegate { return o.Cfg.StampKind == idx; }, delegate { o.Cfg.StampKind = idx; o.Cfg.Save(); o.SetTool(Tool.Stamp); Invalidate(); });
                    num.RightClick = delegate { o.Cfg.StampNext = 1; o.Cfg.Save(); o.UpdateCursor(); Invalidate(); };
                    num.Paint = delegate(Graphics g, Item item, bool hv)
                    {
                        PaintChip(g, item.R, o.Cfg.StampKind == idx, hv, null, null, Color.Empty);
                        float d = 20 * S;
                        RectangleF c0 = new RectangleF(item.R.X + (item.R.Width - d) / 2, item.R.Y + (item.R.Height - d) / 2, d, d);
                        using (SolidBrush b = new SolidBrush(T.IsLight ? Color.Black : Color.White)) g.FillEllipse(b, c0);
                        Label(g, o.Cfg.StampNext.ToString(), c0, T.IsLight ? Color.White : Color.Black, 11, true, StringAlignment.Center);
                    };
                    continue;
                }
                Item it = Icon(L.T(Render.StampName(kind)), Render.StampIcon(kind), Render.StampColor(kind), L.T(Render.StampName(kind)), delegate { return o.Cfg.StampKind == idx; },
                    delegate { o.Cfg.StampKind = idx; o.Cfg.Save(); o.SetTool(Tool.Stamp); Invalidate(); });
                if (Render.StampIcon(kind) == null)
                    it.Paint = delegate(Graphics g, Item item, bool hv)
                    {
                        PaintChip(g, item.R, o.Cfg.StampKind == idx, hv, null, null, Color.Empty);
                        Render.DrawStampPreview(g, kind, item.R, 18 * S);
                    };
            }
            Sep();
            string[] sizes = { "S", "M", "L" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Chip(sizes[i], null, Color.Empty, L.T("Grootte van de stempel"), delegate { return o.Cfg.StampPx <= 0 && o.Cfg.StampSize == idx; }, delegate { o.Cfg.StampSize = idx; o.Cfg.StampPx = 0; o.Cfg.Save(); o.UpdateCursor(); Invalidate(); });
            }
            Finish();
        }
    }

    // ------------------------------------------------------------------ Bord: whiteboard, krijtbord, achtergrond en pagina's
    class BoardPopup : RowPopup
    {
        public BoardPopup(Overlay o) : base(o) { Text = "NexusPen bord"; }

        protected override void Build()
        {
            Overlay o = ov;
            Start(L.T("Bord"));
            Icon(L.T("Scherm"), "scherm", Color.Empty, L.T("Gewoon over je scherm tekenen"), delegate { return o.BoardMode == Board.None; }, delegate { o.SetBoard(Board.None); Invalidate(); });
            Item wb = Icon(L.T("Whiteboard"), "leeg", Color.Empty, L.T("Wit bord"), delegate { return o.BoardMode == Board.White; }, delegate { o.SetBoard(Board.White); Invalidate(); });
            Item kb = Icon(L.T("Krijtbord"), "leeg", Color.Empty, L.T("Groen krijtbord"), delegate { return o.BoardMode == Board.Black; }, delegate { o.SetBoard(Board.Black); Invalidate(); });
            Item zb = Icon(L.T("Zwart bord"), "leeg", Color.Empty, L.T("Zwart bord"), delegate { return o.BoardMode == Board.Dark; }, delegate { o.SetBoard(Board.Dark); Invalidate(); });
            Swatchify(wb, Color.White, () => o.BoardMode == Board.White);
            Swatchify(kb, Overlay.ChalkGreen, () => o.BoardMode == Board.Black);
            Swatchify(zb, Overlay.DarkBoard, () => o.BoardMode == Board.Dark);
            Sep();
            string[] bgs = { L.T("Leeg"), L.T("Schrijflijnen"), L.T("Ruitjes"), L.T("Lijntjes") };
            string[] icons = { "leeg", "schrijflijnen", "ruitjes", "lijnen" };
            string[] tips = { L.T("Geen lijnen"), L.T("Schrijflijnen, handig voor Alfa"), L.T("Ruitjes"), L.T("Lijntjes, zoals in een schrift") };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                Icon(bgs[i], icons[i], Color.Empty, tips[i], delegate { return o.Cfg.BoardBg == idx; },
                    delegate { o.Cfg.BoardBg = idx; o.Cfg.Save(); if (o.BoardMode == Board.None) o.SetBoard(Board.White); else o.Rebuild(); Invalidate(); });
            }
            // lijnen en ruitjes groter of kleiner: één blokje (min, percentage, plus), zodat het bij de lijnen hoort
            float bwz = 30 * S, lw = 50 * S;
            RectangleF group = new RectangleF(x, pad, bwz * 2 + lw + 4 * S, h);
            Item grp = Add(group, L.T("Grootte van lijnen en ruitjes"), null);
            grp.Name = L.T("Lijnen en ruitjes groter of kleiner");
            grp.Paint = delegate(Graphics g, Item item, bool hv)
            {
                using (SolidBrush b = new SolidBrush(ChipFill)) using (GraphicsPath gp = Svg.RoundRect(item.R, 8 * S)) g.FillPath(b, gp);
            };
            Item zmin = Add(new RectangleF(x + 2 * S, pad + 2 * S, bwz, h - 4 * S), L.T("Lijnen en ruitjes kleiner (meer regels)"), delegate { o.ZoomBoard(-1); Rebuild(); });
            zmin.Name = L.T("Lijnen kleiner");
            zmin.Paint = delegate(Graphics g, Item item, bool hv) { if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 6 * S)) g.FillPath(b, gp); Icons.Draw(g, "min", item.R, 15 * S, T.Icon, 2f); };
            Item zl = Add(new RectangleF(x + 2 * S + bwz, pad + 2 * S, lw, h - 4 * S), L.T("Grootte van lijnen en ruitjes"), delegate { o.Cfg.BoardZoom = 1; o.Cfg.Save(); o.ZoomBoard(0); Rebuild(); });
            zl.Name = L.T("Klik = terug naar 100%");
            zl.Paint = delegate(Graphics g, Item item, bool hv) { if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 6 * S)) g.FillPath(b, gp); Label(g, Math.Round(o.Cfg.BoardZoom * 100) + "%", item.R, T.Text, 12, true, StringAlignment.Center); };
            Item zplus = Add(new RectangleF(x + 2 * S + bwz + lw, pad + 2 * S, bwz, h - 4 * S), L.T("Lijnen en ruitjes groter (minder regels)"), delegate { o.ZoomBoard(1); Rebuild(); });
            zplus.Name = L.T("Lijnen groter");
            zplus.Paint = delegate(Graphics g, Item item, bool hv) { if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 6 * S)) g.FillPath(b, gp); Icons.Draw(g, "plus", item.R, 15 * S, T.Icon, 2f); };
            x += group.Width + 6 * S;
            Sep();
            Chip(null, "links", Color.Empty, L.T("Vorige pagina"), null, delegate { o.PrevPage(); Rebuild(); });
            Item pg = Add(new RectangleF(x, pad, 52 * S, h), L.T("Pagina"), null);
            pg.Name = L.T("Pagina");
            pg.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, (o.PageIndex + 1) + " / " + o.PageCount, item.R, T.Text, 13, true, StringAlignment.Center); };
            x += 52 * S + 6 * S;
            Chip(null, "rechts", Color.Empty, L.T("Volgende pagina"), null, delegate { o.NextPage(); Rebuild(); });
            Chip(null, "plus", Color.Empty, L.T("Nieuwe pagina"), null, delegate { o.NewPage(); Rebuild(); });
            Chip(null, "prullenbak", Color.Empty, L.T("Deze pagina verwijderen"), null, delegate { o.DeletePage(); if (!IsDisposed) Rebuild(); });
            if (Overlay.OrderedMonitors().Count > 1)
            {
                // met een beamer: het bord alleen daar, jouw eigen scherm blijft vrij
                Sep();
                Chip(L.T("Alleen op ander scherm"), "naarscherm", Color.Empty, L.T("Bord en tekenen alleen op het andere scherm (de beamer); op jouw scherm werk je gewoon verder"),
                    delegate { return o.OneScreenOn; }, delegate { o.ToggleOneScreen(); Rebuild(); });
            }
            Finish();
        }

        // een vlakje in de kleur van het bord, zonder woord
        void Swatchify(Item it, Color c, Func<bool> on)
        {
            it.Paint = delegate(Graphics g, Item item, bool hv)
            {
                PaintChip(g, item.R, on(), hv, null, null, Color.Empty);
                float d = 16 * S;
                RectangleF sq = new RectangleF(item.R.X + (item.R.Width - d) / 2, item.R.Y + (item.R.Height - d) / 2, d, d);
                using (SolidBrush b = new SolidBrush(c)) using (GraphicsPath gp = Svg.RoundRect(sq, 3 * S)) g.FillPath(b, gp);
                using (Pen p = new Pen(Color.FromArgb(90, 128, 128, 128), 1)) using (GraphicsPath gp = Svg.RoundRect(sq, 3 * S)) g.DrawPath(p, gp);
            };
        }
    }

    // ------------------------------------------------------------------ Meer: de knoppen achter het sleeprandje, en alle knoppen die niet in je balk staan
    // Een klik = de knop meteen gebruiken. Rechtermuisknop = de keuzes van die knop. (Erbij zetten: Instellingen > Werkbalk.)
    class OverflowPopup : BarForm
    {
        public List<string> Keys = new List<string>();    // achter het sleeprandje
        public List<string> Extra = new List<string>();   // niet in je balk
        public OverflowPopup(Overlay o) : base(o) { Text = "NexusPen meer"; }

        protected override void Build()
        {
            Overlay o = ov;
            float pad = 14 * S, cw = 70 * S, ch = 62 * S, head = 26 * S;
            int cols = Math.Min(5, Math.Max(3, Math.Max(Keys.Count, Extra.Count)));
            float w = pad * 2 + cols * cw;
            float y = pad;
            if (Keys.Count > 0)
            {
                y = Heading(L.T("Achter het randje"), pad, y, w, head);
                y = Tiles(Keys, false, pad, y, cols, cw, ch);
                if (o.Cfg.ShortenAt > 0)   // zelf ingekort. Is alleen het scherm te klein, dan helpt deze knop niet.
                {
                    Item all = Add(new RectangleF(pad, y, w - pad * 2, 32 * S), L.T("Het sleeprandje gaat weer naar het einde"), delegate { if (o.Bar != null) o.Bar.ShowAllButtons(); });
                    all.Paint = delegate(Graphics g, Item item, bool hv)
                    {
                        using (SolidBrush br = new SolidBrush(hv ? T.Hover : T.Chip)) using (GraphicsPath gp = Svg.RoundRect(item.R, 9 * S)) g.FillPath(br, gp);
                        Label(g, L.T("Alles weer tonen"), item.R, T.Text, 13, true, StringAlignment.Center);
                    };
                    y += 32 * S + 10 * S;
                }
            }
            if (Extra.Count > 0)
            {
                y = Heading(L.T("Niet in je balk"), pad, y, w, head);
                y = Tiles(Extra, true, pad, y, cols, cw, ch);
            }
            y += pad - 6 * S;
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(y));
        }

        float Heading(string text, float pad, float y, float w, float h)
        {
            Item t = Add(new RectangleF(pad, y, w - pad * 2, h), null, null);
            t.Inert = true;
            t.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, text, item.R, T.Muted, 12, true, StringAlignment.Near); };
            return y + h;
        }

        float Tiles(List<string> keys, bool canAdd, float pad, float y, int cols, float cw, float ch)
        {
            Overlay o = ov;
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                RectangleF r = new RectangleF(pad + (i % cols) * cw, y + (i / cols) * ch, cw, ch);
                Item it = Add(r, Toolbar.NameOf(k), delegate { if (o.Bar != null) o.Bar.PressFromOverflow(k); });
                it.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    RectangleF b = new RectangleF(item.R.X + (item.R.Width - 40 * S) / 2, item.R.Y, 40 * S, 40 * S);
                    using (SolidBrush br = new SolidBrush(hv ? (T.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#3F3F46")) : T.Chip))
                    using (GraphicsPath gp = Svg.RoundRect(b, 9 * S)) g.FillPath(br, gp);
                    if (k == "kleur")
                        using (SolidBrush br = new SolidBrush(o.CurrentColor)) g.FillEllipse(br, b.X + 11 * S, b.Y + 11 * S, 18 * S, 18 * S);
                    else Icons.Draw(g, Toolbar.IconOf(k), b, 20 * S, T.Icon, 2f);
                    if (!Pro.Active && Pro.IsPro(k)) PaintLock(g, b, hv);
                    Label(g, k == "afsluiten" ? L.T("Afsluiten") : Toolbar.NameOf(k), new RectangleF(item.R.X, b.Bottom + 2 * S, item.R.Width, 18 * S), T.Muted, 11, false, StringAlignment.Center);
                };
                // rechtermuisknop: dezelfde keuzes als op de knop in de balk
                RectangleF rr = r;
                it.RightClick = delegate { if (o.Bar != null) { Rectangle sr = RectangleToScreen(Rectangle.Round(rr)); o.Bar.ShowKeyMenu(k, sr, new Point(sr.Right + (int)(4 * S), sr.Y)); } };
            }
            return y + ((keys.Count + cols - 1) / cols) * ch + 4 * S;
        }
    }

    // ------------------------------------------------------------------ Balkje bij een geselecteerd item
    class MiniBar : BarForm
    {
        public MiniBar(Overlay o) : base(o) { Text = "NexusPen selectie"; }
        List<RectangleF> barSeps = new List<RectangleF>();

        public override void Rebuild() { barSeps.Clear(); base.Rebuild(); }

        protected override void Build()
        {
            Overlay o = ov;
            float pad = 6 * S, sw = 26 * S, d = 18 * S, h = 30 * S;
            float x = pad + 2 * S;
            if (o.GroupCount > 0) { BuildGroup(o, pad, h, x); return; }
            // de eerste zes kleuren uit jouw lijst (je meest gebruikte), plus een knop voor een andere kleur
            Color[] cols = o.Colors;
            bool img = o.SelectionIsImage;   // een afbeelding heeft geen kleur: dan geen kleurbolletjes
            for (int pi = 0; pi < (img ? 0 : Math.Min(6, cols.Length)); pi++)
            {
                Color c = cols[pi];
                Item it = Add(new RectangleF(x, pad, sw, h), Palette.NameOf(o.PaletteIndex, c), delegate { o.RecolorSelected(c); Invalidate(); });
                it.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    Swatch(g, item.R, c, o.SelectedColor.ToArgb() == c.ToArgb(), hv ? d + 2 * S : d);
                };
                x += sw;
            }
            if (!img)
            {
                Item more = Add(new RectangleF(x, pad, sw, h), L.T("Andere kleur"), delegate { PickColor(); });
                more.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    RectangleF c = new RectangleF(item.R.X + (item.R.Width - d) / 2, item.R.Y + (item.R.Height - d) / 2, d, d);
                    using (Pen p = new Pen(T.Muted, 1.2f * S) { DashPattern = new float[] { 2, 2 } }) g.DrawEllipse(p, c);
                    Icons.Draw(g, "plus", c, 12 * S, T.Muted, 2.4f);
                };
                x += sw;
            }
            if (!img) { barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S; }
            if (o.SelectionHasWidth)
            {
                // lijn of vorm: links de dikte (min, getal, plus), rechts de vorm zelf groter of kleiner. Zo lopen die twee nooit door elkaar.
                float lw = TextWidth(L.T("Dikte"), 11) + 6 * S;
                Item lab = Add(new RectangleF(x, pad, lw, h), null, null);
                lab.Inert = true;
                lab.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, L.T("Dikte"), item.R, T.Muted, 11, false, StringAlignment.Near); };
                x += lw;
                Button(new RectangleF(x, pad, h, h), "min", L.T("Dunner"), delegate { o.ChangeSelectedWidth(-1); Invalidate(); }, null, null); x += h + 2 * S;
                Item wv = Add(new RectangleF(x, pad, 30 * S, h), L.T("Dikte van de lijn"), null);
                wv.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, o.SelectedWidth.ToString(), item.R, T.Text, 13, true, StringAlignment.Center); };
                x += 32 * S;
                Button(new RectangleF(x, pad, h, h), "plus", L.T("Dikker"), delegate { o.ChangeSelectedWidth(1); Invalidate(); }, null, null); x += h;
                barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
                Button(new RectangleF(x, pad, h, h), "volterug", L.T("Vorm kleiner maken (de lijn blijft even dik)"), delegate { o.ScaleSelected(1 / 1.12f); Invalidate(); }, null, null); x += h + 2 * S;
                Button(new RectangleF(x, pad, h, h), "vol", L.T("Vorm groter maken (de lijn blijft even dik)"), delegate { o.ScaleSelected(1.12f); Invalidate(); }, null, null); x += h;
            }
            else if (img)
            {
                // afbeelding: grootte in procenten (100% = echte grootte, dan het scherpst); klik op het getal = terug naar 100%
                Button(new RectangleF(x, pad, h, h), "min", L.T("Kleiner"), delegate { o.StepImagePercent(-1); Invalidate(); }, null, null); x += h + 2 * S;
                float pw = TextWidth("400%", 13) + 14 * S;
                Item pct = Add(new RectangleF(x, pad, pw, h), L.T("Klik: terug naar 100% (de echte grootte, het scherpst)"), delegate { o.StepImagePercent(0); Invalidate(); });
                pct.Paint = delegate(Graphics g, Item item, bool hv)
                {
                    if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 8 * S)) g.FillPath(b, gp);
                    Label(g, o.SelectedImagePercent + "%", item.R, T.Text, 13, true, StringAlignment.Center);
                };
                x += pw + 2 * S;
                Button(new RectangleF(x, pad, h, h), "plus", L.T("Groter"), delegate { o.StepImagePercent(1); Invalidate(); }, null, null); x += h;
            }
            else
            {
                // tekst of stempel: alleen een grootte
                Button(new RectangleF(x, pad, h, h), "min", L.T("Kleiner"), delegate { o.ScaleSelected(1 / 1.12f); Invalidate(); }, null, null); x += h + 2 * S;
                Item size = Add(new RectangleF(x, pad, 34 * S, h), L.T("Grootte"), null);
                size.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, o.SelectedSize.ToString(), item.R, T.Text, 13, true, StringAlignment.Center); };
                x += 36 * S;
                Button(new RectangleF(x, pad, h, h), "plus", L.T("Groter"), delegate { o.ScaleSelected(1.12f); Invalidate(); }, null, null); x += h;
            }
            if (o.SelectionCanOutline)
            {
                barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
                float rw = TextWidth(L.T("Rand"), 13) + 40 * S;
                bool isText = o.SelectionIsText;
                Item rand = Add(new RectangleF(x, pad, rw, h), isText ? L.T("Rand om de tekst aan of uit") : L.T("Rand aan of uit"), delegate { o.ToggleOutlineSelected(); Invalidate(); });
                rand.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, o.SelectionHasOutline, hv, L.T("Rand"), isText ? "tekst" : "vormen", Color.Empty); };
                x += rw + 2 * S;
            }
            barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
            // met een woordje erbij: dan zie je meteen wat ze doen
            x += TextButton(x, pad, h, "dupliceer", L.T("Kopie"), Shortcuts.Tip(L.T("Kopie maken"), "kopie"), delegate { o.DuplicateSelected(); }) + 4 * S;
            x += TextButton(x, pad, h, "voren", L.T("Naar voren"), L.T("Over de andere dingen heen leggen"), delegate { o.BringSelectedToFront(); }) + 4 * S;
            x += TextButton(x, pad, h, "achter", L.T("Naar achteren"), L.T("Onder de andere dingen leggen"), delegate { o.SendSelectedToBack(); }) + 2 * S;
            barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
            Item del = Add(new RectangleF(x, pad, h, h), L.T("Verwijderen") + "  (Delete)", delegate { o.DeleteSelected(); });
            del.Paint = delegate(Graphics g, Item item, bool hv)
            {
                if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 8 * S)) g.FillPath(b, gp);
                Icons.Draw(g, "prullenbak", item.R, 18 * S, ColorTranslator.FromHtml("#EF4444"), 2f);
            };
            x += h + pad + 2 * S;
            ClientSize = new Size((int)x, (int)(h + pad * 2));
        }

        // Meerdere dingen tegelijk: hoeveel, samen kleiner of groter, en dezelfde knoppen als bij een ding
        void BuildGroup(Overlay o, float pad, float h, float x)
        {
            string count = L.F("{0} dingen", o.GroupCount);
            float lw = TextWidth(count, 12) + 12 * S;
            Item lab = Add(new RectangleF(x, pad, lw, h), null, null);
            lab.Inert = true;
            lab.Paint = delegate(Graphics g, Item item, bool hv) { Label(g, count, item.R, T.Text, 12, true, StringAlignment.Near); };
            x += lw;
            barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
            Button(new RectangleF(x, pad, h, h), "min", L.T("Alles kleiner"), delegate { o.ScaleGroupStep(1 / 1.12f); Invalidate(); }, null, null); x += h + 2 * S;
            Button(new RectangleF(x, pad, h, h), "plus", L.T("Alles groter"), delegate { o.ScaleGroupStep(1.12f); Invalidate(); }, null, null); x += h;
            barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
            x += TextButton(x, pad, h, "dupliceer", L.T("Kopie"), Shortcuts.Tip(L.T("Kopie maken"), "kopie"), delegate { o.DuplicateSelected(); }) + 4 * S;
            x += TextButton(x, pad, h, "voren", L.T("Naar voren"), L.T("Over de andere dingen heen leggen"), delegate { o.BringSelectedToFront(); }) + 4 * S;
            x += TextButton(x, pad, h, "achter", L.T("Naar achteren"), L.T("Onder de andere dingen leggen"), delegate { o.SendSelectedToBack(); }) + 2 * S;
            barSeps.Add(Px(new RectangleF(x + 4 * S, pad + (h - 20 * S) / 2, Math.Max(1, Px(S)), 20 * S))); x += 9 * S;
            Item del = Add(new RectangleF(x, pad, h, h), L.T("Alles verwijderen") + "  (Delete)", delegate { o.DeleteSelected(); });
            del.Paint = delegate(Graphics g, Item item, bool hv)
            {
                if (hv) using (SolidBrush b = new SolidBrush(T.Hover)) using (GraphicsPath gp = Svg.RoundRect(item.R, 8 * S)) g.FillPath(b, gp);
                Icons.Draw(g, "prullenbak", item.R, 18 * S, ColorTranslator.FromHtml("#EF4444"), 2f);
            };
            x += h + pad + 2 * S;
            ClientSize = new Size((int)x, (int)(h + pad * 2));
        }

        float TextButton(float x, float y, float h, string icon, string text, string tip, Action click)
        {
            float bw = TextWidth(text, 13) + 40 * S;
            Item it = Add(new RectangleF(x, y + 3 * S, bw, h - 6 * S), tip, click);
            it.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, false, hv, text, icon, Color.Empty); };
            return bw;
        }

        void PickColor()
        {
            Color c;
            if (ov.PickColor(ov.SelectedColor, out c)) ov.RecolorSelected(c);
        }

        protected override void PaintExtra(Graphics g)
        {
            using (SolidBrush b = new SolidBrush(T.Sep)) foreach (RectangleF r in barSeps) g.FillRectangle(b, r);
        }
    }

    // ------------------------------------------------------------------ Klein logo aan de rand als de balk weggeschoven is
    class Lipje : BarForm
    {
        protected override bool CanFade { get { return true; } }   // vervagen als je muis weggaat (Uiterlijk)
        Toolbar bar;
        int edge;   // aan welke rand: 0 links, 1 boven, 2 rechts, 3 onder
        bool vert { get { return edge == 0 || edge == 2; } }

        public Lipje(Overlay o, Toolbar b) : base(o) { bar = b; Text = "NexusPen"; }

        public void Place(Rectangle barBounds, bool vertical)
        {
            S = W.UiScaleAt(barBounds.Location);
            Rectangle wa = Screen.FromRectangle(barBounds).WorkingArea;
            Point c = new Point(barBounds.Left + barBounds.Width / 2, barBounds.Top + barBounds.Height / 2);
            // staande balk naar de dichtstbijzijnde zijkant, liggende naar boven of onder
            if (vertical) edge = c.X - wa.Left <= wa.Right - c.X ? 0 : 2;
            else edge = c.Y - wa.Top <= wa.Bottom - c.Y ? 1 : 3;
            Rebuild();
            PutAt(c, wa);
        }

        void PutAt(Point c, Rectangle wa)
        {
            int x, y;
            if (vert) { x = edge == 0 ? wa.Left : wa.Right - Width; y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, c.Y - Height / 2)); }
            else { y = edge == 1 ? wa.Top : wa.Bottom - Height; x = Math.Max(wa.Left, Math.Min(wa.Right - Width, c.X - Width / 2)); }
            Location = new Point(x, y);
        }

        public void Restyle() { Point c = Center; Rebuild(); PutAt(c, Screen.FromPoint(c).WorkingArea); }

        // Lipje slepen naar elke rand van het scherm; gewoon klikken = de balk komt terug
        bool pressed, dragged;
        Point downAt;

        protected override bool OnPress(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return false;
            pressed = true; dragged = false; downAt = Control.MousePosition; Capture = true;
            return true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed) return;
            Point m = Control.MousePosition;
            if (!dragged && Math.Abs(m.X - downAt.X) + Math.Abs(m.Y - downAt.Y) < 5) return;
            if (!dragged) bar.LipjeMoved();
            dragged = true;
            Rectangle wa = Screen.FromPoint(m).WorkingArea;
            int[] d = { m.X - wa.Left, m.Y - wa.Top, wa.Right - m.X, wa.Bottom - m.Y };
            int best = 0;
            for (int i = 1; i < 4; i++) if (d[i] < d[best]) best = i;
            if (best != edge) { edge = best; Rebuild(); }
            PutAt(m, wa);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!pressed) return;
            pressed = false; Capture = false;
            if (!dragged) bar.Undock();
        }

        // Muis kwijt tijdens het slepen (Alt+Tab, Windows-toets): stoppen met slepen
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (pressed && !Capture) pressed = false;
        }

        public Point Center { get { return new Point(Left + Width / 2, Top + Height / 2); } }
        public bool Vertical { get { return vert; } }

        protected override void Build()
        {
            ClientSize = vert ? new Size((int)(38 * S), (int)(34 * S)) : new Size((int)(34 * S), (int)(38 * S));
            Item it = Add(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), L.T("Werkbalk terughalen"), delegate { bar.Undock(); });
            it.Paint = delegate(Graphics g, Item item, bool h)
            {
                Theme t = T;
                float W0 = item.R.Width, H0 = item.R.Height;
                if (h) using (SolidBrush b = new SolidBrush(t.Hover)) g.FillRectangle(b, item.R);
                // oranje streepje aan de randkant, logo ernaast
                RectangleF bar2 = edge == 0 ? new RectangleF(4 * S, H0 / 2 - 7 * S, 3 * S, 14 * S)
                    : edge == 2 ? new RectangleF(W0 - 7 * S, H0 / 2 - 7 * S, 3 * S, 14 * S)
                    : edge == 1 ? new RectangleF(W0 / 2 - 7 * S, 4 * S, 14 * S, 3 * S)
                    : new RectangleF(W0 / 2 - 7 * S, H0 - 7 * S, 14 * S, 3 * S);
                using (SolidBrush b = new SolidBrush(t.Accent)) using (GraphicsPath gp = Svg.RoundRect(bar2, 1.5f * S)) g.FillPath(b, gp);
                float z = 20 * S;
                RectangleF lr = edge == 0 ? new RectangleF(14 * S, (H0 - z) / 2, z, z)
                    : edge == 2 ? new RectangleF(W0 - 14 * S - z, (H0 - z) / 2, z, z)
                    : edge == 1 ? new RectangleF((W0 - z) / 2, 13 * S, z, z)
                    : new RectangleF((W0 - z) / 2, H0 - 13 * S - z, z, z);
                Logo.Draw(g, lr, t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
            };
        }

        // Alleen de kant van het scherm af is rond: de afgeronde rechthoek loopt aan de randkant door buiten het venster
        protected override int ShapeKind { get { return 1 + edge; } }
        protected override GraphicsPath ShapePath(float w, float h) { return LipShape(w, h, 0); }
        protected override GraphicsPath BorderPath(float w, float h, float bw) { return LipShape(w, h, bw / 2); }

        GraphicsPath LipShape(float w, float h, float i)
        {
            float r = 10 * S, out1 = r + 2;
            RectangleF b = RectangleF.FromLTRB(i, i, w - i, h - i);
            if (edge == 0) b = RectangleF.FromLTRB(-out1, i, w - i, h - i);
            else if (edge == 2) b = RectangleF.FromLTRB(i, i, w + out1, h - i);
            else if (edge == 1) b = RectangleF.FromLTRB(i, -out1, w - i, h - i);
            else b = RectangleF.FromLTRB(i, i, w - i, h + out1);
            return Svg.RoundRect(b, r - i);
        }
    }

    // ------------------------------------------------------------------ Het logo als alles ingeklapt is
    class LogoTile : BarForm
    {
        protected override bool CanFade { get { return true; } }   // vervagen als je muis weggaat (Uiterlijk)
        Toolbar bar;
        Point downAt;
        bool pressed;

        public LogoTile(Overlay o, Toolbar b) : base(o) { bar = b; Text = "NexusPen"; }

        // maat zonder schaal: zo blijft het logo even groot op elk scherm (ook als je wisselt naar dupliceren of een beamer)
        float side, logo;

        protected override float ExtraScale { get { return ov.Cfg.BarZoom; } }

        // Precies op de plek en in de maat van het logo in de balk: 'center' is het midden van het logo
        public void PlaceAt(Point center, float scale, int tileSide, int logoSize) { PlaceAt(center, scale, tileSide, logoSize, new Point(int.MinValue, 0)); }

        // origin: linksboven van het tegeltje (zodat het rand op rand met de balk ligt); het logo staat dan op zijn eigen plek erin
        public void PlaceAt(Point center, float scale, int tileSide, int logoSize, Point origin)
        {
            S = Math.Max(0.1f, scale); side = tileSide / S; logo = logoSize / S;
            bool exact = origin.X != int.MinValue;
            // plek van het logo in het tegeltje, in hele pixels (dan komt de balk bij uitklappen altijd precies terug)
            hasOff = exact; logoOff = exact ? new Point(center.X - origin.X, center.Y - origin.Y) : Point.Empty; offScale = S;
            // was de balk tijdelijk kleiner (scherm te klein)? Dan blijft het logo op dit scherm ook zo klein
            placedWa = Screen.FromPoint(center).WorkingArea;
            fitRatio = Math.Min(1f, S / Math.Max(0.1f, W.UiScaleAt(center) * ov.Cfg.BarZoom));
            Rebuild();
            Rectangle wa = Screen.FromPoint(center).WorkingArea;
            int x = exact ? origin.X : center.X - Width / 2, y = exact ? origin.Y : center.Y - Height / 2;
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, x)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y)));
        }

        // waar het midden van het logo in het tegeltje staat (vanaf linksboven), zoals in de balk
        Point logoOff; bool hasOff; float offScale = 1f;
        Point LogoOffset
        {
            get
            {
                if (!hasOff) return new Point(Width / 2, Height / 2);
                if (offScale != S)   // andere schaal (ander scherm): de plek een keer mee schalen
                {
                    logoOff = new Point((int)Math.Round(logoOff.X * S / offScale), (int)Math.Round(logoOff.Y * S / offScale));
                    offScale = S;
                }
                return logoOff;
            }
        }
        Point TileCenter { get { return new Point(Left + Width / 2, Top + Height / 2); } }
        public Point LogoCenter { get { Point o = LogoOffset; return new Point(Left + o.X, Top + o.Y); } }

        // Schermen veranderd: de schaal van het scherm waar het logo staat, op dezelfde plek, en altijd in beeld
        public void FitScreen()
        {
            Point c = dpiCenter.IsEmpty ? TileCenter : dpiCenter;
            dpiCenter = Point.Empty;
            Screen on = null;
            foreach (Screen sc in Screen.AllScreens) if (sc.Bounds.Contains(c)) on = sc;
            if (on == null) { on = Screen.PrimaryScreen; c = new Point(on.WorkingArea.Left + 60, on.WorkingArea.Top + 60); }   // scherm weg: naar het hoofdscherm
            Rectangle wa = on.WorkingArea;
            float want = W.UiScaleAt(c) * ov.Cfg.BarZoom * (wa == placedWa ? fitRatio : 1f);
            if (Math.Abs(want - S) > want * 0.004f) { S = want; Rebuild(); }
            int x = c.X - Width / 2, y = c.Y - Height / 2;
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, x)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y)));
        }

        protected override void AfterDpiChange() { FitScreen(); }

        public void RebuildKeepCenter()
        {
            Point c = TileCenter;
            Rebuild();
            Screen on = null;
            foreach (Screen sc in Screen.AllScreens) if (sc.Bounds.Contains(c)) on = sc;
            Rectangle wa = (on ?? Screen.PrimaryScreen).WorkingArea;   // altijd helemaal in beeld
            int x = c.X - Width / 2, y = c.Y - Height / 2;
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, x)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y)));
        }

        // naar een scherm met een andere schaal: het midden onthouden (het venster verschuift anders een beetje bij het groter of kleiner worden)
        Point dpiCenter;
        Rectangle placedWa; float fitRatio = 1f;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == W.WM_DPICHANGED && dpiCenter.IsEmpty && IsHandleCreated) dpiCenter = TileCenter;
            base.WndProc(ref m);
        }

        protected override void Build()
        {
            int sd = side > 0 ? (int)Math.Round(side * S) : (int)(48 * S);
            ClientSize = new Size(sd, sd);
            Item it = Add(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), L.T("Klik om alles weer te tonen. Slepen = verplaatsen, rechtsklik = menu"), null);
            it.Paint = delegate(Graphics g, Item item, bool h)
            {
                Theme t = T;
                if (h) using (SolidBrush b = new SolidBrush(t.Hover)) g.FillRectangle(b, item.R);
                float z = logo > 0 ? logo * S : 34 * S;
                Point o = LogoOffset;
                float lx = (float)Math.Round(o.X - z / 2), ly = (float)Math.Round(o.Y - z / 2);
                Logo.Draw(g, new RectangleF(lx, ly, z, z), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
            };
        }

        protected override bool OnPress(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { bar.ShowLogoMenu(PointToScreen(new Point(0, Height))); return true; }
            if (e.Button == MouseButtons.Left) { pressed = true; downAt = e.Location; return true; }
            return false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed && (Math.Abs(e.X - downAt.X) > 4 || Math.Abs(e.Y - downAt.Y) > 4))
            {
                pressed = false;
                W.ReleaseCapture();
                W.SendMessage(Handle, W.WM_NCLBUTTONDOWN, new IntPtr(W.HTCAPTION), IntPtr.Zero);
                ov.Cfg.TileX = Left; ov.Cfg.TileY = Top; ov.Cfg.Save();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (pressed && e.Button == MouseButtons.Left) { pressed = false; ov.ExpandAll(); }
        }
    }

    // ------------------------------------------------------------------ Tipje met de dikte naast de cursor
    class WidthTip : BarForm
    {
        System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer();
        float value, min, max; string label = "";

        public WidthTip(Overlay o) : base(o) { hideTimer.Interval = 1200; hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); }; }

        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= W.WS_EX_TRANSPARENT; return cp; } }

        public void Show(Point at, float v, float mn, float mx, string lbl)
        {
            value = v; min = mn; max = mx; label = lbl;
            Rebuild();
            // naast de muis, binnen het scherm (aan de rechterrand: links van de muis)
            Rectangle wa = Screen.FromPoint(at).WorkingArea;
            int x = at.X + (int)(22 * S), y = at.Y - Height / 2;
            if (x + Width > wa.Right) x = at.X - (int)(22 * S) - Width;
            x = Math.Max(wa.Left, Math.Min(wa.Right - Width, x));
            y = Math.Max(wa.Top, Math.Min(wa.Bottom - Height, y));
            Location = new Point(x, y);
            if (!Visible) Show();
            W.KeepOnTop(Handle);
            Invalidate();
            hideTimer.Stop(); hideTimer.Start();
        }

        protected override void Build() { ClientSize = new Size((int)(138 * S), (int)(62 * S)); }

        protected override void PaintExtra(Graphics g)
        {
            Theme t = T;
            Label(g, label + " " + (int)Math.Round(value), new RectangleF(12 * S, 8 * S, ClientSize.Width - 20 * S, 18 * S), t.Text, 13, true, StringAlignment.Near);
            RectangleF tr = new RectangleF(12 * S, 31 * S, ClientSize.Width - 24 * S, 4 * S);
            float f = Math.Max(0, Math.Min(1, (value - min) / (max - min)));
            using (SolidBrush b = new SolidBrush(t.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#3F3F46"))) using (GraphicsPath gp = Svg.RoundRect(tr, 2 * S)) g.FillPath(b, gp);
            using (SolidBrush b = new SolidBrush(t.Accent)) using (GraphicsPath gp = Svg.RoundRect(new RectangleF(tr.X, tr.Y, Math.Max(tr.Height, tr.Width * f), tr.Height), 2 * S)) g.FillPath(b, gp);
            Label(g, L.F("{0} tot {1}, scrol of knijp", (int)min, (int)max), new RectangleF(12 * S, 39 * S, ClientSize.Width - 20 * S, 16 * S), t.Muted, 11, false, StringAlignment.Near);
        }
    }

    // ------------------------------------------------------------------ Melding onderin (na een schermafbeelding)
    class Toast : BarForm
    {
        System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer();
        string text = "", bold = "", folder, icon = "info";
        string actionLabel, actionIcon; Action action; bool withAction;   // een knop in de melding (bijv. "Verplaatsen")

        public bool HasAction(Action a) { return a != null && action == a && Visible; }
        public void KeepOpen() { hideTimer.Stop(); }   // blijft staan tot hij klaar is (bijv. Grootte aanpassen)

        public void ShowAction(string t, string b, string label, string ic, Action click)
        {
            withAction = true;
            try { actionLabel = label; actionIcon = ic; action = click; ShowMessage(t, b, null, "info"); }
            finally { withAction = false; }
            hideTimer.Stop(); hideTimer.Interval = 9000; hideTimer.Start();   // even langer: je moet kunnen kiezen
        }

        public Toast(Overlay o) : base(o)
        {
            hideTimer.Interval = 4500; hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); action = null; };
            Owner = o;   // altijd boven de tekenlaag en het bord, anders zie je de melding niet
        }

        public void ShowMessage(string t, string b, string dir, string ic)
        {
            if (!withAction) { actionLabel = null; action = null; hideTimer.Interval = 4500; }
            text = t; bold = b ?? ""; folder = dir; icon = ic ?? "info";
            Rebuild();
            Rectangle wa = Screen.FromPoint(Control.MousePosition).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - (int)(40 * S));
            ViewPill vp = ov.ViewPillNow;   // niet over het balkje "Bekijk als"
            if (vp != null && vp.Visible && vp.Bounds.IntersectsWith(Bounds)) Top = vp.Top - Height - (int)(10 * S);
            if (!Visible) Show();
            W.KeepOnTop(Handle);
            hideTimer.Stop(); hideTimer.Start();
        }

        protected override void Build()
        {
            float bw = folder != null ? TextWidth(L.T("Map openen"), 13) + 46 * S : action != null ? TextWidth(actionLabel, 13) + 46 * S : 0;
            string all = (text + " " + bold).Trim();
            float max = Math.Max(240 * S, Screen.FromPoint(Control.MousePosition).WorkingArea.Width * 0.86f - bw - 76 * S);
            lines = TextWidth(all, 13) > max ? Break(all, max) : null;
            float tw = 0;
            if (lines == null) tw = TextWidth(text + " " + bold, 13); else foreach (string l in lines) tw = Math.Max(tw, TextWidth(l, 13));
            tw += 60 * S;
            float h = (lines == null ? 50 : 26 + lines.Count * 20) * S;
            if (action != null && folder == null)
            {
                Action a = action;
                Item act = Add(new RectangleF(tw, (h - 32 * S) / 2, bw, 32 * S), actionLabel, delegate { Hide(); action = null; try { a(); } catch (Exception ex) { Log.Error("Melding-knop", ex); } });
                string lab = actionLabel, ico = actionIcon;
                act.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, false, hv, lab, ico, Color.Empty); };
            }
            float w = tw + bw + 16 * S;
            if (folder != null)
            {
                Item open = Add(new RectangleF(tw, (h - 32 * S) / 2, bw, 32 * S), folder, delegate
                {
                    try { System.Diagnostics.Process.Start(SettingsForm.Explorer, "\"" + folder + "\""); } catch (Exception ex) { Log.Error("Map openen", ex); }
                    Hide();
                });
                open.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, false, hv, L.T("Map openen"), "map", Color.Empty); };
            }
            ClientSize = new Size((int)w, (int)h);
        }

        List<string> lines;   // alleen bij een lange melding op een klein scherm
        List<string> Break(string s, float max)
        {
            List<string> l = new List<string>(); string cur = "";
            string[] words = s.IndexOf(' ') > 0 ? s.Split(' ') : null;
            if (words == null) { words = new string[s.Length]; for (int i = 0; i < s.Length; i++) words[i] = s[i].ToString(); }
            string gap = words.Length == s.Length ? "" : " ";
            foreach (string w in words)
            {
                string next = cur.Length == 0 ? w : cur + gap + w;
                if (cur.Length > 0 && TextWidth(next, 13) > max) { l.Add(cur); cur = w; } else cur = next;
            }
            l.Add(cur);
            return l;
        }

        protected override void PaintExtra(Graphics g)
        {
            Theme t = T;
            if (icon == "vink")
            {
                // gelukt: een groen rondje met een wit vinkje
                RectangleF c = new RectangleF(13 * S, (ClientSize.Height - 22 * S) / 2, 22 * S, 22 * S);
                using (SolidBrush b = new SolidBrush(ColorTranslator.FromHtml("#16A34A"))) g.FillEllipse(b, c);
                Icons.Draw(g, "vink", c, 14 * S, Color.White, 2.6f);
            }
            // foto (schermafbeelding) in de accentkleur; een gewone melding rustig in de kleur van de tekst
            else Icons.Draw(g, icon, new RectangleF(14 * S, 0, 20 * S, ClientSize.Height), 18 * S, icon == "foto" ? t.Accent : t.Muted, 2f);
            {
                float x = 44 * S;
                float right = ClientSize.Width - 8 * S - (folder != null ? TextWidth(L.T("Map openen"), 13) + 46 * S : action != null ? TextWidth(actionLabel, 13) + 46 * S : 0);
                if (lines != null)
                {
                    for (int i = 0; i < lines.Count; i++)
                        Letters.Draw(g, lines[i], new RectangleF(x, (13 + i * 20) * S, right - x, 20 * S), t.Text, 13 * S, false, L.RightToLeft ? StringAlignment.Far : StringAlignment.Near);
                    return;
                }
                if (L.RightToLeft)
                {
                    // Arabisch: één zin, van rechts naar links (anders komt het tweede deel eerst)
                    Letters.Draw(g, (text + " " + bold).Trim(), new RectangleF(x, 0, right - x, ClientSize.Height), t.Text, 13 * S, false, StringAlignment.Far);
                    return;
                }
                float tw = Letters.Width(text + " ", 13 * S, false);
                Letters.Draw(g, text, new RectangleF(x, 0, Math.Max(0, right - x), ClientSize.Height), t.Text, 13 * S, false, StringAlignment.Near);
                if (!string.IsNullOrEmpty(bold) && x + tw < right)
                    Letters.Draw(g, bold, new RectangleF(x + tw, 0, right - x - tw, ClientSize.Height), t.Text, 13 * S, true, StringAlignment.Near);
            }
        }
    }
}
