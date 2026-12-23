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

        // Koop Pro. name: waar je op klikte (null: vanuit Instellingen)
        public void ShowPro(string name)
        {
            if (proOpen || ChoosingImage) return;
            proOpen = true;
            ChoosingImage = true;   // de tekenlaag duwt het venster niet weg, en Esc is voor het venster
            try
            {
                using (ProForm f = new ProForm(Cfg, name)) if (f.ShowDialog() == DialogResult.OK) ProBought();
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

        void ProBought()
        {
            Pro.Heard(1);
            ProChanged();
            if (toolbar != null) toolbar.ShowToast(L.T("Bedankt! Pro staat aan."), "", null, "vink");
        }

        // Bij het starten: vragen of Pro gekocht is (ook op een tweede computer), naast NexusPen
        void StartPro()
        {
            wasPro = Pro.Active;
            if (!StorePackage.Active) return;
            Cfg.Save();
            ThreadPool.QueueUserWorkItem(delegate
            {
                int owned = Pro.Shop.Owned();
                try { BeginInvoke((MethodInvoker)delegate { Pro.Heard(owned); if (!Pro.Active) wasPro = true; ProTick(true); ProNote(); }); } catch { }
            });
        }

        // Eens per minuut (vanuit de klok van de tekenlaag): is de proef net voorbij?
        void ProTick(bool now)
        {
            if (!StorePackage.Active || (!now && Math.Abs((DateTime.Now - proLookAt).TotalSeconds) < 60)) return;
            proLookAt = DateTime.Now;
            if (current != null || recorder != null || proOpen) { proLookAt = DateTime.MinValue; return; }   // niet midden in een lijn of opname
            if (Pro.Active != wasPro) ProChanged();
        }

        void ProChanged()
        {
            Pro.Recheck();
            wasPro = Pro.Active;
            if (!wasPro) ToFree();
            Cfg.Save();
            if (toolbar != null) toolbar.Restyle();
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
            Cfg.Chalk = false; Cfg.PenStyle = 0; Cfg.Fade = false; Cfg.LineOutline = false;
            if (Cfg.ClickRings) { Cfg.ClickRings = false; ApplyKeyHook(); }
            PaletteIndex = 0; Cfg.PaletteIndex = 0;
            ColorIndex = Math.Min(ColorIndex, ColorCount - 1); Cfg.ColorIndex = ColorIndex;
            if (Pro.ToolKey(LastDrawTool) != null) LastDrawTool = Tool.Pen;
            if (Pro.ToolKey(collapsedTool) != null) collapsedTool = Tool.Pen;
            if (Pro.ToolKey(CurrentTool) != null) { if (DrawMode) SetTool(Tool.Mouse); CurrentTool = Tool.Pen; }
            Rebuild();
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
                case Pro.Why.Bought: return L.T("Pro staat aan. Bedankt!");
                case Pro.Why.Code: return n < 0 ? L.T("Pro staat aan met je code.") : n == 1 ? L.T("Pro staat aan met je code, vandaag voor het laatst.") : L.F("Pro staat aan met je code, nog {0} dagen.", n);
                case Pro.Why.Trial: return n == 1 ? L.T("Je kunt vandaag nog alles proberen.") : L.F("Je kunt nog {0} dagen alles proberen.", n);
                default: return L.T("Je gebruikt de gratis versie.");
            }
        }
    }
}
