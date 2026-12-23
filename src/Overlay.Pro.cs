using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // Deel van de tekenlaag (Overlay): het slot op de Pro-onderdelen (alleen in de versie uit de Microsoft Store)
    partial class Overlay
    {
        bool wasPro = true;
        DateTime proLookAt = DateTime.MinValue;
        public string ProAsked;   // voor de zelftest: waar het laatst om gevraagd werd

        // Hoort dit bij Pro en is Pro er niet? Dan het venstertje laten zien, en true: niet doen.
        public bool NeedPro(string name)
        {
            if (Pro.Active) return false;
            ProAsked = name;
            if (Program.SelfTest || proOpen) return true;
            try { BeginInvoke((MethodInvoker)delegate { ShowPro(name); }); } catch { }
            return true;
        }

        bool proOpen;

        // Koop Pro. name: waar je op klikte (of null). Een kaartje bij de knop in de werkbalk; vanuit Instellingen een venster.
        public void ShowPro(string name)
        {
            if (proOpen || ChoosingImage) return;
            bool fromSettings = settingsForm != null && !settingsForm.IsDisposed && settingsForm.Visible && Form.ActiveForm == settingsForm && settingsForm.Bounds.Contains(Control.MousePosition);
            if (!fromSettings && toolbar != null && toolbar.ShowProCard(name)) return;
            ShowProWindow(name);
        }

        // Betalen: het venster van de Microsoft Store, bij 'window'. after krijgt 1 gekocht, 0 niet, -1 lukte niet.
        DateTime buyingSince; bool buying;
        public void BuyPro(Plan plan, IntPtr window, Func<bool> wanted, Action<int> after)
        {
            StepAside();
            ChoosingImage = true;   // de balk en de tekenlaag duwen het venster van de Store niet weg
            buying = true; buyingSince = DateTime.Now;
            W.SetForegroundWindow(window);
            Pro.Shop.Buy(plan, window, wanted, delegate(int r)
            {
                // betaald: altijd aanzetten, ook als het kaartje intussen dicht is
                try { BeginInvoke((MethodInvoker)delegate { if (buying) { buying = false; ChoosingImage = proOpen; } after(r); if (r == 1) { ProBought(Held.Yes(plan)); AskStore(false); } }); }
                catch { if (r == 1) Pro.Heard(Held.Yes(plan)); }
            });
        }

        void ShowProWindow(string name)
        {
            if (proOpen || ChoosingImage) return;
            proOpen = true;
            ChoosingImage = true;   // de tekenlaag duwt het venster niet weg, en Esc is voor het venster
            try
            {
                using (ProForm f = new ProForm(Cfg, name)) if (f.ShowDialog() == DialogResult.OK && f.Found != null) ProBought(f.Found);
            }
            catch (Exception ex) { Log.Error("Pro-venster", ex); }
            finally { ChoosingImage = false; proOpen = false; }
        }

        public void ShowCode()
        {
            if (proOpen || ChoosingImage) return;
            proOpen = true; ChoosingImage = true;
            try
            {
                using (CodeForm f = new CodeForm(Cfg)) if (f.ShowDialog() == DialogResult.OK) { ProChanged(); if (toolbar != null) toolbar.ShowToast(L.T("Pro staat aan. Veel plezier!"), "", null, "vink"); }
            }
            catch (Exception ex) { Log.Error("Code invullen", ex); }
            finally { ChoosingImage = false; proOpen = false; }
        }

        public void ProBought(Held h)
        {
            bool had = Pro.Subscribed;
            if (Pro.State == Pro.Why.Bought && Pro.PlanNow == h.Plan) { if (h.Until != DateTime.MinValue) Pro.Heard(h); return; }   // al gezegd
            Pro.Heard(h);
            ProChanged();
            if (toolbar != null && had && h.Plan == Plan.Forever)
            {
                // het oude abonnement loopt anders gewoon door
                toolbar.ShowToastAction(L.T("Pro is nu voor altijd van jou. Zeg je abonnement nog op."), L.T("Abonnement beheren"), "extern", delegate { About.Open(About.SubscriptionUrl); });
                return;
            }
            if (toolbar != null) toolbar.ShowToast(L.T("Bedankt! Pro staat aan."), "", null, "vink");
        }

        // Het venster van de Store komt eraan: terug naar de muis, dan ligt er niets meer in de weg
        public void StepAside() { if (DrawMode) SetTool(Tool.Mouse); }

        // Bezig? Dan nu geen slot
        bool Working() { return DrawMode || BoardMode != Board.None || current != null || typing != null || recorder != null || TimerVisible || pinnedLoupes.Count > 0; }

        // Bij het starten: vragen of Pro gekocht is (ook op een tweede computer), naast NexusPen
        void StartPro()
        {
            wasPro = Pro.Active;
            if (!StorePackage.Active) return;
            Pro.InUse = Working;
            if (!wasPro) FreeTools();   // het gereedschap van de vorige keer kan van Pro zijn
            Cfg.Save();
            AskStore(true);
        }

        // De Store vragen of Pro gekocht is, en tot wanneer (naast NexusPen: dat kan even duren)
        void AskStore(bool starting)
        {
            ProShop shop = Pro.Shop;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Held owned = shop.Owned();
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (shop != Pro.Shop) return;   // intussen "Bekijk als" aan of uit: dit antwoord hoort er niet meer bij
                        Pro.Heard(owned);
                        if (starting && !Pro.Active) wasPro = true;
                        ProTick(true);
                        if (starting) ProNote();
                        else RefreshSettingsWindow();
                    });
                }
                catch { }
            });
        }

        // Eens per minuut (vanuit de klok van de tekenlaag): is de proef net voorbij?
        void ProTick(bool now)
        {
            if (!StorePackage.Active || (!now && Math.Abs((DateTime.Now - proLookAt).TotalSeconds) < 60)) return;
            proLookAt = DateTime.Now;
            if (buying && !proOpen && (DateTime.Now - buyingSince).TotalMinutes > 10) { buying = false; ChoosingImage = false; if (toolbar != null) toolbar.HideProCard(); }   // de Store zei nooit meer iets: gewoon verder
            if (proOpen) { proLookAt = DateTime.MinValue; return; }
            // een abonnement dat afloopt of afgelopen is: eerst vragen of het verlengd is, dan pas op slot (AskStore komt hier terug)
            if (Pro.AskAgain()) { AskStore(false); return; }
            if (Pro.Active != wasPro) ProChanged();
        }

        void ProChanged()
        {
            Pro.Recheck();
            wasPro = Pro.Active;
            if (!wasPro) ToFree(); else Restore();
            Cfg.Save();
            if (toolbar != null) toolbar.Restyle();
            if (viewPill != null && !viewPill.IsDisposed) viewPill.Rebuild();
            RefreshUi();
            RefreshSettingsWindow();
        }

        // De proef is voorbij: wat bij Pro hoort gaat uit. Je tekening, thema en werkbalk blijven zoals ze zijn.
        void ToFree()
        {
            CloseTextInput(true); Deselect();
            if (toolbar != null) toolbar.ClosePopups();
            if (BoardMode != Board.None) CloseBoard();
            CloseAllLoupes();
            // je keuzes onthouden: koop je Pro later, dan staan ze zo weer
            if (Cfg.ProKeep == "")
                Cfg.ProKeep = string.Join(",", new[] { Cfg.Chalk ? "1" : "0", Cfg.PenStyle.ToString(), Cfg.Fade ? "1" : "0", Cfg.LineOutline ? "1" : "0", Cfg.ClickRings ? "1" : "0", PaletteIndex.ToString(), ColorIndex.ToString() });
            Cfg.Chalk = false; Cfg.PenStyle = 0; Cfg.Fade = false; Cfg.LineOutline = false;
            if (Cfg.ClickRings) { Cfg.ClickRings = false; ApplyKeyHook(); }
            PaletteIndex = 0; Cfg.PaletteIndex = 0;
            ColorIndex = Math.Min(ColorIndex, ColorCount - 1); Cfg.ColorIndex = ColorIndex;
            FreeTools();
            Rebuild();
        }

        // Weer Pro: de keuzes van voor het slot terug
        void Restore()
        {
            string[] k = (Cfg.ProKeep ?? "").Split(',');
            Cfg.ProKeep = "";
            int[] v = new int[7];
            if (k.Length != v.Length) return;
            for (int i = 0; i < v.Length; i++) if (!int.TryParse(k[i], out v[i])) return;
            Cfg.Chalk = v[0] == 1; Cfg.PenStyle = v[1] == 1 ? 1 : 0; Cfg.Fade = v[2] == 1; Cfg.LineOutline = v[3] == 1;
            Cfg.ClickRings = v[4] == 1; ApplyKeyHook();
            SetPalette(v[5]);
            ChooseColorQuietly(v[6]);
        }

        void FreeTools()
        {
            if (Pro.ToolKey(LastDrawTool) != null) LastDrawTool = Tool.Pen;
            if (Pro.ToolKey(collapsedTool) != null) collapsedTool = Tool.Pen;
            if (Pro.ToolKey(CurrentTool) != null) { if (DrawMode) SetTool(Tool.Mouse); CurrentTool = Tool.Pen; }
        }

        // De laatste drie dagen: een keer per dag even zeggen
        void ProNote()
        {
            if (Pro.State != Pro.Why.Trial || Pro.DaysLeft > 3 || toolbar == null || allHidden) return;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (Cfg.TrialNote == today) return;
            Cfg.TrialNote = today; Cfg.Save();
            toolbar.ShowToastAction(ProText(), L.T("Koop Pro"), "ster", delegate { ShowPro(null); });
        }

        // In gewone woorden hoe het ervoor staat
        public static string ProText()
        {
            int n = Pro.DaysLeft;
            switch (Pro.State)
            {
                case Pro.Why.Bought:
                    if (!Pro.Subscribed || Pro.Until == DateTime.MinValue) return L.T("Pro staat aan. Bedankt!");
                    return L.F(Pro.PlanNow == Plan.Year ? "Pro staat aan, per jaar. Betaald tot {0}." : "Pro staat aan, per maand. Betaald tot {0}.", L.Date(Pro.Until)); // vertaal
                case Pro.Why.Code: return n < 0 ? L.T("Pro staat aan met je code.") : n == 1 ? L.T("Pro staat aan met je code, vandaag voor het laatst.") : L.F("Pro staat aan met je code, nog {0} dagen.", n);
                case Pro.Why.Trial: return n == 1 ? L.T("Je kunt vandaag nog alles proberen.") : L.F("Je kunt nog {0} dagen alles proberen.", n);
                default: return Pro.Ended ? L.T("Je abonnement is afgelopen. Je gebruikt nu de gratis versie.") : L.T("Je gebruikt de gratis versie.");
            }
        }
    }
}
