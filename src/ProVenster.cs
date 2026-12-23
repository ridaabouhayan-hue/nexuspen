using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Waar je uit kunt kiezen: per jaar, per maand of voor altijd
    // Hetzelfde in het kaartje bij de knop en in het venster vanuit Instellingen.
    class PlanChoice
    {
        static readonly Plan[] Order = { Plan.Year, Plan.Month, Plan.Forever };
        public Offer[] Offers;             // null: de prijzen zijn er (nog) niet
        public Plan Chosen = Plan.Year;

        // Heb je al een abonnement, dan is alleen "voor altijd" nog iets nieuws
        public static bool Upgrade { get { return Pro.Subscribed; } }

        public List<Plan> List()
        {
            List<Plan> l = new List<Plan>();
            foreach (Plan p in Order) if ((!Upgrade || p == Plan.Forever) && (Offers == null || Offers[(int)p] != null)) l.Add(p);
            if (l.Count == 0) l.Add(Plan.Forever);
            if (!l.Contains(Chosen)) Chosen = l[0];
            return l;
        }

        public string Price(Plan p) { return Offers == null || Offers[(int)p] == null ? null : Offers[(int)p].Price; }
        public static string Name(Plan p) { return p == Plan.Year ? L.T("Per jaar") : p == Plan.Month ? L.T("Per maand") : L.T("Voor altijd"); }

        // Hoeveel een jaar goedkoper is dan twaalf maanden (alleen als we beide prijzen echt weten)
        public string Badge(Plan p)
        {
            if (p != Plan.Year || Offers == null || Offers[1] == null || Offers[2] == null || Offers[1].Amount <= 0 || Offers[2].Amount <= 0) return null;
            int less = (int)Math.Floor(100 * (1 - Offers[1].Amount / (12 * Offers[2].Amount)) + 0.001);
            return less >= 5 ? L.F("{0}% voordeliger", less) : null;
        }

        public string Foot(Plan p)
        {
            if (p == Plan.Year) return L.T("Verlengt elk jaar. Opzeggen kan altijd.");
            if (p == Plan.Month) return L.T("Verlengt elke maand. Opzeggen kan altijd.");
            return Upgrade ? L.T("Eén keer betalen. Zeg daarna zelf je abonnement op.") : L.T("Eén keer betalen, geen abonnement");
        }

        public string BuyText(Plan p)
        {
            string price = Price(p);
            if (price == null) return L.T("Koop Pro");
            return L.T("Koop Pro") + "   " + (p == Plan.Year ? L.F("{0} per jaar", price) : p == Plan.Month ? L.F("{0} per maand", price) : price);
        }

        // Hoe breed een regel moet zijn
        public float Width(Plan p, float S, Func<string, float, float> wide)
        {
            string b = Badge(p), price = Price(p);
            return 34 * S + wide(Name(p), 13) + (b != null ? wide(b, 11) + 26 * S : 0) + 20 * S + (price != null ? wide(price, 13) : 0) + 16 * S;
        }

        // Een regel: rondje, naam, hoeveel voordeliger, en rechts de prijs. word schrijft een tekst vanaf links in een vak.
        public void Paint(Graphics g, RectangleF r, Plan p, float S, Theme t, Color back, bool hover, Func<string, float, float> wide, Action<string, RectangleF, Color, float> word)
        {
            bool on = Chosen == p;
            using (GraphicsPath gp = Svg.RoundRect(r, 9 * S))
            {
                using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, gp);
                if (hover && !on) using (SolidBrush b = new SolidBrush(t.Hover)) g.FillPath(b, gp);
            }
            if (on) using (Pen pen = new Pen(t.Accent, 1.5f * S)) using (GraphicsPath gp = Svg.RoundRect(RectangleF.Inflate(r, -0.75f * S, -0.75f * S), 9 * S)) g.DrawPath(pen, gp);
            float d = 13 * S, cx = r.X + 12 * S, cy = r.Y + (r.Height - d) / 2;
            using (Pen pen = new Pen(on ? t.Accent : t.Muted, (on ? 4 : 1.6f) * S)) { float i = pen.Width / 2; g.DrawEllipse(pen, cx + i, cy + i, d - 2 * i, d - 2 * i); }
            float x = r.X + 34 * S, nw = wide(Name(p), 13);
            word(Name(p), new RectangleF(x, r.Y, nw + 6 * S, r.Height), t.Text, 13);
            string badge = Badge(p), price = Price(p);
            if (badge != null)
            {
                float bw = wide(badge, 11);
                RectangleF br = new RectangleF(x + nw + 10 * S, r.Y + (r.Height - 19 * S) / 2, bw + 16 * S, 19 * S);
                using (SolidBrush b = new SolidBrush(t.Accent)) using (GraphicsPath gp = Svg.RoundRect(br, 9 * S)) g.FillPath(b, gp);
                word(badge, new RectangleF(br.X + 8 * S, br.Y, bw + 6 * S, br.Height), t.OnAccent, 11);
            }
            if (price != null) { float pw = wide(price, 13); word(price, new RectangleF(r.Right - 12 * S - pw, r.Y, pw + 6 * S, r.Height), t.Text, 13); }
        }

        // Wat Pro geeft, in een paar korte regels
        public static string[][] Lines { get { return new[] {
            new[] { "ster", L.T("Tekst, bord, timer, opnemen en meer") },
            new[] { "scherm", L.T("Op al je computers met je Microsoft-account") } }; } }
    }

    // ------------------------------------------------------------------ Kaartje bij de knop: dit hoort bij Pro
    // Zelfde soort venstertje als bij kleur en vormen: naast de knop, en weg als je ergens anders klikt.
    // De knop Koop Pro opent meteen het betaalvenster van de Microsoft Store.
    class ProPopup : BarForm
    {
        public string Name0;      // waar je op klikte, of null
        public bool Busy;
        public DateTime OpenedAt;
        readonly PlanChoice plans = new PlanChoice();
        string note;
        float footY, noteY;
        Rectangle near;

        public ProPopup(Overlay o) : base(o) { Text = "NexusPen Pro"; }

        // open of dicht: de knop waar het over gaat krijgt of verliest zijn rand
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (ov.Bar != null && !ov.Bar.IsDisposed) ov.Bar.Invalidate(); }

        public void Open(string name, Rectangle anchor)
        {
            Name0 = name; note = null; near = anchor; OpenedAt = DateTime.Now; plans.Chosen = Plan.Year;
            Rebuild(); PlaceNear(near, true); Show();
            ProShop shop = Pro.Shop; bool upgrade = PlanChoice.Upgrade;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Offer[] o = shop.Offers();
                if (o != null) Post(delegate { plans.Offers = o; Again(); });
                // al gekocht (op een andere computer, of net verlengd)? Dan niet nog een keer laten betalen.
                Held owned = shop.Owned();
                if (owned.Answer == 1 && (!upgrade || owned.Plan == Plan.Forever)) Post(delegate { if (Busy || !Visible || shop != Pro.Shop) return; Hide(); ov.ProBought(owned); });
            });
        }

        // Weg ermee, ook als de Store nog bezig is (is er dan toch betaald, dan gaat Pro gewoon aan)
        public void Stop() { Busy = false; Hide(); }

        void Post(MethodInvoker a) { try { ov.BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) a(); }); } catch { } }
        void Again() { Rebuild(); if (Visible) PlaceNear(near, true); }

        string Head { get { return Name0 != null ? L.F("{0} hoort bij Pro", Name0) : "NexusPen Pro"; } }

        protected override void Build()
        {
            float pad = 16 * S, w = TextWidth(Head, 14) + 28 * S;
            foreach (string[] l in PlanChoice.Lines) w = Math.Max(w, TextWidth(l[1], 13) + 28 * S);
            if (note != null) w = Math.Max(w, TextWidth(note, 12));
            string no = L.T("Niet nu");
            float nw = TextWidth(no, 13) + 28 * S;
            // zo breed als de breedste keuze: het kaartje verspringt niet als je een andere kiest
            List<Plan> all = plans.List();
            foreach (Plan p in all)
                w = Math.Max(w, Math.Max(plans.Width(p, S, TextWidth), Math.Max(TextWidth(plans.Foot(p), 12), nw + 8 * S + TextWidth(plans.BuyText(p), 13) + 40 * S)));
            float y = pad + 28 * S + PlanChoice.Lines.Length * 24 * S + 6 * S;
            foreach (Plan p0 in all)
            {
                Plan p = p0;
                Item it0 = Add(new RectangleF(pad, y, w, 38 * S), null, delegate { if (Busy || plans.Chosen == p) return; plans.Chosen = p; Again(); });
                it0.TestName = "plan:" + p;
                it0.Paint = delegate(Graphics g, Item it, bool hv)
                {
                    plans.Paint(g, it.R, p, S, T, ChipFill, hv && !Busy, TextWidth, delegate(string s, RectangleF r, Color c, float px) { Label(g, s, r, c, px, true, StringAlignment.Near); });
                };
                y += 44 * S;
            }
            footY = y; y += 26 * S;
            noteY = y; if (note != null) y += 24 * S;
            y += 4 * S;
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
                Label(g, Busy ? L.T("Bezig...") : plans.BuyText(plans.Chosen), it.R, T.OnAccent, 13, true, StringAlignment.Center);
            };
            ClientSize = new Size((int)Math.Ceiling(w + pad * 2), (int)Math.Ceiling(y + 36 * S + pad));
        }

        protected override void PaintExtra(Graphics g)
        {
            float pad = 16 * S, y = pad, w = ClientSize.Width - pad * 2;
            Icons.Draw(g, "slot", new RectangleF(pad, y, 18 * S, 20 * S), 16 * S, T.Accent, 2.2f);
            Label(g, Head, new RectangleF(pad + 26 * S, y, w - 26 * S, 20 * S), T.Text, 14, true, StringAlignment.Near);
            y += 28 * S;
            foreach (string[] l in PlanChoice.Lines)
            {
                Icons.Draw(g, l[0], new RectangleF(pad, y, 18 * S, 20 * S), 14 * S, T.Muted, 2f);
                Label(g, l[1], new RectangleF(pad + 26 * S, y, w - 26 * S, 20 * S), T.Text, 13, false, StringAlignment.Near);
                y += 24 * S;
            }
            Label(g, plans.Foot(plans.Chosen), new RectangleF(pad, footY, w, 20 * S), T.Muted, 12, false, StringAlignment.Near);
            if (note != null) Label(g, note, new RectangleF(pad, noteY, w, 20 * S), ColorTranslator.FromHtml(T.IsLight ? "#B91C1C" : "#F87171"), 12, true, StringAlignment.Near);
        }

        void Buy()
        {
            if (Busy) return;
            Busy = true; note = null; Again();
            ov.BuyPro(plans.Chosen, Handle, delegate { return !IsDisposed && Visible; }, delegate(int r)
            {
                Busy = false;
                if (r == 1) { Hide(); return; }
                if (r < 0) note = L.T("Kopen lukt nu niet. Is er internet?");
                Again();
            });
        }

        public void BuyForTest() { Buy(); }
        public Plan ChosenForTest { get { return plans.Chosen; } }
        // een echte klik op een van de keuzes
        public void ChooseForTest(Plan p)
        {
            foreach (Item it in items)
                if (it.TestName == "plan:" + p)
                {
                    MouseEventArgs m = new MouseEventArgs(MouseButtons.Left, 1, (int)(it.R.X + it.R.Width / 2), (int)(it.R.Y + it.R.Height / 2), 0);
                    OnMouseMove(m); OnMouseDown(m); OnMouseUp(m);
                    return;
                }
        }
        public void StateForTest(string n) { note = n; Again(); }
    }

    // ------------------------------------------------------------------ Koop Pro vanuit Instellingen (daar is geen knop van de werkbalk in de buurt)
    class ProForm : CardForm
    {
        readonly string name;     // waar je op klikte, of null
        readonly bool upgrade;    // je hebt al een abonnement
        readonly PlanChoice plans = new PlanChoice();
        string note;
        bool busy;
        public Held Found;        // Pro was al gekocht (op een andere computer)

        public ProForm(Settings s, string name) : base(s, "NexusPen Pro")
        {
            this.name = name; upgrade = PlanChoice.Upgrade;
            Arrange();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            // de prijs, en of je Pro al hebt (gekocht op een andere computer): op de achtergrond vragen
            ThreadPool.QueueUserWorkItem(delegate
            {
                Held owned = Pro.Shop.Owned();
                bool have = owned.Answer == 1 && (!upgrade || owned.Plan == Plan.Forever);
                Offer[] o = have ? null : Pro.Shop.Offers();
                Later(delegate
                {
                    if (have && !busy) { Found = owned; DialogResult = DialogResult.OK; return; }
                    if (o != null) { plans.Offers = o; Refit(); }
                });
            });
        }

        void Later(MethodInvoker a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)delegate { if (!IsDisposed && Visible) a(); }); } catch { }
        }

        // De hoogte kan veranderen (een prijs of een melding erbij): dan blijft het venster op het scherm
        void Refit()
        {
            Again();
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (Bottom > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height);
        }

        float Wide13(string s, float px) { return Wide(s, px, true); }

        protected override float Build()
        {
            float x = Pad * S, w = (WidePx - 2 * Pad) * S, y = Top0("NexusPen Pro");
            if (name != null)
            {
                string line = L.F("{0} hoort bij Pro", name);
                Words(line, x, y, w, 26 * S, 14, true, t.Text, false);
                y += 36 * S;
            }
            foreach (string[] l in PlanChoice.Lines) y = Point1(x, y, w, l[0], l[1]);
            y += 6 * S;
            foreach (Plan p0 in plans.List())
            {
                Plan p = p0;
                Add(new RectangleF(x, y, w, 46 * S), delegate { if (busy || plans.Chosen == p) return; plans.Chosen = p; Refit(); }, delegate(Graphics g, Part part, bool h)
                {
                    plans.Paint(g, part.R, p, S, t, t.Chip, h && !busy, Wide13, delegate(string s, RectangleF r, Color c, float px) { Txt(g, s, r, c, px, true, false); });
                });
                y += 54 * S;
            }
            string foot = plans.Foot(plans.Chosen);
            float fh = High(foot, 13, false, w);
            Words(foot, x, y + 2 * S, w, fh + 2 * S, 13, false, t.Muted, true);
            y += fh + 8 * S;
            if (note != null)
            {
                float nh = High(note, 13, true, w);
                Words(note, x, y + 4 * S, w, nh + 2 * S, 13, true, ColorTranslator.FromHtml(t.IsLight ? "#B91C1C" : "#F87171"), true);
                y += nh + 10 * S;
            }
            y += 14 * S;
            return Buttons(y, L.T("Niet nu"), delegate { DialogResult = DialogResult.Cancel; }, busy ? L.T("Bezig...") : plans.BuyText(plans.Chosen), Buy);
        }

        void Buy()
        {
            if (busy) return;
            busy = true; note = null; Refit();
            // het venster van de Store hoort bij dit venster en komt er vanzelf bovenop
            Overlay.Instance.BuyPro(plans.Chosen, Handle, delegate { return !IsDisposed && Visible; }, delegate(int r)
            {
                if (IsDisposed || !Visible) return;
                busy = false;
                if (r == 1) { DialogResult = DialogResult.Yes; return; }
                if (r < 0) note = L.T("Kopen lukt nu niet. Is er internet?");
                Refit();
            });
        }

        public void BuyForTest() { Buy(); }
        public void StateForTest(Offer[] o, Plan p, string n) { if (o != null) plans.Offers = o; plans.Chosen = p; note = n; Refit(); }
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
