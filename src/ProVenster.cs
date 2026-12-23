using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Kaartje bij de knop: dit hoort bij Pro
    // Zelfde soort venstertje als bij kleur en vormen: naast de knop, en weg als je ergens anders klikt.
    // De knop Koop Pro opent meteen het betaalvenster van de Microsoft Store.
    class ProPopup : BarForm
    {
        public string Name0;      // waar je op klikte, of null
        public bool Busy;
        public DateTime OpenedAt;
        string price, note;
        Rectangle near;

        public ProPopup(Overlay o) : base(o) { Text = "NexusPen Pro"; }

        // open of dicht: de knop waar het over gaat krijgt of verliest zijn rand
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (ov.Bar != null && !ov.Bar.IsDisposed) ov.Bar.Invalidate(); }

        // Alles wat Pro geeft, in een paar korte regels (ook in het venster vanuit Instellingen)
        public static string[][] Lines { get { return new[] {
            new[] { "ster", L.T("Tekst, bord, timer, opnemen en meer") },
            new[] { "vink", L.T("Eén keer betalen, geen abonnement") },
            new[] { "scherm", L.T("Op al je computers met je Microsoft-account") } }; } }

        public void Open(string name, Rectangle anchor)
        {
            Name0 = name; note = null; near = anchor; OpenedAt = DateTime.Now;
            Rebuild(); PlaceNear(near, true); Show();
            if (price == null) ThreadPool.QueueUserWorkItem(delegate { string p = Pro.Shop.Price(); if (p != null) Post(delegate { price = p; Again(); }); });
        }

        // Weg ermee, ook als de Store nog bezig is (is er dan toch betaald, dan gaat Pro gewoon aan)
        public void Stop() { Busy = false; Hide(); }

        void Post(MethodInvoker a) { try { ov.BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) a(); }); } catch { } }
        void Again() { Rebuild(); if (Visible) PlaceNear(near, true); }

        string Head { get { return Name0 != null ? L.F("{0} hoort bij Pro", Name0) : "NexusPen Pro"; } }
        string BuyText { get { return Busy ? L.T("Bezig...") : L.T("Koop Pro") + (price != null ? "   " + price : ""); } }

        protected override void Build()
        {
            float pad = 16 * S, w = TextWidth(Head, 14) + 28 * S;
            foreach (string[] l in Lines) w = Math.Max(w, TextWidth(l[1], 13) + 28 * S);
            if (note != null) w = Math.Max(w, TextWidth(note, 12));
            string no = L.T("Niet nu");
            float nw = TextWidth(no, 13) + 28 * S, bw = TextWidth(BuyText, 13) + 40 * S;
            w = Math.Max(w, nw + 8 * S + bw);
            float y = pad + 28 * S + Lines.Length * 24 * S + (note != null ? 24 * S : 0) + 10 * S;
            Item a = Add(new RectangleF(pad, y, nw, 36 * S), null, delegate { Stop(); });
            a.Paint = delegate(Graphics g, Item it, bool hv) { PaintChip(g, it.R, false, hv, null, null, Color.Empty); Label(g, no, it.R, T.Text, 13, true, StringAlignment.Center); };
            Item b = Add(new RectangleF(pad + nw + 8 * S, y, w - nw - 8 * S, 36 * S), null, Buy);
            b.Paint = delegate(Graphics g, Item it, bool hv)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S))
                {
                    using (SolidBrush br = new SolidBrush(T.Accent)) g.FillPath(br, gp);
                    if (hv && !Busy) using (SolidBrush br = new SolidBrush(Color.FromArgb(36, 255, 255, 255))) g.FillPath(br, gp);
                }
                Label(g, BuyText, it.R, T.OnAccent, 13, true, StringAlignment.Center);
            };
            ClientSize = new Size((int)Math.Ceiling(w + pad * 2), (int)Math.Ceiling(y + 36 * S + pad));
        }

        protected override void PaintExtra(Graphics g)
        {
            float pad = 16 * S, y = pad, w = ClientSize.Width - pad * 2;
            Icons.Draw(g, "slot", new RectangleF(pad, y, 18 * S, 20 * S), 16 * S, T.Accent, 2.2f);
            Label(g, Head, new RectangleF(pad + 26 * S, y, w - 26 * S, 20 * S), T.Text, 14, true, StringAlignment.Near);
            y += 28 * S;
            foreach (string[] l in Lines)
            {
                Icons.Draw(g, l[0], new RectangleF(pad, y, 18 * S, 20 * S), 14 * S, T.Muted, 2f);
                Label(g, l[1], new RectangleF(pad + 26 * S, y, w - 26 * S, 20 * S), T.Text, 13, false, StringAlignment.Near);
                y += 24 * S;
            }
            if (note != null) Label(g, note, new RectangleF(pad, y + 2 * S, w, 20 * S), ColorTranslator.FromHtml(T.IsLight ? "#B91C1C" : "#F87171"), 12, true, StringAlignment.Near);
        }

        void Buy()
        {
            if (Busy) return;
            Busy = true; note = null; Again();
            ov.BuyPro(Handle, delegate { return !IsDisposed && Visible; }, delegate(int r)
            {
                Busy = false;
                if (r == 1) { Hide(); return; }
                if (r < 0) note = L.T("Kopen lukt nu niet. Is er internet?");
                Again();
            });
        }

        public void BuyForTest() { Buy(); }
        public void StateForTest(string p, string n) { price = p; note = n; Again(); }
    }

    // ------------------------------------------------------------------ Koop Pro vanuit Instellingen (daar is geen knop van de werkbalk in de buurt)
    class ProForm : CardForm
    {
        readonly string name;     // waar je op klikte, of null
        string price, note;
        bool busy;

        public ProForm(Settings s, string name) : base(s, "NexusPen Pro")
        {
            this.name = name;
            Arrange();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            // de prijs, en of je Pro al hebt (gekocht op een andere computer): op de achtergrond vragen
            ThreadPool.QueueUserWorkItem(delegate
            {
                int owned = Pro.Shop.Owned();
                string p = owned == 1 ? null : Pro.Shop.Price();
                Later(delegate
                {
                    if (owned == 1 && !busy) { DialogResult = DialogResult.OK; return; }
                    if (p != null) { price = p; Again(); }
                });
            });
        }

        void Later(MethodInvoker a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)delegate { if (!IsDisposed && Visible) a(); }); } catch { }
        }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0("NexusPen Pro");
            if (name != null)
            {
                string line = L.F("{0} hoort bij Pro", name);
                Words(line, x, y, w, 26 * S, 14, true, t.Text, false);
                y += 36 * S;
            }
            foreach (string[] l in ProPopup.Lines) y = Point1(x, y, w, l[0], l[1]);
            if (note != null)
            {
                float nh = High(note, 13, true, w);
                Words(note, x, y + 4 * S, w, nh + 2 * S, 13, true, ColorTranslator.FromHtml(t.IsLight ? "#B91C1C" : "#F87171"), true);
                y += nh + 10 * S;
            }
            y += 14 * S;
            string buy = busy ? L.T("Bezig...") : L.T("Koop Pro") + (price != null ? "  " + price : "");
            return Buttons(y, L.T("Niet nu"), delegate { DialogResult = DialogResult.Cancel; }, buy, Buy);
        }

        void Buy()
        {
            if (busy) return;
            busy = true; note = null; Again();
            // het venster van de Store hoort bij dit venster en komt er vanzelf bovenop
            Overlay.Instance.BuyPro(Handle, delegate { return !IsDisposed && Visible; }, delegate(int r)
            {
                if (IsDisposed || !Visible) return;
                busy = false;
                if (r == 1) { DialogResult = DialogResult.Yes; return; }
                if (r < 0) note = L.T("Kopen lukt nu niet. Is er internet?");
                Again();
            });
        }

        public void BuyForTest() { Buy(); }
        public void StateForTest(string p, string n) { price = p; note = n; Again(); }
    }

    // ------------------------------------------------------------------ Een code van Rida invullen
    class CodeForm : CardForm
    {
        readonly TextBox box;
        string note;

        public CodeForm(Settings s) : base(s, L.T("Code invullen"))
        {
            box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.CharacterCasing = CharacterCasing.Upper;
            box.MaxLength = 40;
            box.BackColor = t.Chip; box.ForeColor = t.Text;
            box.RightToLeft = RightToLeft.No;
            Controls.Add(box);
            Arrange();
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); box.Focus(); }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0(L.T("Code invullen"));
            RectangleF r = new RectangleF(x, y, w, 46 * S);
            texts.Add(delegate(Graphics g) { Fill(g, r, t.Chip, 9); });
            Font old = box.Font;
            box.Font = Fonts.Make("Consolas", 18 * S, FontStyle.Regular);
            if (old != null && !ReferenceEquals(old, Control.DefaultFont)) old.Dispose();
            box.SetBounds((int)(r.X + 14 * S), (int)(r.Y + (r.Height - box.PreferredHeight) / 2), (int)(r.Width - 28 * S), box.PreferredHeight);
            y += 58 * S;
            string help = note ?? L.T("Je code heeft 16 letters en cijfers. Streepjes hoef je niet te typen.");
            float h = High(help, 13, note != null, w);
            Words(help, x, y, w, h + 2 * S, 13, note != null, note != null ? ColorTranslator.FromHtml(t.IsLight ? "#B91C1C" : "#F87171") : t.Muted, true);
            y += h + 22 * S;
            return Buttons(y, L.T("Annuleren"), delegate { DialogResult = DialogResult.Cancel; }, L.T("Gebruiken"), Submit);
        }

        protected override bool Typing { get { return box != null && box.Focused; } }

        protected override void Submit()
        {
            int r = Pro.UseCode(box.Text);
            if (r == 1) { DialogResult = DialogResult.OK; return; }
            note = r < 0 ? L.T("Deze code is verlopen.") : L.T("Deze code klopt niet. Kijk hem nog eens na.");
            Again();
            box.Focus(); box.SelectAll();
        }

        public void StateForTest(string code) { box.Text = code; Submit(); }
    }
}
