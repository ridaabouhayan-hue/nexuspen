using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Koop Pro: kort, met twee knoppen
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
                string line = L.F("{0} hoort bij Pro.", name);
                Words(line, x, y, w, 26 * S, 14, true, t.Text, false);
                y += 36 * S;
            }
            y = Point1(x, y, w, "vink", L.T("Je betaalt één keer. Het is geen abonnement."));
            y = Point1(x, y, w, "scherm", L.T("Ook op je andere computers met hetzelfde Microsoft-account."));
            y = Point1(x, y, w, "pen", L.T("Pen, markeerstift, gum en vormen blijven gratis."));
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
            // het venster van de Store hoort bij dit venster en komt er vanzelf bovenop; de tekenlaag laat klikken nu door
            Overlay ov = Overlay.Instance;
            if (ov != null) ov.StepAside();
            Pro.Shop.Buy(Handle, delegate { return !IsDisposed && Visible; }, delegate(int r)
            {
                // betaald: altijd aanzetten, ook als dit venster intussen dicht is
                if (r == 1 && ov != null) { try { ov.BeginInvoke((MethodInvoker)delegate { ov.ProBought(); }); } catch { Pro.Heard(1); } }
                Later(delegate
                {
                    busy = false;
                    if (r == 1) { DialogResult = DialogResult.Yes; return; }
                    if (r < 0) note = L.T("Kopen lukt nu niet. Controleer je internet en probeer het nog eens.");
                    Again();
                });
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
