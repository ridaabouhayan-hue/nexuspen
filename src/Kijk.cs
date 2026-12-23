using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace NexusPen
{
    // ------------------------------------------------------------------ Bekijk als: NexusPen zien zoals een klant hem ziet
    // Alleen voor de maker (de pagina Gebruik) en alleen in de eigen installer, nooit in het pakket van de Store: daar zou het
    // Pro gratis openzetten. Je eigen instellingen en tekeningen gaan even aan de kant. Er wordt niets van bewaard en niets van bijgehouden;
    // met Terug (of na afsluiten) staat alles weer zoals het was.
    static class Viewing
    {
        public static bool On;
    }

    partial class Overlay
    {
        Settings viewKeep; ProShop viewShop; ViewPill viewPill;
        ViewDrawing viewDrawing; bool viewTimer;

        // Alles van je tekening en je bord
        sealed class ViewDrawing { public List<Stroke> Screen; public List<List<Stroke>> Pages, U, R, ScreenU, ScreenR; public int Page; public Dictionary<int, History> Hist; }

        // Je eigen tekening en bordpagina's aan de kant: een klant begint met een leeg scherm
        void KeepDrawingAside()
        {
            StoreActive();
            if (needSave) SaveNow();
            ViewDrawing d = new ViewDrawing();
            d.Screen = screenStrokes; d.Pages = pages; d.Page = pageIndex; d.Hist = pageHist;
            d.U = undo; d.R = redo; d.ScreenU = screenUndo; d.ScreenR = screenRedo;
            viewDrawing = d;
            screenStrokes = new List<Stroke>(); strokes = screenStrokes;
            pages = new List<List<Stroke>>(); pages.Add(new List<Stroke>()); pageIndex = 0;
            pageHist = new Dictionary<int, History>();
            undo = new List<List<Stroke>>(); redo = new List<List<Stroke>>(); screenUndo = new List<List<Stroke>>(); screenRedo = new List<List<Stroke>>();
        }

        // Pas als Cfg weer van jou is (of scherm en bord een tekening zijn, hoort bij jouw instellingen)
        void OwnDrawingBack()
        {
            ViewDrawing d = viewDrawing; viewDrawing = null;
            if (d == null) return;
            BoardMode = Board.None;
            screenStrokes = d.Screen; strokes = d.Screen; pages = d.Pages; pageIndex = d.Page; pageHist = d.Hist;
            undo = d.U; redo = d.R; screenUndo = d.ScreenU; screenRedo = d.ScreenR;
            current = null; fading.Clear();
            MarkChanged();
        }

        public ViewPill ViewPillNow { get { return viewPill; } }

        // Een nieuwe klant heeft de standaardinstellingen. Alleen dit blijft van jou: waar alles staat, je mappen, je schermen en je taal.
        static readonly string[] ViewSame = { "ToolbarX", "ToolbarY", "TileX", "TileY", "ShotFolder", "RecordFolder", "RecordMicName", "KeepDrawing", "DrawScreen", "HideFromCapture", "Language", "TermsAccepted", "TermsAcceptedAt" };

        static void CopySettings(Settings from, Settings to, Func<string, bool> which)
        {
            foreach (FieldInfo f in typeof(Settings).GetFields())
                if (!f.IsStatic && !f.IsInitOnly && (which == null || which(f.Name))) f.SetValue(to, f.GetValue(from));
        }

        // Hoe een klant er nu voor staat: 0 proef, 1 gratis, 2 Pro
        public static int ViewNow { get { Pro.Why w = Pro.State; return w == Pro.Why.Trial ? 0 : w == Pro.Why.Free ? 1 : 2; } }

        // who: 0 proef (net begonnen), 1 gratis (de proef is voorbij), 2 Pro (gekocht)
        public void ViewAs(int who)
        {
            if (StorePackage.Managed || proOpen || ChoosingImage || updating) return;
            if (recorder != null) { if (toolbar != null) toolbar.ShowToast(L.T("Stop eerst de opname."), "", null, "info"); return; }
            bool first = !Viewing.On;
            Settle();
            if (first)
            {
                if (settingsForm != null && !settingsForm.IsDisposed) settingsForm.Close();
                Usage.ToolChanged(null); Usage.Flush();   // wat je hiervoor deed hoort nog bij jou
                SyncCfg(); Cfg.Save();
                viewKeep = new Settings(); CopySettings(Cfg, viewKeep, null);
                viewShop = Pro.Shop; Pro.Shop = new PracticeShop();
                KeepDrawingAside();
                viewTimer = TimerVisible;
                Viewing.On = true;
                Settings customer = new Settings();
                CopySettings(viewKeep, customer, delegate(string n) { return Array.IndexOf(ViewSame, n) >= 0; });
                CopySettings(customer, Cfg, null);
            }
            Cfg.ProKnown = who == 2; Cfg.ProPlan = 0; Cfg.ProUntil = ""; Cfg.ProOver = ""; Cfg.ProMissed = 0; Cfg.ProMissedDay = ""; Cfg.ProCode = ""; Cfg.ProCodeAt = "";
            Cfg.TrialSeen = ""; Cfg.TrialJump = "";
            Cfg.TrialStart = Pro.Stamp(Pro.Clock().AddDays(who == 1 ? -(Pro.TrialDays + 2) : 0));
            Pro.Init(Cfg);
            if (first) { LinkBoard(false); TakeSettings(); }
            if (who == 1 && TimerVisible) ToggleTimer();   // de timer hoort bij Pro
            ProChanged();
            if (viewPill == null || viewPill.IsDisposed)
            {
                viewPill = new ViewPill(this);
                Rectangle at = toolbar != null ? toolbar.Bounds : Screen.PrimaryScreen.Bounds;
                Rectangle wa = Screen.FromRectangle(at).WorkingArea;
                viewPill.S = W.UiScaleAt(new Point(wa.X + wa.Width / 2, wa.Bottom - 40));
                viewPill.Rebuild();
                int x = wa.X + (wa.Width - viewPill.Width) / 2, gap = (int)(16 * viewPill.S);
                viewPill.Location = new Point(x, wa.Bottom - viewPill.Height - gap);
                if (viewPill.Bounds.IntersectsWith(Rectangle.Inflate(at, gap, gap))) viewPill.Location = new Point(x, wa.Top + gap);   // niet over de werkbalk
                viewPill.Owner = this;
                viewPill.Show();
            }
            viewPill.Rebuild();
        }

        // Terug naar je eigen versie. closing: NexusPen sluit af, dan niets meer opnieuw tekenen.
        public void ViewOwn(bool closing)
        {
            if (!Viewing.On || (!closing && (proOpen || ChoosingImage))) return;
            if (!closing)
            {
                if (recorder != null) { if (toolbar != null) toolbar.ShowToast(L.T("Stop eerst de opname."), "", null, "info"); return; }
                Settle();
            }
            Viewing.On = false;
            CopySettings(viewKeep, Cfg, null);
            viewKeep = null;
            OwnDrawingBack();
            Pro.Shop = viewShop; viewShop = null;
            Pro.Init(Cfg); wasPro = true;
            Usage.TurnedOn();
            ViewPill p = viewPill; viewPill = null;
            if (p != null && !p.IsDisposed) p.Dispose();
            ColorIndex = Cfg.ColorIndex; PaletteIndex = Cfg.PaletteIndex; PenWidth = Cfg.Width; LastDrawTool = Cfg.Tool;
            if (closing) return;
            int bx = Cfg.ToolbarX, by = Cfg.ToolbarY;
            TakeSettings();
            if (toolbar != null && !allHidden) { toolbar.Location = new Point(bx, by); toolbar.EnsureOnScreen(); }
            if (viewTimer != TimerVisible) ToggleTimer();
            SyncCfg(); Cfg.Save();
            RefreshUi(); RefreshSettingsWindow();
        }

        // Eerst netjes afmaken waar je mee bezig was
        void Settle()
        {
            if (allHidden) ExpandAll();
            CancelRecordSetup();
            CloseTextInput(true); Deselect();
            if (toolbar != null) { toolbar.ClosePopups(); toolbar.HideToast(); }   // (een knop in een oude melding hoort bij de vorige tekening)
            if (BoardMode != Board.None) SetBoard(Board.None, false);   // (niet CloseBoard: die kan het bord wissen)
            if (DrawMode) SetTool(Tool.Mouse);
            CloseAllLoupes();
        }

        // De instellingen in Cfg zijn in een keer anders: alles daarnaar zetten
        void TakeSettings()
        {
            Cfg.Clamp();
            ColorIndex = Cfg.ColorIndex; PaletteIndex = Cfg.PaletteIndex;
            PenWidth = Math.Max(1, Math.Min(Settings.MaxWidth, Cfg.Width));
            LastDrawTool = Cfg.Tool;
            if (IsShape(Cfg.Tool)) LastShape = Cfg.Tool;
            ApplySettings();
            RegisterGlobalHotkeys();
            ApplyKeyHook();
            Rebuild();
        }
    }

    // ------------------------------------------------------------------ De winkel om te oefenen: er wordt niets betaald
    sealed class PracticeShop : ProShop
    {
        sealed class Win : IWin32Window { readonly IntPtr h; public Win(IntPtr h0) { h = h0; } public IntPtr Handle { get { return h; } } }

        public override Held Owned() { return Held.Unknown; }
        public override Offer[] Offers() { return new[] { new Offer("\u20AC 49,99", 49.99), new Offer("\u20AC 19,99", 19.99), new Offer("\u20AC 2,49", 2.49) }; }
        public override void Buy(Plan plan, IntPtr window, Func<bool> wanted, Action<int> done)
        {
            bool yes = Program.SelfTest || MessageBox.Show(new Win(window), L.T("Dit is om te oefenen: je betaalt niets. Bij een klant opent hier het venster van de Microsoft Store.\n\nDoen alsof je betaalt?"), App.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            done(yes ? 1 : 0);
        }
    }

    // ------------------------------------------------------------------ Het balkje onderin zolang je kijkt als een klant
    // Komt zelf nooit op een schermfoto, in een opname of bij schermdelen: zo kun je ook beelden voor de website maken.
    class ViewPill : BarForm
    {
        public ViewPill(Overlay o) : base(o) { Text = App.Name + " bekijk als"; draggable = true; }

        protected override bool NeverShared { get { return !Program.SelfTest; } }   // (de zelftest maakt er wel een foto van)

        protected override void Build()
        {
            Overlay o = ov;
            float pad = 6 * S, h = 32 * S, x = 12 * S;
            string head = L.T("Bekijk als");
            float hw = TextWidth(head, 12) + 8 * S;
            Item lab = Add(new RectangleF(x, pad, hw, h), null, null);
            lab.Inert = true;   // ook om aan te slepen
            lab.Paint = delegate(Graphics g, Item it, bool hv) { Label(g, head, it.R, T.Muted, 12, true, StringAlignment.Near); };
            x += hw + 4 * S;
            string[] names = { L.T("Proef"), L.T("Gratis"), "Pro" };
            for (int i = 0; i < names.Length; i++)
            {
                int who = i; string name = names[i];
                float w = TextWidth(name, 13) + 24 * S;
                Item it = Add(new RectangleF(x, pad, w, h), null, delegate { o.ViewAs(who); });
                it.Paint = delegate(Graphics g, Item item, bool hv) { PaintChip(g, item.R, Overlay.ViewNow == who, hv, name, null, Color.Empty); };
                x += w + 2 * S;
            }
            x += 8 * S;
            string back = L.T("Terug naar mijn versie");
            float bw = TextWidth(back, 13) + 26 * S;
            // het balkje gaat dicht tijdens zijn eigen klik: dus net daarna
            Item b = Add(new RectangleF(x, pad, bw, h), null, delegate { try { o.BeginInvoke((MethodInvoker)delegate { o.ViewOwn(false); }); } catch { } });
            b.Paint = delegate(Graphics g, Item it, bool hv)
            {
                using (System.Drawing.Drawing2D.GraphicsPath gp = Svg.RoundRect(it.R, 9 * S)) using (SolidBrush br = new SolidBrush(T.Accent)) g.FillPath(br, gp);
                Label(g, back, it.R, T.OnAccent, 13, true, StringAlignment.Center);
            };
            x += bw + pad;
            ClientSize = new Size((int)Math.Ceiling(x), (int)Math.Ceiling(h + 2 * pad));
        }
    }
}
