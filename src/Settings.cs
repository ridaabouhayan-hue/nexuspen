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
    // ------------------------------------------------------------------ Instellingen (instellingen.ini in %APPDATA%\NexusPen)
    // Elk publiek veld wordt automatisch bewaard en geladen onder zijn eigen naam.
    class Settings
    {
        // werkbalk
        public int ToolbarX = -1, ToolbarY = -1, TileX = -1, TileY = -1;
        public int ThemeIndex = 0, SizeIndex = 1, OpacityIndex = 0;
        public Color CustomAccent = ColorTranslator.FromHtml("#A3E635");
        public bool Vertical, Square, HideFromCapture;
        public string BarLayout = "";          // leeg = standaardvolgorde
        public int ShortenAt = 0;               // 0 = niet ingekort, anders het aantal knoppen voor het menu met het getal
        // tekenen
        public int ColorIndex = 2, PaletteIndex = 0;   // 2 = rood
        public string ColorsFel = "", ColorsZacht = "";   // eigen kleurenlijst (#RRGGBB,...); leeg = de 16 standaardkleuren
        public bool PaletteV2 = true;                     // false = bewaard met de oude 10 kleuren (tot 1.2.9)
        public float Width = 4;
        public Tool Tool = Tool.Pen;
        public bool WheelWidth = true, PerToolWidth = true, Chalk, Fade;
        public int PenStyle;                    // 0 gewone pen, 1 kalligrafiepen (krijt is Chalk)
        public bool Smooth;                     // vloeiende lijn: een trillende hand wordt rustiger
        public bool Pressure = true;            // drukgevoeligheid met een tabletpen (met de muis verandert er niets)
        public string ToolWidths = "";
        public float FocusRadius = 160;
        public int FocusShape = 0;              // spotlicht: 0 rond, 1 rechthoek (om zinnen te lezen), 2 vierkant
        public int FadeSeconds = 5;             // vervagen na 3, 5, 7 of 12 seconden
        public float StampPx = 0;               // eigen stempelgrootte (muiswiel); 0 = S, M of L
        public int BoardScale = 1;              // (oud, niet meer gebruikt)
        public float BoardZoom = 1;             // lijnen en ruitjes: van 0,5 (veel kleine regels) tot 6 (een grote regel)
        public float LoupeZoom = 2f;            // vergrootglas: 1,5 tot 10 keer
        public int LoupeShape = 0;              // 0 rechthoek (om te lezen), 1 rond
        public bool Buttons130;                 // eenmalig: timer en vergrootglas in een eigen balk zetten (vanaf 1.3.0)
        public string ShotFolder = "";          // eigen map voor schermafbeeldingen; leeg = Afbeeldingen\NexusPen
        public int LaserMode = 0;               // laser: 0 verdwijnt na LaserSeconds, 2 blijft staan tot een nieuwe lijn of Esc (1 was "langzaam", wordt 3 seconden)
        public float LaserSeconds = 1.5f;       // hoe lang een laserlijn te zien is
        public int ActiveStyle = 0;             // gekozen knop: 0 rustig (ingedrukt), 1 in de accentkleur
        public int GlassMode = 0;               // effect van de balk: 0 dicht, 1 mat glas, 2 helder glas, 3 mica
        public int GlassStrength = 2;           // hoe sterk het glas is: 0 weinig, 1 normaal, 2 sterk, 3 extra sterk
        public int QuickColors = 4;             // snelle kleuren in de werkbalk: hoeveel (1 tot 8)
        public int QuickStyle = 0;              // snelle kleuren: 0 in vierkantjes van vier, 1 op een rij
        public const int MaxQuickColors = 8;
        public bool FadeBar;                    // werkbalk en logo vervagen als je muis weggaat
        public bool ClickRings;                 // bij elke klik een kringetje (rechtermuisknop op de knop Muis)
        public int EraserMode = 0;              // gum: 0 hele lijn, 1 alleen wat de gum raakt
        public bool MarkerFlat = true;          // markeerstift: platte punt (zoals een echte) of rond
        public int PixelStyle = 0;              // verpixelen: 0 blokjes, 1 wazig
        public bool PixelButtonAdded;           // eenmalig: de knop Verpixelen in je balk (vanaf 1.10.0)
        public bool ShotAsk;                    // schermafbeelding: elke keer vragen waar
        public bool RecordAsk;                  // opname: elke keer vragen waar
        // opnemen
        public string RecordFolder = "";        // leeg = Video's\NexusPen
        public int RecordQuality = 1;           // 0 720p, 1 1080p, 2 ware grootte
        public int RecordFps = 60;              // 30 of 60 beelden per seconde
        public int RecordCountdown = 1;         // 0 uit, 1 drie seconden, 2 vijf seconden
        public bool RecordMic = true;
        public string RecordMicName = "";       // leeg = de standaardmicrofoon van Windows
        public bool RecordShowBar;              // werkbalk zichtbaar in de opname
        public bool RecordWhileSharing;         // je deelt ook je scherm (Teams, Zoom): de tekening blijft daar zichtbaar tijdens het opnemen
        public int RecordArea = 0;              // 0 dit scherm, 1 een venster, 2 een stuk
        public bool RecordButtonAdded;          // eenmalig: de knop Opnemen in je balk (vanaf 1.9.0)
        public string HotkeyRecord = "Ctrl+Shift+U";
        public bool ImageButtonAdded;           // eenmalig: de knop Afbeelding in je balk (vanaf 1.4.0)
        public bool ChalkChecked;               // eenmalige controle bij het bijwerken naar 1.2.6
        // tekst
        public string FontName = "Andika";
        public bool TextOutline = true;
        public int TimerSound = 0;              // 0 klankschaal, 1 drie tonen, 2 piano, 3 harp, 4 belletjes
        public int TimerRepeat = 0;             // 0 een keer, 1 twee keer, 2 drie keer, 3 tot je klikt
        public bool TimerMute;
        public float TimerZoom = 1.5f;
        public bool TimerBigger = false;       // vanaf 1.23.0 is de timer standaard anderhalf keer zo groot
        public int TimerView;                   // timer op het hele scherm: 0 cirkel, 1 alleen cijfers, 2 balk
        public float BarZoom = 1f;              // eigen grootte van de werkbalk (Grootte aanpassen via het logo)
        public int LastBoard = 1;               // het bord van de vorige keer (1 wit, 2 krijtbord, 3 zwart)
        public int BoardOpenAs = 0;             // bordknop opent: 0 zoals de vorige keer, anders 1 wit, 2 krijtbord, 3 zwart
        public int SettingsW, SettingsH;        // maat van het instellingenvenster (bij 100%); 0 = gewone maat
        public bool BoardShared = true;         // bord en scherm een tekening: wat je schrijft blijft staan als het bord aan of uit gaat
        public bool BoardClearOnClose;          // bij sluiten van het bord: wat erop staat wissen (anders bewaren)
        public bool LoupeDraw = true;           // in een vastgezet vergrootglas tekenen = tekenen op de plek die het vergroot
        public bool LoupeCursor = true;         // muisaanwijzer in het vergrootglas            // hoe groot de timer is (muiswiel of hoekje slepen)                  // timer zonder geluid
        public int DrawScreen = 0;              // 0 alle schermen, anders scherm nummer (1 = eerste, 2 = tweede, ...)
        public bool LineOutline;                // rand om lijnen en vormen (pen, krijt, lijn, pijl, rechthoek, cirkel)
        public bool UsageV2;                    // eenmalig: strepen bijhouden erbij (vanaf 1.3.13)
        public int OutlineWidth = 1, OutlineColor = 0;   // dun, middel, dik / zwart, wit, automatisch
        public float TextSize = 36;
        // stempels en bord
        public int StampKind = 0, StampSize = 1, StampNext = 1, BoardBg = 0;
        // algemeen
        // akkoord met de voorwaarden (het akkoordscherm): welke versie en wanneer. Leeg = nog niet
        public string TermsAccepted = "", TermsAcceptedAt = "";
        // Pro (alleen de versie uit de Store): sinds wanneer de proef loopt, de laatste tijd die we zagen, en wat er bekend is
        public string TrialStart = "", TrialSeen = "", TrialNote = "", TrialJump = "", ProKeep = "";
        public bool ProKnown;                   // gekocht (het laatste antwoord van de Store)
        public int ProPlan;                     // wat er gekocht is: 0 voor altijd, 1 per jaar, 2 per maand (zie Plan)
        public string ProUntil = "";            // abonnement: tot wanneer er betaald is
        public string ProOver = "";             // abonnement: sinds wanneer de Store zegt dat het afgelopen is (Pro blijft die dag nog aan)
        public int ProMissed; public string ProMissedDay = "";
        public string ProCode = "", ProCodeAt = "", ProCodesDone = "";
        public bool MakerView;                  // de pagina Gebruik in Instellingen: alleen voor de maker (zeven keer klikken op de versie bij Over NexusPen)
        public string Language = "en";   // nieuwe installatie: de taal van Windows (zie Load), anders Engels
        public bool ShowInTaskbar = true, UpdateCheck = true;   // ShowInTaskbar: oud, niet meer gebruikt
        public bool InTaakbalk = false;         // als programma in de taakbalk; standaard alleen het icoon bij de klok
        public int KeepDrawing = 1;             // nooit, na Opslaan, altijd
        // sneltoetsen
        public string HotkeyDraw = "Ctrl+Shift+D", HotkeyHide = "Ctrl+Shift+H";
        public bool ShortcutsEverywhere;        // Ctrl+Shift + letter werkt ook als je in een ander programma werkt (zelf aanzetten: botst soms met Teams of je browser)
        public int ShortcutMode = 0;            // Ctrl+Shift + letter, alleen een letter, uit
        public string ShortcutOverrides = "";   // actie=combinatie;actie=combinatie
        // gebruik
        public bool ShowTips = false;           // uitleg tonen als je met de muis over een knop gaat
        public bool Usage;                      // gebruik bijhouden (alleen op deze pc): uit, tot je het zelf aanzet
        public int UsageCats = 255;

        public const float MaxWidth = 68;
        public static readonly int[] FadeChoices = { 3, 5, 7, 12 };
        public static readonly float[] LaserChoices = { 1f, 1.5f, 3f, 5f, 10f };   // seconden voor de laserpen (1,5 is de standaard)
        public static readonly float[] BoardScales = { 0.75f, 1f, 1.4f, 2f };
        public const float MinZoom = 0.5f, MaxZoom = 6f;

        public static bool ParseHotkey(string text, out int mods, out int vk)
        {
            mods = 0; vk = 0;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string raw in text.Split('+'))
            {
                string part = raw.Trim().ToLowerInvariant();
                if (part == "ctrl" || part == "control") mods |= W.MOD_CONTROL;
                else if (part == "shift") mods |= W.MOD_SHIFT;
                else if (part == "alt") mods |= 1;
                else if (part == "win") mods |= 8;
                else if (part.Length > 0)
                {
                    if (part.Length == 1 && char.IsDigit(part[0])) vk = (int)Keys.D0 + (part[0] - '0');   // "5" is de toets 5, niet Keys-nummer 5
                    else { try { vk = (int)(Keys)Enum.Parse(typeof(Keys), part, true); } catch { return false; } }
                }
            }
            return vk != 0;
        }

        public static string FilePath
        {
            get { return Path.Combine(App.Folder, "instellingen.ini"); }
        }

        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        // namen uit versie 1.1
        static readonly Dictionary<string, string> OldNames = new Dictionary<string, string> {
            { "toolbarX", "ToolbarX" }, { "toolbarY", "ToolbarY" }, { "kleur", "ColorIndex" }, { "palet", "PaletteIndex" },
            { "dikte", "Width" }, { "spotlicht", "FocusRadius" }, { "gereedschap", "Tool" }, { "thema", "ThemeIndex" },
            { "eigenKleur", "CustomAccent" }, { "grootte", "SizeIndex" }, { "doorzichtig", "OpacityIndex" }, { "staand", "Vertical" },
            { "strak", "Square" }, { "verbergenBijDelen", "HideFromCapture" }, { "tekstRand", "TextOutline" }, { "lettertype", "FontName" },
            { "sneltoetsTekenen", "HotkeyDraw" }, { "sneltoetsVerbergen", "HotkeyHide" } };

        static string Write(object v)
        {
            if (v is Color) return ColorTranslator.ToHtml((Color)v);
            if (v is bool) return (bool)v ? "1" : "0";
            if (v is float) return ((float)v).ToString(IC);
            return v == null ? "" : v.ToString();
        }

        static bool Read(System.Reflection.FieldInfo f, string v, Settings s)
        {
            Type t = f.FieldType;
            try
            {
                if (t == typeof(int)) { int n; if (!int.TryParse(v, NumberStyles.Integer, IC, out n)) return false; f.SetValue(s, n); }
                else if (t == typeof(float)) { float n; if (!float.TryParse(v, NumberStyles.Float, IC, out n)) return false; f.SetValue(s, n); }
                else if (t == typeof(bool)) f.SetValue(s, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                else if (t == typeof(string)) f.SetValue(s, v);
                else if (t == typeof(Color)) f.SetValue(s, ColorTranslator.FromHtml(v));
                else if (t.IsEnum) f.SetValue(s, Enum.Parse(t, v));
                return true;
            }
            catch { return false; }
        }

        static System.Reflection.FieldInfo[] Fields { get { return typeof(Settings).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance); } }

        public static Settings Load() { return Load(FilePath); }

        // Het bestand is er wel, maar was niet te lezen (op slot): dan er deze keer ook niet overheen schrijven
        public bool LoadFailed { get; private set; }

        public static Settings Load(string path)
        {
            Settings s = new Settings();
            bool isOld = false, hasV2 = false, existed = false, hasLang = false, hasUsageV2 = false, hasMaker = false, complete = false, readOk = false;
            int known = 0;
            try
            {
                if (File.Exists(path))
                {
                    existed = true;
                    Dictionary<string, System.Reflection.FieldInfo> byName = new Dictionary<string, System.Reflection.FieldInfo>();
                    foreach (System.Reflection.FieldInfo f in Fields) byName[f.Name] = f;
                    foreach (string line in SafeFile.ReadLines(path))   // leeg of kapot (stroomuitval): de vorige versie
                    {
                        int i = line.IndexOf('=');
                        if (i < 0) continue;
                        string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                        string mapped;
                        if (OldNames.TryGetValue(k, out mapped)) { k = mapped; isOld = true; }
                        if (k == "PaletteV2") hasV2 = true;
                        if (k == "UsageV2") hasUsageV2 = true;
                        if (k == "MakerView" || k == "TermsAccepted") hasMaker = true;
                        if (k == "UsageCats") complete = true;   // het laatste veld: het bestand is niet afgebroken
                        if (k == "Language" || k == "taal") hasLang = true;
                        System.Reflection.FieldInfo f;
                        if (byName.TryGetValue(k, out f)) { Read(f, v, s); known++; }
                    }
                    readOk = true;
                    if (known == 0) existed = false;   // leeg of onleesbaar (en geen reservekopie): als een eerste start, in de taal van Windows
                }
            }
            catch { }
            s.LoadFailed = existed && !readOk;
            if (!readOk) existed = false;   // niet te lezen: als een eerste start (taal van Windows, niets bijhouden)
            if (isOld && s.FontName == "") s.FontName = "Andika";
            if (!existed) s.Language = L.WindowsLanguage();   // eerste keer: in de taal van Windows
            else if (!hasLang) s.Language = "nl";             // een heel oud bestand (voor 1.2): toen was alles Nederlands
            // (gebruik bijhouden staat uit tenzij het in het bestand aan staat: een afgebroken bestand zet het dus nooit aan)
            // de pagina Gebruik is alleen voor de maker (vanaf 1.19.0): wie NexusPen al had is de maker zelf, klanten zien hem niet
            if (existed && readOk && complete && !hasMaker) s.MakerView = true;
            if (App.Test && !existed) s.MakerView = true;   // de testversie is ook alleen voor de maker
            // van 10 naar 16 kleuren: je gekozen kleur blijft dezelfde kleur
            // strepen bijhouden kwam er in 1.3.13 bij: aan, tenzij je eerder zelf al iets had uitgezet
            if (!hasUsageV2) { if (s.UsageCats == 127) s.UsageCats = 255; s.UsageV2 = true; }
            if (existed && !hasV2) { if (s.ColorIndex >= 0 && s.ColorIndex < Palette.OldToNew.Length) s.ColorIndex = Palette.OldToNew[s.ColorIndex]; s.PaletteV2 = true; }
            // de timer stond nog op de oude standaardgrootte: naar de nieuwe, een keer
            if (!s.TimerBigger) { s.TimerBigger = true; if (Math.Abs(s.TimerZoom - 1f) < 0.01f) s.TimerZoom = 1.5f; }
            s.Clamp();
            return s;
        }

        public void Clamp()
        {
            ThemeIndex = Math.Max(0, Math.Min(Theme.All.Length - 1, ThemeIndex));
            SizeIndex = Math.Max(0, Math.Min(2, SizeIndex));
            OpacityIndex = Math.Max(0, Math.Min(2, OpacityIndex));
            GlassMode = Math.Max(0, Math.Min(3, GlassMode));
            GlassStrength = Math.Max(0, Math.Min(3, GlassStrength));
            QuickColors = Math.Max(1, Math.Min(MaxQuickColors, QuickColors));
            QuickStyle = QuickStyle == 1 ? 1 : 0;
            EraserMode = EraserMode == 1 ? 1 : 0;
            PaletteIndex = Math.Max(0, Math.Min(Palette.Sets.Length - 1, PaletteIndex));
            ColorIndex = Math.Max(0, Math.Min(Palette.MaxColors - 1, ColorIndex));
            if (ShotFolder == null) ShotFolder = "";
            if (ColorsFel == null) ColorsFel = ""; if (ColorsZacht == null) ColorsZacht = "";
            if (float.IsNaN(Width) || float.IsInfinity(Width)) Width = 4;
            if (float.IsNaN(TextSize) || float.IsInfinity(TextSize)) TextSize = 36;
            if (!Enum.IsDefined(typeof(Tool), Tool)) Tool = Tool.Pen;
            Width = Math.Max(1, Math.Min(MaxWidth, Width));
            FocusShape = Math.Max(0, Math.Min(2, FocusShape));
            PenStyle = Math.Max(0, Math.Min(1, PenStyle));
            ActiveStyle = Math.Max(0, Math.Min(1, ActiveStyle));
            LaserMode = Math.Max(0, Math.Min(2, LaserMode));
            if (LaserMode == 1) { LaserMode = 0; LaserSeconds = 3; }   // oude stand "langzaam"
            if (float.IsNaN(LaserSeconds) || float.IsInfinity(LaserSeconds)) LaserSeconds = 1.5f;
            LaserSeconds = Math.Max(0.5f, Math.Min(30f, LaserSeconds));
            if (float.IsNaN(LoupeZoom) || float.IsInfinity(LoupeZoom)) LoupeZoom = 2f;
            LoupeZoom = Math.Max(1.5f, Math.Min(10f, LoupeZoom));
            LoupeShape = Math.Max(0, Math.Min(1, LoupeShape));
            if (FadeSeconds != 3 && FadeSeconds != 5 && FadeSeconds != 7 && FadeSeconds != 12) FadeSeconds = 5;
            if (float.IsNaN(StampPx) || StampPx < 0) StampPx = 0;
            StampPx = Math.Min(200, StampPx);
            BoardScale = Math.Max(0, Math.Min(3, BoardScale));
            if (float.IsNaN(BoardZoom) || float.IsInfinity(BoardZoom)) BoardZoom = 1;
            if (BoardScale != 1 && Math.Abs(BoardZoom - 1) < 0.01f) { BoardZoom = BoardScales[BoardScale]; BoardScale = 1; }   // oude keuze overnemen
            BoardZoom = Math.Max(MinZoom, Math.Min(MaxZoom, BoardZoom));
            if (float.IsNaN(FocusRadius)) FocusRadius = 200;
            FocusRadius = Math.Max(60, Math.Min(700, FocusRadius));
            OutlineWidth = Math.Max(0, Math.Min(2, OutlineWidth));
            TimerSound = Math.Max(0, Math.Min(4, TimerSound));
            TimerRepeat = Math.Max(0, Math.Min(3, TimerRepeat));
            if (float.IsNaN(BarZoom) || BarZoom < 0.6f || BarZoom > 2.5f) BarZoom = float.IsNaN(BarZoom) ? 1f : Math.Max(0.6f, Math.Min(2.5f, BarZoom));
            if (TimerView < 0 || TimerView > 2) TimerView = 0;
            if (float.IsNaN(TimerZoom) || TimerZoom < 0.7f || TimerZoom > 4f) TimerZoom = Math.Max(0.7f, Math.Min(4f, float.IsNaN(TimerZoom) ? 1f : TimerZoom));
            if (FontName == "Comic Sans MS") FontName = "Andika";   // zat in 1.3.12 tot 1.3.15, vervangen door Verdana
            DrawScreen = Math.Max(0, Math.Min(8, DrawScreen));
            OutlineColor = Math.Max(0, Math.Min(2, OutlineColor));
            TextSize = Math.Max(12, Math.Min(300, TextSize));
            StampKind = Math.Max(0, Math.Min(Render.StampKinds.Length - 1, StampKind));
            StampSize = Math.Max(0, Math.Min(2, StampSize));
            StampNext = Math.Max(1, Math.Min(999, StampNext));
            BoardBg = Math.Max(0, Math.Min(3, BoardBg));
            LastBoard = Math.Max(1, Math.Min(3, LastBoard)); BoardOpenAs = Math.Max(0, Math.Min(3, BoardOpenAs));
            KeepDrawing = Math.Max(0, Math.Min(2, KeepDrawing));
            ShortcutMode = Math.Max(0, Math.Min(2, ShortcutMode));
            ShortenAt = Math.Max(0, ShortenAt);
            if (Tool == Tool.Focus || Tool == Tool.Select || Tool == Tool.Mouse || Tool == Tool.Loupe || Tool == Tool.Pixel) Tool = Tool.Pen;
            if (Array.IndexOf(L.Codes, Language) < 0) Language = "en";
        }

        public void Save() { Save(FilePath); }

        public void Save(string path) { TrySave(path); }

        // Bewaren en zeggen of het lukte (voor exporteren naar een stick of een andere map)
        public bool TrySave(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                List<string> lines = new List<string>();
                lines.Add("# NexusPen instellingen");
                foreach (System.Reflection.FieldInfo f in Fields) lines.Add(f.Name + "=" + Write(f.GetValue(this)));
                // de eigen instellingen met een reservekopie; een export (naar een stick) zonder
                bool own = string.Equals(Path.GetFullPath(path), Path.GetFullPath(FilePath), StringComparison.OrdinalIgnoreCase);
                if (Viewing.On && own) return true;   // je kijkt als een klant: daar wordt niets van bewaard
                if (LoadFailed && own) { Log.Info("Instellingen niet bewaard: het bestand was bij het starten niet te lezen"); return false; }
                SafeFile.Write(path, string.Join("\r\n", lines.ToArray()) + "\r\n", own);
                return File.Exists(path);
            }
            catch (Exception ex) { Log.Error("Instellingen bewaren mislukt", ex); return false; }
        }

        // Is dit echt een bestand met NexusPen-instellingen? (kopregel en genoeg bekende namen)
        public static bool LooksLikeSettings(string path)
        {
            try
            {
                string[] lines = File.ReadAllLines(path);
                if (lines.Length == 0 || !lines[0].StartsWith("# NexusPen")) return false;
                Dictionary<string, bool> known = new Dictionary<string, bool>();
                foreach (System.Reflection.FieldInfo f in Fields) known[f.Name] = true;
                int hits = 0;
                foreach (string l in lines) { int i = l.IndexOf('='); if (i > 0 && known.ContainsKey(l.Substring(0, i).Trim())) hits++; }
                return hits >= 10;
            }
            catch { return false; }
        }

        // ---- breedte per gereedschap
        public float WidthFor(Tool t, float fallback)
        {
            foreach (string part in ToolWidths.Split(';'))
            {
                int i = part.IndexOf('=');
                float f;
                if (i > 0 && part.Substring(0, i) == t.ToString() && float.TryParse(part.Substring(i + 1), NumberStyles.Float, IC, out f) && !float.IsNaN(f)) return Math.Max(1, Math.Min(MaxWidth, f));
            }
            if (t == Tool.Marker) return Math.Max(fallback, 6);
            return fallback;
        }

        public void SetWidthFor(Tool t, float w)
        {
            List<string> keep = new List<string>();
            foreach (string part in ToolWidths.Split(';'))
                if (part.Length > 0 && !part.StartsWith(t + "=")) keep.Add(part);
            keep.Add(t + "=" + w.ToString(IC));
            ToolWidths = string.Join(";", keep.ToArray());
        }
    }
}
