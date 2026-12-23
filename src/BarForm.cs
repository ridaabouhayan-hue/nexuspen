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
    // ------------------------------------------------------------------ Basis voor de werkbalk en de kleine vensters ernaast
    class Item
    {
        public RectangleF R;
        public string Tip, Icon, Key;
        public string TestName;   // alleen voor de zelftest (Key hoort bij slepen)
        public bool PlainCursor;   // geen handje (niet te zien dat je erop kunt klikken)
        public Action Click, RightClick;
        public Func<bool> Active, Lit;
        public Action<Graphics, Item, bool> Paint;   // eigen tekenwerk (kleurbolletje, logo, schuifje)
        public bool Muted;
        public string Name;               // korte naam, in kleine venstertjes onderaan te zien als je erover gaat
        public Func<bool> On;             // staat deze keuze aan (voor die naam als je nergens over gaat)
        public bool Inert;                // alleen om te lezen (zoals een kopje): geen handje, niets te klikken
    }

    class BarForm : Form
    {
        protected Overlay ov;
        protected List<Item> items = new List<Item>();
        protected Item hover;
        protected ToolTip tip = new ToolTip();
        public float S = 1;
        protected virtual float ExtraScale { get { return 1f; } }
        protected virtual void AfterDpiChange() { }   // de werkbalk: je eigen grootte erbij
        protected bool draggable;
        protected Point moveStart, moveMouse;
        protected bool vertical;

        public BarForm(Overlay o)
        {
            ov = o;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            tip.InitialDelay = 350;
        }

        protected Theme T { get { return ov.Theme; } }
        // ook op glas ronde, zachte hoeken: het glas maken we zelf (zie Glas.cs)
        protected float Radius { get { return (ov.Cfg.Square ? 6 : 14) * S; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // WS_EX_LAYERED: we tekenen zelf het hele venster met zachte randen (geen gekartelde hoekjes)
                cp.ExStyle |= W.WS_EX_NOACTIVATE | W.WS_EX_TOOLWINDOW | W.WS_EX_TOPMOST | W.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            W.SetProp(Handle, "MicrosoftTabletPenServiceProperty", new IntPtr(W.TABLET_FLAGS));
            outOfCapture = W.HideFromCapture(Handle, HiddenFromCapture);
            RenderNow();
            ApplyGlass();
            UpdateFadeTimer();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == W.WM_TABLET_QUERYSYSTEMGESTURESTATUS) { m.Result = new IntPtr(W.TABLET_FLAGS); return; }
            if (m.Msg == 0x0231) { moveStart = Location; moveMouse = Control.MousePosition; }   // WM_ENTERSIZEMOVE: slepen begint
            if (m.Msg == 0x0216)   // WM_MOVING
            {
                // Positie rekenen vanaf waar je begon te slepen (anders blijft het venster aan de rand plakken),
                // dicht bij de rand ertegenaan klikken, en nooit buiten het scherm
                W.RECT r = (W.RECT)Marshal.PtrToStructure(m.LParam, typeof(W.RECT));
                Point mouse = Control.MousePosition;
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                int x = moveStart.X + mouse.X - moveMouse.X, y = moveStart.Y + mouse.Y - moveMouse.Y;
                Rectangle wa = Screen.FromPoint(mouse).WorkingArea;
                int th = (int)(12 * S);
                if (Math.Abs(x - wa.Left) < th) x = wa.Left; else if (Math.Abs(wa.Right - (x + w)) < th) x = wa.Right - w;
                if (Math.Abs(y - wa.Top) < th) y = wa.Top; else if (Math.Abs(wa.Bottom - (y + h)) < th) y = wa.Bottom - h;
                x = Math.Max(wa.Left, Math.Min(wa.Right - w, x));
                y = Math.Max(wa.Top, Math.Min(wa.Bottom - h, y));
                r.Left = x; r.Top = y; r.Right = x + w; r.Bottom = y + h;
                Marshal.StructureToPtr(r, m.LParam, false);
                m.Result = new IntPtr(1);
                return;
            }
            if (m.Msg == W.WM_DPICHANGED)
            {
                // Naar een scherm met andere schaal gesleept: opnieuw opbouwen op de juiste grootte
                int dpi = m.WParam.ToInt32() & 0xFFFF;
                W.RECT r = (W.RECT)Marshal.PtrToStructure(m.LParam, typeof(W.RECT));
                float d = Math.Max(1f, dpi / 96f);
                S = d * W.ScreenFactorAt(new Point((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2), d) * ExtraScale;
                Location = new Point(r.Left, r.Top);
                Rebuild();
                AfterDpiChange();
                // tijdens het slepen naar een scherm met een andere schaal: opnieuw meten vanaf hier
                moveStart = Location; moveMouse = Control.MousePosition;
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        // ook glas en vervagen: die kunnen bij een andere instelling veranderd zijn
        public void ApplyCaptureSetting()
        {
            if (IsHandleCreated)
            {
                bool was = outOfCapture;
                outOfCapture = W.HideFromCapture(Handle, HiddenFromCapture);
                if (was != outOfCapture) DropBackdrop();   // het glas kijkt nu anders (zie Glas.Backdrop)
            }
            ApplyGlass(); UpdateFadeTimer();
        }
        bool outOfCapture;   // valt buiten schermfoto's: dan kan het glas echt zien wat erachter staat

        // Tijdens een opname: de werkbalk en zijn venstertjes niet in het filmpje (tenzij je dat in Instellingen anders zet)
        public static bool RecordingHides;
        // Nooit in een opname of bij schermdelen (de opnamebalk zelf)
        protected virtual bool NeverShared { get { return false; } }
        bool HiddenFromCapture { get { return !ShowEverything && (NeverShared || ((ov.Cfg.HideFromCapture || RecordingHides) && !AlwaysShared)); } }
        // alleen voor de filmpjes op GitHub (--reclame): ook de opnamebalk en zijn venstertjes in beeld
        public static bool ShowEverything;

        // ---- glas (Uiterlijk > Effect): 0 dicht, 1 mat glas, 2 helder glas, 3 mica
        // NexusPen maakt het glas zelf: wat erachter staat (bij mica: je bureaubladachtergrond) wazig in het venster,
        // met een laagje in de themakleur erover. Dan zijn de hoeken rond en zacht, en kan het effect echt sterk.
        protected virtual bool Glassy { get { return true; } }
        protected int GlassMode { get { return Glassy ? Math.Max(0, Math.Min(3, ov.Cfg.GlassMode)) : 0; } }
        bool glassOn, oldGlassCleared;
        Bitmap backdrop; Rectangle backdropAt; DateTime backdropTime; int backdropKey = -1;
        int[] shownSamples;   // een paar pixels van wat we lieten zien (om te merken of Windows de balk zelf mee fotografeert)
        System.Windows.Forms.Timer glassTimer;

        public void ApplyGlass()
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (!oldGlassCleared)
            {
                // het oude waas van Windows en de hoekige knip van vroeger: nooit meer
                oldGlassCleared = true;
                W.SetBlurBehind(Handle, false);
                try { W.SetWindowRgn(Handle, IntPtr.Zero, true); } catch { }
            }
            bool want = GlassMode != 0;
            int key = GlassMode * 10 + Math.Max(0, Math.Min(3, ov.Cfg.GlassStrength)) + (T.IsLight ? 100 : 0);
            if (want == glassOn && key == backdropKey) return;
            glassOn = want;
            backdropKey = key;
            DropBackdrop();
            UpdateGlassTimer();
            RenderNow();
        }

        void DropBackdrop() { if (backdrop != null) { backdrop.Dispose(); backdrop = null; } }

        void UpdateGlassTimer()
        {
            bool want = glassOn && Visible && !IsDisposed;
            if (want && glassTimer == null)
            {
                glassTimer = new System.Windows.Forms.Timer();
                glassTimer.Interval = 400;   // wat erachter staat kan veranderen (een filmpje, een ander venster)
                glassTimer.Tick += delegate { GlassTick(); };
                glassTimer.Start();
            }
            else if (!want && glassTimer != null) { glassTimer.Stop(); glassTimer.Dispose(); glassTimer = null; }
        }

        void GlassTick()
        {
            if (!glassOn || IsDisposed || !Visible || fade < 0.6f || building) return;
            Rectangle at = new Rectangle(Location, CurrentSize);
            if (GlassMode == 3 && backdrop != null && at == backdropAt) return;   // mica: alleen de achtergrond van je bureaublad, die verandert niet
            long before = backdrop == null || at != backdropAt ? 0 : Checksum(backdrop);
            Bitmap fresh = MakeBackdrop(CurrentSize);
            if (fresh == null) return;
            if (backdrop != null && Checksum(fresh) == before) { fresh.Dispose(); backdropTime = DateTime.Now; return; }   // niets veranderd: niet opnieuw tekenen
            DropBackdrop(); backdrop = fresh; backdropAt = at; backdropTime = DateTime.Now;
            RenderNow();
        }

        static long Checksum(Bitmap b)
        {
            long sum = 0;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++) sum = sum * 31 + b.GetPixel(Math.Min(b.Width - 1, x * b.Width / 8 + 1), Math.Min(b.Height - 1, y * b.Height / 8 + 1)).ToArgb();
            return sum;
        }

        Size CurrentSize { get { return wantSize.IsEmpty ? ClientSize : wantSize; } }

        Bitmap MakeBackdrop(Size sz)
        {
            if (sz.Width <= 0 || sz.Height <= 0) return null;
            try
            {
                bool solid = Math.Abs(alpha * fade - 255) < 1;   // alleen als we helemaal dicht waren kunnen we onszelf herkennen
                return Glas.Backdrop(GlassMode, ov.Cfg.GlassStrength, new Rectangle(Location, sz), S, ov.InkOutOfCapture ? ov : null, outOfCapture, solid ? shownSamples : null);
            }
            catch (Exception ex) { Log.Error("Glas: achtergrond", ex); return null; }
        }

        // het plaatje achter het glas: alleen opnieuw als er nog geen is of als het venster verschoven is
        // (tijdens het slepen hooguit om de 120 ms; wat erachter verandert ververst GlassTick)
        Bitmap Backdrop(Size sz)
        {
            if (!Visible) return backdrop;   // nog niet op het scherm: geen foto van een plek waar het venster niet staat
            Rectangle at = new Rectangle(Location, sz);
            if (backdrop == null || (at != backdropAt && (at.Size != backdropAt.Size || (DateTime.Now - backdropTime).TotalMilliseconds > 120)))
            {
                Bitmap fresh = MakeBackdrop(sz);
                if (fresh != null) { DropBackdrop(); backdrop = fresh; backdropAt = at; backdropTime = DateTime.Now; }
            }
            return backdrop;
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            // het glas laat zien wat er op de nieuwe plek achter staat (tijdens het slepen hooguit om de 120 ms; de rest doet GlassTick)
            if (glassOn && !building && Visible && (DateTime.Now - backdropTime).TotalMilliseconds > 120) RenderNow();
        }

        // de kleur van het vlak: dicht, of doorzichtig zodat het waas erdoor schijnt
        protected Color BarFill
        {
            get
            {
                Color b = T.Bar;
                if (!glassOn) return b;
                return Color.FromArgb(GlassAlpha(GlassMode, ov.Cfg.GlassStrength, T.IsLight), b);
            }
        }

        // hoe dicht het laagje over het waas is: per effect, en minder dicht naarmate je het glas sterker zet
        // ("weinig" is ongeveer het oude "extra sterk")
        public static int GlassAlpha(int mode, int strength, bool light)
        {
            int[] mat = light ? new int[] { 80, 64, 48, 34 } : new int[] { 70, 55, 40, 28 };
            int[] clear = light ? new int[] { 60, 46, 34, 24 } : new int[] { 50, 38, 28, 18 };
            int[] mica = light ? new int[] { 100, 82, 64, 48 } : new int[] { 90, 72, 56, 40 };
            int i = Math.Max(0, Math.Min(3, strength));
            return mode == 1 ? mat[i] : mode == 2 ? clear[i] : mica[i];
        }

        // het vakje achter een knop met tekst: op glas een licht laagje in plaats van een dicht blokje
        protected TextRenderingHint TextHint { get { return BarFill.A == 255 ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAlias; } }
        protected Color ChipFill { get { return glassOn ? (T.IsLight ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(26, 255, 255, 255)) : T.Chip; } }

        // ---- vervagen (Uiterlijk): werkbalk en logo worden bijna doorzichtig als je muis weggaat, en komen meteen terug
        protected virtual bool CanFade { get { return false; } }
        protected virtual bool StayAwake { get { return false; } }   // bijvoorbeeld een open venstertje van de balk
        const float FadeLow = 0.22f;
        float fade = 1f;
        DateTime nearAt = DateTime.Now;
        System.Windows.Forms.Timer fadeTimer;

        public void UpdateFadeTimer()
        {
            bool want = CanFade && ov.Cfg.FadeBar && !IsDisposed;
            if (want && fadeTimer == null)
            {
                nearAt = DateTime.Now;
                fadeTimer = new System.Windows.Forms.Timer();
                fadeTimer.Interval = 40;
                fadeTimer.Tick += delegate { FadeTick(); };
                fadeTimer.Start();
            }
            else if (!want && fadeTimer != null)
            {
                fadeTimer.Stop(); fadeTimer.Dispose(); fadeTimer = null;
                if (fade != 1f) { fade = 1f; RenderNow(); }
            }
        }

        void FadeTick()
        {
            if (IsDisposed || !IsHandleCreated || !Visible) return;
            Rectangle r = Bounds; r.Inflate((int)(28 * S), (int)(28 * S));
            if (r.Contains(Control.MousePosition) || StayAwake || Capture || (Control.MouseButtons != MouseButtons.None && r.Contains(Control.MousePosition))) nearAt = DateTime.Now;
            float target = (DateTime.Now - nearAt).TotalMilliseconds > 1200 ? FadeLow : 1f;
            if (Math.Abs(fade - target) < 0.001f) return;
            fade = target > fade ? Math.Min(target, fade + 0.3f) : Math.Max(target, fade - 0.06f);   // snel terug, rustig weg
            RenderNow();
        }

        // Vensters die je cursisten juist moeten zien (de timer): nooit verbergen bij schermdelen
        protected virtual bool AlwaysShared { get { return false; } }

        // ---- zelf tekenen met UpdateLayeredWindow: zachte ronde hoeken, scherpe rand, en direct zichtbaar na een klik
        byte alpha = 255;
        bool renderQueued;
        protected bool building;
        // De grootte die Build heeft uitgerekend. Windows kan het venster even anders maken (bij het aanmaken of
        // bij een ander scherm); dan tekenen we toch op deze grootte en zetten het venster weer goed.
        Size wantSize = Size.Empty;
        Bitmap maskCache; Size maskSize; float maskRadius; int maskKind;

        // Doorzichtigheid van het hele venster (100%, 90% of 80%)
        public byte BarAlpha { get { return alpha; } set { if (alpha != value) { alpha = value; RenderNow(); } } }

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            base.OnInvalidated(e);
            if (renderQueued || !IsHandleCreated || IsDisposed) return;
            renderQueued = true;
            try { BeginInvoke((MethodInvoker)RenderQueued); } catch { renderQueued = false; }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateGlassTimer();
            if (!Visible) return;
            RenderNow();
            // nog een keer kort daarna: soms zet Windows bij het tonen de grootte of de schaal nog even anders
            System.Windows.Forms.Timer again = new System.Windows.Forms.Timer();
            again.Interval = 250;
            again.Tick += delegate { again.Stop(); again.Dispose(); if (!IsDisposed && Visible) RenderNow(); };
            again.Start();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            RenderNow();
        }

        // De vorm van het venster. Standaard een afgeronde rechthoek.
        protected virtual GraphicsPath ShapePath(float w, float h) { return Svg.RoundRect(new RectangleF(0, 0, w, h), Radius); }
        protected virtual int ShapeKind { get { return 0; } }
        protected virtual bool SkipMask { get { return false; } }   // venster zonder ronde hoeken (de timer op het hele scherm)

        // Is er intussen al getekend (bijvoorbeeld direct na een klik), dan hoeft het niet nog een keer
        void RenderQueued() { if (renderQueued) RenderNow(); }

        // Meteen tekenen en aan Windows geven (niet wachten op de volgende verversing)
        public void RenderNow()
        {
            renderQueued = false;
            if (!IsHandleCreated || IsDisposed || building) return;
            Size want = wantSize.IsEmpty ? ClientSize : wantSize;
            int w = want.Width, h = want.Height;
            if (w <= 0 || h <= 0) return;
            if (ClientSize != want)
            {
                building = true;
                try { ClientSize = want; } finally { building = false; }
                // kan intussen naar een ander scherm met een andere schaal zijn gegaan: dan opnieuw de goede maat nemen
                want = wantSize.IsEmpty ? ClientSize : wantSize;
                w = want.Width; h = want.Height;
                if (w <= 0 || h <= 0) return;
            }
            try
            {
                Bitmap big = RenderReuse();
                using (Bitmap small = big == null ? RenderBitmap() : null)
                {
                    Bitmap b = big ?? small;
                    if (glassOn) RememberShown(b);
                    IntPtr screen = W.GetDC(IntPtr.Zero);
                    IntPtr mem = W.CreateCompatibleDC(screen);
                    IntPtr hb = IntPtr.Zero, old = IntPtr.Zero;
                    try
                    {
                        hb = b.GetHbitmap(Color.FromArgb(0));
                        old = W.SelectObject(mem, hb);
                        W.SIZE size = new W.SIZE(w, h);
                        W.POINT src = new W.POINT(0, 0);
                        W.BLENDFUNCTION bf = new W.BLENDFUNCTION();
                        bf.BlendOp = 0; bf.BlendFlags = 0; bf.SourceConstantAlpha = (byte)Math.Max(1, Math.Round(alpha * fade)); bf.AlphaFormat = 1;
                        W.UpdateLayeredWindowSize(Handle, screen, IntPtr.Zero, ref size, mem, ref src, 0, ref bf, W.ULW_ALPHA);
                    }
                    finally
                    {
                        if (old != IntPtr.Zero) W.SelectObject(mem, old);
                        if (hb != IntPtr.Zero) W.DeleteObject(hb);
                        W.DeleteDC(mem);
                        W.ReleaseDC(IntPtr.Zero, screen);
                    }
                }
            }
            catch (Exception ex) { Log.Error("Venster tekenen", ex); }
        }

        void RememberShown(Bitmap b)
        {
            try
            {
                int[] pts = Glas.SamplePoints(b.Size);
                int[] got = new int[pts.Length / 2];
                for (int n = 0; n < got.Length; n++) got[n] = b.GetPixel(Math.Min(b.Width - 1, pts[n * 2]), Math.Min(b.Height - 1, pts[n * 2 + 1])).ToArgb();
                shownSamples = got;
            }
            catch { shownSamples = null; }
        }

        // Grote vensters (de timer op het hele scherm): hetzelfde plaatje steeds opnieuw gebruiken in plaats van elke keer een nieuw
        Bitmap reuse;
        Bitmap RenderReuse()
        {
            Size want = wantSize.IsEmpty ? ClientSize : wantSize;
            int w = Math.Max(1, want.Width), h = Math.Max(1, want.Height);
            if ((long)w * h < 1000000)
            {
                if (reuse != null) { reuse.Dispose(); reuse = null; }
                return null;
            }
            if (reuse == null || reuse.Width != w || reuse.Height != h)
            {
                if (reuse != null) reuse.Dispose();
                reuse = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            }
            using (Graphics g = Graphics.FromImage(reuse)) PaintAll(g);
            if (!SkipMask) ApplyMask(reuse);
            return reuse;
        }

        // Het hele venster als plaatje (ook voor de zelftest)
        public Bitmap RenderBitmap()
        {
            Size want = wantSize.IsEmpty ? ClientSize : wantSize;
            int w = Math.Max(1, want.Width), h = Math.Max(1, want.Height);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) PaintAll(g);
            if (!SkipMask) ApplyMask(b);
            return b;
        }

        // Alles buiten de afgeronde vorm doorzichtig maken, met een zachte rand
        void ApplyMask(Bitmap b)
        {
            int w = b.Width, h = b.Height;
            float rad = Radius;
            if (maskCache == null || maskSize != b.Size || maskRadius != rad || maskKind != ShapeKind)
            {
                if (maskCache != null) maskCache.Dispose();
                maskCache = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(maskCache))
                using (GraphicsPath gp = ShapePath(w, h))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.FillPath(Brushes.White, gp);
                }
                maskSize = b.Size; maskRadius = rad; maskKind = ShapeKind;
            }
            Rectangle all = new Rectangle(0, 0, w, h);
            BitmapData bd = b.LockBits(all, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            BitmapData md = maskCache.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int n = w;
                int[] row = new int[n], mrow = new int[n];
                for (int y = 0; y < h; y++)
                {
                    IntPtr pr = new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride);
                    IntPtr mr = new IntPtr(md.Scan0.ToInt64() + (long)y * md.Stride);
                    Marshal.Copy(pr, row, 0, n);
                    Marshal.Copy(mr, mrow, 0, n);
                    bool changed = false;
                    for (int x = 0; x < n; x++)
                    {
                        int m = (mrow[x] >> 24) & 0xFF;
                        if (m == 255) continue;
                        changed = true;
                        if (m == 0) { row[x] = 0; continue; }
                        int c = row[x];
                        int a = ((c >> 24) & 0xFF) * m / 255, r = ((c >> 16) & 0xFF) * m / 255, gg = ((c >> 8) & 0xFF) * m / 255, bb = (c & 0xFF) * m / 255;
                        row[x] = (a << 24) | (r << 16) | (gg << 8) | bb;
                    }
                    if (changed) Marshal.Copy(row, 0, pr, n);
                }
            }
            finally { b.UnlockBits(bd); maskCache.UnlockBits(md); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && maskCache != null) { maskCache.Dispose(); maskCache = null; }
            if (disposing && fadeTimer != null) { fadeTimer.Stop(); fadeTimer.Dispose(); fadeTimer = null; }
            if (disposing && reuse != null) { reuse.Dispose(); reuse = null; }
            if (disposing && glassTimer != null) { glassTimer.Stop(); glassTimer.Dispose(); glassTimer = null; }
            if (disposing) DropBackdrop();
            base.Dispose(disposing);
        }

        // Op hele pixels zetten: dan blijven randen en icoontjes scherp
        public static float Px(float v) { return (float)Math.Round(v); }
        public static RectangleF Px(RectangleF r)
        {
            return RectangleF.FromLTRB(Px(r.Left), Px(r.Top), Px(r.Right), Px(r.Bottom));
        }

        protected virtual void Build() { }

        public virtual void Rebuild()
        {
            hover = null;
            items.Clear();
            building = true;
            try { Build(); } finally { building = false; }
            wantSize = ClientSize;
            RenderNow();
        }

        protected Item Add(RectangleF r, string tipText, Action click)
        {
            Item it = new Item();
            it.R = Px(r); it.Tip = tipText; it.Click = click;
            items.Add(it);
            return it;
        }

        protected Item Button(RectangleF r, string icon, string tipText, Action click, Func<bool> active, Func<bool> lit)
        {
            Item it = Add(r, tipText, click);
            it.Icon = icon; it.Active = active; it.Lit = lit;
            return it;
        }

        protected float IconSize
        {
            get { int i = ov.Cfg.SizeIndex; return (i == 0 ? 18 : i == 2 ? 24 : 20) * S; }
        }

        protected float StrokeW { get { return T.Thick ? 2.4f : 2f; } }

        // Windows tekent dit venster niet zelf (UpdateLayeredWindow), dus hier niets dubbel doen
        protected override void OnPaint(PaintEventArgs e) { }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected void PaintAll(Graphics g)
        {
            Theme t = T;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color fill = BarFill;
            // de balk is helemaal dicht: dan de scherpe ClearType-tekst van Windows (zoals in Verkenner); doorzichtig zetten gebeurt pas daarna, over het hele balkje.
            // Op glas kan ClearType niet (dat geeft gekleurde randjes): dan gewone gladde tekst.
            g.TextRenderingHint = fill.A == 255 ? TextRenderingHint.ClearTypeGridFit : TextRenderingHint.AntiAlias;
            Size sz = wantSize.IsEmpty ? ClientSize : wantSize;
            if (glassOn)
            {
                // glas: wat erachter staat (wazig), en daaroverheen een laagje in de kleur van het thema
                g.Clear(Color.FromArgb(255, t.Bar));
                Bitmap back = Backdrop(sz);
                if (back != null)
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        // over de dichte themakleur heen: zo blijft de balk altijd helemaal dicht
                        ia.SetColorMatrix(Glas.Tone(GlassMode, ov.Cfg.GlassStrength, t.IsLight));
                        g.DrawImage(back, new Rectangle(0, 0, back.Width, back.Height), 0, 0, back.Width, back.Height, GraphicsUnit.Pixel, ia);
                    }
                using (SolidBrush tint = new SolidBrush(fill)) g.FillRectangle(tint, 0, 0, sz.Width, sz.Height);
            }
            else g.Clear(fill);
            // rand van een hele pixel breed, precies op de pixels: scherp in plaats van wazig
            float bw = Math.Max(1, Px((t.Thick ? 2 : 1) * S));
            if (fill.A < 255)
            {
                // helder glas: een zachte glans over de bovenste helft (geen los lichtstreepje bovenaan: dat zag eruit als een kras)
                if (GlassMode == 2)
                    using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(0, -1, sz.Width, Math.Max(2, sz.Height / 2f) + 2), Color.FromArgb(t.IsLight ? 90 : 60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                    {
                        lb.WrapMode = WrapMode.TileFlipXY;   // anders tekent Windows op de onderrand van de glans een harde streep
                        g.FillRectangle(lb, 0, 0, sz.Width, sz.Height / 2f);
                    }
            }
            // op glas een lichte rand, zoals bij echt glas
            Color edge = fill.A < 255 ? (t.IsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(GlassMode == 2 ? 90 : 60, 255, 255, 255)) : t.Border;
            using (Pen p = new Pen(edge, bw))
            using (GraphicsPath gp = BorderPath(sz.Width, sz.Height, bw))
                g.DrawPath(p, gp);
            PaintExtra(g);
            foreach (Item it in items) PaintItem(g, it);
            PaintOverlay(g);
        }

        protected virtual GraphicsPath BorderPath(float w, float h, float bw)
        {
            return Svg.RoundRect(new RectangleF(bw / 2, bw / 2, w - bw, h - bw), Radius - bw / 2);
        }

        protected virtual void PaintOverlay(Graphics g) { }

        protected virtual void PaintExtra(Graphics g) { }

        // Het vakje achter een knop (aan of eronder met de muis): iets kleiner dan de knop zelf, dan oogt de balk rustiger
        protected RectangleF Highlight(RectangleF r)
        {
            float d = Px(Math.Max(1, r.Width - (IconSize + 12 * S)) / 2);
            float dy = Px(Math.Max(1, r.Height - (IconSize + 12 * S)) / 2);
            return RectangleF.Inflate(r, -d, -dy);
        }

        protected void PaintItem(Graphics g, Item it)
        {
            Theme t = T;
            bool active = it.Active != null && it.Active();
            bool hov = it == hover;
            if (it.Paint != null) { it.Paint(g, it, hov); return; }
            bool quiet = ov.Cfg.ActiveStyle == 0 && !t.Thick;   // rustig: ingedrukt in plaats van gekleurd (niet bij Hoog contrast)
            if (active || hov)
                using (SolidBrush b = new SolidBrush(active ? (quiet ? t.Pressed : t.Accent) : t.Hover))
                using (GraphicsPath gp = Svg.RoundRect(Highlight(it.R), 7 * S))
                {
                    g.FillPath(b, gp);
                    if (active && quiet) using (Pen p = new Pen(t.PressedEdge, Math.Max(1, Px(S)))) g.DrawPath(p, gp);
                }
            Color c = active ? (quiet ? t.Accent : t.OnAccent) : (it.Lit != null && it.Lit()) ? t.Accent : it.Muted ? t.Muted : t.Icon;
            if (it.Icon != null) Icons.Draw(g, it.Icon, it.R, IconSize, c, StrokeW);
        }

        // een klein slotje rechtsonder op een knop: hoort bij Pro
        protected void PaintLock(Graphics g, RectangleF r, bool hov) { PaintLock(g, r, hov, false); }
        protected void PaintLock(Graphics g, RectangleF r, bool hov, bool accent)
        {
            float d = Math.Max(11, 13 * S);
            RectangleF b = new RectangleF((float)Math.Round(r.X + r.Width / 2 + IconSize / 2 - d * 0.55f), (float)Math.Round(r.Y + r.Height / 2 + IconSize / 2 - d * 0.55f), d, d);
            using (SolidBrush br = new SolidBrush(T.Bar)) g.FillEllipse(br, RectangleF.Inflate(b, 1 * S, 1 * S));
            Icons.Draw(g, "slot", b, d * 0.8f, accent ? T.Accent : hov ? T.Text : T.Muted, 2.6f);
        }

        protected Item ItemAt(Point p)
        {
            for (int i = items.Count - 1; i >= 0; i--) if (!items[i].Inert && items[i].R.Contains(p)) return items[i];
            return null;
        }

        protected virtual bool OnPress(MouseEventArgs e) { return false; }
        // Zelf slepen (de werkbalk): true = geregeld, anders sleept Windows het venster
        protected virtual bool BeginCustomDrag(MouseEventArgs e) { return false; }

        // Klikschild: springt een venster net onder je muis weg (de timer naar het andere scherm), dan telt een tweede klik
        // op dezelfde plek vlak daarna niet. Anders kwam die klik op wat eronder lag terecht, zoals de bordknop.
        static int shieldUntil; static bool shieldUp;
        public static Point ShieldAt;
        public static void RaiseShield() { ShieldAt = Control.MousePosition; shieldUntil = Environment.TickCount + SystemInformation.DoubleClickTime + 300; shieldUp = true; }
        public static bool Shielded(Point screen)
        {
            if (!shieldUp) return false;
            if (Environment.TickCount - shieldUntil > 0) { shieldUp = false; return false; }
            Size d = SystemInformation.DoubleClickSize;
            return Math.Abs(screen.X - ShieldAt.X) <= d.Width * 3 && Math.Abs(screen.Y - ShieldAt.Y) <= d.Height * 3;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Shielded(Control.MousePosition)) return;   // tweede klik na een wegspringend venster: niets doen
            double t0 = Perf.Now;
            if (OnPress(e)) return;
            Item it = ItemAt(e.Location);
            if (e.Button == MouseButtons.Right)
            {
                if (it != null && it.RightClick != null) { it.RightClick(); if (!IsDisposed) RenderNow(); }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (it != null)
            {
                if (it.Click != null) it.Click();
                if (!IsDisposed) RenderNow();   // knop meteen oranje, in hetzelfde beeldje
                Perf.Click.Add(Perf.Now - t0);
                return;
            }
            if (draggable && !BeginCustomDrag(e))
            {
                W.ReleaseCapture();
                W.SendMessage(Handle, W.WM_NCLBUTTONDOWN, new IntPtr(W.HTCAPTION), IntPtr.Zero);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Item it = ItemAt(e.Location);
            if (it != hover)
            {
                hover = it;
                RenderNow();
                if (it != null && !string.IsNullOrEmpty(it.Tip) && ov.Cfg.ShowTips)
                {
                    Point at = vertical
                        ? new Point((int)(it.R.Right + 10 * S), (int)(it.R.Y + 6 * S))
                        : new Point((int)it.R.X, (int)(it.R.Bottom + 8 * S));
                    tip.Show(TipLines(it.Tip), this, at, 3000);
                }
                else tip.Hide(this);
            }
            Cursor = it != null ? Cursors.Hand : draggable ? Cursors.SizeAll : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = null;
            tip.Hide(this);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ov.Wheel(e.Delta);
        }

        // Kleurbolletje met witte ring als het gekozen is
        protected void Swatch(Graphics g, RectangleF r, Color c, bool chosen, float d)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            Theme t = T;
            if (chosen)   // een ring met lucht ertussen (een ring, geen vlak: dan werkt het ook op glas)
                using (Pen p = new Pen(t.IsLight ? Color.Black : Color.White, 1.5f * S))
                    g.DrawEllipse(p, cx - d / 2 - 2.75f * S, cy - d / 2 - 2.75f * S, d + 5.5f * S, d + 5.5f * S);
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
            if (Theme.Luma(c) > 0.9 || Theme.Luma(c) < 0.12)
                using (Pen p = new Pen(t.IsLight ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(90, 255, 255, 255), 1)) g.DrawEllipse(p, cx - d / 2, cy - d / 2, d, d);
        }

        // scherpe letters (zoals Windows ze tekent), ook op glas: zie Letters
        protected void Label(Graphics g, string text, RectangleF r, Color c, float px, bool bold, StringAlignment align)
        {
            // past het niet: iets kleinere letters, liever dan een afgekapt woord
            float use = px;
            if (!string.IsNullOrEmpty(text) && r.Width > 8 * S)
            {
                float w = Letters.Width(text, px * S, bold);
                if (w > r.Width) { use = Math.Max(px * 0.76f, (float)Math.Floor(px * S * (r.Width - 1) / w) / S); w = Letters.Width(text, use * S, bold); }
                if (Program.SelfTest && w > r.Width + 1 && CutForTest.Add(L.Code + " " + GetType().Name + ": " + text)) { Program.SelfTestErrors++; Console.WriteLine("Afgekapt venster " + L.Code + " " + GetType().Name + ": " + text + "  (" + (int)w + " in " + (int)r.Width + ")"); }
            }
            Letters.Draw(g, text, r, c, use * S, bold, align);
        }
        static readonly HashSet<string> CutForTest = new HashSet<string>();

        // Een lange uitleg over meer regels: anders loopt hij van het scherm af
        protected static string TipLines(string text)
        {
            const int Max = 62;
            StringBuilder sb = new StringBuilder(); int n = 0;
            foreach (string word in text.Split(' '))
            {
                int w = 0; foreach (char ch in word) w += ch >= 0x2E80 ? 2 : 1;   // Chinese tekens zijn twee keer zo breed
                if (n > 0 && n + 1 + w > Max) { sb.Append('\n'); n = 0; } else if (n > 0) { sb.Append(' '); n++; }
                foreach (char ch in word)
                {
                    int cw = ch >= 0x2E80 ? 2 : 1;
                    if (cw == 2 && n + 2 > Max && "，。、；：！？）”".IndexOf(ch) < 0) { sb.Append('\n'); n = 0; }
                    sb.Append(ch); n += cw;
                }
            }
            return sb.ToString();
        }

        // Knopje met tekst (en eventueel een icoon), aan of uit
        protected void PaintChip(Graphics g, RectangleF r, bool on, bool hov, string text, string icon, Color iconColor)
        {
            Theme t = T;
            Color bg = on ? (t.IsLight ? Color.White : ColorTranslator.FromHtml("#3F3F46")) : hov ? (t.IsLight ? ColorTranslator.FromHtml("#E4E4E7") : ColorTranslator.FromHtml("#34343A")) : ChipFill;
            using (SolidBrush b = new SolidBrush(bg)) using (GraphicsPath gp = Svg.RoundRect(r, 8 * S)) g.FillPath(b, gp);
            if (on) using (Pen p = new Pen(t.Accent, 1.5f * S)) using (GraphicsPath gp = Svg.RoundRect(RectangleF.Inflate(r, -0.75f * S, -0.75f * S), 8 * S)) g.DrawPath(p, gp);
            float x = r.X + 10 * S;
            if (icon != null)
            {
                float isz = 16 * S;
                RectangleF ir = string.IsNullOrEmpty(text) ? r : new RectangleF(x, r.Y, isz, r.Height);
                Icons.Draw(g, icon, ir, isz, iconColor.IsEmpty ? t.Icon : iconColor, 2f);
                x += isz + 6 * S;
            }
            if (!string.IsNullOrEmpty(text))
            {
                RectangleF tr = icon == null ? r : new RectangleF(x, r.Y, r.Right - x - 6 * S, r.Height);
                Label(g, text, tr, on ? t.Text : (t.IsLight ? ColorTranslator.FromHtml("#3F3F46") : ColorTranslator.FromHtml("#E4E4E7")), 13, true, icon == null ? StringAlignment.Center : StringAlignment.Near);
            }
        }

        protected float TextWidth(string text, float px)
        {
            return Letters.Width(text, px * S, true) + 2 * S;
        }

        // Klein venster naast de werkbalk plaatsen, binnen het scherm
        public void PlaceNear(Rectangle anchor, bool belowOrRight)
        {
            Rectangle wa = Screen.FromRectangle(anchor).WorkingArea;
            int gap = (int)(8 * S);
            int x, y;
            if (!vertical)
            {
                x = anchor.X + anchor.Width / 2 - Width / 2;
                y = anchor.Bottom + gap;
                if (y + Height > wa.Bottom) y = anchor.Top - gap - Height;
            }
            else
            {
                x = anchor.Right + gap;
                y = anchor.Y + anchor.Height / 2 - Height / 2;
                if (x + Width > wa.Right) x = anchor.Left - gap - Width;
            }
            x = Math.Max(wa.Left + 4, Math.Min(wa.Right - Width - 4, x));
            y = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - Height - 4, y));
            Location = new Point(x, y);
        }

        public void SetVertical(bool v) { vertical = v; }
    }

    // Lettertype voor de knoppen en instellingen: Segoe UI, zoals in het ontwerp (Inter / Segoe UI).
    // Dat lettertype zit in Windows, dus Windows kan het zelf haarscherp tekenen (ClearType).
    static class UiFont
    {
        // Chinees staat niet in Segoe UI: dan het Chinese lettertype van Windows (Arabisch en Russisch zitten wel in Segoe UI)
        public static string Name { get { return L.Code == "zh" && Fonts.Has("Microsoft YaHei UI") ? "Microsoft YaHei UI" : "Segoe UI"; } }

        // Vet wordt Semibold: rustiger en minder dik, zoals in het ontwerp
        public static Font Make(float px, bool bold)
        {
            if (bold && Name == "Segoe UI" && Fonts.Has("Segoe UI Semibold")) return Fonts.Make("Segoe UI Semibold", px, FontStyle.Regular);
            return Fonts.Make(Name, px, bold ? FontStyle.Bold : FontStyle.Regular);
        }
    }
}
