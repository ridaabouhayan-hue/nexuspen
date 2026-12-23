using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging;
namespace NexusPen {
static class Tests {
  static int fails = 0;
  static void Check(bool ok, string name) { Console.WriteLine((ok ? "OK    " : "FOUT  ") + name); if (!ok) fails++; }
  static int Main() {
    // 1. Sneltoetsen inlezen (dit ging mis in versie 1.0)
    int mods, vk;
    Check(Settings.ParseHotkey("Ctrl+Shift+D", out mods, out vk) && mods == 6 && vk == 68, "Sneltoets Ctrl+Shift+D");
    Check(Settings.ParseHotkey("ctrl + alt + F9", out mods, out vk) && mods == 3 && vk == 0x78, "Sneltoets Ctrl+Alt+F9");
    Check(!Settings.ParseHotkey("Ctrl+Bestaatniet", out mods, out vk), "Ongeldige sneltoets wordt geweigerd");
    Check(!Settings.ParseHotkey("", out mods, out vk), "Lege sneltoets wordt geweigerd");

    // 2. Opslaan en terugladen
    var list = new List<Stroke>();
    foreach (Tool t in new[]{Tool.Pen,Tool.Marker,Tool.Line,Tool.Arrow,Tool.Rect,Tool.Ellipse,Tool.Text}) {
      Stroke s = new Stroke(); s.Tool=t; s.Color=Color.FromArgb(255,232,17,35); s.Width=4.5f; s.FontSize=22;
      s.Pts.Add(new PointF(10.25f,20)); s.Pts.Add(new PointF(300,400.5f)); s.Pts.Add(new PointF(150,60));
      if (t==Tool.Text) s.Text = "Héél goed! | ✓ één, twee\nregel 2";
      list.Add(s);
    }
    string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_test.dat");
    StrokeStore.Save(list, path); StrokeStore.Save(list, path); // twee keer: test ook vervangen
    var back = StrokeStore.Load(path);
    Check(back.Count == list.Count, "Aantal lijnen terug na opslaan: " + back.Count);
    Check(back[6].Text == list[6].Text, "Tekst met accenten, | en nieuwe regel blijft gelijk");
    Check(back[0].Color.ToArgb() == list[0].Color.ToArgb() && Math.Abs(back[0].Width-4.5f) < 0.01, "Kleur en dikte blijven gelijk");
    Check(Math.Abs(back[3].Pts[1].Y-400.5f) < 0.06 && back[3].Tool == Tool.Arrow, "Punten en gereedschap blijven gelijk");
    System.IO.File.AppendAllText(path, "rommel|zonder|zin\nPen|x|y|z|w|1,2\n");
    Check(StrokeStore.Load(path).Count == list.Count, "Kapotte regels worden overgeslagen zonder crash");
    Check(StrokeStore.Load(path + ".bestaatniet").Count == 0, "Ontbrekend bestand geeft lege tekening");

    // 3. Gum raakt de goede lijnen
    var line = new Stroke{Tool=Tool.Line, Width=4}; line.Pts.Add(new PointF(0,0)); line.Pts.Add(new PointF(100,0));
    Check(Render.Hit(line, new PointF(50,5), 8), "Gum raakt lijn dichtbij");
    Check(!Render.Hit(line, new PointF(50,40), 8), "Gum raakt lijn ver weg niet");
    var dot = new Stroke{Tool=Tool.Pen, Width=6}; dot.Pts.Add(new PointF(10,10));
    Check(Render.Hit(dot, new PointF(14,10), 8) && !Render.Hit(dot, new PointF(60,60), 8), "Gum en losse stip");

    // 4. Alles tekenen op een doorzichtig vlak (zoals de echte tekenlaag), ook rare gevallen
    using (var bmp = new Bitmap(800, 600, PixelFormat.Format32bppPArgb))
    using (var g = Graphics.FromImage(bmp)) {
      Render.Setup(g);
      bool ok = true;
      try {
        foreach (var s in back) Render.Draw(g, s, 1f);
        var laser = new Stroke{Tool=Tool.Laser, Color=Color.Red, Width=4}; laser.Pts.Add(new PointF(5,5)); laser.Pts.Add(new PointF(90,90)); laser.Pts.Add(new PointF(200,30));
        Render.Draw(g, laser, 0.37f); Render.Draw(g, laser, 0f);
        var zero = new Stroke{Tool=Tool.Rect, Color=Color.Blue, Width=2}; zero.Pts.Add(new PointF(50,50)); zero.Pts.Add(new PointF(50,50)); Render.Draw(g, zero, 1f);
        var arrow0 = new Stroke{Tool=Tool.Arrow, Color=Color.Blue, Width=2}; arrow0.Pts.Add(new PointF(50,50)); arrow0.Pts.Add(new PointF(51,50)); Render.Draw(g, arrow0, 1f);
        var ell0 = new Stroke{Tool=Tool.Ellipse, Color=Color.Blue, Width=60}; ell0.Pts.Add(new PointF(5,5)); ell0.Pts.Add(new PointF(5,5)); Render.Draw(g, ell0, 1f);
      } catch (Exception ex) { ok = false; Console.WriteLine(ex); }
      Check(ok, "Alle gereedschappen tekenen zonder fout, ook vormen van 0 pixels");
      Color px = bmp.GetPixel(300, 400);
      Check(bmp.GetPixel(799, 599).A == 0, "Lege plek blijft doorzichtig");
      bmp.Save(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_render_test.png"), ImageFormat.Png);
    }

    // 5. Nieuw in 1.2: oud bestand (1.1) blijft leesbaar
    string oldPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_oud.dat");
    System.IO.File.WriteAllText(oldPath, "NEXUSPEN1\nPen|-1497051|4|0||10,10 20,20 30,25\nText|-16777216|4|22|" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Hallo")) + "|5,5\n");
    var old = StrokeStore.Load(oldPath);
    Check(old.Count == 2 && old[1].Text == "Hallo" && !old[1].Outline, "Tekening uit versie 1.1 laadt nog");

    // 6. Lettertype, zwarte rand en stempel blijven bewaard
    var t2 = new Stroke{Tool=Tool.Text, Color=Color.Yellow, Width=4, FontSize=30, Text="Rand", Outline=true, FontName="Andika"}; t2.Pts.Add(new PointF(40,40));
    var st = new Stroke{Tool=Tool.Stamp, Color=Color.Lime, Width=6, FontSize=Render.StampSize(6)}; st.Pts.Add(new PointF(400,300));
    StrokeStore.Save(new List<Stroke>{t2, st}, path);
    var b2 = StrokeStore.Load(path);
    Check(b2.Count == 2 && b2[0].Outline && b2[0].FontName == "Andika" && b2[1].Tool == Tool.Stamp, "Rand, lettertype en stempel blijven bewaard");

    // 7. Kopie bij verplaatsen: ongedaan maken houdt de oude plek
    var orig = new Stroke{Tool=Tool.Pen, Width=4}; orig.Pts.Add(new PointF(1,1)); orig.Pts.Add(new PointF(5,5));
    var copy = orig.Clone(); Render.Move(copy, 100, 0);
    Check(orig.Pts[0].X == 1 && copy.Pts[0].X == 101, "Verplaatsen raakt het origineel niet (ongedaan maken klopt)");
    Check(Render.Hit(st, new PointF(405,305), 4) && !Render.Hit(st, new PointF(600,300), 4), "Stempel is te selecteren");

    // 8. Instellingen met thema bewaren en terugladen
    string ini = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_test.ini");
    var cfg = new Settings(); cfg.ThemeIndex = Theme.Custom; cfg.CustomAccent = Color.FromArgb(255, 0x12, 0x34, 0x56); cfg.Vertical = true; cfg.SizeIndex = 2; cfg.TextOutline = true; cfg.FontName = "Nunito"; cfg.PaletteIndex = 1; cfg.ColorIndex = 9;
    cfg.Save(ini);
    var c2 = Settings.Load(ini);
    Check(c2.ThemeIndex == Theme.Custom && c2.CustomAccent.ToArgb() == cfg.CustomAccent.ToArgb() && c2.Vertical && c2.SizeIndex == 2 && c2.TextOutline && c2.FontName == "Nunito" && c2.PaletteIndex == 1 && c2.ColorIndex == 9, "Thema en werkbalk-instellingen blijven bewaard");
    Check(Theme.Get(c2).Accent.ToArgb() == cfg.CustomAccent.ToArgb(), "Eigen accentkleur wordt gebruikt");
    System.IO.File.WriteAllText(ini, "thema=99\ngrootte=-4\nkleur=55\n");
    var c3 = Settings.Load(ini);
    Check(c3.ThemeIndex == Theme.All.Length - 1 && c3.SizeIndex == 0 && c3.ColorIndex == Palette.MaxColors - 1, "Rare waarden in instellingen geven geen crash");
    int[] ord = (int[])Theme.Order.Clone(); Array.Sort(ord); bool ordOk = ord.Length == Theme.All.Length && Theme.Order[Theme.Order.Length - 1] == Theme.Custom; for (int oi = 0; oi < ord.Length; oi++) if (ord[oi] != oi) ordOk = false;
    Check(ordOk, "Elk thema staat precies een keer op de pagina Uiterlijk, Eigen als laatste");
    Check(Theme.All.Length == 12 && Theme.All[9].Name == "Eigen" && Theme.All[0].Name == "Nexus" && Theme.All[0].Accent.ToArgb() == Color.FromArgb(255, 0xFF, 0x80, 0x00).ToArgb(), "Nexus is het eerste thema met NOL-oranje");

    // 9. Icoontjes uit het ontwerp worden goed gelezen (ook bogen als 'a2 2 0 01-2 2')
    bool icOk = true;
    foreach (string ic in new[]{"muis","pen","markeer","laser","vormen","tekst","stempel","focus","gum","undo","bord","foto","oog","oogopen","instellingen","selecteer","opslaan","prullenbak","map","vraag","dupliceer"}) {
      using (var bmp = new Bitmap(48, 48, PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(bmp)) {
        try { Icons.Draw(g, ic, new RectangleF(0,0,48,48), 48, Color.White, 1.8f); } catch (Exception ex) { icOk = false; Console.WriteLine(ic + ": " + ex.Message); }
      }
    }
    Check(icOk, "Alle icoontjes tekenen zonder fout");
    using (var gp = Svg.Path("M4 9h10a6 6 0 010 12h-3")) { RectangleF bb = gp.GetBounds(); Check(Math.Abs(bb.Right - 20) < 0.3 && Math.Abs(bb.Bottom - 21) < 0.3, "Boog in het ongedaan-icoon heeft de goede maat (" + bb + ")"); }
    using (var gp = Svg.Path("M19.4 15a1.65 1.65 0 00.33 1.82l.06.06")) { RectangleF bb = gp.GetBounds(); Check(bb.Right < 19.9 && bb.Right > 19.6, "Aan elkaar geschreven boogvlaggen ('00.33') kloppen"); }

    // 10. Het logo: tegel in de accentkleur, N wit (of donker op een heel lichte kleur)
    using (var lb = Logo.Bitmap(256, Color.FromArgb(255, 0x38, 0xBD, 0xF8), Color.White)) {
      Color corner = lb.GetPixel(30, 128), stem = lb.GetPixel(176, 100), wood = lb.GetPixel(70, 170), tipC = lb.GetPixel(78, 196);
      Check(corner.B > 240 && corner.R < 70, "Logotegel krijgt de accentkleur van het thema");
      Check(stem.R > 240 && stem.G > 240 && stem.B > 240, "N is wit");
      Check(wood.R > 240 && wood.G > 240 && wood.B > 240, "Potlood is wit (alleen de grafietpunt heeft kleur)");
      Check(tipC.R < 90 && tipC.G < 70, "Grafietpunt is donker");
      lb.Save(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_logo_test.png"), ImageFormat.Png);
    }
    Check(Logo.LetterColor(Color.FromArgb(255, 0xFF, 0xE6, 0x00), Color.Black).ToArgb() == Color.Black.ToArgb(), "Op geel wordt de N donker");
    Check(Logo.LetterColor(Color.FromArgb(255, 0xFF, 0x80, 0x00), Color.Black).ToArgb() == Color.White.ToArgb(), "Op oranje blijft de N wit");
    using (var sm = Logo.Bitmap(16, Color.FromArgb(255, 0xFF, 0x80, 0x00), Color.White)) Check(sm.GetPixel(8, 1).R > 200, "Klein logo (16 px) tekent");

    // 7. Vertalingen
    bool rowsOk = true; foreach (string[] r in LangData.Rows) if (r.Length != L.Columns.Length || string.Join("", r).IndexOf('—') >= 0) rowsOk = false;
    foreach (string[] r in LangData.Rows) for (int ci = 1; ci < r.Length; ci++) if (string.IsNullOrEmpty(r[ci])) rowsOk = false;
    Check(rowsOk && LangData.Rows.Length > 250, "Elke tekst heeft alle " + L.Columns.Length + " talen, zonder lang streepje (" + LangData.Rows.Length + ")");
    bool phOk = true; foreach (string[] r in LangData.Rows) for (int ci = 1; ci < r.Length; ci++) for (int k = 0; k < 3; k++) if (r[0].Contains("{" + k + "}") != r[ci].Contains("{" + k + "}")) phOk = false;
    Check(phOk, "Invulplekken {0} {1} {2} staan in elke vertaling");
    L.Set("en"); string en = L.T("Opslaan"); L.Set("fr"); string fr = L.T("Opslaan"); L.Set("es"); string es = L.T("Opslaan");
    string unk = L.T("Dit bestaat niet"); L.Set("nl");
    Check(en == "Save" && fr == "Enregistrer" && es == "Guardar" && L.T("Opslaan") == "Opslaan", "Opslaan in vier talen");
    Check(unk == "Dit bestaat niet", "Onbekende tekst blijft Nederlands, geen crash");
    L.Set("en"); Check(L.F("Pagina {0} van {1}", 2, 3) == "Page 2 of 3", "Tekst met getallen vertaalt goed"); L.Set("nl");
    L.Set("xx"); Check(L.Code == "en", "Onbekende taal valt terug op Engels"); L.Set("nl");
    Check(L.Codes[0] == "en" && L.Codes.Length == 9 && L.Columns[0] == "nl", "Engels eerst, negen talen");
    // overstap naar Engels als standaard: bestaande gebruikers houden hun taal, een heel oud bestand blijft Nederlands
    {
      string oldIni = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np-oud-zonder-taal.ini");
      System.IO.File.WriteAllText(oldIni, "# NexusPen instellingen\nThemeIndex=0\n");
      string nlIni = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np-met-taal.ini");
      System.IO.File.WriteAllText(nlIni, "# NexusPen instellingen\nLanguage=nl\n");
      Check(Settings.Load(oldIni).Language == "nl" && Settings.Load(nlIni).Language == "nl", "Bestaande en heel oude instellingen houden Nederlands");
      string noIni = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np-bestaat-niet-" + Guid.NewGuid().ToString("N") + ".ini");
      Check(Array.IndexOf(L.Codes, Settings.Load(noIni).Language) >= 0, "Nieuwe installatie krijgt een taal die we hebben");
      Check(L.TIn("tr", "Opslaan") == "Kaydet" && L.TIn("xx", "Opslaan") == "Save", "Onbekende taal geeft Engels");
      try { System.IO.File.Delete(oldIni); System.IO.File.Delete(nlIni); } catch { }
    }
    L.Set("zh"); string zh = L.T("Opslaan"); L.Set("ar"); string ar = L.T("Opslaan"); L.Set("nl");
    Check(zh != "Opslaan" && ar != "Opslaan" && zh != ar, "Opslaan ook in het Chinees en Arabisch");

    // 8. Sneltoetsen: standaard Ctrl+Shift, eigen keuze en botsingen
    var sc = new Settings(); Shortcuts.Cfg = sc;
    Check(Shortcuts.Combo("pen") == "Ctrl+Shift+P" && Shortcuts.Combo("redo") == "Ctrl+Y" && Shortcuts.Combo("undo") == "Ctrl+Z", "Pen is Ctrl+Shift+P, opnieuw is Ctrl+Y");
    sc.ShortcutMode = 1; Check(Shortcuts.Combo("pen") == "P", "Stand alleen een letter");
    sc.ShortcutMode = 2; Check(Shortcuts.Combo("pen") == "" && Shortcuts.Combo("undo") == "Ctrl+Z", "Stand uit laat Ctrl+Z werken");
    sc.ShortcutMode = 0;
    Check(Shortcuts.Conflict("pen", "Ctrl+Shift+M") != null, "Botsing met markeerstift wordt gemeld");
    Check(Shortcuts.Conflict("pen", "Ctrl+Shift+D") != null, "Botsing met tekenen aan of uit wordt gemeld");
    Shortcuts.SetOverride("pen", "Ctrl+Alt+P"); Check(Shortcuts.Combo("pen") == "Ctrl+Alt+P", "Eigen sneltoets wordt gebruikt");
    Shortcuts.SetOverride("pen", ""); Check(Shortcuts.Combo("pen") == "", "Sneltoets kan leeg");
    var ke = new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.M | System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.Shift);
    Check(Shortcuts.ActionFor(ke) == "markeer", "Ctrl+Shift+M kiest de markeerstift");
    var plain = new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.M);
    Check(Shortcuts.ActionFor(plain) == null, "Gewoon M typen doet niets in de standaardstand");
    Check(Shortcuts.FromKeys(System.Windows.Forms.Keys.Y | System.Windows.Forms.Keys.Control) == "Ctrl+Y", "Toetsen worden goed opgeschreven");

    // 9. Werkbalk: volgorde, verbergen en terugzetten
    var bc = new Settings();
    var lay = Toolbar.Layout(bc);
    Check(lay.Count > 15 && lay[0] == "muis" && lay.Contains("|") && lay[lay.Count - 1] == "weg", "Standaardbalk begint met muis en eindigt met wegschuiven");
    lay.Remove("laser"); lay.Insert(0, "redo"); bc.BarLayout = Toolbar.LayoutString(lay);
    var lay2 = Toolbar.Layout(bc);
    Check(lay2[0] == "redo" && !lay2.Contains("laser"), "Eigen volgorde en verborgen knop blijven bewaard");
    bc.BarLayout = "pen,bestaatniet,,|,|,gum"; var lay3 = Toolbar.Layout(bc);
    Check(!lay3.Contains("bestaatniet") && lay3.Contains("pen") && lay3.Contains("gum"), "Rare werkbalk-instelling geeft geen crash");
    Check(Toolbar.NameOf("foto") == "Schermafbeelding" && Toolbar.IconOf("foto") != null, "Elke knop heeft een naam en icoontje");
    bc.BarLayout = "pen,kleur,kleur1,kleur2,kleur3,kleur4,gum"; var lay4 = Toolbar.Layout(bc);
    Check(lay4.Contains("snel") && !lay4.Contains("kleur1") && lay4.IndexOf("snel") == lay4.IndexOf("kleur") + 1 && lay4.Contains("gum"), "Oude snelle kleuren (vier knoppen) worden een blokje snelle kleuren");
    bool allIcons = true; foreach (string k in Toolbar.Catalog) if (k != "|" && k != "kleur" && !Toolbar.IsQuickColor(k) && !Icons.Has(Toolbar.IconOf(k))) allIcons = false;
    Check(allIcons, "Alle knoppen in de catalogus hebben een Lucide-icoontje");

    // 10. Nieuwe instellingen blijven bewaard
    var ns = new Settings(); ns.Language = "fr"; ns.KeepDrawing = 2; ns.ShortcutMode = 1; ns.ShortcutOverrides = "pen=Ctrl+Alt+P"; ns.StampKind = 4; ns.StampNext = 7;
    ns.BoardBg = 2; ns.OutlineWidth = 2; ns.OutlineColor = 1; ns.TextSize = 48; ns.Chalk = true; ns.Fade = true; ns.BarLayout = "pen,gum"; ns.UsageCats = 5; ns.ShowInTaskbar = false;
    string nsPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_test2.ini"); ns.Save(nsPath); var nb = Settings.Load(nsPath);
    Check(nb.Language == "fr" && nb.KeepDrawing == 2 && nb.ShortcutMode == 1 && nb.ShortcutOverrides == "pen=Ctrl+Alt+P" && nb.StampKind == 4 && nb.StampNext == 7 && nb.BoardBg == 2
      && nb.OutlineWidth == 2 && nb.OutlineColor == 1 && Math.Abs(nb.TextSize - 48) < 0.01 && nb.Chalk && nb.Fade && nb.BarLayout == "pen,gum" && nb.UsageCats == 5 && !nb.ShowInTaskbar, "Taal, sneltoetsen, stempels, bord en tekst blijven bewaard");
    var dflt = new Settings(); Check(dflt.FontName == "Andika" && dflt.TextOutline && Math.Abs(dflt.TextSize - 36) < 0.01 && dflt.KeepDrawing == 1 && dflt.ShortcutMode == 0, "Standaard: Andika, rand aan, grootte 36, bewaren na Opslaan, Ctrl+Shift");

    // Gebruik bijhouden: uit bij een schone installatie, wie NexusPen al had houdt zijn keuze
    {
      string up = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_gebruik_" + Guid.NewGuid().ToString("N") + ".ini");
      Check(!Settings.Load(up).Usage, "Schone installatie: gebruik bijhouden staat uit");
      System.IO.File.WriteAllText(up, "# NexusPen instellingen\r\nLanguage=nl\r\nUsage=True\r\n"); bool on = Settings.Load(up).Usage;
      System.IO.File.WriteAllText(up, "# NexusPen instellingen\r\nLanguage=nl\r\nUsage=False\r\n"); bool off = Settings.Load(up).Usage;
      System.IO.File.WriteAllText(up, "# NexusPen instellingen\r\nLanguage=nl\r\n"); bool leeg = Settings.Load(up).Usage;
      Check(on && !off && !leeg, "Bestaande installatie: je eigen keuze over gebruik blijft");
      System.IO.File.WriteAllText(up, "# NexusPen instellingen\r\nLanguage=nl\r\nUsageV2=True\r\nThem");
      Check(!Settings.Load(up).Usage, "Afgebroken instellingenbestand zet gebruik bijhouden niet aan");
      using (var slot = new System.IO.FileStream(up, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
        Check(!Settings.Load(up).Usage, "Instellingenbestand op slot zet gebruik bijhouden niet aan");
      try { System.IO.File.Delete(up); } catch { }
    }

    // De versie uit de Microsoft Store kijkt nooit op GitHub
    {
      bool called = false; string got = "x";
      Check(!StorePackage.Active, "Gewone versie: geen pakket van de Store");
      StorePackage.ForTest = true;
      try {
        Check(!Updates.CheckLater(0, delegate(Updates.Info i) { called = true; }, delegate { called = true; }, delegate { called = true; }) && !called, "Store-versie: geen vraag aan GitHub");
        Updates.Info si = new Updates.Info(); si.Version = "9.9.9"; si.Sha256 = new string('0', 64); si.SetupUrl = "https://github.com/x";
        Updates.Download(si, delegate(string f) { got = f; });
        Check(got == null, "Store-versie: geen installer ophalen");
      } finally { StorePackage.ForTest = false; }
    }

    // Akkoord met de voorwaarden, en de pagina Gebruik alleen voor de maker
    {
      string ap = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_akkoord_" + Guid.NewGuid().ToString("N") + ".ini");
      var a1 = Settings.Load(ap);
      Check(About.NeedsConsent(a1) && !a1.MakerView, "Eerste start: akkoord nodig, en geen pagina Gebruik");
      About.Accept(a1, false); a1.Save(ap); var a2 = Settings.Load(ap);
      Check(!About.NeedsConsent(a2) && !a2.Usage && !a2.MakerView && a2.TermsAcceptedAt.Length > 15, "Na akkoord niet meer vragen, statistieken uit (" + a2.TermsAcceptedAt + ")");
      a2.TermsAccepted = "0"; a2.Save(ap);
      Check(About.NeedsConsent(Settings.Load(ap)), "Nieuwe voorwaarden: opnieuw vragen");
      System.IO.File.WriteAllText(ap, "# NexusPen instellingen\r\nLanguage=nl\r\nUsageV2=True\r\nUsage=True\r\nUsageCats=255\r\n"); var a3 = Settings.Load(ap);
      Check(About.NeedsConsent(a3) && a3.MakerView && a3.Usage, "Wie NexusPen al had: pagina Gebruik blijft, en een keer akkoord");
      System.IO.File.WriteAllText(ap, "# NexusPen instellingen\r\nLanguage=nl\r\nUsageV2=True\r\n");
      Check(!Settings.Load(ap).MakerView, "Afgebroken bestand laat de pagina Gebruik niet zien");
      using (var slot2 = new System.IO.FileStream(ap, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
        Check(Settings.Load(ap).LoadFailed, "Bestand op slot wordt herkend");
      Check(!Settings.Load(ap).LoadFailed, "Gewoon bestand is geen fout");
      try { System.IO.File.Delete(ap); System.IO.File.Delete(ap + ".bak"); } catch { }
      bool lic = true; foreach (var li in About.Licenses) { string lt = About.LicenseText(li[2]); if (lt == null || lt.Length < 200) lic = false; }
      Check(lic, "Alle licentieteksten zitten in het programma");
      bool pageIcons = true; foreach (string ic in new[] { "over", "mail", "document", "extern", "schild", "vraag", "rechts", "links", "oog" }) if (!Icons.Has(ic)) pageIcons = false;
      Check(pageIcons, "Icoontjes van Over en het akkoordscherm bestaan");
    }

    // Pro: proef, codes, kopen en offline
    {
      DateTime now = new DateTime(2027, 1, 1, 10, 0, 0, DateTimeKind.Local); var keepClock = Pro.Clock; Pro.Clock = delegate { return now; };
      string keepF = ProCodes.Forever[0], keepT = ProCodes.Days90[0];
      try {
        var own = new Settings(); Pro.Init(own); Check(Pro.State == Pro.Why.Own && own.TrialStart == "", "Eigen installer: altijd volledig, geen proef");
        StorePackage.ForTest = true;
        var ps = new Settings(); Pro.Init(ps);
        Check(Pro.State == Pro.Why.Trial && Pro.DaysLeft == 14, "Pro: proef begint met 14 dagen");
        now = now.AddDays(14); Pro.Init(ps); Check(Pro.State == Pro.Why.Trial && Pro.DaysLeft == 1, "Pro: laatste dag van de proef");
        // bezig om middernacht: pas daarna op slot
        bool busyNow = true; Pro.InUse = delegate { return busyNow; };
        now = now.Date.AddDays(1).AddMinutes(5); Pro.Recheck(); Check(Pro.Active, "Pro: niet op slot terwijl je bezig bent");
        busyNow = false; now = now.AddMinutes(5); Pro.Recheck(); Check(Pro.State == Pro.Why.Free && !Pro.Active, "Pro: na 14 dagen op slot, als je klaar bent");
        Pro.Init(ps); Check(!Pro.Active, "Pro: bij de volgende start op slot");
        DateTime later = now; now = now.AddDays(-10); Pro.Init(ps); Check(Pro.State == Pro.Why.Free, "Pro: klok terugzetten helpt niet"); now = later;
        // een keer een foute klok (ver vooruit) maakt de proef niet stuk; echt lang weg wel
        var fs = new Settings(); Pro.Init(fs); DateTime good = now; now = now.AddYears(3); Pro.Init(fs); Check(Pro.State == Pro.Why.Trial, "Pro: foute klok telt niet meteen");
        now = good.AddDays(1); Pro.Init(fs); Check(Pro.State == Pro.Why.Trial && Pro.DaysLeft >= 13, "Pro: klok weer goed, proef loopt door (" + Pro.DaysLeft + ")");
        now = good.AddDays(60); Pro.Init(fs); now = now.AddDays(1); Pro.Init(fs); Check(!Pro.Active, "Pro: twee maanden weg, bij de tweede start op slot"); now = later;
        // codes
        ProCodes.Forever[0] = Pro.Hash("AAAABBBBCCCC0011"); ProCodes.Days90[0] = Pro.Hash("DDDDEEEEFFFF2222");
        Pro.Init(ps);
        Check(Pro.UseCode("rommel") == 0 && Pro.UseCode("") == 0 && Pro.UseCode("AAAA-BBBB-CCCC-0012") == 0 && !Pro.Active, "Code: een foute code doet niets");
        Check(Pro.UseCode(" dddd-eeee ffff-2222 ") == 1 && Pro.State == Pro.Why.Code && Pro.DaysLeft == 90, "Code voor 90 dagen, ook met kleine letters en spaties");
        now = now.AddDays(91); Pro.Init(ps); now = now.AddHours(1); Pro.Init(ps); Check(!Pro.Active && Pro.UseCode("DDDDEEEEFFFF2222") == -1 && !Pro.Active, "Code van 90 dagen verloopt en kan niet nog een keer");
        Check(Pro.UseCode("aaaabbbbccccooIl") == 1 && Pro.Active && Pro.DaysLeft == -1, "Code voor altijd, en O I L worden goed gelezen");
        now = now.AddDays(2000); Pro.Init(ps); Check(Pro.Active, "Code voor altijd blijft werken");
        Check(Pro.UseCode("DDDDEEEEFFFF2222") == 1 && Pro.DaysLeft == -1, "Een korte code vervangt een code voor altijd niet");
        var ps2 = new Settings(); ps2.TrialStart = ps.TrialStart; ps2.TrialSeen = ps.TrialSeen; ps2.ProCode = "AAAABBBBCCCC0012"; Pro.Init(ps2); Check(!Pro.Active, "Een ingetrokken of verzonnen code in het bestand telt niet");
        // kopen en offline
        Pro.Heard(Held.Yes(Plan.Forever)); Check(Pro.State == Pro.Why.Bought && ps2.ProKnown, "Gekocht: meteen Pro");
        for (int i = 0; i < 50; i++) { now = now.AddDays(1); Pro.Heard(Held.Unknown); } Check(Pro.Active, "Geen internet: een koper houdt Pro");
        Pro.Heard(Held.No); Pro.Heard(Held.No); Pro.Heard(Held.No); Check(Pro.Active, "Een keer 'niet gekocht' op een dag telt niet zwaar");
        for (int i = 0; i < 4; i++) { now = now.AddDays(1); Pro.Heard(Held.No); } Check(!ps2.ProKnown, "Vijf dagen zeker niet gekocht: Pro uit");
        // abonnementen
        Pro.Heard(Held.Yes(Plan.Month)); Check(Pro.Subscribed && Pro.Until == now.AddMonths(1), "Maand gekocht: een maand vanaf nu, tot de Store de datum zegt");
        DateTime end = now.AddDays(30); Pro.Heard(Held.Yes(Plan.Month, end)); Check(Pro.Until == end, "Maand: de einddatum van de Store telt");
        now = end.AddDays(5); Pro.Init(ps2); Check(Pro.Active, "Abonnement zonder internet: een paar dagen speling");
        now = end.AddDays(6); Pro.Init(ps2); Check(Pro.State == Pro.Why.Free && Pro.Ended, "Abonnement zonder internet: na de speling gratis");
        Pro.Heard(Held.Yes(Plan.Month, now.AddDays(25))); Check(Pro.Active && !Pro.Ended, "Verlengd: weer Pro");
        Check(!Pro.AskAgain(), "Halverwege hoeven we de Store niets te vragen"); now = now.AddDays(24).AddHours(12); Pro.Recheck();
        Check(Pro.AskAgain() && !Pro.AskAgain(), "Bijna afgelopen: een keer vragen"); now = now.AddHours(7); Pro.Recheck(); Check(Pro.AskAgain(), "En later nog eens");
        Pro.Heard(Held.No); Check(Pro.Active, "Een keer nee tijdens de betaalde periode telt niet zwaar");
        now = now.AddDays(3); Pro.Recheck(); Pro.Heard(Held.No); Check(Pro.Active, "Periode voorbij en de Store zegt nee: vandaag nog aan");
        now = now.Date.AddDays(1).AddMinutes(5); Pro.Recheck(); Check(Pro.State == Pro.Why.Free && Pro.Ended && Pro.AskAgain(), "Na middernacht op slot, en eerst nog eens vragen");
        Pro.Heard(Held.No); Check(!ps2.ProKnown && Pro.Ended && !Pro.AskAgain(), "Zeker afgelopen: niet blijven vragen");
        // geslapen tot ver na de betaalde periode, en intussen verlengd
        Pro.Heard(Held.Yes(Plan.Month, now.AddDays(3))); now = now.AddDays(20); Pro.Recheck(); Check(!Pro.Active && Pro.AskAgain() && !Pro.AskAgain(), "Lang geslapen: op slot, maar we vragen het");
        now = now.AddMinutes(20); Check(Pro.AskAgain(), "Geen antwoord: elk kwartier opnieuw"); Pro.Heard(Held.Yes(Plan.Month, now.AddDays(12))); Check(Pro.Active, "Verlengd tijdens het slapen: weer Pro zonder opnieuw te starten");
        // de klok stond even ver vooruit
        DateTime real = now; now = now.AddDays(42); Pro.Recheck(); var dummy = Pro.State; now = real.AddMinutes(20); Pro.Recheck(); Check(!Pro.Active && Pro.AskAgain(), "Klok vooruit geweest: we vragen het");
        Pro.Heard(Held.Yes(Plan.Month, now.AddDays(12))); Check(Pro.Active, "Klok vooruit geweest: de Store zegt ja, dus Pro");
        Pro.Heard(Held.Yes(Plan.Year, new DateTime(9999, 12, 31))); Check(Pro.Active && Pro.Until == now.AddYears(1), "Een onmogelijke datum: een periode vanaf nu");
        ps2.ProUntil = "9999-12-31 00:00"; Pro.Init(ps2); Check(Pro.Active && Pro.Until == DateTime.MinValue, "Een onmogelijke datum in het bestand: geen fout");
        Pro.Heard(Held.Yes(Plan.Year, now.AddDays(300))); Pro.Heard(Held.Yes(Plan.Forever)); Check(!Pro.Subscribed && Pro.Until == DateTime.MinValue, "Van jaar naar voor altijd");
        Pro.Heard(Held.Yes(Plan.Year, now.AddDays(300))); Check(Pro.PlanNow == Plan.Forever, "Een lopend abonnement haalt voor altijd niet meteen weg");
        for (int i = 0; i < 5; i++) { now = now.AddDays(1); Pro.Heard(Held.Yes(Plan.Year, now.AddDays(200))); } Check(Pro.PlanNow == Plan.Year && Pro.Active, "Geld terug voor altijd: na vijf dagen telt het abonnement");
        Check(Held.Best(Held.Yes(Plan.Month, now), Held.Yes(Plan.Year, now.AddDays(9))).Plan == Plan.Year && Held.Best(Held.Yes(Plan.Year, now), Held.Yes(Plan.Forever)).Plan == Plan.Forever && Held.Best(null, null) == null, "De beste aankoop wint");
        var pc = new PlanChoice(); Check(pc.List().Count == (Pro.Subscribed ? 1 : 3) && pc.Badge(Plan.Year) == null && pc.Price(Plan.Year) == null, "Zonder prijzen: geen korting bedenken");
        ps2.ProKnown = false; Pro.Recheck();
        pc.Offers = new Offer[] { new Offer("49", 49.99), new Offer("19", 19.99), new Offer("2", 2.49) }; pc.Chosen = Plan.Year; Check(pc.List().Count == 3 && pc.Badge(Plan.Year).StartsWith("33") && pc.Badge(Plan.Month) == null, "Per jaar 33% voordeliger");
        pc.Offers = new Offer[] { new Offer("49", 49.99), null, null }; Check(pc.List().Count == 1 && pc.Chosen == Plan.Forever, "Alleen wat te koop is");
        foreach (string dc in L.Codes) { L.Set(dc); if (!L.Date(new DateTime(2027, 12, 24)).Contains("2027")) Check(false, "Datum in " + dc + ": " + L.Date(new DateTime(2027, 12, 24))); } L.Set("nl"); Check(L.Date(new DateTime(2027, 12, 24)) == "24 december 2027", "Datum voluit");
        string psPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_pro_" + Guid.NewGuid().ToString("N") + ".ini"); ps.Save(psPath); var pb = Settings.Load(psPath);
        Check(pb.TrialStart == ps.TrialStart && pb.TrialSeen == ps.TrialSeen && pb.ProCode == ps.ProCode && pb.ProCodesDone == ps.ProCodesDone, "Proef en code blijven bewaard");
        System.IO.File.Delete(psPath);
      } finally { StorePackage.ForTest = false; Pro.Clock = keepClock; Pro.InUse = delegate { return false; }; ProCodes.Forever[0] = keepF; ProCodes.Days90[0] = keepT; Pro.Init(new Settings()); }
      foreach (string k in new[] { "pen", "markeer", "gum", "vormen", "lijn", "pijl", "rechthoek", "cirkel", "undo", "redo", "wis", "foto", "kleur", "muis", "instellingen", "afsluiten" }) if (Pro.IsPro(k)) Check(false, "Gratis knop staat bij Pro: " + k);
      Check(ProCodes.Forever.Length > 0 && ProCodes.Days90.Length > 0 && Array.TrueForAll(ProCodes.Forever, delegate(string h) { return h.Length == 64; }), "Er zitten controlegetallen van codes in");
    }

    // Probleem melden
    {
      string mt = Report.MailTo();
      Check(mt.StartsWith("mailto:" + About.Mail + "?subject=") && mt.Length <= 2000 && mt.IndexOf(' ') < 0, "Probleem melden: de mail past (" + mt.Length + " tekens)");
      Check(Report.Text().Contains("NexusPen " + Program.Version), "Probleem melden: de versie staat erin");
      var lg = new List<string>(); lg.Add("2026-12-01 10:00:00 FOUT Afbeelding openen"); lg.Add(@"System.IO.FileNotFoundException: kan niet 'D:\Leerlingen\Fatima.jpg' openen"); for (int i = 0; i < 40; i++) lg.Add("   bij stap " + i);
      for (int i = 0; i < 200; i++) lg.Add("2026-12-02 10:00:00 INFO Start NexusPen " + i);
      string rt = Report.Text(lg.ToArray());
      Check(rt.Contains("Afbeelding openen") && rt.Contains("FileNotFoundException") && rt.IndexOf("FOUT") < rt.IndexOf("INFO"), "Probleem melden: de fout staat er altijd in, bovenaan");
      Check(!rt.Contains("Fatima") && !rt.Contains("Leerlingen") && Report.Private(@"bewaren in \\school\home\r.naam\x.png lukt niet").IndexOf("naam") < 0, "Probleem melden: geen namen van mappen en bestanden");
      Check(StorePackage.RealPath(@"C:\\x\\y") == @"C:\\x\\y", "Zonder pakket blijft een map gewoon die map");
    }

    // 11. Stempels
    bool stOk = true;
    using (var sb = new Bitmap(200, 200, PixelFormat.Format32bppArgb)) using (var sg = Graphics.FromImage(sb)) {
      foreach (string k in Render.StampKinds) { var s = new Stroke{Tool=Tool.Stamp, FontSize=40, Text = k == "nummer" ? "#12" : k, Color = Render.StampColor(k)}; s.Pts.Add(new PointF(100,100));
        try { Render.Draw(sg, s, 1); } catch { stOk = false; } }
    }
    Check(stOk && Render.StampKinds.Length == 6 && Render.StampOrder.Length == 6, "Alle zes stempels tekenen (ook zo-zo en nummer 12)");
    // 12. Versies vergelijken
    Check(Updates.IsNewer("1.2.1", "1.2.0") && Updates.IsNewer("v1.3", "1.2.0") && !Updates.IsNewer("1.2.0", "1.2.0") && !Updates.IsNewer("1.1.9", "1.2.0") && !Updates.IsNewer("rommel", "1.2.0"), "Nieuwe versie wordt goed herkend");
    // 13. Punten uit de code-review
    Check(Settings.ParseHotkey("Ctrl+Shift+5", out mods, out vk) && vk == 0x35, "Ctrl+Shift+5 is echt de toets 5");
    var hs = new Settings(); hs.HotkeyDraw = "Ctrl+Shift+P"; Shortcuts.Cfg = hs;
    Check(Shortcuts.Conflict("lijn", "ctrl + shift + p") != null, "Botsing met je eigen wereldwijde sneltoets wordt gemeld");
    Check(Shortcuts.ConflictGlobal("Ctrl+Shift+M") != null && Shortcuts.ConflictGlobal("Ctrl+Alt+F9") == null, "Wereldwijde sneltoets botst met markeerstift");
    var longPen = new Stroke{Tool=Tool.Pen, Width=4}; for (int i = 0; i < 2000; i++) longPen.Pts.Add(new PointF(i, (i % 50)));
    var sw = System.Diagnostics.Stopwatch.StartNew(); int hits = 0; for (int i = 0; i < 2000; i++) if (Render.Hit(longPen, new PointF(5000, 5000 + i), 8)) hits++;
    Check(hits == 0 && sw.ElapsedMilliseconds < 200, "Gum is snel bij lange lijnen ver weg (" + sw.ElapsedMilliseconds + " ms)");
    Check(Render.Hit(longPen, new PointF(1000, 0), 8) && !Render.Hit(longPen, new PointF(1000, 80), 8), "Gum raakt lange penlijn nog wel goed");
    var bad = new Settings(); bad.Width = float.NaN; bad.TextSize = float.PositiveInfinity; bad.Tool = (Tool)99; bad.Clamp();
    Check(!float.IsNaN(bad.Width) && Math.Abs(bad.TextSize - 36) < 0.01 && bad.Tool == Tool.Pen, "Kapotte getallen in instellingen worden hersteld");
    Shortcuts.Cfg = new Settings();

    // 14. Nieuw in 1.2.1: natte inkt (alleen het nieuwste stukje tekenen) geeft precies dezelfde lijn als alles in een keer
    // 1.3.26: ook de kalligrafiepen (3), drukgevoeligheid (4) en krijt met druk (5)
    foreach (int wv in new[]{0, 1, 2, 3, 4, 5}) {
      Tool wt = wv == 1 ? Tool.Marker : wv == 2 ? Tool.Laser : Tool.Pen;
      var rnd = new Random(7);
      var ws = new Stroke{Tool=wt, Color=Color.FromArgb(255, 41, 98, 255), Width=wt == Tool.Marker ? 6 : 5};
      if (wv == 3) ws.Style = Stroke.Callig;
      if (wv == 5) ws.Style = Stroke.Chalk;
      if (wv >= 4) ws.Press = new List<float>();
      PointF cur = new PointF(200, 200); ws.Pts.Add(cur); if (ws.Press != null) ws.Press.Add(0.5f);
      using (var wetBmp = new Bitmap(500, 420, PixelFormat.Format32bppPArgb))
      using (var dryBmp = new Bitmap(500, 420, PixelFormat.Format32bppPArgb)) {
        using (var g = Graphics.FromImage(wetBmp)) {
          Render.Setup(g);
          for (int i = 0; i < 400; i++) {
            int n = ws.Pts.Count;
            RectangleF before = n >= 2 ? Render.SegmentBox(ws.Pts, n - 2) : new RectangleF(ws.Pts[0], SizeF.Empty);
            cur = new PointF(Math.Max(20, Math.Min(480, cur.X + rnd.Next(-14, 15))), Math.Max(20, Math.Min(400, cur.Y + rnd.Next(-14, 15))));
            ws.Pts.Add(cur); if (ws.Press != null) ws.Press.Add((float)rnd.NextDouble());
            RectangleF a = RectangleF.Union(before, Render.SegmentBox(ws.Pts, n - 1));
            if (n >= 2) a = RectangleF.Union(a, Render.SegmentBox(ws.Pts, n - 2));
            float pad = (wt == Tool.Marker ? Render.MarkerWidth(ws.Width) : wt == Tool.Laser ? Render.LaserWidest(ws.Width) : Render.PenWidest(ws)) / 2 + 3;
            a.Inflate(pad, pad);
            Rectangle ai = Rectangle.FromLTRB((int)Math.Floor(a.Left), (int)Math.Floor(a.Top), (int)Math.Ceiling(a.Right), (int)Math.Ceiling(a.Bottom));
            ai.Intersect(new Rectangle(0, 0, 500, 420));
            g.SetClip(ai);
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
            g.FillRectangle(Brushes.Transparent, ai);
            g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
            Render.DrawWet(g, ws, ai);
            g.ResetClip();
          }
        }
        using (var g = Graphics.FromImage(dryBmp)) { Render.Setup(g); Render.Draw(g, ws, 1f); }
        int diff = 0, big = 0, inked = 0;
        for (int y = 0; y < 420; y += 1) for (int x = 0; x < 500; x += 1) {
          Color w1 = wetBmp.GetPixel(x, y), w2 = dryBmp.GetPixel(x, y);
          int d = Math.Max(Math.Abs(w1.A - w2.A), Math.Max(Math.Abs(w1.R - w2.R), Math.Max(Math.Abs(w1.G - w2.G), Math.Abs(w1.B - w2.B))));
          if (w2.A > 0) inked++; if (d > 2) diff++; if (d > 140) big++;
        }
        // Tijdens het schrijven mag een randpixel een fractie anders zijn (mono tekent iets anders dan Windows).
        // Bij loslaten wordt de lijn een keer helemaal getekend ('droog'), dan is hij precies gelijk.
        string wname = wv == 3 ? "Kalligrafie" : wv == 4 ? "Pen met druk" : wv == 5 ? "Krijt met druk" : wt.ToString();
        Check(big == 0 && diff * 200 < inked, "Natte inkt is gelijk aan de hele lijn (" + wname + ", " + diff + " van " + inked + " pixels een fractie anders)");
      }
    }
    // lijnen met druk of kalligrafie zijn helemaal dicht: geen gaatjes waar stukjes overlappen (de draairichting klopt)
    foreach (int hv in new[]{0, 1}) foreach (float hw in new[]{2f, 4f, 8f, 14f}) {
      var hs2 = new Stroke{Tool=Tool.Pen, Color=Color.Black, Width=hw, Press = hv == 0 ? new List<float>() : null, Style = hv == 1 ? Stroke.Callig : 0};
      for (int i = 0; i <= 40; i++) { hs2.Pts.Add(new PointF(20 + i * 9, 50)); if (hs2.Press != null) hs2.Press.Add(0.6f); }
      int holes = 0;
      using (var hb = new Bitmap(420, 100, PixelFormat.Format32bppArgb)) {
        using (var g = Graphics.FromImage(hb)) { Render.Setup(g); Render.Draw(g, hs2, 1f); }
        for (int x = 40; x < 370; x++) if (hb.GetPixel(x, 50).A < 250) holes++;
      }
      Check(holes == 0, "Geen gaatjes in een lijn " + (hv == 0 ? "met druk" : "met de kalligrafiepen") + " (dikte " + hw + ", " + holes + " gaatjes)");
    }
    // 1.4.0: afbeeldingen bewaren, tekenen, raken en terugladen
    {
      using (var src = new Bitmap(40, 30, PixelFormat.Format32bppArgb)) {
        using (var g = Graphics.FromImage(src)) g.Clear(Color.FromArgb(255, 10, 200, 30));
        string id = ImageStore.Save(src);
        var im = new Stroke{Tool=Tool.Image, Text=id, Width=1, Color=Color.Black};
        im.Pts.Add(new PointF(10, 10)); im.Pts.Add(new PointF(90, 70));
        RectangleF ib = Render.Bounds(im);
        Check(Math.Abs(ib.Width - 80) < 0.5f && Math.Abs(ib.Height - 60) < 0.5f && Render.Hit(im, new PointF(50, 40), 2) && !Render.Hit(im, new PointF(150, 40), 2), "Afbeelding: omtrek en raken kloppen");
        using (var b = new Bitmap(120, 100, PixelFormat.Format32bppArgb)) {
          using (var g = Graphics.FromImage(b)) { Render.Setup(g); Render.Draw(g, im, 1f); }
          Color c = b.GetPixel(50, 40);
          Check(c.G > 150 && c.R < 60 && b.GetPixel(110, 90).A == 0, "Afbeelding wordt getekend in zijn vlak (" + c + ")");
        }
        if (Environment.OSVersion.Platform == PlatformID.Win32NT) {   // rechtstreeks kopieren gebruikt Windows zelf
          int bw = 120, bh = 100;
          IntPtr buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(bw * bh * 4);
          try {
            for (int i = 0; i < bw * bh; i++) System.Runtime.InteropServices.Marshal.WriteInt32(buf, i * 4, 0);
            bool ok = Render.BlitOpaqueImage(im, buf, bw * 4, bw, bh, new Rectangle(0, 0, 60, 100));
            int inside = System.Runtime.InteropServices.Marshal.ReadInt32(buf, (40 * bw + 50) * 4), cut = System.Runtime.InteropServices.Marshal.ReadInt32(buf, (40 * bw + 70) * 4);
            Check(ok && ((inside >> 24) & 0xFF) == 255 && ((inside >> 8) & 0xFF) > 150 && cut == 0, "Dekkende afbeelding wordt rechtstreeks gekopieerd, alleen binnen het stuk dat ververst wordt");
          } finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
        }
        if (Environment.OSVersion.Platform == PlatformID.Win32NT) {   // snel vergroten met Windows: kleur en dekking blijven goed, alleen binnen het stuk
          using (var red = new Bitmap(10, 10, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(red)) g.Clear(Color.FromArgb(255, 220, 20, 20));
            var q = Render.QuickStretch.From(red);
            IntPtr dc = W.CreateCompatibleDC(IntPtr.Zero);
            var bi = new W.BITMAPINFOHEADER(); bi.biSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(W.BITMAPINFOHEADER));
            bi.biWidth = 80; bi.biHeight = -60; bi.biPlanes = 1; bi.biBitCount = 32;
            IntPtr px; IntPtr hb = W.CreateDIBSection(dc, ref bi, 0, out px, IntPtr.Zero, 0); IntPtr oldSel = W.SelectObject(dc, hb);
            try {
              bool ok = q != null && q.Draw(dc, new Rectangle(10, 10, 40, 40), new Rectangle(0, 0, 30, 60));
              int inside = System.Runtime.InteropServices.Marshal.ReadInt32(px, (20 * 80 + 20) * 4), cut = System.Runtime.InteropServices.Marshal.ReadInt32(px, (20 * 80 + 40) * 4);
              Check(ok && ((inside >> 24) & 0xFF) == 255 && ((inside >> 16) & 0xFF) > 200 && cut == 0, "Snel vergroten houdt kleur en dekking, en blijft binnen het stuk (" + inside.ToString("X8") + ")");
            } finally { W.SelectObject(dc, oldSel); W.DeleteObject(hb); W.DeleteDC(dc); if (q != null) q.Dispose(); }
          }
        }
        string iPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_afbeelding.dat");
        StrokeStore.Save(new List<Stroke>{im}, iPath); var il = StrokeStore.Load(iPath);
        Check(il.Count == 1 && il[0].Tool == Tool.Image && il[0].Text == id && ImageStore.Get(id) != null, "Afbeelding blijft bewaard en laadt weer");
        Check(ImageStore.Get("../../geheim") == null && ImageStore.Get("bestaatniet123") == null, "Rare afbeeldingsnamen geven niets terug (geen bestanden buiten de map)");
      }
    }
    // markeerstift met een platte punt: opzij breed, op en neer dun (alleen op Windows: daar werkt de schuine pen van .NET echt)
    if (Environment.OSVersion.Platform == PlatformID.Win32NT) {
      var mh = new Stroke{Tool=Tool.Marker, Color=Color.Red, Width=4, Style=Stroke.FlatMarker};   // hoogte 4*3+8 = 20, punt 4.8 breed
      mh.Pts.Add(new PointF(20, 50)); mh.Pts.Add(new PointF(180, 50));
      var mv = new Stroke{Tool=Tool.Marker, Color=Color.Red, Width=4, Style=Stroke.FlatMarker};
      mv.Pts.Add(new PointF(250, 20)); mv.Pts.Add(new PointF(250, 180));
      using (var bm = new Bitmap(300, 200, PixelFormat.Format32bppArgb)) {
        using (var g = Graphics.FromImage(bm)) { Render.Setup(g); Render.Draw(g, mh, 1f); Render.Draw(g, mv, 1f); }
        bool wide = bm.GetPixel(100, 58).A > 50 && bm.GetPixel(100, 63).A == 0;      // opzij: 20 hoog
        bool thin = bm.GetPixel(250, 100).A > 50 && bm.GetPixel(256, 100).A == 0;    // op en neer: maar 5 breed
        bool square = bm.GetPixel(21, 58).A > 50 && bm.GetPixel(13, 50).A == 0;      // recht eindje: niets voorbij het begin
        Check(wide && thin && square, "Markeerstift heeft een platte punt: opzij breed, op en neer dun, rechte eindjes");
      }
    }
        // gum die alleen wegveegt wat hij raakt: een lijn doorknippen, en gaatjes in vormen (bewaard, meeverplaatst, niet getekend)
    {
      var ln = new Stroke{Tool=Tool.Pen, Color=Color.Black, Width=4};
      ln.Pts.Add(new PointF(0, 100)); ln.Pts.Add(new PointF(300, 100));
      var parts = Render.CutStroke(ln, new PointF(150, 100), 20);
      bool cutOk = parts.Count == 2 && parts[0].Pts[parts[0].Pts.Count - 1].X < 130 && parts[1].Pts[0].X > 170 && parts[0].Pts[0].X == 0 && parts[1].Pts[parts[1].Pts.Count - 1].X == 300;
      Check(cutOk, "Gum knipt een lijn in twee stukken, het midden is weg (" + parts.Count + " stukken)");
      Check(Render.CutStroke(ln, new PointF(300, 100), 20).Count == 1 && Render.CutStroke(ln, new PointF(150, 400), 20).Count == 1, "Gum aan het eind laat een stuk over, ernaast blijft de lijn heel");
      var lp = new Stroke{Tool=Tool.Pen, Color=Color.Black, Width=4, Press=new List<float>{0.2f, 0.9f}};
      lp.Pts.Add(new PointF(0, 0)); lp.Pts.Add(new PointF(200, 0));
      var pp = Render.CutStroke(lp, new PointF(100, 0), 10);
      Check(pp.Count == 2 && pp[0].Press != null && pp[0].Press.Count == pp[0].Pts.Count && pp[1].Press.Count == pp[1].Pts.Count, "Doorgeknipte lijn houdt zijn drukgevoeligheid per punt");
      var bar = new Stroke{Tool=Tool.Line, Color=Color.FromArgb(255, 200, 0, 0), Width=20};
      bar.Pts.Add(new PointF(10, 50)); bar.Pts.Add(new PointF(190, 50));
      bar.Holes = new List<RectangleF>{ new RectangleF(85, 25, 30, 50) };
      Check(!Render.Hit(bar, new PointF(100, 50), 1) && Render.Hit(bar, new PointF(40, 50), 1), "Een weggegumd stukje telt niet meer mee bij aanklikken");
      using (var bb = new Bitmap(200, 100, PixelFormat.Format32bppArgb)) {
        using (var g = Graphics.FromImage(bb)) { Render.Setup(g); Render.Draw(g, bar, 1f); }
        Check(bb.GetPixel(100, 50).A == 0 && bb.GetPixel(40, 50).A > 200, "Een weggegumd stukje wordt niet getekend, de rest wel");
      }
      var bcl = bar.Clone(); Render.Move(bcl, 10, 0);
      Check(bcl.Holes[0].X == 95 && bar.Holes[0].X == 85, "Gaatje schuift mee met de vorm, en een kopie is los van het origineel");
      string hPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_gaatjes.dat");
      StrokeStore.Save(new List<Stroke>{bar}, hPath); var hl = StrokeStore.Load(hPath);
      Check(hl.Count == 1 && hl[0].Holes != null && hl[0].Holes.Count == 1 && Math.Abs(hl[0].Holes[0].Width - 30) < 0.2f, "Weggegumde stukjes blijven bewaard");
    }
        // drukgevoeligheid en kalligrafie blijven bewaard (en oude bestanden zonder druk laden gewoon)
    {
      var ps = new Stroke{Tool=Tool.Pen, Color=Color.Black, Width=4, Style=Stroke.Callig, Press=new List<float>{0.2f, 0.9f, 0.55f}};
      ps.Pts.Add(new PointF(1, 2)); ps.Pts.Add(new PointF(30, 40)); ps.Pts.Add(new PointF(60, 10));
      string pPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_druk.dat");
      StrokeStore.Save(new List<Stroke>{ps}, pPath); var pl = StrokeStore.Load(pPath);
      Check(pl.Count == 1 && pl[0].Style == Stroke.Callig && pl[0].Press != null && pl[0].Press.Count == 3 && Math.Abs(pl[0].Press[1] - 0.9f) < 0.01f, "Kalligrafie en drukgevoeligheid blijven bewaard");
      var pc = ps.Clone(); pc.Press[0] = 1f; Check(Math.Abs(ps.Press[0] - 0.2f) < 0.001f, "Kopie van een lijn met druk is los van het origineel");
    }
    var bs = new Stroke{Tool=Tool.Text, Text="Hallo", FontSize=30}; bs.Pts.Add(new PointF(10, 10));
    RectangleF bb1 = Render.Bounds(bs); Render.Move(bs, 50, 0); RectangleF bb2 = Render.Bounds(bs);
    Check(Math.Abs(bb2.X - bb1.X - 50) < 0.01, "Onthouden omtrek gaat mee als je iets verplaatst");
    bs.Text = "Hallo allemaal, dit is langer"; Check(Render.Bounds(bs).Width > bb2.Width + 20, "Onthouden omtrek gaat mee als de tekst verandert");
    using (var p0 = new System.Drawing.Drawing2D.GraphicsPath()) {
      p0.AddLine(3.1f, 5.2f, 20.7f, 5.2f);
      using (var sp = Icons.Snapped(p0, 1f, 0, 0, 2)) { PointF[] q = sp.PathPoints; Check(q[0].X == 3 && q[0].Y == 5 && q[1].X == 21, "Icoontjes staan op hele pixels (lijn van 2 pixels)"); }
      using (var sp = Icons.Snapped(p0, 1f, 0, 0, 1)) { PointF[] q = sp.PathPoints; Check(q[0].X == 3.5f && q[0].Y == 5.5f, "Icoontjes staan op hele pixels (lijn van 1 pixel)"); }
    }
    Check(Icons.DeviceStroke(2, 20 / 24f) == 2 && Icons.DeviceStroke(2, 30 / 24f) == 3 && Icons.DeviceStroke(2, 16 / 24f) == 1, "Lijndikte van icoontjes in hele pixels");

    // 15d. Bijwerken: het antwoord van GitHub goed lezen (installer en controlecode), en nooit een vreemde link
    {
      string gh = "{\"html_url\":\"https://github.com/ridaabouhayan-hue/nexuspen/releases/tag/v1.3.1\",\"tag_name\":\"v1.3.1\",\"name\":\"NexusPen 1.3.1\",\"assets\":[{\"url\":\"https://api.github.com/repos/ridaabouhayan-hue/nexuspen/releases/assets/719390116\",\"id\":719390116,\"name\":\"NexusPen-Setup.exe\",\"label\":\"\",\"uploader\":{\"login\":\"github-actions[bot]\",\"following_url\":\"https://api.github.com/users/github-actions%5Bbot%5D/following{/other_user}\"},\"content_type\":\"application/x-msdos-program\",\"state\":\"uploaded\",\"size\":2522825,\"digest\":\"sha256:3d6c2d48a90f964b7efce6742415f081c3038b93cf701687780db16003ef81f2\",\"browser_download_url\":\"https://github.com/ridaabouhayan-hue/nexuspen/releases/download/v1.3.1/NexusPen-Setup.exe\"},{\"url\":\"https://api.github.com/repos/ridaabouhayan-hue/nexuspen/releases/assets/719390115\",\"id\":719390115,\"name\":\"NexusPen.exe\",\"label\":\"\",\"uploader\":{\"login\":\"github-actions[bot]\",\"following_url\":\"https://api.github.com/users/github-actions%5Bbot%5D/following{/other_user}\"},\"content_type\":\"application/x-msdos-program\",\"state\":\"uploaded\",\"size\":1242624,\"digest\":\"sha256:08c4ab86c90a0b06e135cc14feac1ff20659983c054da8d7d4f1aa4ca7f0b124\",\"browser_download_url\":\"https://github.com/ridaabouhayan-hue/nexuspen/releases/download/v1.3.1/NexusPen.exe\"}]}";
      var ui = Updates.Parse(gh);
      Check(ui != null && ui.Version == "1.3.1" && ui.Sha256 != null && ui.Sha256.Length == 64 && ui.SetupUrl != null && ui.SetupUrl.EndsWith("/v1.3.1/NexusPen-Setup.exe"), "Bijwerken: installer en controlecode uit het GitHub-antwoord");
      var ubad = Updates.Parse(gh.Replace("https://github.com/ridaabouhayan-hue/nexuspen/releases/download/", "https://example.com/x/"));
      Check(ubad != null && ubad.SetupUrl == null, "Bijwerken: een download van een andere plek wordt nooit gebruikt");
      System.IO.Directory.CreateDirectory(StrokeStore.Dir);
      Updates.WriteFlag(Program.Version); int f1 = Updates.ReadFlag();
      Updates.WriteFlag("0.0.1"); int f2 = Updates.ReadFlag();
      Check(f1 == 1 && f2 == -1 && Updates.ReadFlag() == 0, "Na bijwerken: gelukt, niet gelukt of niets, en het vlagbestand wordt opgeruimd");
      // de testversie: eigen plek, nummer in de naam, en nooit door elkaar met de gewone versie
      string gt = "{\"html_url\":\"https://github.com/ridaabouhayan-hue/nexuspen/releases/tag/test\",\"tag_name\":\"test\",\"name\":\"NexusPen Test 1.22.0.57\",\"assets\":[{\"name\":\"NexusPen-Test-Setup.exe\",\"digest\":\"sha256:" + new string('b', 64) + "\",\"browser_download_url\":\"https://github.com/ridaabouhayan-hue/nexuspen/releases/download/test/NexusPen-Test-Setup.exe\"}]}";
      var ut = Updates.Parse(gt, true); var ux = Updates.Parse(gh, true);
      Check(ut != null && ut.Version == "1.22.0.57" && ut.SetupUrl != null && ut.Sha256 == new string('b', 64) && ut.PageUrl.EndsWith("/tag/test") && Updates.Parse(gt, false) == null && (ux == null || ux.SetupUrl == null), "Testversie: eigen nieuwe versies");
      Check(Updates.IsNewer("1.22.0.58", "1.22.0.57") && Updates.IsNewer("1.23.0.60", "1.22.0.99") && !Updates.IsNewer("1.22.0.57", "1.22.0.57"), "Testversie: nummers vergelijken");
      Check(Updates.LoginPage == "https://github.com/login?return_to=%2Fridaabouhayan-hue%2Fnexuspen%2Freleases%2Flatest", "Op privé: inloggen en dan naar de downloadpagina");
      Check(!Updates.IsHidden(null) && !Updates.IsHidden(new System.Net.WebException("geen internet", System.Net.WebExceptionStatus.NameResolutionFailure)), "Geen internet is iets anders dan privé");
      Check(!App.Test && App.Full == "NexusPen " + Program.Version && App.Folder.EndsWith("NexusPen"), "De gewone versie heet gewoon NexusPen");
      Check(Updates.IsNewer("1.3.2", "1.3.1") && !Updates.IsNewer("1.3.1", "1.3.1") && !Updates.IsNewer("1.2.9", "1.3.0"), "Versienummers vergelijken");
    }

    // 15g. Rand om lijnen en vormen
    {
      Stroke rLn = new Stroke(); rLn.Tool = Tool.Line; rLn.Width = 6; rLn.Color = Color.Red; rLn.Pts.Add(new PointF(10, 10)); rLn.Pts.Add(new PointF(100, 10));
      RectangleF rPlain = Render.Bounds(rLn);
      Stroke rLo = rLn.Clone(); rLo.Outline = true; rLo.OutlineWidth = 1; rLo.OutlineColor = 0;
      RectangleF rWith = Render.Bounds(rLo);
      Stroke rMk = new Stroke(); rMk.Tool = Tool.Marker; rMk.Width = 6; rMk.Outline = true; rMk.Pts.Add(new PointF(0, 0));
      bool rDrew = true;
      try { using (Bitmap rBb = new Bitmap(120, 40)) using (Graphics rGg = Graphics.FromImage(rBb)) Render.Draw(rGg, rLo, 1f); } catch { rDrew = false; }
      Check(rWith.Height > rPlain.Height && Render.OutlineWidth(rMk) == 0 && Render.CanOutline(Tool.Pen) && !Render.CanOutline(Tool.Laser) && rDrew,
        "Rand om een lijn: tekent, en de omtrek groeit mee; markeerstift en laser krijgen geen rand");
    }

    // 15h. Timergeluiden zitten in het programma
    Check(TimerSound.AllPresent() && TimerSound.Names.Length == 5, "De vijf timergeluiden zitten in het programma");

    // 15f. Timer: zelf een tijd typen
    {
      int tTs; bool tA = TimerForm.TryParseTime("5", out tTs) && tTs == 300;
      bool tB = TimerForm.TryParseTime("5:30", out tTs) && tTs == 330;
      bool tC = TimerForm.TryParseTime("1.05", out tTs) && tTs == 65;
      bool tD = TimerForm.TryParseTime("90s", out tTs) && tTs == 90;
      bool tE = !TimerForm.TryParseTime("abc", out tTs) && !TimerForm.TryParseTime("5:75", out tTs) && !TimerForm.TryParseTime("0", out tTs) && !TimerForm.TryParseTime("5:-3", out tTs) && !TimerForm.TryParseTime("-2", out tTs);
      Check(tA && tB && tC && tD && tE, "Timer: 5, 5:30, 1.05 en 90s worden goed gelezen, onzin niet");
    }

    // 15e. Wat is er nieuw: bovenaan staat deze versie, en elk icoontje bestaat
    {
      bool iconsOk = true;
      foreach (var cv in Changelog.All) foreach (var ln in cv.Lines) if (!IconData.All.ContainsKey(ln[0])) iconsOk = false;
      Check(Changelog.All.Length > 0 && Changelog.All[0].Number == Program.Version && iconsOk, "Wat is er nieuw: deze versie staat bovenaan en alle icoontjes bestaan");
    }

    // 15c. Instellingen exporteren en importeren: alleen echte NexusPen-bestanden
    {
      string ex = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np-export-test.nexuspen");
      string junk = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np-export-junk.ini");
      System.IO.File.WriteAllText(junk, "[.ShellClassInfo]\nIconResource=x\n");
      bool saved = new Settings().TrySave(ex);
      Check(saved && Settings.LooksLikeSettings(ex) && !Settings.LooksLikeSettings(junk), "Importeren accepteert alleen echte NexusPen-instellingen");
      try { System.IO.File.Delete(ex); System.IO.File.Delete(junk); } catch { }
    }

    // 15b. Woorden slepen in een tekst (zoals in Word)
    {
      var ms = new Stroke{Tool=Tool.Text, Text="ik ga snel naar huis", FontSize=30}; ms.Pts.Add(new PointF(0, 0));
      var me = new TextEditor(ms, 0);
      me.SelectWordAt(7);                                    // "snel"
      bool moved = me.MoveSelectionTo(ms.Text.Length, false);
      Check(moved && ms.Text == "ik ga  naar huissnel" && me.Selected == "snel", "Geselecteerde woorden naar het einde slepen (" + ms.Text + ")");
      me.Undo();
      Check(ms.Text == "ik ga snel naar huis", "Woorden slepen is ongedaan te maken");
      me.SelectWordAt(7);
      Check(!me.MoveSelectionTo(8, false) && ms.Text == "ik ga snel naar huis", "Loslaten in de selectie zelf doet niets");
      me.MoveSelectionTo(0, true);
      Check(ms.Text == "snelik ga snel naar huis", "Met Ctrl slepen maakt een kopie");
    }

    // 15. Teksteditor: pijltjes, selectie, woorden, ongedaan maken
    {
      var ts = new Stroke{Tool=Tool.Text, Text="", FontSize=30, FontName="Andika"}; ts.Pts.Add(new PointF(100, 100));
      var ed = new TextEditor(ts, 0);
      foreach (char ch in "Ik ga met de trein") ed.Insert(ch.ToString());
      ed.Left(true, false); ed.Left(true, false);            // voor "de"
      ed.Insert("niet ");
      Check(ts.Text == "Ik ga met niet de trein", "Tekst invoegen midden in de zin met Ctrl+pijltje (" + ts.Text + ")");
      ed.End(false, false); ed.Left(true, true);              // "trein" selecteren
      Check(ed.Selected == "trein", "Shift+Ctrl+pijltje selecteert een woord");
      ed.Insert("bus");
      Check(ts.Text == "Ik ga met niet de bus", "Typen vervangt de selectie");
      ed.Backspace(true);
      Check(ts.Text == "Ik ga met niet de ", "Ctrl+Backspace wist een woord");
      ed.Undo();
      Check(ts.Text == "Ik ga met niet de bus", "Ongedaan maken binnen de tekst");
      {
        Stroke wt = new Stroke(); wt.Tool = Tool.Text; wt.Text = ""; wt.FontSize = 30; wt.Pts.Add(new PointF(10, 10));
        TextEditor we = new TextEditor(wt, 0);
        foreach (char ch in "ik ga") we.Insert(ch.ToString());
        we.Undo();
        Check(wt.Text == "ik", "Ctrl+Z tijdens typen haalt een woord weg, niet de hele zin (" + wt.Text + ")");
        we.Undo(); we.Undo();
        Check(!we.Undo() && wt.Text == "", "Daarna is er niets meer terug te zetten in de tekst (dan gaat Ctrl+Z verder terug)");
      }
      ed.Home(false, false); ed.Insert("\n"); ed.Home(true, false); ed.Insert("Regel 1");
      using (var tlay = new TextLayout(ts)) {
        Check(tlay.Lines.Length == 2, "Twee regels na Enter");
        ed.End(true, false); ed.Vertical(-1, false, tlay);
        int tline, tcol; tlay.ToLineCol(ed.Caret, out tline, out tcol);
        Check(tline == 0, "Pijltje omhoog gaat naar de regel erboven");
        int tidx = tlay.ToIndex(1, 3); RectangleF tcr = tlay.CaretRect(tidx, 2);
        Check(tlay.Hit(new PointF(tcr.X + 1, tcr.Y + tcr.Height / 2)) == tidx, "Klikken met de muis zet het streepje op de goede letter");
      }
      ed.SelectWordAt(2);
      Check(ed.Selected == "Regel", "Dubbelklik selecteert het woord");
    }

    // gum Stukje: een rechthoek of cirkel wordt een penlijn op dezelfde plek; tekst kan niet doorgeknipt worden
    {
      Stroke rr = new Stroke(); rr.Tool = Tool.Rect; rr.Width = 4; rr.Color = System.Drawing.Color.Blue; rr.Pts.Add(new PointF(10, 10)); rr.Pts.Add(new PointF(110, 60));
      Stroke pl = Render.AsPenLine(rr);
      bool around = pl.Tool == Tool.Pen && pl.Pts.Count > 40 && pl.Pts[0] == new PointF(10, 10) && pl.Pts[pl.Pts.Count - 1] == new PointF(10, 10) && pl.Pts.Contains(new PointF(110, 60));
      Check(around && rr.Tool == Tool.Rect, "Gum stukje: een rechthoek wordt een penlijn langs dezelfde rand");
      Stroke el = new Stroke(); el.Tool = Tool.Ellipse; el.Width = 4; el.Pts.Add(new PointF(0, 0)); el.Pts.Add(new PointF(200, 100));
      Stroke ep = Render.AsPenLine(el); bool onEdge = true;
      foreach (PointF q in ep.Pts) { double v = Math.Pow((q.X - 100) / 100.0, 2) + Math.Pow((q.Y - 50) / 50.0, 2); if (Math.Abs(v - 1) > 0.01) onEdge = false; }
      Check(onEdge && Render.CutStroke(ep, new PointF(200, 50), 6).Count == 1, "Gum stukje: een cirkel wordt een penlijn en is door te knippen");
      Stroke tx = new Stroke(); tx.Tool = Tool.Text; tx.Text = "a"; tx.Pts.Add(new PointF(0, 0));
      Stroke arw = new Stroke(); arw.Tool = Tool.Arrow; arw.Pts.Add(new PointF(0, 0)); arw.Pts.Add(new PointF(50, 0));
      Check(!Render.CanCut(tx) && !Render.CanCut(arw) && Render.CanCut(rr) && Render.CanCut(el), "Gum stukje: tekst en pijlen gaan in een keer weg");
    }

    // verpixelen: blokjes zijn binnen een blokje overal dezelfde kleur, wazig is zacht, en de tekst is weg
    using (var src = new System.Drawing.Bitmap(280, 140)) {
      using (var g = System.Drawing.Graphics.FromImage(src)) {
        g.Clear(System.Drawing.Color.White);
        for (int i = 0; i < 280; i += 4) g.FillRectangle(i % 8 == 0 ? System.Drawing.Brushes.Black : System.Drawing.Brushes.Red, i, 0, 2, 140);
      }
      using (var bl = Overlay.Pixelate(src, false))
      using (var wz = Overlay.Pixelate(src, true)) {
        Check(bl.Width == 280 && bl.Height == 140 && wz.Width == 280, "Verpixelen houdt dezelfde maat");
        bool same = bl.GetPixel(22, 22) == bl.GetPixel(25, 25) && bl.GetPixel(41, 61) == bl.GetPixel(43, 64);
        Check(same, "Blokjes: binnen een blokje overal dezelfde kleur");
        bool noStripes = true;
        for (int x = 20; x < 260; x++) { var c = bl.GetPixel(x, 70); if (c.R < 30 && c.G < 30) noStripes = false; }
        Check(noStripes, "Blokjes: de dunne zwarte streepjes zijn niet meer te zien");
        int diff = 0; for (int x = 20; x < 260; x += 3) if (bl.GetPixel(x, 70) != wz.GetPixel(x, 70)) diff++;
        Check(diff > 10, "Wazig ziet er anders uit dan blokjes");
      }
    }

    // Glas: het venster zelf telt niet mee; links rood en rechts blauw eromheen, dan ook in het glas links rood en rechts blauw
    {
      Rectangle win = new Rectangle(300, 200, 400, 50);
      Glas.CaptureForTest = delegate(Rectangle r) {
        Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        for (int y = 0; y < r.Height; y++) for (int x = 0; x < r.Width; x++) {
          Point p = new Point(r.X + x, r.Y + y);
          b.SetPixel(x, y, win.Contains(p) ? Color.Lime : (p.X < 500 ? Color.Red : Color.Blue));   // het venster zelf: groen (mag niet te zien zijn)
        }
        return b;
      };
      try {
        using (Bitmap f = Glas.Frosted(win, 12, 1f, null)) {
          Color l = f.GetPixel(30, 25), m = f.GetPixel(200, 25), rr = f.GetPixel(370, 25);
          Check(f.Width == 400 && f.Height == 50, "Glas: zo groot als het venster");
          Check(l.R > 150 && l.B < 100 && rr.B > 150 && rr.R < 100, "Glas: links de kleur van links, rechts van rechts (" + l + " " + rr + ")");
          Check(l.G < 60 && m.G < 60 && rr.G < 60, "Glas: het venster zelf staat er niet in");
        }
        using (Bitmap d = Glas.Backdrop(1, 3, win, 1f, null, true, null)) {
          Check(d.Width == 400 && d.Height == 50, "Glas echt: zo groot als het venster");
        }
      } finally { Glas.CaptureForTest = null; }
    }

    // Veilig wegschrijven: na stroomuitval (bestand vol nullen) komt de vorige versie terug
    {
      string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "np_veilig_" + Guid.NewGuid().ToString("N"));
      System.IO.Directory.CreateDirectory(dir);
      string f = System.IO.Path.Combine(dir, "x.ini");
      SafeFile.Write(f, "# NexusPen\r\nA=1\r\n", true);
      SafeFile.Write(f, "# NexusPen\r\nA=2\r\n", true);
      Check(SafeFile.ReadLines(f)[1] == "A=2", "Veilig bewaren: de nieuwste versie");
      System.IO.File.WriteAllBytes(f, new byte[64]);   // zoals na stroomuitval
      Check(SafeFile.ReadLines(f).Length > 1 && SafeFile.ReadLines(f)[1] == "A=1", "Kapot bestand: de vorige versie wordt gelezen");
      System.IO.File.WriteAllText(f, "");
      Check(SafeFile.ReadLines(f)[1] == "A=1", "Leeg bestand: de vorige versie wordt gelezen");
      try { System.IO.Directory.Delete(dir, true); } catch { }
    }

    // Weggegumde gaatjes gaan mee naar een ander scherm (zoals de punten)
    {
      Stroke h = new Stroke(); h.Tool = Tool.Pen; h.Pts.Add(new PointF(100, 100)); h.Holes = new List<RectangleF> { new RectangleF(90, 90, 20, 20) };
      Render.MapHoles(h, -50, -50, 2f, 10, 20);
      Check(Math.Abs(h.Holes[0].X - 90) < 0.01 && Math.Abs(h.Holes[0].Y - 100) < 0.01 && Math.Abs(h.Holes[0].Width - 40) < 0.01, "Gaatjes mee bij een ander scherm: " + h.Holes[0]);
    }

    Console.WriteLine(fails == 0 ? "\nALLE TESTS GESLAAGD" : "\n" + fails + " TEST(S) MISLUKT");
    return fails;
  }
}}
