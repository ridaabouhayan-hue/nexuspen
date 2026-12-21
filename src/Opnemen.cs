using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Opnemen: het venstertje onder de knop
    // Laten zien in plaats van uitleggen: drie keuzes met een icoon, twee schakelaars, een grote knop.
    class RecordPopup : BarForm
    {
        public RecordPopup(Overlay o) : base(o) { Text = "NexusPen opnemen"; }

        protected override void Build()
        {
            Overlay o = ov; Settings c = o.Cfg;
            float pad = 12 * S, w = 288 * S, x = pad, y = pad;
            // kop: rood stipje, Opnemen, en de sneltoets
            Item head = Add(new RectangleF(pad, y, w - 2 * pad, 24 * S), null, null);
            head.Inert = true;
            head.Paint = delegate(Graphics g, Item it, bool h)
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(239, 68, 68))) g.FillEllipse(b, it.R.X + 2 * S, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                Label(g, L.T("Opnemen"), new RectangleF(it.R.X + 20 * S, it.R.Y, it.R.Width - 20 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
                Label(g, c.HotkeyRecord, it.R, T.Muted, 11, false, StringAlignment.Far);
            };
            y += 32 * S;
            // wat: dit scherm, een venster, een stuk
            string[] icons = { "scherm", "venster", "stuk" };
            string[] names = { L.T("Dit scherm"), L.T("Een venster"), L.T("Een stuk") };
            float tw = (w - 2 * pad - 2 * 6 * S) / 3, th = 64 * S;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Item t = Add(new RectangleF(pad + i * (tw + 6 * S), y, tw, th), null, delegate { c.RecordArea = idx; c.Save(); Invalidate(); });
                t.Paint = delegate(Graphics g, Item it, bool h)
                {
                    bool on = c.RecordArea == idx;
                    PaintChip(g, it.R, on, h, null, null, Color.Empty);
                    Icons.Draw(g, icons[idx], new RectangleF(it.R.X, it.R.Y + 8 * S, it.R.Width, 24 * S), 20 * S, on ? T.Accent : T.Icon, 2f);
                    Label(g, names[idx], new RectangleF(it.R.X + 2 * S, it.R.Y + 36 * S, it.R.Width - 4 * S, 20 * S), on ? T.Text : T.Muted, 12, on, StringAlignment.Center);
                };
            }
            y += th + 8 * S;
            // microfoon en klikken laten zien: aan of uit (rechtermuisknop op de microfoon: welke)
            float cw = (w - 2 * pad - 6 * S) / 2, ch = 34 * S;
            Item mic = Add(new RectangleF(pad, y, cw, ch), L.T("Microfoon aan of uit. Rechtermuisknop: welke microfoon"), delegate { c.RecordMic = !c.RecordMic; c.Save(); Invalidate(); });
            mic.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, c.RecordMic, h, L.T("Microfoon"), c.RecordMic ? "microfoon" : "microfoonuit", c.RecordMic ? Color.Empty : T.Muted); };
            mic.RightClick = delegate { ShowMicMenu(PointToScreen(new Point((int)mic.R.X, (int)mic.R.Bottom))); };
            Item clicks = Add(new RectangleF(pad + cw + 6 * S, y, cw, ch), L.T("Klikken laten zien (rode kring)"), delegate { c.ClickRings = !c.ClickRings; c.Save(); o.ApplyKeyHook(); Invalidate(); });
            clicks.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, c.ClickRings, h, L.T("Klikken"), "klik", Color.Empty); };
            y += ch + 10 * S;
            // de grote knop, en een tandwieltje voor de rest
            float gw = 40 * S;
            Item start = Add(new RectangleF(pad, y, w - 2 * pad - gw - 6 * S, 40 * S), null, delegate { if (o.Bar != null) o.Bar.ClosePopups(); o.BeginRecording(c.RecordArea); });
            start.Paint = delegate(Graphics g, Item it, bool h)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 10 * S)) using (SolidBrush b = new SolidBrush(T.Accent)) g.FillPath(b, gp);
                if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 10 * S)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, gp);
                float tx = TextWidth(L.T("Start opname"), 14);
                float cx = it.R.X + (it.R.Width - tx - 18 * S) / 2;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(185, 28, 28))) g.FillEllipse(b, cx, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                Label(g, L.T("Start opname"), new RectangleF(cx + 18 * S, it.R.Y, tx + 8 * S, it.R.Height), T.OnAccent, 14, true, StringAlignment.Near);
            };
            Item gear = Add(new RectangleF(w - pad - gw, y, gw, 40 * S), L.T("Instellingen voor opnemen"), delegate { if (o.Bar != null) o.Bar.ClosePopups(); o.ShowSettings("Opnemen"); });
            gear.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, false, h, null, "instellingen", Color.Empty); };
            y += 40 * S + pad;
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(y));
        }

        void ShowMicMenu(Point at)
        {
            Settings c = ov.Cfg;
            MenuPopup m = new MenuPopup(ov);
            m.Title = L.T("Microfoon");
            m.AddCheck(L.T("Standaard van Windows"), string.IsNullOrEmpty(c.RecordMicName), delegate { c.RecordMicName = ""; c.RecordMic = true; c.Save(); Invalidate(); });
            foreach (string n0 in Mic.Names())
            {
                string n = n0;
                m.AddCheck(n, c.RecordMicName == n, delegate { c.RecordMicName = n; c.RecordMic = true; c.Save(); Invalidate(); });
            }
            m.AddSeparator();
            m.AddCheck(L.T("Geen geluid"), !c.RecordMic, delegate { c.RecordMic = false; c.Save(); Invalidate(); });
            m.ShowAt(at);
        }
    }

    // ------------------------------------------------------------------ Een stuk of een venster kiezen
    // Een donkere laag over alle schermen; wat je kiest is een gat waar je doorheen kijkt.
    class RecordShade : Form
    {
        readonly Overlay ov;
        readonly bool pickWindow;
        readonly Action<Rectangle> picked;
        readonly Action cancelled;
        Rectangle vs;          // alle schermen (schermpixels)
        Rectangle sel;         // gekozen stuk (schermpixels), leeg = nog niets
        Point dragFrom; bool dragging;
        int handle = -1; Rectangle handleStart;
        RectangleF startBtn, cancelBtn;
        float S = 1;
        static readonly Color Hole = Color.FromArgb(255, 0, 255);

        public RecordShade(Overlay o, bool window, Action<Rectangle> onPicked, Action onCancel)
        {
            ov = o; pickWindow = window; picked = onPicked; cancelled = onCancel;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true; KeyPreview = true;
            BackColor = Color.Black; TransparencyKey = Hole; Opacity = 0.55;
            vs = SystemInformation.VirtualScreen;
            Bounds = vs;
            S = W.UiScaleAt(Control.MousePosition);
            Cursor = pickWindow ? Cursors.Hand : Cursors.Cross;
        }

        protected override bool ShowWithoutActivation { get { return false; } }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); if (pickWindow) UpdateWindowUnderMouse(); }

        Rectangle Local(Rectangle r) { r.Offset(-vs.X, -vs.Y); return r; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (sel.Width <= 0 || sel.Height <= 0) return;
            Rectangle r = Local(sel);
            using (SolidBrush b = new SolidBrush(Hole)) g.FillRectangle(b, r);   // het gat: daar is het helder
            using (Pen p = new Pen(Color.FromArgb(255, 128, 0), 3 * S)) g.DrawRectangle(p, r.X - 1.5f * S, r.Y - 1.5f * S, r.Width + 3 * S, r.Height + 3 * S);
            // maat, en bij een stuk: hoekjes, Start en Annuleren
            string size = sel.Width + " × " + sel.Height;
            using (Font f = UiFont.Make(13 * S, true))
            {
                SizeF ts = g.MeasureString(size, f);
                RectangleF lab = new RectangleF(r.X, r.Y - ts.Height - 14 * S, ts.Width + 16 * S, ts.Height + 8 * S);
                if (lab.Y < 4) lab.Y = r.Y + 6 * S;
                Pill(g, lab, Color.FromArgb(28, 28, 28)); g.DrawString(size, f, Brushes.White, lab.X + 8 * S, lab.Y + 4 * S);
            }
            if (pickWindow) return;
            foreach (RectangleF h in Handles(r)) { g.FillRectangle(Brushes.White, h); using (Pen p = new Pen(Color.FromArgb(255, 128, 0), 2 * S)) g.DrawRectangle(p, h.X, h.Y, h.Width, h.Height); }
            if (dragging) return;
            float bh = 40 * S, by = r.Bottom + 14 * S;
            if (by + bh > Height - 8 * S) by = r.Bottom - bh - 14 * S;
            using (Font f = UiFont.Make(13 * S, true))
            {
                string st = L.T("Start opname"), ca = L.T("Annuleren");
                float sw = g.MeasureString(st, f).Width + 44 * S, cw = g.MeasureString(ca, f).Width + 28 * S;
                startBtn = new RectangleF(r.Right - sw, by, sw, bh); cancelBtn = new RectangleF(startBtn.X - cw - 8 * S, by, cw, bh);
                Pill(g, cancelBtn, Color.FromArgb(38, 38, 38));
                g.DrawString(ca, f, Brushes.White, cancelBtn.X + 14 * S, by + (bh - f.Height) / 2);
                Pill(g, startBtn, Color.FromArgb(255, 128, 0));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(185, 28, 28))) g.FillEllipse(b, startBtn.X + 14 * S, by + bh / 2 - 5 * S, 10 * S, 10 * S);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(26, 15, 0))) g.DrawString(st, f, b, startBtn.X + 30 * S, by + (bh - f.Height) / 2);
            }
        }

        void Pill(Graphics g, RectangleF r, Color c) { using (GraphicsPath gp = Svg.RoundRect(r, 9 * S)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, gp); }

        RectangleF[] Handles(Rectangle r)
        {
            float d = 12 * S;
            PointF[] c = { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Bottom) };
            RectangleF[] h = new RectangleF[4];
            for (int i = 0; i < 4; i++) h[i] = new RectangleF(c[i].X - d / 2, c[i].Y - d / 2, d, d);
            return h;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right) { Cancel(); return; }
            if (pickWindow) { if (sel.Width > 0) Pick(); return; }
            if (sel.Width > 0 && !dragging)
            {
                if (startBtn.Contains(e.Location)) { Pick(); return; }
                if (cancelBtn.Contains(e.Location)) { Cancel(); return; }
                RectangleF[] hs = Handles(Local(sel));
                for (int i = 0; i < 4; i++) if (RectangleF.Inflate(hs[i], 6 * S, 6 * S).Contains(e.Location)) { handle = i; handleStart = sel; Capture = true; return; }
            }
            dragging = true; dragFrom = PointToScreen(e.Location); sel = Rectangle.Empty; Capture = true; Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point p = PointToScreen(e.Location);
            if (pickWindow) { UpdateWindowUnderMouse(); return; }
            if (handle >= 0)
            {
                Rectangle s = handleStart;
                int l = s.Left, t = s.Top, r = s.Right, b = s.Bottom;
                if (handle == 0 || handle == 2) l = p.X; else r = p.X;
                if (handle == 0 || handle == 1) t = p.Y; else b = p.Y;
                sel = Rectangle.FromLTRB(Math.Min(l, r), Math.Min(t, b), Math.Max(l, r), Math.Max(t, b));
                Invalidate(); return;
            }
            if (!dragging) return;
            sel = Rectangle.FromLTRB(Math.Min(dragFrom.X, p.X), Math.Min(dragFrom.Y, p.Y), Math.Max(dragFrom.X, p.X), Math.Max(dragFrom.Y, p.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
            if (handle >= 0) { handle = -1; Invalidate(); return; }
            if (!dragging) return;
            dragging = false;
            if (sel.Width < 40 || sel.Height < 40) sel = Rectangle.Empty;   // een klikje is geen stuk
            Invalidate();
        }

        void UpdateWindowUnderMouse()
        {
            uint me = (uint)Process.GetCurrentProcess().Id;
            Rectangle w = W.VisibleWindowAt(Control.MousePosition, me);
            w.Intersect(vs);
            if (w != sel) { sel = w; Invalidate(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Cancel();
            else if (e.KeyCode == Keys.Enter && sel.Width > 0) Pick();
        }

        bool done;
        void Pick() { if (done) return; done = true; Rectangle r = sel; Close(); picked(r); }
        void Cancel() { if (done) return; done = true; Close(); if (cancelled != null) cancelled(); }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // ergens anders heen (Alt+Tab, de Windows-toets): dan stoppen we met kiezen
            if (!done && !dragging) BeginInvoke((MethodInvoker)delegate { if (!done && !IsDisposed && Form.ActiveForm != this) Cancel(); });
        }
    }

    // ------------------------------------------------------------------ Aftellen: 3, 2, 1 in een oranje ring
    class RecordCountdown : BarForm
    {
        readonly Action done, cancelled;
        readonly double total;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer();
        bool finished;

        public RecordCountdown(Overlay o, int seconds, Action onDone, Action onCancel) : base(o)
        {
            Text = "NexusPen aftellen"; total = seconds; done = onDone; cancelled = onCancel;
            timer.Interval = 30;
            timer.Tick += delegate { Step(); };
        }

        protected override bool Glassy { get { return false; } }
        protected override GraphicsPath ShapePath(float w, float h) { GraphicsPath gp = new GraphicsPath(); gp.AddEllipse(0, 0, w, h); return gp; }
        protected override int ShapeKind { get { return 9; } }

        public void ShowAt(Point center)
        {
            S = W.UiScaleAt(center);
            Rebuild();
            Location = new Point(center.X - Width / 2, center.Y - Height / 2);
            Show();
            timer.Start();
        }

        protected override void Build() { ClientSize = new Size((int)(176 * S), (int)(176 * S)); }

        void Step()
        {
            if (finished) return;
            if ((W.GetAsyncKeyState(W.VK_ESCAPE) & 0x8000) != 0) { Finish(false); return; }
            if (clock.Elapsed.TotalSeconds >= total) { Finish(true); return; }
            Invalidate();
        }

        void Finish(bool ok)
        {
            finished = true; timer.Stop(); Hide();
            if (ok) done(); else if (cancelled != null) cancelled();
            Close();
        }

        protected override void PaintExtra(Graphics g)
        {
            float w = ClientSize.Width, pad = 10 * S;
            double left = Math.Max(0, total - clock.Elapsed.TotalSeconds);
            int n = (int)Math.Ceiling(left);
            float part = (float)(left - Math.Floor(left));   // elke seconde een keer rond
            if (part <= 0 && left > 0) part = 1;
            RectangleF ring = new RectangleF(pad, pad, w - 2 * pad, w - 2 * pad);
            using (Pen p = new Pen(Color.FromArgb(48, 48, 48), 8 * S)) g.DrawEllipse(p, ring);
            using (Pen p = new Pen(T.Accent, 8 * S)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; if (part > 0.01f) g.DrawArc(p, ring, -90, 360 * part); }
            using (Font f = new Font("Segoe UI", 64 * S, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush b = new SolidBrush(T.Text))
                g.DrawString(Math.Max(1, n).ToString(), f, b, new RectangleF(0, 0, w, w), sf);
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // ------------------------------------------------------------------ Tijdens de opname: rode stip, tijd, Pauze, Stop, weggooien
    // Komt zelf nooit in de opname. Is verplaatsbaar (slepen), en gaat nooit over de werkbalk heen.
    class RecordPill : BarForm
    {
        readonly ScreenRecorder rec;
        readonly Timer timer = new Timer();
        public RecordPill(Overlay o, ScreenRecorder r) : base(o)
        {
            rec = r; Text = "NexusPen opname"; draggable = true;
            timer.Interval = 250; timer.Tick += delegate { if (!IsDisposed && Visible) { Invalidate(); ov.CheckRecording(); } };
            timer.Start();
        }

        protected override bool NeverShared { get { return true; } }

        protected override void Build()
        {
            Overlay o = ov;
            float pad = 6 * S, h = 34 * S, x = 12 * S;
            // stip en tijd (ook om aan te slepen)
            Item time = Add(new RectangleF(x, pad, 76 * S, h), null, null);
            time.Inert = true;
            time.Paint = delegate(Graphics g, Item it, bool hv)
            {
                bool blink = rec.Paused || (DateTime.Now.Millisecond < 600);
                using (SolidBrush b = new SolidBrush(rec.Paused ? T.Muted : Color.FromArgb(blink ? 255 : 110, 239, 68, 68))) g.FillEllipse(b, it.R.X, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                TimeSpan t = rec.Elapsed;
                string s = t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0:00}:{1:00}", (int)t.TotalMinutes, t.Seconds);
                Label(g, s, new RectangleF(it.R.X + 16 * S, it.R.Y, it.R.Width - 16 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
            };
            x += 76 * S;
            if (o.Cfg.RecordMic)
            {
                Item lvl = Add(new RectangleF(x, pad, 34 * S, h), null, null);
                lvl.Inert = true;
                lvl.Paint = delegate(Graphics g, Item it, bool hv)
                {
                    if (!rec.MicWorks) { Icons.Draw(g, "microfoonuit", it.R, 16 * S, T.Muted, 2f); return; }
                    float lv = rec.MicLevel;
                    for (int i = 0; i < 4; i++)
                    {
                        float bh = (5 + i * 3) * S;
                        bool on = lv > (i + 0.5f) / 5f;
                        using (SolidBrush b = new SolidBrush(on ? Color.FromArgb(34, 197, 94) : Color.FromArgb(70, 128, 128, 128)))
                            g.FillRectangle(b, it.R.X + 6 * S + i * 6 * S, it.R.Y + it.R.Height / 2 + 7 * S - bh, 3.5f * S, bh);
                    }
                };
                x += 34 * S;
            }
            x += 6 * S;
            Item pause = Add(new RectangleF(x, pad, h, h), L.T("Pauze"), delegate { o.PauseRecording(); });
            pause.Paint = delegate(Graphics g, Item it, bool hv) { PaintChip(g, it.R, rec.Paused, hv, null, rec.Paused ? "afspelen" : "pauze", Color.Empty); };
            x += h + 6 * S;
            float sw = TextWidth(L.T("Stop"), 13) + 40 * S;
            Item stop = Add(new RectangleF(x, pad, sw, h), L.T("Stoppen en bewaren") + "  (" + o.Cfg.HotkeyRecord + ")", delegate { o.StopRecording(true); });
            stop.Paint = delegate(Graphics g, Item it, bool hv)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(hv ? Color.FromArgb(220, 38, 38) : Color.FromArgb(239, 68, 68))) g.FillPath(b, gp);
                g.FillRectangle(Brushes.White, it.R.X + 13 * S, it.R.Y + it.R.Height / 2 - 5 * S, 10 * S, 10 * S);
                Label(g, L.T("Stop"), new RectangleF(it.R.X + 30 * S, it.R.Y, it.R.Width - 32 * S, it.R.Height), Color.White, 13, true, StringAlignment.Near);
            };
            x += sw + 4 * S;
            Item discard = Add(new RectangleF(x, pad, h, h), L.T("Weggooien"), delegate { o.StopRecording(false); });
            discard.Paint = delegate(Graphics g, Item it, bool hv) { if (hv) using (GraphicsPath gp = Svg.RoundRect(it.R, 8 * S)) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillPath(b, gp); Icons.Draw(g, "kruis", it.R, 16 * S, T.Muted, 2f); };
            x += h + pad;
            ClientSize = new Size((int)Math.Ceiling(x), (int)Math.Ceiling(h + 2 * pad));
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    // ------------------------------------------------------------------ Klaar: een kaartje met een plaatje, Afspelen en Toon in map
    class RecordDone : BarForm
    {
        string file; Bitmap thumb; TimeSpan length;
        readonly Timer timer = new Timer();
        DateTime shownAt;
        public RecordDone(Overlay o) : base(o)
        {
            Text = "NexusPen opname opgeslagen";
            timer.Interval = 500;
            timer.Tick += delegate
            {
                // na 12 seconden vanzelf weg (niet als je muis erop staat)
                if (Bounds.Contains(Control.MousePosition)) shownAt = DateTime.Now;
                else if ((DateTime.Now - shownAt).TotalSeconds > 12) { timer.Stop(); Hide(); }
            };
        }

        public void ShowFor(string path, Bitmap picture, TimeSpan len, Rectangle screen)
        {
            file = path; length = len;
            if (thumb != null) thumb.Dispose();
            thumb = picture;
            S = W.UiScaleAt(screen.Location);
            Rebuild();
            Rectangle wa = Screen.FromRectangle(screen).WorkingArea;
            Location = new Point(wa.Right - Width - (int)(20 * S), wa.Bottom - Height - (int)(20 * S));
            shownAt = DateTime.Now; timer.Start();
            Show();
        }

        protected override void Build()
        {
            float pad = 14 * S, w = 400 * S, tw = 132 * S, th = 74 * S;
            if (thumb != null) th = Math.Min(100 * S, tw * thumb.Height / Math.Max(1, thumb.Width));
            Item pic = Add(new RectangleF(pad, pad, tw, th), L.T("Afspelen"), delegate { Play(); });
            pic.Paint = delegate(Graphics g, Item it, bool h)
            {
                GraphicsState st = g.Save();
                using (GraphicsPath gp = Svg.RoundRect(it.R, 8 * S)) g.SetClip(gp);
                if (thumb != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(thumb, it.R); }
                else using (SolidBrush b = new SolidBrush(Color.FromArgb(38, 38, 38))) g.FillRectangle(b, it.R);
                g.Restore(st);
                RectangleF c = new RectangleF(it.R.X + it.R.Width / 2 - 15 * S, it.R.Y + it.R.Height / 2 - 15 * S, 30 * S, 30 * S);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(h ? 235 : 200, 20, 20, 20))) g.FillEllipse(b, c);
                Icons.Draw(g, "afspelen", c, 14 * S, Color.White, 2f);
                string len = length.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)length.TotalHours, length.Minutes, length.Seconds) : string.Format("{0}:{1:00}", (int)length.TotalMinutes, length.Seconds);
                using (Font f = UiFont.Make(10 * S, true))
                {
                    SizeF ts = g.MeasureString(len, f);
                    RectangleF lb = new RectangleF(it.R.Right - ts.Width - 8 * S, it.R.Bottom - ts.Height - 6 * S, ts.Width + 4 * S, ts.Height + 2 * S);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.FillRectangle(b, lb);
                    g.DrawString(len, f, Brushes.White, lb.X + 2 * S, lb.Y + 1 * S);
                }
            };
            float tx = pad + tw + 12 * S, txw = w - tx - pad - 30 * S;
            Item title = Add(new RectangleF(tx, pad, txw, 22 * S), null, null);
            title.Inert = true;
            title.Paint = delegate(Graphics g, Item it, bool h)
            {
                Icons.Draw(g, "vink", new RectangleF(it.R.X, it.R.Y, 18 * S, it.R.Height), 16 * S, Color.FromArgb(34, 197, 94), 2.4f);
                Label(g, L.T("Opname opgeslagen"), new RectangleF(it.R.X + 24 * S, it.R.Y, it.R.Width - 24 * S, it.R.Height), T.Text, 14, true, StringAlignment.Near);
            };
            Item close = Add(new RectangleF(w - pad - 26 * S, pad - 2 * S, 26 * S, 26 * S), null, delegate { timer.Stop(); Hide(); });
            close.Paint = delegate(Graphics g, Item it, bool h) { if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 7 * S)) using (SolidBrush b = new SolidBrush(T.Hover)) g.FillPath(b, gp); Icons.Draw(g, "kruis", it.R, 14 * S, T.Muted, 2f); };
            Item name = Add(new RectangleF(tx, pad + 26 * S, w - tx - pad, 18 * S), null, null);
            name.Inert = true;
            string size = "";
            try { long b = new FileInfo(file).Length; size = b > 1024L * 1024 ? (b / (1024 * 1024)) + " MB" : Math.Max(1, b / 1024) + " kB"; } catch { }
            string fname = Path.GetFileName(file);
            name.Paint = delegate(Graphics g, Item it, bool h)
            {
                Label(g, fname, it.R, T.Text, 12, false, StringAlignment.Near);
                Label(g, size, new RectangleF(it.R.X, it.R.Y + 18 * S, it.R.Width, it.R.Height), T.Muted, 12, false, StringAlignment.Near);
            };
            float by = Math.Max(pad + th, pad + 66 * S) + 12 * S, bx = pad;
            float pw = TextWidth(L.T("Afspelen"), 13) + 44 * S;
            Item play = Add(new RectangleF(bx, by, pw, 36 * S), null, delegate { Play(); });
            play.Paint = delegate(Graphics g, Item it, bool h)
            {
                using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(T.Accent)) g.FillPath(b, gp);
                if (h) using (GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillPath(b, gp);
                Icons.Draw(g, "afspelen", new RectangleF(it.R.X + 10 * S, it.R.Y, 18 * S, it.R.Height), 14 * S, T.OnAccent, 2.2f);
                Label(g, L.T("Afspelen"), new RectangleF(it.R.X + 32 * S, it.R.Y, it.R.Width - 34 * S, it.R.Height), T.OnAccent, 13, true, StringAlignment.Near);
            };
            bx += pw + 8 * S;
            float mw = TextWidth(L.T("Toon in map"), 13) + 44 * S;
            Item map = Add(new RectangleF(bx, by, mw, 36 * S), null, delegate { ShowInFolder(); });
            map.Paint = delegate(Graphics g, Item it, bool h) { PaintChip(g, it.R, false, h, L.T("Toon in map"), "mapopen", Color.Empty); };
            ClientSize = new Size((int)Math.Ceiling(w), (int)Math.Ceiling(by + 36 * S + pad));
        }

        void Play()
        {
            timer.Stop(); Hide();
            try { Process.Start(new ProcessStartInfo(file) { UseShellExecute = true }); } catch (Exception ex) { Log.Error("Opname afspelen", ex); ShowInFolder(); }
        }

        void ShowInFolder()
        {
            timer.Stop(); Hide();
            try { Process.Start(SettingsForm.Explorer, "/select,\"" + file + "\""); } catch (Exception ex) { Log.Error("Opname in map tonen", ex); }
        }

        protected override void Dispose(bool disposing) { if (disposing) { timer.Dispose(); if (thumb != null) thumb.Dispose(); } base.Dispose(disposing); }
    }
}
