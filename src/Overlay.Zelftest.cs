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
    // Deel van de tekenlaag (Overlay). Zelfde klasse, opgesplitst per onderwerp zodat elk bestand overzichtelijk blijft.
    partial class Overlay
    {
        // Voor de automatische test op GitHub: alles een keer openen, plaatjes maken en weer netjes sluiten
        public void RunSelfTest()
        {
            Cfg.Language = "nl"; L.Set("nl");   // de schermafbeeldingen van de test in het Nederlands (Rida kijkt mee)
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            int step = 0;
            string shots = Path.Combine(Environment.CurrentDirectory, Path.Combine("out", "schermen"));
            try { Directory.CreateDirectory(shots); } catch { }
            Action<Control, string> snap = delegate(Control c, string name)
            {
                try
                {
                    if (c == null || !c.Visible || c.Width <= 0) return;
                    BarForm bf = c as BarForm;
                    if (bf != null)
                    {
                        // zo ziet het venster er echt uit, met zachte hoeken, op een grijze achtergrond
                        using (Bitmap img = bf.RenderBitmap())
                        using (Bitmap b = new Bitmap(img.Width + 24, img.Height + 24, PixelFormat.Format32bppArgb))
                        {
                            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(200, 200, 204)); g.DrawImage(img, new Rectangle(12, 12, img.Width, img.Height)); }
                            b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png);
                        }
                        return;
                    }
                    using (Bitmap b = new Bitmap(c.Width, c.Height))
                    {
                        c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height));
                        b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png);
                    }
                }
                catch (Exception ex) { Log.Error("Zelftest plaatje " + name, ex); }
            };
            Action<string> screen = delegate(string name)
            {
                try
                {
                    Rectangle r = Screen.PrimaryScreen.Bounds;
                    using (Bitmap b = new Bitmap(r.Width, r.Height))
                    {
                        using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                        b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png);
                    }
                }
                catch (Exception ex) { Log.Error("Zelftest scherm " + name, ex); }
            };
            string[] pagesToShow = SettingsForm.PageIds;
            makerBefore = Cfg.MakerView;
            Cfg.MakerView = true;   // ook de pagina Gebruik op de foto (klanten zien die niet: zie 14-over-klant)
            int pageStep = 0;
            t.Interval = 500;
            bool inStep = false;
            t.Tick += delegate
            {
                // een stap die zelf even wacht (DoEvents) mag niet al de volgende stap starten
                if (inStep) return;
                inStep = true;
                try
                {
                    switch (step++)
                    {
                        case 0:
                            screen("00-start");   // zo staat de balk er echt bij het opstarten
                            snap(toolbar, "01-werkbalk"); SetTool(Tool.Pen);
                            try
                            {
                                List<string> rep = Fonts.Report();
                                using (Bitmap b = new Bitmap(900, 40 + rep.Count * 22 + 5 * 50))
                                using (Graphics g = Graphics.FromImage(b))
                                using (Font f = new Font("Segoe UI", 12, GraphicsUnit.Pixel))
                                {
                                    g.Clear(Color.White);
                                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                                    float yy = 10;
                                    foreach (string line in rep) { g.DrawString(line, f, Brushes.Black, 10, yy); yy += 22; }
                                    foreach (string n in new string[] { "Andika", "Atkinson Hyperlegible", "Lexend", "Nunito", "Patrick Hand" })
                                    {
                                        using (Font ff = Fonts.Make(n, 30, FontStyle.Bold)) g.DrawString(n + ": Ik ga met de trein. (" + ff.Name + ", " + ff.Style + ")", ff, Brushes.Black, 10, yy);
                                        yy += 50;
                                    }
                                    b.Save(Path.Combine(shots, "00-lettertypes.png"), ImageFormat.Png);
                                }
                            }
                            catch (Exception ex) { Log.Error("Zelftest lettertypes", ex); }
                            break;
                        case 1:
                            {
                                MenuPopup mm = new MenuPopup(this);
                                mm.AddCheck(L.T("Rond"), true, null); mm.AddCheck(L.T("Rechthoek (om te lezen)"), false, delegate { });
                                mm.AddSeparator(); mm.Add(L.T("Verbergen uit de balk"), delegate { }); mm.Add(L.T("Werkbalk aanpassen..."), delegate { });
                                mm.ShowAt(new Point(400, 300)); snap(mm, "02-menu"); mm.Close();
                            }
                            toolbar.OpenForTest("kleur"); break;
                        case 2: toolbar.SnapPopupsForTest(snap, "02-kleur"); toolbar.OpenForTest("stempel"); break;
                        case 3: toolbar.SnapPopupsForTest(snap, "03-stempel"); toolbar.OpenForTest("bord"); break;
                        case 4: toolbar.SnapPopupsForTest(snap, "04-bord"); toolbar.ClosePopups(); Cfg.BoardBg = 1; SetBoard(Board.White); break;
                        case 5: screen("05-whiteboard"); NewPage(); PrevPage(); SetBoard(Board.Black); break;
                        case 6: screen("06-krijtbord"); SetBoard(Board.None); SetTool(Tool.Focus); break;
                        case 7: SetTool(Tool.Select); Cfg.Vertical = true; ApplySettings(); break;
                        case 8: snap(toolbar, "07-werkbalk-staand"); Cfg.Vertical = false; Cfg.ShortenAt = 8; ApplySettings(); break;
                        case 9: snap(toolbar, "08-werkbalk-ingekort"); Cfg.ShortenAt = 0; ApplySettings(); CollapseAll(); break;
                        case 10: screen("09-ingeklapt"); ExpandAll(); SetTool(Tool.Mouse); break;
                        case 11: PerfTestDraw(); break;
                        case 12: screen("13-natte-inkt"); PerfTestRelease(); break;
                        case 13: screen("14-droge-inkt"); PerfTestErase(); break;
                        case 14: PerfTestReport(shots); break;
                        case 15: TypeTest(); break;
                        case 16: screen("16-tekst-typen"); TypingKey(new KeyEventArgs(Keys.Escape)); break;
                        case 17:
                            screen("17-tekst-klaar");
                            {
                                // Ctrl+Z en Ctrl+Y met het toetsenbord
                                int before = strokes.Count;
                                OnKeyDown(new KeyEventArgs(Keys.Control | Keys.Z));
                                int afterUndo = strokes.Count;
                                OnKeyDown(new KeyEventArgs(Keys.Control | Keys.Y));
                                int afterRedo = strokes.Count;
                                string r = "Ctrl+Z en Ctrl+Y: " + before + " > " + afterUndo + " > " + afterRedo;
                                Console.WriteLine(r); Log.Info("Zelftest. " + r);
                                if (!(afterUndo == before - 1 && afterRedo == before)) { Program.SelfTestErrors++; Console.Error.WriteLine("Ongedaan maken of opnieuw werkt niet: " + r); }
                            }
                            strokes.Clear(); undo.Clear(); redo.Clear(); Rebuild(); SetTool(Tool.Mouse);
                            // afbeelding plakken: komt onder de inkt, is geselecteerd, en de gum laat hem staan
                            {
                                Tool keepTool = CurrentTool; bool keepDraw = DrawMode;   // daarna alles terug zoals het was (de volgende tests rekenen erop)
                                List<List<Stroke>> keepUndo = new List<List<Stroke>>(undo), keepRedo = new List<List<Stroke>>(redo);
                                Stroke ink = new Stroke(); ink.Tool = Tool.Pen; ink.Color = Color.Red; ink.Width = 6; ink.Pts.Add(new PointF(200, 200)); ink.Pts.Add(new PointF(260, 230));
                                strokes.Add(ink);
                                Stroke img;
                                using (Bitmap bmp = new Bitmap(300, 200)) { using (Graphics g = Graphics.FromImage(bmp)) g.Clear(Color.SteelBlue); img = AddImage(bmp, "zelftest"); }
                                int iImg = strokes.IndexOf(img), iInk = strokes.IndexOf(ink);
                                bool under = img != null && img.Tool == Tool.Image && iImg >= 0 && iInk > iImg;
                                if (!under) Console.WriteLine("Afbeelding: plek " + iImg + ", inkt op " + iInk + ", lijnen " + strokes.Count + ", bord " + BoardMode + ", tekenen " + DrawMode);
                                bool sel = selected == img && CurrentTool == Tool.Select;
                                RectangleF ib = img != null ? Render.Bounds(img) : RectangleF.Empty;
                                erasedThisDrag = false; EraseAt(new PointF(ib.X + ib.Width / 2, ib.Y + ib.Height / 2));
                                bool stays = strokes.Contains(img);
                                // muiswiel: eerst snel opgerekt (opgetild), even later weer haarscherp in de vaste laag, en een stap bij Ongedaan maken
                                float w0 = Render.Bounds(selected).Width; int undo0 = undo.Count;
                                WheelScaleImage(1.08f); WheelScaleImage(1.08f);
                                bool wheelLift = wheelScaling && lifted;
                                EndWheelScaling(false);
                                float w1 = selected != null ? Render.Bounds(selected).Width : 0;
                                bool wheelOk = wheelLift && !wheelScaling && !lifted && w1 > w0 * 1.1f && undo.Count == undo0 + 1;
                                Console.WriteLine("Afbeelding met het wiel: opgetild " + wheelLift + ", breedte " + (int)w0 + " > " + (int)w1 + ", stappen ongedaan " + (undo.Count - undo0));
                                img = selected; stays = stays && strokes.Contains(img);
                                bool ok = under && sel && stays && wheelOk;
                                Console.WriteLine("Afbeelding onder de inkt " + under + ", meteen geselecteerd " + sel + ", gum laat hem staan " + stays);
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Afbeelding plakken werkt niet goed"); }
                                Deselect(); strokes.Remove(img); strokes.Remove(ink);
                                undo.Clear(); undo.AddRange(keepUndo); redo.Clear(); redo.AddRange(keepRedo);
                                if (keepDraw) SetTool(keepTool); else SetTool(Tool.Mouse);
                                Rebuild();
                            }
                            // meerdere dingen: een gebied trekken pakt alles wat het raakt, samen verplaatsen en groter maken is een stap bij Ongedaan maken
                            {
                                Tool keepTool2 = CurrentTool; bool keepDraw2 = DrawMode;
                                List<List<Stroke>> keepUndo2 = new List<List<Stroke>>(undo), keepRedo2 = new List<List<Stroke>>(redo); List<Stroke> keepStrokes2 = new List<Stroke>(strokes);
                                SetTool(Tool.Select);
                                Stroke ga = new Stroke(); ga.Tool = Tool.Pen; ga.Color = Color.Red; ga.Width = 4; ga.Pts.Add(new PointF(300, 300)); ga.Pts.Add(new PointF(360, 330));
                                Stroke gb = new Stroke(); gb.Tool = Tool.Rect; gb.Color = Color.Blue; gb.Width = 4; gb.Pts.Add(new PointF(320, 340)); gb.Pts.Add(new PointF(400, 380));
                                Stroke gc = new Stroke(); gc.Tool = Tool.Pen; gc.Color = Color.Green; gc.Width = 4; gc.Pts.Add(new PointF(900, 300)); gc.Pts.Add(new PointF(950, 320));
                                strokes.Add(ga); strokes.Add(gb); strokes.Add(gc); Rebuild();
                                StartBand(new PointF(280, 280), false); bandTo = new PointF(340, 400); FinishBand();   // raakt de lijn en de rechthoek half, de groene lijn ver weg niet
                                Stroke diag = new Stroke(); diag.Tool = Tool.Line; diag.Width = 4; diag.Pts.Add(new PointF(500, 300)); diag.Pts.Add(new PointF(700, 500));
                                bool diagOk = !BandTouches(diag, RectangleF.FromLTRB(650, 300, 700, 340)) && BandTouches(diag, RectangleF.FromLTRB(590, 390, 610, 410));   // alleen de lijn zelf telt, niet de lege hoek
                                bool picked = GroupCount == 2 && groupSet.Contains(ga) && groupSet.Contains(gb) && diagOk;
                                if (!picked) { string names = ""; if (group != null) foreach (Stroke gs in group) names += gs.Tool + "@" + Render.Bounds(gs) + " "; Console.WriteLine("Gebied: " + GroupCount + " stuks, schuine lijn goed " + diagOk + ", gekozen " + (selected != null ? "een: " + selected.Tool : names) + ", op de pagina " + strokes.Count); }
                                int u0 = undo.Count;
                                RectangleF gb0 = GroupBounds(); StartGroupLift(); bool liftOk = lifted && groupSprite != null; groupMoving = true; gdx = 50; gdy = 20; EndGroupLift();
                                RectangleF gbx = GroupBounds();
                                bool movedOk = group != null && Math.Abs(gbx.X - gb0.X - 50) < 1 && Math.Abs(gbx.Y - gb0.Y - 20) < 1 && undo.Count == u0 + 1 && !lifted;
                                if (!movedOk) Console.WriteLine("Groep verplaatst: van " + gb0 + " naar " + gbx + ", stappen " + (undo.Count - u0) + ", opgetild " + lifted + ", groep " + (group != null));
                                float wBefore = GroupBounds().Width; ScaleGroupStep(2f); bool scaledOk = Math.Abs(GroupBounds().Width - wBefore * 2) < 1.5f;
                                SelectAll(); bool allOk = GroupCount == strokes.Count;
                                Undo(); Undo(); bool undoOk = Render.Bounds(strokes[strokes.IndexOf(ga) >= 0 ? strokes.IndexOf(ga) : 0]).X < 305;
                                Console.WriteLine("Meerdere dingen: gebied " + picked + ", opgetild " + liftOk + ", samen verplaatst " + movedOk + ", samen groter " + scaledOk + ", alles " + allOk + ", ongedaan " + undoOk);
                                if (!(picked && liftOk && movedOk && scaledOk && allOk && undoOk)) { Program.SelfTestErrors++; Console.Error.WriteLine("Meerdere dingen selecteren werkt niet goed"); }
                                Deselect();
                                strokes.Clear(); strokes.AddRange(keepStrokes2); StoreActive();
                                undo.Clear(); undo.AddRange(keepUndo2); redo.Clear(); redo.AddRange(keepRedo2);
                                if (keepDraw2) SetTool(keepTool2); else SetTool(Tool.Mouse);
                                Rebuild();
                            }
                            {
                                // Opnieuw blijft bewaard als je van pagina wisselt of het bord dicht en weer open doet
                                SetBoard(Board.White);
                                Stroke ts = new Stroke(); ts.Tool = Tool.Pen; ts.Color = Color.Red; ts.Width = 4; ts.Pts.Add(new PointF(100, 100)); ts.Pts.Add(new PointF(200, 150));
                                Checkpoint(); strokes.Add(ts); StoreActive();
                                Undo();
                                NewPage(); PrevPage();
                                SetBoard(Board.None); SetBoard(Board.White);
                                Redo();
                                bool ok = strokes.Contains(ts);
                                Console.WriteLine("Opnieuw na pagina en bord wisselen: " + ok);
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Opnieuw gaat verloren bij wisselen van pagina of bord"); }
                                SetBoard(Board.None);
                                pages.Clear(); pages.Add(new List<Stroke>()); pageIndex = 0; pageHist.Clear(); undo.Clear(); redo.Clear(); Rebuild();
                            }
                            break;
                        case 18:
                            // zwart bord, een lijn die zichzelf kruist, en de neon-laser (nog ingedrukt)
                            SetBoard(Board.Dark); SetColor(5); SetTool(Tool.Pen); SetWidth(6);
                            {
                                PointF c0 = TestPoint(0, 1);
                                SimDown(Mouse(MouseButtons.Left, new PointF(c0.X - 300, c0.Y - 120)));
                                for (int i = 1; i <= 120; i++) { double a = i / 120.0 * Math.PI * 3; SimMove(Mouse(MouseButtons.Left, new PointF(c0.X - 300 + i * 4, c0.Y - 120 + (float)Math.Sin(a) * 90))); }
                                for (int i = 0; i <= 120; i++) SimMove(Mouse(MouseButtons.Left, new PointF(c0.X + 180 - i * 4, c0.Y - 120 + (float)Math.Cos(i / 20.0) * 60)));
                                SimUp(Mouse(MouseButtons.Left, new PointF(c0.X, c0.Y)));
                                SetColor(2); SetTool(Tool.Laser); SetWidth(5);
                                SimDown(Mouse(MouseButtons.Left, new PointF(c0.X - 300, c0.Y + 120)));
                                for (int i = 1; i <= 150; i++) { double a = i / 150.0 * Math.PI * 4; SimMove(Mouse(MouseButtons.Left, new PointF(c0.X - 300 + i * 4, c0.Y + 120 + (float)Math.Sin(a) * 70))); }
                                for (int i = 0; i <= 100; i++) SimMove(Mouse(MouseButtons.Left, new PointF(c0.X + 300 - i * 5, c0.Y + 120 + (float)Math.Cos(i / 15.0) * 50)));
                            }
                            break;
                        case 19:
                            screen("18-zwart-bord-laser");
                            SimUp(Mouse(MouseButtons.Left, TestPoint(0, 1)));
                            strokes.Clear(); undo.Clear(); lasers.Clear(); SetBoard(Board.None);
                            Cfg.FocusShape = 1; SetTool(Tool.Focus); focusAt = TestPoint(0, 1); fullDirty = true; RenderFrame();
                            Console.WriteLine("Spotlicht direct: buiten alfa " + ((FramePixels(new Rectangle(20, 20, 1, 1))[0] >> 24) & 0xFF) + ", gat alfa " + ((FramePixels(new Rectangle((int)focusAt.X, (int)focusAt.Y, 1, 1))[0] >> 24) & 0xFF) + ", DrawMode " + DrawMode + ", tool " + CurrentTool);
                            break;
                        case 20:
                            Console.WriteLine("Spotlicht later: buiten alfa " + ((FramePixels(new Rectangle(20, 20, 1, 1))[0] >> 24) & 0xFF) + ", DrawMode " + DrawMode + ", tool " + CurrentTool);
                            screen("19-spotlicht-rechthoek"); Cfg.FocusShape = 0; SetTool(Tool.Mouse); break;
                        case 21:
                            // vergrootglas vast boven de werkbalk, en de timer erbij
                            Console.WriteLine("Vergrootglas beschikbaar: " + Loupe.Available);
                            if (toolbar != null) PinLoupe(new Point(toolbar.Left + 160, toolbar.Top + toolbar.Height / 2 + 40));
                            ToggleTimer();
                            break;
                        case 22:
                            screen("20-vergrootglas-timer");
                            if (lesTimer != null) snap(lesTimer, "21-timer");
                            if (lesTimer != null)
                            {
                                // timer op het hele scherm: vult precies het hele scherm, in alle drie de weergaven
                                int keepView = Cfg.TimerView;
                                for (int v = 0; v < 3; v++) { Cfg.TimerView = v; lesTimer.FullForTest(); snap(lesTimer, "21-timer-heel-scherm-" + (v + 1)); }
                                Rectangle sb = Screen.FromControl(lesTimer).Bounds;
                                bool fills = lesTimer.Bounds == sb;
                                Console.WriteLine("Timer op het hele scherm: " + lesTimer.Bounds + ", scherm " + sb + (fills ? " (vult het hele scherm)" : ""));
                                if (!fills) { Program.SelfTestErrors++; Console.Error.WriteLine("De timer vult niet het hele scherm"); }
                                lesTimer.ExitFull(); Cfg.TimerView = keepView;
                                // schermen anders (zelfde plek, andere resolutie): de tekening schaalt mee en blijft op dat scherm
                                Rectangle mon = Screen.PrimaryScreen.Bounds;
                                Stroke probe = new Stroke(); probe.Tool = Tool.Line; probe.Color = Color.Red; probe.Width = 8;
                                probe.Pts.Add(new PointF(mon.X - vs.X + 200, mon.Y - vs.Y + 200)); probe.Pts.Add(new PointF(mon.X - vs.X + 400, mon.Y - vs.Y + 200));
                                strokes.Add(probe);
                                List<KeyValuePair<string, Rectangle>> fakeOld = new List<KeyValuePair<string, Rectangle>>();
                                foreach (KeyValuePair<string, Rectangle> kv in W.NamedMonitors()) fakeOld.Add(kv.Value == mon ? new KeyValuePair<string, Rectangle>(kv.Key, new Rectangle(mon.X, mon.Y, mon.Width * 2, mon.Height * 2)) : kv);
                                NoteScreensChanging(fakeOld, vs);
                                if (remapTimer != null) remapTimer.Stop();
                                remapStrokes = new HashSet<Stroke>(); remapStrokes.Add(probe);   // alleen de proefstreep (de rest van de test blijft staan)
                                RemapToScreens();
                                PointF q = probe.Pts[0];
                                bool ok = Math.Abs(q.X - (mon.X - vs.X + 100)) < 1 && Math.Abs(q.Y - (mon.Y - vs.Y + 100)) < 1 && Math.Abs(probe.Width - 4) < 0.01f;
                                Console.WriteLine("Tekening na scherm-wissel: " + q + ", dikte " + probe.Width + (ok ? " (klopt)" : ""));
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("De tekening schuift niet goed mee met een scherm-wissel"); }
                                strokes.Remove(probe); Rebuild(); RenderFrame();
                            }
                            foreach (Loupe l in pinnedLoupes) if (l.Strip != null) snap(l.Strip, "22-vergrootglas-balkje");
                            CloseAllLoupes();
                            if (lesTimer != null) lesTimer.EditForTest();   // klik op de cijfers: zelf een tijd typen
                            break;
                        case 23:
                            {
                                bool open = lesTimer != null && lesTimer.Editing;
                                Console.WriteLine("Timer: invulvak blijft staan: " + open + ", vooraan: " + (lesTimer != null && lesTimer.EditorInFront));
                                if (!open) { Program.SelfTestErrors++; Console.Error.WriteLine("Het invulvak van de timer sluit meteen weer"); }
                                screen("23-timer-tijd-typen");
                                if (open) lesTimer.FinishEditForTest("2:30");
                            }
                            break;
                        case 24:
                            {
                                bool ok = lesTimer != null && !lesTimer.Editing && lesTimer.SetSecondsForTest == 150;
                                Console.WriteLine("Timer: 2:30 getypt en Enter: " + ok);
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Een getypte tijd in de timer werkt niet"); }
                                ToggleTimer();
                                SetBoard(Board.White);
                                LastShotPath = null; Screenshot();
                            }
                            break;
                        case 25:
                            {
                                bool ok = LastShotPath != null && File.Exists(LastShotPath);
                                Console.WriteLine("Schermafbeelding opgeslagen: " + ok + (ok ? " (" + LastShotPath + ")" : ""));
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Schermafbeelding wordt niet opgeslagen"); }
                                else
                                {
                                    // het witte bord moet op de foto staan (anders mist de tekenlaag)
                                    try
                                    {
                                        using (Bitmap shot = new Bitmap(LastShotPath))
                                        {
                                            Rectangle ps = Screen.PrimaryScreen.Bounds, vs = SystemInformation.VirtualScreen;
                                            // een paar plekken, want een lijntje van het bord kan precies op een plek liggen
                                            Color c = Color.Empty; bool board = false;
                                            foreach (int dy in new int[] { 37, 51, 66, 83, 99 })
                                            {
                                                c = shot.GetPixel(ps.X - vs.X + ps.Width / 2, ps.Y - vs.Y + ps.Height / 2 + dy);
                                                if (c.R > 225 && c.G > 225 && c.B > 225) { board = true; break; }
                                            }
                                            Console.WriteLine("Bord op de schermafbeelding: " + board + " (" + c + ")");
                                            if (!board) { Program.SelfTestErrors++; Console.Error.WriteLine("De tekenlaag staat niet op de schermafbeelding"); }
                                        }
                                    }
                                    catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Schermafbeelding nakijken: " + ex.Message); }
                                }
                                screen("24-melding-schermafbeelding");
                                ShowSettings(null);
                            }
                            break;
                        case 26: break;   // even wachten: de tekenlaag zet zichzelf elke 900 ms weer bovenop
                        case 27:
                            {
                                bool ok = settingsForm != null && settingsForm.Visible && BoardMode == Board.White;
                                if (ok)
                                {
                                    Rectangle sb = settingsForm.Bounds;
                                    W.POINT mid; mid.X = sb.Left + sb.Width / 2; mid.Y = sb.Top + sb.Height / 2;
                                    IntPtr hit = W.GetAncestor(W.WindowFromPoint(mid), 2);   // GA_ROOT
                                    ok = hit == settingsForm.Handle;
                                }
                                Console.WriteLine("Instellingen boven het bord: " + ok);
                                if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Instellingen komt niet boven het bord"); }
                                screen("25-instellingen-op-het-bord");
                                // glas: de werkbalk met elk effect, op een paar dikke gekleurde lijnen (dan zie je het waas)
                                try
                                {
                                    List<Stroke> keepGlass = new List<Stroke>(strokes);
                                    if (settingsForm != null) settingsForm.Hide();   // even weg: dan ligt de tekening achter de balk
                                    Rectangle tb = toolbar.Bounds;
                                    Color[] gcols = { Color.FromArgb(255, 37, 99, 235), Color.FromArgb(255, 255, 128, 0), Color.FromArgb(255, 34, 197, 94), Color.FromArgb(255, 17, 24, 39) };
                                    for (int gi = 0; gi < 8; gi++)
                                    {
                                        Stroke gs = new Stroke(); gs.Tool = Tool.Pen; gs.Color = gcols[gi % gcols.Length]; gs.Width = 18;
                                        float gx = tb.X - vs.X - 30 + gi * (tb.Width + 60) / 8f;
                                        gs.Pts.Add(new PointF(gx, tb.Y - vs.Y - 30)); gs.Pts.Add(new PointF(gx + 40, tb.Bottom - vs.Y + 30));
                                        strokes.Add(gs);
                                    }
                                    Rebuild(); RenderFrame();
                                    Rectangle crop = Rectangle.Inflate(tb, 40, 40);
                                    int keepStrength = Cfg.GlassStrength; bool keepHide = Cfg.HideFromCapture;
                                    // de balk staat in schermfoto's: het glas kijkt naar de rand eromheen (foto van het scherm)
                                    for (int gm = 1; gm <= 3; gm++)
                                        foreach (int st in new[] { 0, 3 })
                                        {
                                            Cfg.GlassMode = gm; Cfg.GlassStrength = st; ApplySettings();
                                            for (int wi = 0; wi < 8; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                            using (Bitmap gb = new Bitmap(crop.Width, crop.Height))
                                            {
                                                using (Graphics gg = Graphics.FromImage(gb)) gg.CopyFromScreen(crop.Location, Point.Empty, crop.Size);
                                                gb.Save(Path.Combine(shots, "26-glas-" + gm + "-sterkte" + st + ".png"), ImageFormat.Png);
                                            }
                                        }
                                    // de balk buiten schermfoto's: het glas ziet echt wat erachter staat (dan kan alleen de balk zelf op de foto)
                                    Cfg.HideFromCapture = true;
                                    for (int gm = 1; gm <= 3; gm++)
                                    {
                                        Cfg.GlassMode = gm; Cfg.GlassStrength = 3; ApplySettings();
                                        for (int wi = 0; wi < 8; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                        using (Bitmap gb = toolbar.RenderBitmap()) gb.Save(Path.Combine(shots, "26-glas-echt-" + gm + ".png"), ImageFormat.Png);
                                    }
                                    Console.WriteLine("Glas: kijkt naar de rand na een eigen foto: " + Glas.UseRing);
                                    if (Glas.UseRing) { Program.SelfTestErrors++; Console.Error.WriteLine("Glas: de balk zag zichzelf terug terwijl hij buiten schermfoto's staat"); }
                                    Cfg.HideFromCapture = keepHide; Cfg.GlassStrength = keepStrength;
                                    Cfg.GlassMode = 0; ApplySettings();
                                    if (settingsForm != null) settingsForm.Show();
                                    strokes.Clear(); strokes.AddRange(keepGlass); StoreActive(); Rebuild();
                                    Console.WriteLine("Glas: voorbeelden gemaakt");
                                    // klikken laten zien: een rood kringetje op de plek van de klik
                                    {
                                        bool keepRings = Cfg.ClickRings; Cfg.ClickRings = true;
                                        Rectangle ps = Screen.PrimaryScreen.Bounds;
                                        int kx = ps.X + ps.Width / 2, ky = ps.Y + ps.Height / 2 + 120;
                                        AddClickRing(kx, ky, false); RenderFrame();
                                        bool red = false; int px = kx - vs.X, py = ky - vs.Y;
                                        for (int ddx = -40; ddx <= 40 && !red; ddx += 2)
                                        {
                                            Color pc = frame.GetPixel(Math.Max(0, Math.Min(frame.Width - 1, px + ddx)), py);
                                            if (pc.A > 100 && pc.R > 150 && pc.G < 120 && pc.B < 120) red = true;
                                        }
                                        Console.WriteLine("Klikken laten zien: rode kring " + red);
                                        if (!red) { Program.SelfTestErrors++; Console.Error.WriteLine("Klikken laten zien werkt niet"); }
                                        clickRings.Clear(); Cfg.ClickRings = keepRings; RenderFrame();
                                    }
                                    // gum "Stukje": een lijn wordt twee stukken, een rechthoek wordt doorgeknipte penlijnen,
                                    // een tekst gaat in een keer weg, en Ongedaan maken is een stap
                                    {
                                        int keepMode = Cfg.EraserMode; Cfg.EraserMode = 1;
                                        List<Stroke> keepE = new List<Stroke>(strokes);
                                        Stroke el = new Stroke(); el.Tool = Tool.Pen; el.Color = Color.Red; el.Width = 4; el.Pts.Add(new PointF(200, 600)); el.Pts.Add(new PointF(600, 600));
                                        Stroke er = new Stroke(); er.Tool = Tool.Rect; er.Color = Color.Blue; er.Width = 4; er.Pts.Add(new PointF(200, 680)); er.Pts.Add(new PointF(600, 780));
                                        Stroke et = new Stroke(); et.Tool = Tool.Text; et.Color = Color.Green; et.Text = "Gum"; et.FontSize = 40; et.Pts.Add(new PointF(800, 600));
                                        strokes.Add(el); strokes.Add(er); strokes.Add(et); int n0 = strokes.Count, u0 = undo.Count;
                                        RectangleF tb0 = Render.Bounds(et);
                                        erasedThisDrag = false; EraseAt(new PointF(400, 600)); EraseAt(new PointF(400, 680)); EraseAt(new PointF(tb0.X + tb0.Width / 2, tb0.Y + tb0.Height / 2));
                                        bool two = !strokes.Contains(el) && strokes.FindAll(delegate(Stroke x) { return x.Tool == Tool.Pen && x.Color == Color.Red; }).Count == 2;
                                        int blue = strokes.FindAll(delegate(Stroke x) { return x.Tool == Tool.Pen && x.Color == Color.Blue; }).Count;
                                        bool rectCut = !strokes.Contains(er) && blue == 2;
                                        bool textGone = !strokes.Contains(et) && !strokes.Exists(delegate(Stroke x) { return x.Tool == Tool.Text && x.Color == Color.Green; });
                                        bool oneStep = undo.Count == u0 + 1;
                                        Console.WriteLine("Gum stukje: lijn in twee " + two + ", rechthoek doorgeknipt " + rectCut + " (" + blue + "), tekst helemaal weg " + textGone + ", een stap ongedaan " + oneStep);
                                        if (!(two && rectCut && textGone && oneStep)) { Program.SelfTestErrors++; Console.Error.WriteLine("Gum stukje werkt niet goed"); }
                                        strokes.Clear(); strokes.AddRange(keepE); StoreActive(); Rebuild();
                                        Cfg.EraserMode = keepMode;
                                    }
                                    // verpixelen: een plaatje met "geheime" tekst, daaroverheen slepen; er komt een nieuw plaatje en Ongedaan maken is een stap
                                    try
                                    {
                                        List<Stroke> keepP = new List<Stroke>(strokes);
                                        int keepStyle = Cfg.PixelStyle;
                                        Rectangle pr = new Rectangle(260, 560, 520, 150);
                                        using (Bitmap secret = new Bitmap(pr.Width, pr.Height))
                                        {
                                            using (Graphics sg = Graphics.FromImage(secret))
                                            using (Font sf = new Font("Arial", 40, FontStyle.Bold))
                                            {
                                                sg.Clear(Color.FromArgb(255, 250, 240));
                                                sg.DrawString("Wachtwoord 1234", sf, Brushes.DarkBlue, 10, 40);
                                            }
                                            Stroke im = new Stroke(); im.Tool = Tool.Image; im.Text = ImageStore.Save(secret); im.Width = 1; im.Color = Color.Black;
                                            im.Pts.Add(new PointF(pr.X, pr.Y)); im.Pts.Add(new PointF(pr.Right, pr.Bottom));
                                            strokes.Insert(0, im);
                                        }
                                        Rebuild();
                                        Rectangle crop2 = Rectangle.Inflate(pr, 20, 20);
                                        using (Bitmap both = new Bitmap(crop2.Width, crop2.Height * 3))
                                        {
                                            using (Graphics bg = Graphics.FromImage(both))
                                            {
                                                bg.Clear(Color.White);
                                                bg.DrawImage(committed, new Rectangle(0, 0, crop2.Width, crop2.Height), crop2, GraphicsUnit.Pixel);
                                                bool okAll = true;
                                                for (int ps2 = 0; ps2 < 2; ps2++)
                                                {
                                                    Cfg.PixelStyle = ps2;
                                                    int n0 = strokes.Count, u0 = undo.Count;
                                                    PixelateArea(new RectangleF(pr.X + 5, pr.Y + 5, pr.Width - 10, pr.Height - 10));
                                                    bool made = strokes.Count == n0 + 1 && strokes[1].Tool == Tool.Image && undo.Count == u0 + 1;
                                                    if (!made) okAll = false;
                                                    Rebuild();
                                                    bg.DrawImage(committed, new Rectangle(0, crop2.Height * (ps2 + 1), crop2.Width, crop2.Height), crop2, GraphicsUnit.Pixel);
                                                    if (made) { strokes.RemoveAt(1); undo.RemoveAt(undo.Count - 1); Rebuild(); }
                                                }
                                                Console.WriteLine("Verpixelen: blokjes en wazig maken een plaatje met een stap ongedaan " + okAll);
                                                if (!okAll) { Program.SelfTestErrors++; Console.Error.WriteLine("Verpixelen werkt niet"); }
                                            }
                                            both.Save(Path.Combine(shots, "27-verpixelen.png"), ImageFormat.Png);
                                        }
                                        Cfg.PixelStyle = keepStyle;
                                        strokes.Clear(); strokes.AddRange(keepP); StoreActive(); Rebuild();
                                    }
                                    catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Verpixelen: " + ex.Message); }
                                    // snelle kleuren: vier rondjes in de werkbalk, en het kleurvenster met de knop "In de balk"
                                    try
                                    {
                                        bool had = toolbar.HasQuickColors;
                                        if (!had) toolbar.ToggleQuickColors();
                                        for (int wi = 0; wi < 6; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                        int keepStyle = Cfg.QuickStyle, keepN = Cfg.QuickColors;
                                        for (int qs = 0; qs < 3; qs++)
                                        {
                                            // vierkant met 4, vierkant met 6, en op een rij met 6
                                            Cfg.QuickStyle = qs == 2 ? 1 : 0; toolbar.SetQuickColors(qs == 0 ? 4 : 6);
                                            for (int wi = 0; wi < 6; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                            Rectangle tb2 = Rectangle.Inflate(toolbar.Bounds, 12, 12);
                                            using (Bitmap qb = new Bitmap(tb2.Width, tb2.Height))
                                            {
                                                using (Graphics qg = Graphics.FromImage(qb)) qg.CopyFromScreen(tb2.Location, Point.Empty, tb2.Size);
                                                qb.Save(Path.Combine(shots, "27-snelle-kleuren-" + (qs + 1) + ".png"), ImageFormat.Png);
                                            }
                                        }
                                        Cfg.QuickStyle = keepStyle; Cfg.QuickColors = keepN;
                                        bool shown = toolbar.HasQuickColors;
                                        Console.WriteLine("Snelle kleuren in de balk: " + shown);
                                        if (!shown) { Program.SelfTestErrors++; Console.Error.WriteLine("Snelle kleuren komen niet in de balk"); }
                                        if (!had) toolbar.ToggleQuickColors();
                                    }
                                    catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Snelle kleuren: " + ex.Message); }
                                    // markeerstift: een plaatje met een trillende hand (zoals echt), plat en rond, om de randjes te bekijken
                                    try
                                    {
                                        using (Bitmap mb = new Bitmap(900, 300, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                                        {
                                            using (Graphics mg = Graphics.FromImage(mb))
                                            {
                                                mg.Clear(Color.FromArgb(28, 28, 28));
                                                Render.Setup(mg);
                                                Random rnd = new Random(7);
                                                for (int row = 0; row < 4; row++)
                                                {
                                                    Stroke ms = new Stroke(); ms.Tool = Tool.Marker; ms.Width = row < 2 ? 10 : 6; ms.Color = row % 2 == 0 ? Color.FromArgb(37, 99, 235) : Color.FromArgb(250, 204, 21);
                                                    if (row != 3) ms.Style = Stroke.FlatMarker;
                                                    float yy = 50 + row * 65;
                                                    // hele pixels met een trillende hand (zoals de muis); de platte punt gaat door dezelfde rust als bij het tekenen
                                                    PointF sm = new PointF(50, yy);
                                                    for (int k = 0; k <= 120; k++)
                                                    {
                                                        PointF raw = new PointF(50 + k * 6.5f, yy + (float)Math.Round(Math.Sin(k / 18.0) * 3 + rnd.Next(-1, 2)));
                                                        { float kk = 1f - (float)Math.Exp(-16 / 36.0); sm = new PointF(sm.X + (raw.X - sm.X) * kk, sm.Y + (raw.Y - sm.Y) * kk); raw = sm; }
                                                        if (ms.Pts.Count == 0 || Math.Abs(raw.X - ms.Pts[ms.Pts.Count - 1].X) + Math.Abs(raw.Y - ms.Pts[ms.Pts.Count - 1].Y) > 1.5f) ms.Pts.Add(raw);
                                                    }
                                                    Render.Draw(mg, ms, 1f);
                                                }
                                            }
                                            mb.Save(Path.Combine(shots, "28-markeerstift.png"), System.Drawing.Imaging.ImageFormat.Png);
                                        }
                                    }
                                    catch (Exception ex) { Log.Error("Zelftest markeerstift", ex); }
                                    // opnemen: zo ziet het kiezen van een stuk eruit (donker eromheen, Start bovenaan)
                                    try
                                    {
                                        Rectangle ps0 = Screen.PrimaryScreen.Bounds;
                                        RecordShade sh = new RecordShade(this, 2, delegate(Rectangle r0) { }, null);
                                        recordShade = sh;   // zoals echt: dan houdt NexusPen hem boven de tekenlaag en het bord
                                        sh.Owner = this;
                                        sh.Show();
                                        sh.PresetForTest(new Rectangle(ps0.X + 200, ps0.Y + 200, 640, 360));
                                        KeepRecordingOnTop();
                                        for (int wi = 0; wi < 6; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                        using (Bitmap sb = new Bitmap(ps0.Width, ps0.Height))
                                        {
                                            using (Graphics sg = Graphics.FromImage(sb)) W.CopyScreen(sg, ps0);
                                            sb.Save(Path.Combine(shots, "29-opnemen-kiezen.png"), ImageFormat.Png);
                                        }
                                        bool shown = sh.Visible && !sh.IsDisposed;
                                        IntPtr sdc = W.GetDC(IntPtr.Zero); int px = W.GetPixel(sdc, ps0.X + 60, ps0.Y + 700); W.ReleaseDC(IntPtr.Zero, sdc);
                                        Console.WriteLine("Opnemen kiezen: in beeld " + shown + ", getekend " + sh.Updates + " keer, fout " + sh.LastError + ", stijl " + W.GetWindowLong(sh.Handle, -20).ToString("X") + ", maat " + sh.Bounds + ", pixel " + px.ToString("X6") + ", venster daar " + (W.WindowFromPoint(new W.POINT(ps0.X + 60, ps0.Y + 700)) == sh.Handle ? "kiesscherm" : W.WindowFromPoint(new W.POINT(ps0.X + 60, ps0.Y + 700)) == Handle ? "tekenlaag" : "ander") + ", zichtbaar " + W.IsWindowVisible(sh.Handle));
                                        if (!shown) { Program.SelfTestErrors++; Console.Error.WriteLine("Opnemen kiezen sluit vanzelf"); }
                                        sh.Close(); recordShade = null;
                                    }
                                    catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Opnemen kiezen werkt niet: " + ex.Message); }
                                    // opnemen: de opnamebalk komt nooit over de werkbalk, en een korte opname geeft een echt filmpje
                                    {
                                        Console.WriteLine("Buffers voor de opname: " + (committed != null && frame != null ? "in orde" : "KWIJT"));
                                        Rectangle full = Screen.PrimaryScreen.Bounds;
                                        Size ps = new Size(320, 46);
                                        Point pp = PillPlace(full, ps);
                                        Rectangle pr = new Rectangle(pp, ps);
                                        bool free = !pr.IntersectsWith(toolbar.Bounds) && Screen.PrimaryScreen.WorkingArea.Contains(pr);
                                        Console.WriteLine("Opnamebalk bij het hele scherm: niet over de werkbalk " + free + " (" + pr + ", balk " + toolbar.Bounds + ")");
                                        if (!free) { Program.SelfTestErrors++; Console.Error.WriteLine("Opnamebalk komt over de werkbalk"); }
                                        if (!ScreenRecorder.Available) Console.WriteLine("Opnemen: Windows Media Foundation is er niet op deze computer, overgeslagen");
                                        else
                                        {
                                            string vp = Path.Combine(Path.GetTempPath(), "nexuspen-zelftest.mp4");
                                            try { if (File.Exists(vp)) File.Delete(vp); } catch { }
                                            ScreenRecorder tr = new ScreenRecorder(new Rectangle(full.X, full.Y, 641, 361), vp, 1080, -1, 60);   // linksboven, met de werkbalk erin: zo zie je of het filmpje rechtop staat
                                            bool recOk = false; long size = 0;
                                            try
                                            {
                                                // eerst zonder opname tekenen (om te vergelijken), dan hetzelfde tijdens de opname
                                                string calm = MeasureDrawing("zonder opname");
                                                measureFlush = true; string flushed = MeasureDrawing("zonder opname, met DwmFlush"); measureFlush = false;
                                                Console.WriteLine("Meting: " + flushed);
                                                Console.WriteLine("Buffers na meten: " + (committed != null ? "in orde" : "KWIJT") + ", dicht " + IsDisposed + ", zichtbaar " + Visible);
                                                // zoals echt: de tekening legt NexusPen zelf over elk beeld
                                                bool excl = W.ExcludeFromCapture(Handle, true);
                                                if (excl) { inkHwnd = Handle; tr.InkSource = CopyInk; tr.InkExcluded = true; }
                                                Console.WriteLine("Opnemen: tekening zelf in het filmpje " + excl);
                                                tr.Start();
                                                for (int wi = 0; wi < 6; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(50); }
                                                Console.WriteLine("Buffers na start opname: " + (committed != null ? "in orde" : "KWIJT") + ", dicht " + IsDisposed + ", zichtbaar " + Visible);
                                                int u0 = tr.ScreenUpdates; double t0r = Perf.Now;
                                                string busy = MeasureDrawing("tijdens opname");
                                                double secs = (Perf.Now - t0r) / 1000.0;
                                                Console.WriteLine("Meting: " + calm);
                                                Console.WriteLine("Meting: " + busy + ", scherm veranderde " + (int)Math.Round((tr.ScreenUpdates - u0) / Math.Max(0.1, secs)) + " keer per seconde, tekening over " + tr.InkFrames + " beelden gelegd");
                                                recOk = tr.Stop();
                                                size = File.Exists(vp) ? new FileInfo(vp).Length : 0;
                                            }
                                            catch (Exception ex) { Console.WriteLine("Opnemen: " + ex + " (dicht " + IsDisposed + ", zichtbaar " + Visible + ")"); }
                                            finally { W.ExcludeFromCapture(Handle, false); }
                                            Bitmap th = tr.TakeThumbnail(); if (th != null) th.Dispose();
                                            bool good = recOk && size > 2000 && tr.FramesWritten >= 40 && tr.Width == 640 && tr.Height == 360;
                                            Console.WriteLine("Opnemen: filmpje " + good + " (" + size + " bytes, " + tr.FramesWritten + " beelden, " + tr.FramesSkipped + " overgeslagen, " + tr.Width + "x" + tr.Height + ", via " + tr.Method + (tr.Error != null ? ", fout: " + tr.Error : "") + ")");
                                            if (!good) { Program.SelfTestErrors++; Console.Error.WriteLine("Opnemen werkt niet"); }
                                            try { if (File.Exists(vp)) File.Copy(vp, Path.Combine(shots, "27-opname.mp4"), true); File.Delete(vp); } catch { }
                                        }
                                        if (ScreenRecorder.Available) TestWindowRecording(shots);
                                    }
                                }
                                catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Glas werkt niet: " + ex); }
                            }
                            break;
                        default:
                            if (settingsForm != null && pageStep < pagesToShow.Length)
                            {
                                settingsForm.ShowPage(pagesToShow[pageStep]);
                                settingsForm.Refresh();
                                snap(settingsForm, "10-instellingen-" + (pageStep + 1).ToString("00") + "-" + pagesToShow[pageStep]);
                                if (pagesToShow[pageStep] == "Pen" && !settingsForm.PaletteSwitchForTest()) { Program.SelfTestErrors++; Console.Error.WriteLine("Fel en Zacht: de kleuren in Instellingen veranderen niet"); }
                                if (pagesToShow[pageStep] == "Werkbalk") TestStand(shots);
                                if (pagesToShow[pageStep] == "Over") { settingsForm.NewsForTest(); snap(settingsForm, "10-instellingen-nieuws"); }
                                pageStep++;
                                if (pageStep == pagesToShow.Length) { L.Set("en"); settingsForm.ShowPage("Algemeen"); settingsForm.Refresh(); snap(settingsForm, "11-english"); snap(toolbar, "12-werkbalk-english");
                                    // Chinees en Arabisch: komen de letters goed op het scherm?
                                    L.Set("zh"); settingsForm.Rebuild(); settingsForm.ShowPage("Hulp"); settingsForm.Refresh(); snap(settingsForm, "11-chinees");
                                    L.Set("ar"); settingsForm.Rebuild(); settingsForm.ShowPage("Algemeen"); settingsForm.Refresh(); snap(settingsForm, "11-arabisch");
                                    // past elke tekst in elke taal, ook als het venster zo klein mogelijk is?
                                    Size sizeNow = settingsForm.ClientSize;
                                    foreach (int wide in new[] { 0, 1, 920, 980 })
                                    {
                                        settingsForm.ClientSize = wide == 0 ? sizeNow : wide == 1 ? settingsForm.MinimumSize : new Size(wide * settingsForm.MinimumSize.Width / SettingsForm.MinW, sizeNow.Height);
                                        foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                                        {
                                            L.Set(code);
                                            foreach (string cut in settingsForm.CutTextsForTest()) { Program.SelfTestErrors++; Console.WriteLine("Afgekapt " + wide + " " + code + " " + cut); }
                                        }
                                    }
                                    settingsForm.ClientSize = sizeNow;
                                    foreach (string code in new[] { "fr", "tr", "es" }) { L.Set(code); settingsForm.Rebuild(); settingsForm.ShowPage("Bord"); settingsForm.Refresh(); snap(settingsForm, "11-bord-" + code); }
                                    settingsForm.ClientSize = settingsForm.MinimumSize;
                                    foreach (string code in new[] { "nl", "ru" }) foreach (string pg in new[] { "Sneltoetsen", "Bord", "Uiterlijk", "Tekst", "Over" }) { L.Set(code); settingsForm.Rebuild(); settingsForm.ShowPage(pg); settingsForm.Refresh(); snap(settingsForm, "11-klein-" + pg + "-" + code); }
                                    settingsForm.ClientSize = sizeNow;
                                    L.Set("nl"); settingsForm.Rebuild();
                                    // licht thema: zijn de letters rechts ook scherp?
                                    int keepTheme = Cfg.ThemeIndex; Cfg.ThemeIndex = 1; ApplySettings(); settingsForm.Rebuild(); settingsForm.ShowPage("Uiterlijk"); settingsForm.Refresh(); snap(settingsForm, "11-licht-uiterlijk");
                                    Cfg.ThemeIndex = keepTheme; ApplySettings();
                                    settingsForm.ShowPage("Knoppen"); settingsForm.ScrollToEnd(); settingsForm.Refresh(); snap(settingsForm, "11-knoppen-gescrold");
                                    // zoals het in de Microsoft Store eruitziet: Bijwerken zonder GitHub
                                    StorePackage.ForTest = true;
                                    settingsForm.ShowPage("Over"); settingsForm.Refresh(); snap(settingsForm, "14-store-bijwerken");
                                    StorePackage.ForTest = false;
                                    // GitHub op privé: downloaden in de browser (de zelftest keurt afgekapte tekst af, in elke taal)
                                    Updates.PageOnly = true;
                                    foreach (string code in new[] { "ru", "ar", "fr", "nl" }) { L.Set(code); settingsForm.Rebuild(); settingsForm.ShowPage("Over"); settingsForm.Refresh(); snap(settingsForm, "14-bijwerken-prive-" + code); }
                                    Updates.PageOnly = false;
                                    // Gebruik: uit (een schone installatie) en aan
                                    bool keepUse = Cfg.Usage;
                                    Console.WriteLine("Gebruik bij een schone start: " + (Cfg.Usage ? "aan" : "uit") + ", bewaard " + Usage.HasData + ", pakket " + StorePackage.Active);
                                    // Over NexusPen zoals een klant het ziet (zonder de pagina Gebruik), en alle licenties te openen
                                    bool keepMaker = Cfg.MakerView; Cfg.MakerView = false;
                                    settingsForm.ShowPage("Over"); settingsForm.Refresh(); snap(settingsForm, "14-over-klant");
                                    for (int li = 0; li < About.Licenses.Length; li++)
                                    {
                                        string lt = About.LicenseText(About.Licenses[li][2]);
                                        if (lt == null || lt.Length < 200) { Program.SelfTestErrors++; Console.Error.WriteLine("Licentie ontbreekt: " + About.Licenses[li][0]); }
                                    }
                                    settingsForm.ShowLicenseForTest(1); settingsForm.Refresh(); snap(settingsForm, "14-licentie");
                                    Cfg.MakerView = keepMaker;
                                    // Probleem melden: past het, en blijft de mail kort genoeg voor Windows?
                                    foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                                    {
                                        L.Set(code);
                                        using (ReportForm rf = new ReportForm(Cfg))
                                        {
                                            rf.Show(); rf.Refresh(); snap(rf, "14-melden-" + code);
                                            if (code == "nl") { rf.NoteForTest(); rf.Refresh(); snap(rf, "14-melden-geen-mail"); }
                                            if (!rf.FitsForTest || Report.MailTo().Length > 2000 || Report.IdeaTo().Length > 2000) { Program.SelfTestErrors++; Console.Error.WriteLine("Probleem melden klopt niet: " + code + " " + Report.MailTo().Length); }
                                            rf.Close();
                                        }
                                    }
                                    L.Set("nl");
                                    // het akkoordscherm: eerste keer (in een paar talen) en bij nieuwe voorwaarden
                                    foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                                    {
                                        L.Set(code);
                                        Settings cs = new Settings(); if (code == "en") { cs.TermsAccepted = "0"; cs.ThemeIndex = 1; }
                                        using (ConsentForm cf = new ConsentForm(cs))
                                        {
                                            cf.Show(); cf.Refresh(); snap(cf, "14-akkoord-" + code);
                                            if (!cf.FitsForTest || cf.Stats) { Program.SelfTestErrors++; Console.Error.WriteLine("Akkoordscherm klopt niet: " + code); }
                                            cf.Close();
                                        }
                                    }
                                    L.Set("nl");
                                    Cfg.Usage = true; settingsForm.ShowPage("Gebruik"); settingsForm.Refresh(); snap(settingsForm, "14-gebruik-aan");
                                    Cfg.Usage = keepUse;
                                    // de kleinste maat: elke pagina moet nog netjes passen, en de lijst links moet tot onderaan te scrollen zijn
                                    Size keepSize = settingsForm.ClientSize;
                                    for (int pi = 0; pi < pagesToShow.Length; pi++)
                                    {
                                        settingsForm.ShowPage(pagesToShow[pi]);
                                        settingsForm.SmallestForTest(false);
                                        settingsForm.Refresh();
                                        snap(settingsForm, "13-klein-" + (pi + 1).ToString("00") + "-" + pagesToShow[pi]);
                                    }
                                    bool navOk = settingsForm.SmallestForTest(true);
                                    settingsForm.Refresh(); snap(settingsForm, "13-klein-lijst-onderaan");
                                    Console.WriteLine("Instellingen op de kleinste maat: onderste pagina in de lijst te zien " + navOk);
                                    if (!navOk) { Program.SelfTestErrors++; Console.Error.WriteLine("Instellingen: de lijst links scrolt niet tot onderaan"); }
                                    settingsForm.ClientSize = keepSize; }
                                break;
                            }
                            TestSharedBoard(screen);
                            TestGlassEdges(shots);
                            TestPro(shots);
                            TestView(shots);
                            // Meer: de knoppen die niet in je balk staan, met scherpe letters (foto om te bekijken)
                            try
                            {
                                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                                Rectangle mr = toolbar.OpenMoreForTest();
                                for (int wi = 0; wi < 6; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                                Console.WriteLine("Meer: open " + (mr.Width > 0) + " " + mr);
                                if (mr.Width <= 0) { Program.SelfTestErrors++; Console.Error.WriteLine("De knop Meer opent niet"); }
                                else
                                {
                                    Rectangle both = Rectangle.Union(Rectangle.Inflate(mr, 10, 10), toolbar.Bounds);
                                    both.Intersect(SystemInformation.VirtualScreen);
                                    using (Bitmap mb = new Bitmap(both.Width, both.Height))
                                    {
                                        using (Graphics mg = Graphics.FromImage(mb)) mg.CopyFromScreen(both.Location, Point.Empty, both.Size);
                                        mb.Save(Path.Combine(shots, "31-meer.png"), ImageFormat.Png);
                                    }
                                }
                                toolbar.ClosePopups();
                            }
                            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Meer: " + ex); }
                            TestClicksAfterShot();
                            t.Stop(); Close(); break;
                    }
                }
                catch (Exception ex) { Program.SelfTestErrors++; Log.Error("Zelftest stap " + step, ex); Console.Error.WriteLine("Zelftest stap " + step + ": " + ex); }
                finally { inStep = false; }
            };
            Shown += delegate { t.Start(); };
        }

        // ---------- snelheid meten in de zelftest (op een echte Windows-pc van GitHub)
        Perf.Meter testMove = new Perf.Meter("Een beweging met inkt (lange lijn van 2000 punten)", 4000);
        Perf.Meter testErase = new Perf.Meter("Een beweging met de gum (500 lijnen op het scherm)", 1000);
        double testOldFull;
        int testWetDiff = -1, testWetBig = -1, testInked;
        Rectangle testArea;
        int[] testWetPixels;

        static MouseEventArgs Mouse(MouseButtons b, PointF p) { return new MouseEventArgs(b, 1, (int)Math.Round(p.X), (int)Math.Round(p.Y), 0); }

        // In de zelftest bewegen we de muis zelf; de echte muis van de testcomputer telt dan niet mee
        bool simulated;
        void SimDown(MouseEventArgs e) { simulated = true; try { OnMouseDown(e); } finally { simulated = false; } }
        void SimMove(MouseEventArgs e) { simulated = true; try { OnMouseMove(e); } finally { simulated = false; } }
        void SimUp(MouseEventArgs e) { simulated = true; try { OnMouseUp(e); } finally { simulated = false; } }
        bool RealMouseInSelfTest { get { return Program.SelfTest && !simulated; } }

        PointF TestPoint(int i, int n)
        {
            Rectangle pr = Screen.PrimaryScreen.Bounds;
            float cx = pr.X - vs.X + pr.Width / 2f, cy = pr.Y - vs.Y + pr.Height / 2f;
            float rmax = Math.Min(pr.Height, pr.Width) * 0.42f;
            double t = (double)i / n;
            double ang = t * Math.PI * 2 * 9;
            float r = (float)(rmax * (0.15 + 0.85 * t));
            return new PointF(cx + (float)(Math.Cos(ang) * r), cy + (float)(Math.Sin(ang) * r * 0.8));
        }

        int[] FramePixels(Rectangle r)
        {
            int[] px = new int[r.Width * r.Height];
            for (int y = 0; y < r.Height; y++)
                Marshal.Copy(new IntPtr(bits.ToInt64() + ((long)(r.Y + y) * frame.Width + r.X) * 4), px, y * r.Width, r.Width);
            return px;
        }

        // Liggend en staand: past de balk altijd op het scherm, en gaat de timer onder (of naast) zijn eigen knop open?
        void TestStand(string shots)
        {
            Point keepAt = toolbar.Location; bool keepV = Cfg.Vertical; float keepZoom = Cfg.BarZoom; string keepLay = Cfg.BarLayout;
            Action<string> fail = delegate(string s) { Program.SelfTestErrors++; Console.Error.WriteLine("Stand: " + s); };
            Action<string> screen = delegate(string name)
            {
                for (int i = 0; i < 12; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
                Rectangle b = Screen.PrimaryScreen.Bounds;
                using (Bitmap bm = new Bitmap(b.Width, b.Height)) { using (Graphics g = Graphics.FromImage(bm)) g.CopyFromScreen(b.Location, Point.Empty, b.Size); bm.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png); }
            };
            try
            {
                settingsForm.Hide();
                foreach (bool all in new[] { false, true })
                {
                    // de standaardbalk, en een heel volle balk: die is staand te lang, dus de laatste knoppen gaan achter de drie puntjes
                    Cfg.BarLayout = all ? string.Join(",", Toolbar.Catalog) : ""; ApplySettings();
                    foreach (bool stand in new[] { true, false })
                    {
                        string n = (stand ? "staand" : "liggend") + (all ? " vol" : "");
                        // met een echte klik in Instellingen
                        settingsForm.ShowPage("Werkbalk");
                        if (!settingsForm.ClickForTest(L.T("Stand"), stand ? 1 : 0)) fail("de keuze Stand staat niet in Instellingen");
                        Rectangle wa = Screen.FromControl(toolbar).WorkingArea;
                        Console.WriteLine("Stand " + n + ": balk " + toolbar.Bounds + " op " + wa + ", grens " + toolbar.FitLimitForTest);
                        if (Cfg.Vertical != stand || (toolbar.Height > toolbar.Width) != stand) fail(n + ": draait niet");
                        if (!wa.Contains(toolbar.Bounds)) fail(n + ": past niet op het scherm");
                        if (TimerVisible) ToggleTimer();
                        ToggleTimer();
                        Rectangle tm = lesTimer.Bounds;
                        int far = stand ? Math.Max(tm.Left - toolbar.Right, toolbar.Left - tm.Right) : Math.Max(tm.Top - toolbar.Bottom, toolbar.Top - tm.Bottom);
                        if (tm.IntersectsWith(toolbar.Bounds) || far > 40 * toolbar.S || !wa.Contains(tm)) fail(n + ": timer op de verkeerde plek " + tm);
                        screen("34-stand-" + n.Replace(' ', '-'));
                        ToggleTimer();
                    }
                }
                // weggeschoven, en dan staand: komt hij heel terug, en op het scherm?
                toolbar.DockForTest(); toolbar.Turn(true); toolbar.Undock();
                if (!Screen.FromControl(toolbar).WorkingArea.Contains(toolbar.Bounds)) fail("na wegschuiven past de balk niet: " + toolbar.Bounds);
                toolbar.ShowCollapsed(); toolbar.Turn(false); toolbar.Turn(true); toolbar.ShowExpanded();
                if (!Screen.FromControl(toolbar).WorkingArea.Contains(toolbar.Bounds)) fail("na inklappen past de balk niet: " + toolbar.Bounds);
            }
            catch (Exception ex) { fail(ex.ToString()); }
            finally
            {
                Cfg.BarLayout = keepLay; Cfg.BarZoom = keepZoom; Cfg.Vertical = keepV; ApplySettings(); toolbar.Location = keepAt;
                Cfg.ToolbarX = keepAt.X; Cfg.ToolbarY = keepAt.Y;
                settingsForm.Show(); settingsForm.ShowPage("Werkbalk"); settingsForm.Refresh();
            }
        }

        // Een venster opnemen: alleen dat venster, met je tekening erover. Een rood venster dat ervoor ligt mag er niet in.
        void TestWindowRecording(string shots)
        {
            Form win = null, cover = null;
            Board keepBoard = BoardMode;
            List<Stroke> keep = new List<Stroke>(strokes);
            try
            {
                if (BoardMode != Board.None) SetBoard(Board.None, false);
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                win = new Form();
                win.Text = "NexusPen testvenster"; win.StartPosition = FormStartPosition.Manual; win.ShowInTaskbar = true;
                win.Bounds = new Rectangle(wa.X + 360, wa.Y + 200, 420, 300);
                win.BackColor = Color.FromArgb(30, 110, 230);
                win.Show();
                cover = new Form();
                cover.FormBorderStyle = FormBorderStyle.None; cover.ShowInTaskbar = false; cover.StartPosition = FormStartPosition.Manual;
                cover.BackColor = Color.FromArgb(230, 20, 20); cover.TopMost = true;
                cover.Bounds = new Rectangle(win.Left + 240, win.Top + 120, 220, 220);   // half over het venster
                cover.Show();
                for (int wi = 0; wi < 10; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                // een groene lijn op de tekenlaag, dwars over het venster
                Stroke g = new Stroke(); g.Tool = Tool.Pen; g.Color = Color.FromArgb(20, 200, 60); g.Width = 10;
                g.Pts.Add(new PointF(win.Left + 40 - vs.X, win.Top + 80 - vs.Y)); g.Pts.Add(new PointF(win.Left + 200 - vs.X, win.Top + 80 - vs.Y));
                strokes.Add(g); Rebuild(); RenderFrame();
                Rectangle r = W.WindowFrame(win.Handle); r.Intersect(wa);
                string vp = Path.Combine(Path.GetTempPath(), "nexuspen-venster.mp4");
                try { if (File.Exists(vp)) File.Delete(vp); } catch { }
                ScreenRecorder rec = new ScreenRecorder(r, vp, 1080, -1, 30);
                rec.Window = win.Handle; inkHwnd = Handle; rec.InkSource = CopyInk;
                rec.Start();
                for (int wi = 0; wi < 40; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                bool ok = rec.Stop();
                Bitmap th = rec.TakeThumbnail();
                int red = 0, green = 0, blue = 0;
                if (th != null)
                {
                    using (th)
                    {
                        th.Save(Path.Combine(shots, "27-venster.png"), ImageFormat.Png);
                        for (int y = 0; y < th.Height; y++)
                            for (int x = 0; x < th.Width; x++)
                            {
                                Color c = th.GetPixel(x, y);
                                if (c.R > 180 && c.G < 80 && c.B < 80) red++;
                                else if (c.G > 150 && c.R < 90 && c.B < 120) green++;
                                else if (c.B > 180 && c.R < 80) blue++;
                            }
                    }
                }
                bool only = rec.Method != "venster" || red < 30;   // een paar rode puntjes: het icoontje linksboven
                Console.WriteLine("Venster opnemen: via " + rec.Method + ", gelukt " + ok + ", rood (mag niet) " + red + ", groen (tekening) " + green + ", blauw (venster) " + blue + ", " + rec.FramesWritten + " beelden, scherm veranderde " + rec.ScreenUpdates + " keer");
                if (!ok || !only || green == 0 || blue == 0) { Program.SelfTestErrors++; Console.Error.WriteLine("Venster opnemen werkt niet goed"); }
                try { if (File.Exists(vp)) File.Copy(vp, Path.Combine(shots, "27-venster.mp4"), true); File.Delete(vp); } catch { }
            }
            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Venster opnemen: " + ex); }
            finally
            {
                if (cover != null) cover.Close();
                if (win != null) win.Close();
                strokes.Clear(); strokes.AddRange(keep); StoreActive(); Rebuild();
                if (keepBoard != Board.None) SetBoard(keepBoard, false);
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct DwmTiming { public int cbSize; public uint rateRefreshNum, rateRefreshDen; public ulong qpcRefreshPeriod; public uint rateComposeNum, rateComposeDen; public ulong qpcVBlank, cRefresh; public uint cDXRefresh; public ulong qpcCompose, cFrame; public uint cDXPresent; public ulong cRefreshFrame, cFrameSubmitted; public uint cDXPresentSubmitted; public ulong cFrameConfirmed; public uint cDXPresentConfirmed; public ulong cRefreshConfirmed; public uint cDXRefreshConfirmed; public ulong cFramesLate; public uint cFramesOutstanding; public ulong cFrameDisplayed, qpcFrameDisplayed, cRefreshFrameDisplayed, cFrameComplete, qpcFrameComplete, cFramePending, qpcFramePending, cFramesDisplayed, cFramesComplete, cFramesPending, cFramesAvailable, cFramesDropped, cFramesMissed, cRefreshNextDisplayed, cRefreshNextPresented, cRefreshesDisplayed, cRefreshesPresented, cRefreshStarted, cPixelsReceived, cPixelsDrawn, cBuffersEmpty; }
        [DllImport("dwmapi.dll")] static extern int DwmGetCompositionTimingInfo(IntPtr hwnd, ref DwmTiming info);
        bool measureFlush;
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        // hoeveel beelden Windows (DWM) tot nu toe heeft opgebouwd; -1 = weet ik niet
        static long DwmFrames()
        {
            try { DwmTiming t = new DwmTiming(); t.cbSize = Marshal.SizeOf(typeof(DwmTiming)); return DwmGetCompositionTimingInfo(IntPtr.Zero, ref t) == 0 ? (long)t.cFrame : -1; }
            catch { return -1; }
        }

        // Een nep-winkel: zegt wat we willen
        class FakeShop : ProShop
        {
            public Held Has = Held.Unknown; public int Result = 1; public Plan Asked;
            public override Held Owned() { return Has; }
            public override Offer[] Offers() { return new[] { new Offer("€ 49,99", 49.99), new Offer("€ 19,99", 19.99), new Offer("€ 2,49", 2.49) }; }
            public bool Silent; public Action<int> Late;
            public override void Buy(Plan plan, IntPtr w, Func<bool> wanted, Action<int> done) { Asked = plan; if (Silent) Late = done; else done(Result); }
        }

        // Pro: alsof dit de versie uit de Store is. Tijdens de proef alles open, daarna op slot, na kopen meteen weer open.
        void TestPro(string shots)
        {
            Func<DateTime> keepClock = Pro.Clock; ProShop keepShop = Pro.Shop;
            Action<bool, string> check = delegate(bool ok, string what) { Console.WriteLine("Pro: " + what + " " + ok); if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Pro klopt niet: " + what); } };
            Action<int> wait = delegate(int n) { for (int i = 0; i < n; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); } };
            Action<Control, string> pic = delegate(Control c, string name)
            {
                wait(5);
                Rectangle r = c.Bounds;
                using (Bitmap b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height))) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png); }
            };
            try
            {
                // de echte Store vragen (op deze computer weet die niets van NexusPen): het mag alleen nooit misgaan
                int real = 9; ulong size = 0; string err = "", why = "";
                string me = Application.ExecutablePath;
                System.Threading.Thread ask = new System.Threading.Thread(delegate()
                {
                    try { size = StoreShop.ProveForTest(me); } catch (Exception ex) { err = ex.ToString(); }
                    StoreShop s0 = new StoreShop(); real = s0.Owned().Answer; why = s0.LastError;
                });
                ask.IsBackground = true; ask.Start();
                for (int i = 0; i < 400 && ask.IsAlive; i++) wait(1);
                Console.WriteLine("Pro: antwoord van de echte Store " + real + " " + why);
                check(size == (ulong)new FileInfo(me).Length, "vragen aan Windows op dezelfde manier als aan de Store " + err);

                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                FakeShop shop = new FakeShop();
                DateTime at = DateTime.Now;
                Pro.Shop = shop; Pro.Clock = delegate { return at; };
                StorePackage.ForTest = true;
                Cfg.TrialStart = ""; Cfg.TrialSeen = ""; Cfg.ProKnown = false; Cfg.ProCode = "";
                Pro.Init(Cfg); wasPro = Pro.Active;
                check(Pro.State == Pro.Why.Trial && Pro.DaysLeft == 14, "proef van 14 dagen");
                SetTool(Tool.Text); check(CurrentTool == Tool.Text, "in de proef is Tekst open");
                Cfg.Chalk = true; SetBoard(Board.White);
                check(BoardMode == Board.White, "in de proef is het bord open");
                if (settingsForm != null) { settingsForm.Show(); settingsForm.ShowPage("Over"); settingsForm.Refresh(); pic(settingsForm, "33-pro-over-proef"); settingsForm.Hide(); }

                // 15 dagen later, opnieuw gestart
                at = at.AddDays(15); SetTool(Tool.Mouse); Pro.Init(Cfg); wasPro = true; ProTick(true);
                check(!Pro.Active, "na 14 dagen op slot");
                check(BoardMode == Board.None && !Cfg.Chalk && Pro.ToolKey(CurrentTool) == null, "Pro-onderdelen staan uit");
                Tool[] locked = { Tool.Text, Tool.Select, Tool.Stamp, Tool.Laser, Tool.Focus, Tool.Loupe, Tool.Pixel };
                foreach (Tool lt in locked) { ProAsked = null; SetTool(lt); check(CurrentTool != lt && ProAsked != null, lt + " op slot"); }
                foreach (Tool ft in new[] { Tool.Pen, Tool.Marker, Tool.Eraser, Tool.Line, Tool.Arrow, Tool.Rect, Tool.Ellipse }) { ProAsked = null; SetTool(ft); check(CurrentTool == ft && ProAsked == null, ft + " gratis"); }
                ProAsked = null; ToggleBoard(); check(BoardMode == Board.None && ProAsked != null, "bord op slot");
                ProAsked = null; ToggleTimer(); check(!TimerVisible && ProAsked != null, "timer op slot");
                ProAsked = null; ToggleRecording(); check(!Recording && ProAsked != null, "opnemen op slot");
                ProAsked = null; ChooseImage(); check(ProAsked != null, "afbeelding op slot");
                ProAsked = null; SetPalette(1); check(PaletteIndex == 0 && ProAsked != null && Colors.Length == 5, "vijf vaste kleuren");
                {
                    // de slotjes vooraf: in Instellingen en in het kleurvenstertje (Zacht bekijken mag, tekenen ermee niet)
                    if (settingsForm != null)
                    {
                        settingsForm.Show();
                        foreach (string pg in new[] { "Uiterlijk", "Werkbalk", "Pen", "Tekst", "Bord", "Opslaan" }) { settingsForm.ShowPage(pg); settingsForm.Refresh(); pic(settingsForm, "33-pro-slotjes-" + pg); }
                        settingsForm.LookForTest(1); pic(settingsForm, "33-pro-slotjes-Pen-zacht"); settingsForm.LookForTest(0);
                        foreach (string code in new[] { "nl", "ru", "fr", "tr" }) { L.Set(code); foreach (string cut in settingsForm.CutTextsForTest()) check(false, "afgekapt met slotjes " + code + " " + cut); }
                        L.Set("nl"); settingsForm.Rebuild(); settingsForm.Hide();
                    }
                    ColorPopup cp = toolbar.ColorsForTest;
                    if (cp != null) { cp.LookForTest(0); using (Bitmap b = cp.RenderBitmap()) b.Save(Path.Combine(shots, "33-pro-kleuren-fel.png"), ImageFormat.Png); cp.LookForTest(1); using (Bitmap b = cp.RenderBitmap()) b.Save(Path.Combine(shots, "33-pro-kleuren-zacht.png"), ImageFormat.Png); cp.LookForTest(0); }
                    check(PaletteIndex == 0 && Colors.Length == 5, "bekijken verandert je kleuren niet");
                }
                string lay = Cfg.BarLayout; toolbar.HideKey("pen"); check(Cfg.BarLayout == lay, "werkbalk aanpassen op slot");
                SetTool(Tool.Pen);
                pic(toolbar, "33-pro-werkbalk");
                Rectangle mr = toolbar.OpenMoreForTest(); wait(6);
                if (mr.Width > 0) using (Bitmap mb = new Bitmap(mr.Width, mr.Height)) { using (Graphics mg = Graphics.FromImage(mb)) mg.CopyFromScreen(mr.Location, Point.Empty, mr.Size); mb.Save(Path.Combine(shots, "33-pro-meer.png"), ImageFormat.Png); }
                toolbar.ClosePopups();
                if (settingsForm != null) { settingsForm.Show(); settingsForm.ShowPage("Over"); settingsForm.Refresh(); pic(settingsForm, "33-pro-over-gratis"); settingsForm.Hide(); }

                // het kaartje bij de knop: zo ziet een klant het na een klik op een knop met een slotje
                foreach (bool stand in new[] { false, true })
                {
                    bool keepV = Cfg.Vertical;
                    if (Cfg.Vertical != stand) { Cfg.Vertical = stand; ApplySettings(); wait(8); }
                    foreach (string code in stand ? new[] { "nl" } : new[] { "nl", "ru", "ar" })
                    {
                        L.Set(code); toolbar.Restyle(); wait(3);
                        ShowPro(Toolbar.NameOf("tekst")); wait(12);
                        ProPopup card = toolbar.ProCardForTest;
                        check(card != null, "kaartje bij de knop open " + code);
                        if (card == null) continue;
                        Point q = new Point(card.Left + card.Width / 2, card.Bottom - (int)(30 * card.S));
                        check(W.WindowFromPoint(new W.POINT(q.X, q.Y)) == card.Handle && Screen.FromPoint(q).WorkingArea.Contains(card.Bounds), "kaartje staat bovenop en in beeld " + code);
                        Rectangle both = Rectangle.Intersect(Rectangle.Inflate(Rectangle.Union(toolbar.Bounds, card.Bounds), 16, 16), Screen.PrimaryScreen.Bounds);
                        using (Bitmap b = new Bitmap(both.Width, both.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(both.Location, Point.Empty, both.Size); b.Save(Path.Combine(shots, "33-pro-kaartje-" + (stand ? "staand" : "liggend") + "-" + code + ".png"), ImageFormat.Png); }
                        if (code == "nl" && !stand) 
                        {
                            card.StateForTest(L.T("Kopen lukt nu niet. Is er internet?")); pic(card, "33-pro-kaartje-mislukt"); card.StateForTest(null);
                            check(card.ChosenForTest == Plan.Year, "per jaar staat vooraf gekozen");
                            // zoals op een scherm van 200%, met de letters van voor en na versie 1.24.1
                            {
                                float s0 = card.S; card.S = 2;
                                foreach (bool plain in new[] { true, false }) { Letters.WayForTest = plain ? 0 : -1; card.Rebuild(); using (Bitmap b = card.RenderBitmap()) b.Save(Path.Combine(shots, "33-pro-kaartje-200-" + (plain ? "oud" : "nieuw") + ".png"), ImageFormat.Png); }
                                card.S = s0; card.Rebuild();
                                using (Bitmap b = Letters.SheetForTest()) b.Save(Path.Combine(shots, "36-letters.png"), ImageFormat.Png);
                            }
                            Size wasSize = card.Size;
                            foreach (Plan pl in new[] { Plan.Month, Plan.Forever }) { card.ChooseForTest(pl); check(card.ChosenForTest == pl && card.Size == wasSize && toolbar.ProCardForTest != null, "kiezen " + pl); pic(card, "33-pro-kaartje-" + pl); }
                        }
                        wait(25); ShowPro(Toolbar.NameOf("tekst")); check(toolbar.ProCardForTest == null, "nog een keer klikken sluit het kaartje");
                    }
                    if (Cfg.Vertical != keepV) { Cfg.Vertical = keepV; ApplySettings(); wait(5); }
                }
                L.Set("nl"); toolbar.Restyle();
                // het echte venster, zoals na een klik op een knop met een slotje: het moet boven je tekening staan (en blijven)
                {
                    bool onTop = false, seen = false;
                    System.Windows.Forms.Timer look = new System.Windows.Forms.Timer(); look.Interval = 2500;
                    look.Tick += delegate
                    {
                        look.Stop();
                        ProForm pf = null;
                        foreach (Form of in Application.OpenForms) if (of is ProForm) pf = (ProForm)of;
                        if (pf == null) return;
                        seen = true; onTop = true;
                        foreach (Point q in new[] { new Point(pf.Left + 80, pf.Top + 130), new Point(pf.Left + pf.Width / 2, pf.Top + pf.Height / 2), new Point(pf.Right - 60, pf.Bottom - 40) })
                            if (W.WindowFromPoint(new W.POINT(q.X, q.Y)) != pf.Handle) onTop = false;
                        using (Bitmap b = new Bitmap(pf.Width, pf.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(pf.Location, Point.Empty, pf.Size); b.Save(Path.Combine(shots, "33-pro-koop-echt.png"), ImageFormat.Png); }
                        pf.DialogResult = DialogResult.Cancel;
                    };
                    look.Start();
                    ShowProWindow(Toolbar.NameOf("tekst"));
                    look.Dispose();
                    check(seen && onTop && !Pro.Active && !ChoosingImage, "koopvenster staat boven de tekening");
                }
                foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                {
                    L.Set(code);
                    using (ProForm f = new ProForm(Cfg, Toolbar.NameOf("tekst")))
                    {
                        f.Show(); wait(10); pic(f, "33-pro-koop-" + code);
                        if (code == "nl") { f.StateForTest(null, Plan.Forever, L.T("Kopen lukt nu niet. Is er internet?")); pic(f, "33-pro-koop-mislukt"); }
                        check(f.FitsForTest, "koopvenster past " + code);
                        f.Close();
                    }
                }
                L.Set("nl");
                using (CodeForm f = new CodeForm(Cfg)) { f.Show(); pic(f, "33-pro-code"); f.StateForTest("AAAA-BBBB-CCCC-DDDD"); pic(f, "33-pro-code-fout"); check(!Pro.Active && f.FitsForTest, "foute code doet niets"); f.Close(); }

                // de Store antwoordt nooit: "Niet nu" en inklappen halen het kaartje weg; antwoordt hij later toch, dan is alles weer gewoon
                shop.Silent = true; ShowPro(Toolbar.NameOf("tekst")); wait(5);
                check(toolbar.ProCardForTest != null, "kaartje open voor kopen");
                toolbar.ProCardForTest.BuyForTest(); wait(3); check(ChoosingImage && toolbar.ProCardForTest != null, "tijdens het betalen blijft het kaartje staan");
                CollapseAll(); wait(5); check(toolbar.ProCardForTest == null, "inklappen haalt het kaartje weg"); ExpandAll(); wait(5);
                shop.Late(0); wait(5); check(!ChoosingImage && !Pro.Active, "laat antwoord: alles weer gewoon");
                shop.Silent = false;
                // betaald, maar het venster was al dicht: toch open
                using (ProForm f = new ProForm(Cfg, null)) { f.Show(); wait(3); shop.Result = 1; f.BuyForTest(); f.Close(); wait(5); }
                check(Pro.State == Pro.Why.Bought, "betaald terwijl het venster dichtging");
                check(shop.Asked == Plan.Year && Pro.Subscribed && Pro.PlanNow == Plan.Year && Pro.Until.Date == at.AddYears(1).Date, "een jaar gekocht, tot " + Pro.Until);
                // Over NexusPen met een abonnement, in elke taal
                if (settingsForm != null)
                {
                    settingsForm.Show();
                    foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                    {
                        L.Set(code); foreach (string cut in settingsForm.CutTextsForTest()) check(false, "afgekapt met abonnement " + code + " " + cut);
                        settingsForm.ShowPage("Over"); settingsForm.Refresh(); if (code == "nl" || code == "ar") pic(settingsForm, "33-pro-over-abonnement-" + code);
                    }
                    L.Set("nl"); settingsForm.Rebuild(); settingsForm.Hide();
                }
                // naar "voor altijd": alleen die keuze, met de tip over het abonnement
                using (ProForm f = new ProForm(Cfg, null)) { f.Show(); wait(6); pic(f, "33-pro-koop-altijd"); f.BuyForTest(); f.Close(); wait(5); }
                check(shop.Asked == Plan.Forever && Pro.State == Pro.Why.Bought && Pro.PlanNow == Plan.Forever && !Pro.Subscribed, "van abonnement naar voor altijd");
                // een maand, en die loopt af
                Cfg.ProKnown = false; Pro.Init(Cfg); wasPro = true; ProTick(true);
                shop.Has = Held.Yes(Plan.Month, at.AddMonths(1)); ProBought(shop.Has); check(Pro.Active && Pro.PlanNow == Plan.Month, "een maand gekocht");
                shop.Has = Held.No; at = at.AddMonths(1).AddDays(2); Pro.Recheck(); ProTick(true); wait(8); check(Pro.Active, "abonnement afgelopen: die dag nog aan");
                at = at.AddDays(1); Pro.Recheck(); ProTick(true); wait(8);
                check(!Pro.Active && Pro.Ended && !Cfg.Chalk, "abonnement afgelopen: weer gratis");
                shop.Has = Held.Unknown;
                Cfg.ProKnown = false; Pro.Init(Cfg); wasPro = true; ProTick(true); check(!Pro.Active, "weer op slot voor de volgende proef");
                // kopen: meteen open, zonder opnieuw te starten; daarna zonder internet nog steeds
                shop.Has = Held.Yes(Plan.Forever); ProBought(shop.Has);
                check(Pro.State == Pro.Why.Bought, "na kopen meteen open");
                check(Cfg.Chalk, "krijt van voor het slot staat weer aan");
                SetTool(Tool.Text); check(CurrentTool == Tool.Text, "Tekst weer open");
                shop.Has = Held.Unknown; at = at.AddDays(400); Pro.Init(Cfg); Pro.Heard(Held.Unknown); check(Pro.Active, "zonder internet blijft Pro aan");
                if (toolbar != null) pic(toolbar, "33-pro-werkbalk-open");
            }
            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Pro: " + ex); }
            finally
            {
                StorePackage.ForTest = false; Pro.Clock = keepClock; Pro.Shop = keepShop;
                Cfg.TrialStart = ""; Cfg.TrialSeen = ""; Cfg.ProKnown = false; Cfg.ProPlan = 0; Cfg.ProUntil = ""; Cfg.ProOver = ""; Pro.Init(Cfg); wasPro = true;
                SetTool(Tool.Mouse); L.Set("nl"); toolbar.Restyle();
            }
        }

        // Bekijk als: zoals een klant, en daarna alles precies weer van jou (ook het bestand met je instellingen)
        void TestView(string shots)
        {
            Action<bool, string> check = delegate(bool ok, string what) { Console.WriteLine("Bekijk als: " + what + " " + ok); if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Bekijk als klopt niet: " + what); } };
            Action<int> wait = delegate(int n) { for (int i = 0; i < n; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); } };
            Action<string> screen = delegate(string name)
            {
                wait(12);
                Rectangle r = Screen.PrimaryScreen.Bounds;
                using (Bitmap b = new Bitmap(r.Width, r.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); b.Save(Path.Combine(shots, name + ".png"), ImageFormat.Png); }
            };
            Func<string> all = delegate
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (System.Reflection.FieldInfo f in typeof(Settings).GetFields()) if (!f.IsStatic && !f.IsInitOnly) sb.Append(f.Name).Append('=').Append(f.GetValue(Cfg)).Append('\n');
                return sb.ToString();
            };
            int keepTheme = Cfg.ThemeIndex; string keepLayout = Cfg.BarLayout; bool keepUse = Cfg.Usage, hadUse = Usage.HasData, keepShared = Cfg.BoardShared;
            try
            {
                // een eigen versie die er anders uitziet dan standaard
                Cfg.ThemeIndex = 3; Cfg.BarLayout = "pen,gum,|,tekst,instellingen,afsluiten"; Cfg.Chalk = true; Cfg.Usage = true; Cfg.StampNext = 7; PenWidth = 11;
                ApplySettings(); SetTool(Tool.Pen); SetTool(Tool.Mouse); wait(5);
                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                Usage.Log("klik", "pen", "balk"); Usage.Flush(); bool had = Usage.HasData;
                SyncCfg(); Cfg.Save();
                SetBoardShared(false);   // scherm en bord apart: dan kan er iets door elkaar lopen
                Stroke pageLine = new Stroke(); pageLine.Tool = Tool.Pen; pageLine.Color = Color.Blue; pageLine.Width = 5; pageLine.Pts.Add(new PointF(300, 500)); pageLine.Pts.Add(new PointF(420, 520));
                pages[pageIndex].Add(pageLine); SaveNow(); Cfg.Save();
                string mine = all(), file = File.ReadAllText(Settings.FilePath); float w = PenWidth;
                List<Stroke> myScreen = screenStrokes; int myCount = strokes.Count, myPages = pages.Count, myPage = pageIndex, myUndo = undo.Count;
                string myFiles = File.ReadAllText(StrokeStore.CurrentPath) + File.ReadAllText(StrokeStore.BoardPath(pageIndex));
                check(myCount > 0, "er staat een tekening");

                ViewAs(0); screen("34-bekijk-proef");
                check(Viewing.On && Pro.State == Pro.Why.Trial && Pro.DaysLeft == 14, "proef");
                check(Cfg.ThemeIndex == 0 && Cfg.BarLayout == "" && !Cfg.MakerView && !Cfg.Usage && StorePackage.Active, "standaard zoals bij een klant");
                SetTool(Tool.Text); check(CurrentTool == Tool.Text, "in de proef is Tekst open");
                SetTool(Tool.Mouse);
                bool seesOwn = false; ForEachStroke(delegate(Stroke st) { if (st == pageLine) seesOwn = true; });
                check(seesOwn, "andere schermen aangesloten: ook je eigen tekening schuift mee");
                check(strokes.Count == 0, "een klant begint met een leeg scherm");
                // tekenen, het bord gebruiken, bewaren en alles wissen: niets daarvan mag bij jouw tekening komen
                Stroke its = pageLine.Clone(); Checkpoint(); strokes.Add(its); MarkChanged(); SaveNow(); SaveExplicit();
                SetBoard(Board.White); NewPage(); strokes.Add(its.Clone()); MarkChanged(); SaveNow(); CloseBoard(); ClearAll(); SaveNow(); RestorePrevious();
                check(File.ReadAllText(StrokeStore.CurrentPath) + File.ReadAllText(StrokeStore.BoardPath(myPage)) == myFiles, "je tekening op de schijf blijft zoals hij was");
                ViewAs(1); screen("34-bekijk-gratis");
                check(Pro.State == Pro.Why.Free && !DrawMode, "gratis");
                ProAsked = null; SetTool(Tool.Text); check(CurrentTool != Tool.Text && ProAsked != null, "Tekst op slot");
                ShowPro(Toolbar.NameOf("tekst")); wait(8); check(toolbar.ProCardForTest != null, "kaartje met de prijs");
                screen("34-bekijk-kaartje");
                if (toolbar.ProCardForTest != null) toolbar.ProCardForTest.BuyForTest(); wait(8);
                check(Pro.State == Pro.Why.Bought && ViewNow == 2, "doen alsof je koopt");
                ViewAs(2); wait(5); SetTool(Tool.Text); check(CurrentTool == Tool.Text, "Pro is open"); SetTool(Tool.Mouse);
                Usage.Clear(); check(had && Usage.HasData, "jouw gegevens over gebruik blijven staan");
                Cfg.StampNext = 3; Cfg.Save();
                check(File.ReadAllText(Settings.FilePath) == file, "er wordt niets van bewaard");
                foreach (string code in new[] { "nl", "en", "fr", "es", "pt", "tr", "ru", "ar", "zh" })
                {
                    L.Set(code); viewPill.Rebuild(); viewPill.Refresh(); wait(3);
                    check(viewPill.Width < Screen.PrimaryScreen.WorkingArea.Width / 2, "balkje past " + code);
                    if (code == "ru" || code == "ar") using (Bitmap b = new Bitmap(viewPill.Width, viewPill.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(viewPill.Location, Point.Empty, viewPill.Size); b.Save(Path.Combine(shots, "34-bekijk-balkje-" + code + ".png"), ImageFormat.Png); }
                }
                L.Set("nl");

                ViewOwn(false); wait(8);
                SyncCfg();
                check(!Viewing.On && !StorePackage.Active && Pro.State == Pro.Why.Own && viewPill == null, "weer je eigen versie");
                string now = all();
                check(now == mine && PenWidth == w, "alle instellingen terug");
                check(ReferenceEquals(strokes, myScreen) && strokes.Count == myCount && pages.Count == myPages && pageIndex == myPage && pages[pageIndex].Contains(pageLine) && !ReferenceEquals(pages[pageIndex], strokes) && undo.Count == myUndo, "je tekening en je bord terug");
                SaveNow(); check(File.ReadAllText(StrokeStore.CurrentPath) + File.ReadAllText(StrokeStore.BoardPath(myPage)) == myFiles, "en precies zo bewaard");
                if (now != mine) { string[] a = mine.Split('\n'), b = now.Split('\n'); for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) Console.WriteLine("  was " + a[i] + ", nu " + b[i]); }
                screen("34-bekijk-terug");
                // afsluiten terwijl je kijkt: ook dan je eigen instellingen
                ViewAs(1); ViewOwn(true); check(Cfg.ThemeIndex == 3 && Cfg.StampNext == 7 && !Viewing.On && ReferenceEquals(strokes, myScreen), "afsluiten tijdens het kijken");
                pages[pageIndex].Remove(pageLine);
            }
            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Bekijk als: " + ex); }
            finally
            {
                if (Viewing.On) ViewOwn(false);
                if (!hadUse) Usage.Clear();
                SetBoardShared(keepShared);
                Cfg.ThemeIndex = keepTheme; Cfg.BarLayout = keepLayout; Cfg.Chalk = false; Cfg.StampNext = 1; Cfg.Usage = keepUse; PenWidth = 4;
                ApplySettings(); SetTool(Tool.Mouse);
            }
        }

        // Glas: vergrote foto's via de videokaart (alleen dan zie je wat Windows er echt van maakt): balk en ingeklapt logo
        void TestGlassEdges(string shots)
        {
            int keepMode = Cfg.GlassMode;
            try
            {
                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                Cfg.GlassMode = 2; ApplySettings();
                for (int wi = 0; wi < 10; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                // van stand wisselen met glas aan: de vorm moet precies zo groot zijn als de balk (anders viel er een stuk weg)
                for (int round = 0; round < 2; round++)
                {
                    Cfg.Vertical = !Cfg.Vertical; ApplySettings();
                    for (int wi = 0; wi < 8; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                    W.RECT rb; int kind = GetWindowRgnBox(toolbar.Handle, out rb);
                    Size cs = toolbar.ClientSize;
                    bool fits = kind <= 1 || (rb.Right - rb.Left >= cs.Width && rb.Bottom - rb.Top >= cs.Height);   // precies: ook de laatste pixel (het randje)
                    Console.WriteLine("Glas na wisselen (" + (Cfg.Vertical ? "staand" : "liggend") + "): vorm " + (rb.Right - rb.Left) + "x" + (rb.Bottom - rb.Top) + ", balk " + cs.Width + "x" + cs.Height + ", past " + fits);
                    if (!fits) { Program.SelfTestErrors++; Console.Error.WriteLine("Glas: de vorm volgt de balk niet na wisselen van stand"); }
                }
                Rectangle tb = toolbar.Bounds;
                DupShot(new Rectangle(tb.X - 6, tb.Y - 6, Math.Min(tb.Width + 12, 220), tb.Height + 12), Path.Combine(shots, "32-glas-balk-x4.png"));
                CollapseAll();
                for (int wi = 0; wi < 15; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                Rectangle lt = toolbar.TileBoundsForTest;
                if (lt.Width > 0) DupShot(Rectangle.Inflate(lt, 8, 8), Path.Combine(shots, "32-glas-logo-x4.png"));
                Console.WriteLine("Glas: foto's gemaakt (logo " + lt + ")");
                ExpandAll();
            }
            catch (Exception ex) { Console.WriteLine("Glas foto's: " + ex.Message); }
            finally { Cfg.GlassMode = keepMode; ApplySettings(); }
        }

        [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr hwnd, out W.RECT r);

        // een stuk scherm via de videokaart (met het waas van Windows erin), vier keer vergroot
        static void DupShot(Rectangle r, string path)
        {
            r.Intersect(Screen.PrimaryScreen.Bounds);
            if (r.Width < 4 || r.Height < 4) return;
            DesktopDup d = DesktopDup.Create(r);
            if (d == null) return;
            try
            {
                d.Grab(300); d.Grab(100);
                using (Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb))
                {
                    BitmapData bd = b.LockBits(new Rectangle(0, 0, r.Width, r.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                    bool ok;
                    try { ok = d.CopyTo(bd.Scan0, bd.Stride); } finally { b.UnlockBits(bd); }
                    if (!ok) return;
                    using (Bitmap big = new Bitmap(r.Width * 4, r.Height * 4))
                    {
                        using (Graphics g = Graphics.FromImage(big)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(b, 0, 0, big.Width, big.Height); }
                        big.Save(path, ImageFormat.Png);
                    }
                }
            }
            finally { d.Dispose(); }
        }

        // Bord en scherm een tekening: "2 + 2" op je bureaublad komt op het bord, en wat je op het bord schrijft blijft staan als het bord dicht gaat
        void TestSharedBoard(Action<string> screen)
        {
            bool keepShared = Cfg.BoardShared;
            List<Stroke> keepScreen = screenStrokes; List<List<Stroke>> keepPages = new List<List<Stroke>>(pages); int keepIndex = pageIndex;
            try
            {
                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                if (BoardMode != Board.None) SetBoard(Board.None, false);
                SetBoardShared(true);
                Stroke a = new Stroke(); a.Tool = Tool.Text; a.Text = "2 + 2"; a.FontSize = 40; a.Color = Color.Red; a.Pts.Add(new PointF(300, 300));
                Checkpoint(); strokes.Add(a); StoreActive();
                SetBoard(Board.White, false);
                bool onBoard = strokes.Contains(a);
                Stroke b = new Stroke(); b.Tool = Tool.Pen; b.Color = Color.Blue; b.Width = 4; b.Pts.Add(new PointF(300, 380)); b.Pts.Add(new PointF(420, 380));
                Checkpoint(); strokes.Add(b); StoreActive();
                SetBoard(Board.None, false);
                bool stays = strokes.Contains(a) && strokes.Contains(b);
                // een nieuwe bordpagina: het scherm laat dan die pagina zien; terug naar pagina 1 en alles staat er weer
                SetBoard(Board.White, false); NewPage();
                bool fresh = strokes.Count == 0;
                Stroke c = new Stroke(); c.Tool = Tool.Pen; c.Color = Color.Green; c.Width = 4; c.Pts.Add(new PointF(300, 450)); c.Pts.Add(new PointF(420, 450));
                Checkpoint(); strokes.Add(c); StoreActive();
                SetBoard(Board.None, false);
                bool page2 = strokes.Contains(c) && !strokes.Contains(a);
                SetBoard(Board.White, false); PrevPage(); SetBoard(Board.None, false);
                bool page1 = strokes.Contains(a) && strokes.Contains(b) && !strokes.Contains(c);
                int count = StrokeCountAll();
                screen("30-bord-en-scherm-een-tekening");
                // uitzetten: scherm en bord weer elk hun eigen tekening (het scherm houdt een kopie)
                SetBoardShared(false);
                SetBoard(Board.White, false);
                Stroke d = new Stroke(); d.Tool = Tool.Pen; d.Color = Color.Black; d.Width = 4; d.Pts.Add(new PointF(300, 520)); d.Pts.Add(new PointF(420, 520));
                Checkpoint(); strokes.Add(d); StoreActive();
                SetBoard(Board.None, false);
                bool apart = !strokes.Contains(d) && strokes.Count == 2;
                Console.WriteLine("Bord en scherm een tekening: op het bord " + onBoard + ", blijft staan " + stays + ", nieuwe pagina leeg " + fresh + ", scherm toont pagina 2 " + page2 + ", terug op pagina 1 " + page1 + ", geteld " + count + " (3), uit: weer apart " + apart);
                if (!(onBoard && stays && fresh && page2 && page1 && count == 3 && apart)) { Program.SelfTestErrors++; Console.Error.WriteLine("Bord en scherm een tekening werkt niet goed"); }
            }
            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Bord en scherm een tekening: " + ex); }
            finally
            {
                if (BoardMode != Board.None) SetBoard(Board.None, false);
                Cfg.BoardShared = keepShared;
                screenStrokes = keepScreen; pages = keepPages; pageIndex = keepIndex; strokes = screenStrokes; undo.Clear(); redo.Clear(); pageHist.Clear();
                Rebuild(); RenderFrame();
            }
        }

        // Na een schermafbeelding in de gewone muisstand moet je overal op je scherm kunnen klikken.
        // We kijken op een rij plekken welk venster de klik zou krijgen: nooit een venster van NexusPen (behalve de werkbalk zelf).
        void TestClicksAfterShot()
        {
            try
            {
                if (settingsForm != null && settingsForm.Visible) settingsForm.Hide();
                if (BoardMode != Board.None) SetBoard(Board.None, false);
                SetTool(Tool.Mouse);
                for (int wi = 0; wi < 10; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                // verpixelen: een gewone klik (of een keer slepen) en je bent terug, nooit vast in de verpixelstand
                SetTool(Tool.Pixel);
                Rectangle wa0 = Screen.PrimaryScreen.WorkingArea;
                PointF pc = new PointF(wa0.X - vs.X + wa0.Width / 2, wa0.Y - vs.Y + wa0.Height / 2);
                SimDown(Mouse(MouseButtons.Left, pc)); SimUp(Mouse(MouseButtons.Left, pc));
                for (int wi = 0; wi < 5; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                bool back = !DrawMode;   // de muis: klikken gaan weer naar je programma's
                Console.WriteLine("Verpixelen: na een klik weer gewoon de muis " + back + " (gereedschap " + CurrentTool + ")");
                if (!back) { Program.SelfTestErrors++; Console.Error.WriteLine("Na verpixelen blijft NexusPen in de verpixelstand"); }
                string before = WhoGetsClicks();
                LastShotPath = null; Screenshot();
                for (int wi = 0; wi < 60; wi++) { Application.DoEvents(); System.Threading.Thread.Sleep(30); }
                string after = WhoGetsClicks();
                Console.WriteLine("Klikken voor de schermafbeelding: " + (before.Length == 0 ? "overal vrij" : before));
                Console.WriteLine("Klikken na de schermafbeelding: " + (after.Length == 0 ? "overal vrij" : after) + ", bewaard " + (LastShotPath != null));
                if (after.Length > 0) { Program.SelfTestErrors++; Console.Error.WriteLine("Na een schermafbeelding houdt NexusPen klikken tegen"); }
            }
            catch (Exception ex) { Program.SelfTestErrors++; Console.Error.WriteLine("Klikken na schermafbeelding: " + ex); }
        }

        string WhoGetsClicks()
        {
            StringBuilder sb = new StringBuilder();
            Rectangle ps = Screen.PrimaryScreen.WorkingArea;
            for (int gy = 1; gy <= 3; gy++)
                for (int gx = 1; gx <= 3; gx++)
                {
                    W.POINT p; p.X = ps.X + ps.Width * gx / 4; p.Y = ps.Y + ps.Height * gy / 4;
                    if (toolbar != null && toolbar.Visible && toolbar.Bounds.Contains(p.X, p.Y)) continue;
                    IntPtr h = W.GetAncestor(W.WindowFromPoint(p), 2);
                    if (h == IntPtr.Zero || !IsOurs(h)) continue;
                    Control c = Control.FromHandle(h);
                    sb.Append("(" + p.X + "," + p.Y + ") " + (c != null ? c.GetType().Name : "?") + " stijl " + W.GetWindowLong(h, -20).ToString("X") + "; ");
                }
            return sb.ToString();
        }

        // Een lijn tekenen zoals met de muis (60 bewegingen per seconde) en meten hoe snel elk beeldje op het scherm staat
        string MeasureDrawing(string label)
        {
            List<Stroke> keep = new List<Stroke>(strokes);
            Tool keepTool = CurrentTool;
            SetTool(Tool.Pen);
            Perf.Frame.Clear(); Perf.Ink.Clear();
            Rectangle pr = Screen.PrimaryScreen.Bounds;
            PointF a = new PointF(pr.X - vs.X + 80, pr.Y - vs.Y + 120);
            // los meten (zonder opname): hoe vaak bouwt Windows het scherm op, en hoe vaak ziet de videokaart iets nieuws?
            DesktopDup dup = null;
            if (label.StartsWith("zonder")) { try { dup = DesktopDup.Create(new Rectangle(pr.X, pr.Y, 640, 360)); if (dup != null) { dup.Grab(100); dup.Updates = 0; } } catch { dup = null; } }
            long dwm0 = DwmFrames();
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            SimDown(Mouse(MouseButtons.Left, a));
            int n = 120, late = 0; double last = 0;
            for (int i = 1; i <= n; i++)
            {
                double due = i * 1000.0 / 60;
                while (sw.Elapsed.TotalMilliseconds < due) System.Threading.Thread.Sleep(1);
                double now = sw.Elapsed.TotalMilliseconds;
                if (now - last > 34) late++;
                last = now;
                PointF p = new PointF(a.X + i * 4, a.Y + (float)Math.Sin(i / 9.0) * 60);
                SimMove(Mouse(MouseButtons.Left, p));
                if (measureFlush) DwmFlush();
                Application.DoEvents();
                if (dup != null) dup.Grab(0);
            }
            SimUp(Mouse(MouseButtons.Left, new PointF(a.X + n * 4, a.Y)));
            double total = sw.Elapsed.TotalMilliseconds;
            string r = label + ": " + n + " bewegingen in " + (int)total + " ms (verwacht " + (n * 1000 / 60) + "), " + late + " keer te laat, beeldje " + Perf.Frame.Percentile(0.5).ToString("0.0") + " ms (95%: " + Perf.Frame.Percentile(0.95).ToString("0.0") + ")";
            long dwm1 = DwmFrames();
            if (dwm0 >= 0 && dwm1 >= 0) r += ", Windows bouwde het scherm " + (int)Math.Round((dwm1 - dwm0) / (total / 1000.0)) + " keer per seconde op";
            if (dup != null) { r += ", videokaart zag " + (int)Math.Round(dup.Updates / (total / 1000.0)) + " nieuwe beelden per seconde"; dup.Dispose(); }
            strokes.Clear(); strokes.AddRange(keep); StoreActive(); Rebuild(); RenderFrame();
            SetTool(keepTool);
            return r;
        }

        void PerfTestDraw()
        {
            try
            {
                SetTool(Tool.Pen);
                strokes.Clear(); Rebuild(); RenderFrame();
                perfForceRender = true;
                Perf.Ink.Clear(); Perf.Frame.Clear();
                const int n = 2000;
                SimDown(Mouse(MouseButtons.Left, TestPoint(0, n)));
                for (int i = 1; i < n; i++)
                {
                    double t0 = Perf.Now;
                    SimMove(Mouse(MouseButtons.Left, TestPoint(i, n)));
                    testMove.Add(Perf.Now - t0);
                }
                // zo duurde het in 1.2.0: elk beeldje de hele lijn opnieuw tekenen
                if (current != null)
                {
                    Rectangle sb = StrokeBounds(current);
                    using (Bitmap tmp = new Bitmap(Math.Max(1, sb.Right), Math.Max(1, sb.Bottom), PixelFormat.Format32bppPArgb))
                    using (Graphics g = Graphics.FromImage(tmp))
                    {
                        Render.Setup(g);
                        double t0 = Perf.Now;
                        for (int k = 0; k < 10; k++) Render.Draw(g, current, 1f);
                        testOldFull = (Perf.Now - t0) / 10;
                    }
                    testArea = sb;
                    testWetPixels = FramePixels(sb);
                }
            }
            catch (Exception ex) { Program.SelfTestErrors++; Log.Error("Zelftest snelheid tekenen", ex); Console.Error.WriteLine(ex); }
        }

        void PerfTestRelease()
        {
            try
            {
                SimUp(Mouse(MouseButtons.Left, TestPoint(1999, 2000)));
                RenderFrame();
                if (testWetPixels != null)
                {
                    int[] dry = FramePixels(testArea);
                    testWetDiff = 0; testWetBig = 0; testInked = 0;
                    for (int i = 0; i < dry.Length; i++)
                    {
                        int a = dry[i], b = testWetPixels[i], d = 0;
                        for (int sh = 0; sh < 32; sh += 8) d = Math.Max(d, Math.Abs(((a >> sh) & 0xFF) - ((b >> sh) & 0xFF)));
                        if (((a >> 24) & 0xFF) > 1) testInked++;
                        if (d > 2) testWetDiff++;
                        if (d > 140) testWetBig++;
                    }
                }
            }
            catch (Exception ex) { Program.SelfTestErrors++; Log.Error("Zelftest snelheid loslaten", ex); Console.Error.WriteLine(ex); }
        }

        void PerfTestErase()
        {
            try
            {
                // een volle tekening: 500 korte lijnen verspreid over het scherm
                Random rnd = new Random(3);
                Rectangle pr = Screen.PrimaryScreen.Bounds;
                for (int i = 0; i < 500; i++)
                {
                    Stroke s = new Stroke(); s.Tool = Tool.Pen; s.Color = CurrentColor; s.Width = 4;
                    PointF a = new PointF(pr.X - vs.X + rnd.Next(pr.Width), pr.Y - vs.Y + rnd.Next(pr.Height));
                    for (int k = 0; k < 30; k++) { s.Pts.Add(a); a = new PointF(a.X + rnd.Next(-6, 9), a.Y + rnd.Next(-6, 7)); }
                    strokes.Add(s);
                }
                Rebuild(); RenderFrame();
                SetTool(Tool.Eraser);
                Perf.Erase.Clear();
                PointF p0 = new PointF(pr.X - vs.X + 20, pr.Y - vs.Y + pr.Height / 2f);
                SimDown(Mouse(MouseButtons.Left, p0));
                for (int i = 0; i < 300; i++)
                {
                    PointF p = new PointF(p0.X + i * (pr.Width - 40) / 300f, p0.Y + (float)Math.Sin(i / 20.0) * pr.Height * 0.3f);
                    double t0 = Perf.Now;
                    SimMove(Mouse(MouseButtons.Left, p));
                    testErase.Add(Perf.Now - t0);
                }
                SimUp(Mouse(MouseButtons.Left, p0));
            }
            catch (Exception ex) { Program.SelfTestErrors++; Log.Error("Zelftest snelheid gummen", ex); Console.Error.WriteLine(ex); }
        }

        void PerfTestReport(string shots)
        {
            perfForceRender = false;
            List<string> lines = new List<string>();
            lines.Add(App.Full + ": snelheid op deze pc (" + vs.Width + " x " + vs.Height + " pixels)");
            lines.Add(testMove.Summary());
            lines.Add(Perf.Ink.Summary());
            lines.Add(Perf.Frame.Summary());
            lines.Add(string.Format(CultureInfo.InvariantCulture, "Zo was het in 1.2.0 (hele lijn opnieuw per beeldje): {0:0.0} ms per beeldje, plus wachten op de timer (tot 16 ms)", testOldFull));
            lines.Add(testErase.Summary());
            lines.Add(Perf.Erase.Summary());
            lines.Add("Natte inkt tegen droge inkt: " + testWetDiff + " van " + testInked + " pixels een fractie anders, " + testWetBig + " duidelijk anders");
            lines.Add(Perf.Click.Summary());
            foreach (string l in lines) { Console.WriteLine(l); Log.Info("Zelftest. " + l); }
            try
            {
                using (Bitmap b = new Bitmap(1100, 40 + lines.Count * 30))
                using (Graphics g = Graphics.FromImage(b))
                using (Font f = new Font("Segoe UI", 15, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.White);
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    for (int i = 0; i < lines.Count; i++) g.DrawString(lines[i], f, i == 0 ? Brushes.Black : Brushes.DimGray, 14, 14 + i * 30);
                    b.Save(Path.Combine(shots, "15-snelheid.png"), ImageFormat.Png);
                }
            }
            catch (Exception ex) { Log.Error("Zelftest snelheid plaatje", ex); }
            // ruime grenzen: dit vangt het als het ooit weer per beeldje de hele lijn gaat tekenen
            if (testMove.Percentile(0.95) > 25) { Program.SelfTestErrors++; Console.Error.WriteLine("Te traag: inkt bij een lange lijn"); }
            if (testErase.Percentile(0.95) > 60) { Program.SelfTestErrors++; Console.Error.WriteLine("Te traag: gummen in een volle tekening"); }
            if (testWetBig > 20) { Program.SelfTestErrors++; Console.Error.WriteLine("Natte inkt wijkt te veel af van de droge inkt"); }
            strokes.Clear(); undo.Clear(); redo.Clear(); Rebuild();
            SetTool(Tool.Mouse);
        }

        // Zelftest: met T klikken en meteen typen, in zwart (met rand)
        void TypeTest()
        {
            try
            {
                SetColor(0);   // zwart
                SetTool(Tool.Text);
                PointF c = TestPoint(0, 1);
                SimDown(Mouse(MouseButtons.Left, new PointF(c.X - 200, c.Y)));
                foreach (char ch in "Ik ga met de trein.") OnKeyPress(new KeyPressEventArgs(ch));
                TypingKey(new KeyEventArgs(Keys.Enter));
                foreach (char ch in "Één, twee: café!") OnKeyPress(new KeyPressEventArgs(ch));
                if (typing == null || typing.Text != "Ik ga met de trein.\nÉén, twee: café!") { Program.SelfTestErrors++; Console.Error.WriteLine("Typen werkt niet"); }
                // als in een tekstverwerker: omhoog, naar het begin, een woord verder, iets invoegen, en een woord selecteren
                TypingKey(new KeyEventArgs(Keys.Up)); TypingKey(new KeyEventArgs(Keys.Home)); TypingKey(new KeyEventArgs(Keys.Control | Keys.Right));
                foreach (char ch in " echt") OnKeyPress(new KeyPressEventArgs(ch));
                TypingKey(new KeyEventArgs(Keys.Control | Keys.Right)); TypingKey(new KeyEventArgs(Keys.Control | Keys.Shift | Keys.Right));
                string want = "Ik echt ga met de trein.\nÉén, twee: café!";
                Console.WriteLine("Tekstverwerker: '" + (typing != null ? typing.Text.Replace("\n", " / ") : "") + "', geselecteerd '" + (ed != null ? ed.Selected : "") + "'");
                if (typing == null || typing.Text != want || ed.Selected != " met") { Program.SelfTestErrors++; Console.Error.WriteLine("Pijltjes of selecteren in de tekst werken niet"); }
                // sneltoetsen overal: in een ander programma alleen gereedschap en kleur met Ctrl+Shift, nooit Ctrl+Z of opslaan
                {
                    int keepMode = Cfg.ShortcutMode; Cfg.ShortcutMode = 0;
                    bool penOk = ShortcutAction(new KeyEventArgs(Keys.Control | Keys.Shift | Keys.P), true) != null;
                    bool colorOk = ShortcutAction(new KeyEventArgs(Keys.Control | Keys.Shift | Keys.D2), true) != null;
                    bool undoFree = ShortcutAction(new KeyEventArgs(Keys.Control | Keys.Z), true) == null && ShortcutAction(new KeyEventArgs(Keys.Control | Keys.S), true) == null;
                    bool plainFree = ShortcutAction(new KeyEventArgs(Keys.P), true) == null;
                    Cfg.ShortcutMode = keepMode;
                    bool ok = penOk && colorOk && undoFree && plainFree;
                    Console.WriteLine("Sneltoetsen in een ander programma: pen " + penOk + ", kleur " + colorOk + ", Ctrl+Z en Ctrl+S vrij " + undoFree + ", gewone letter vrij " + plainFree);
                    if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Sneltoetsen in een ander programma kloppen niet"); }
                }
                // misklik met de pen: een stip die je meteen gevolgd door de wijzer zette, gaat weg (en de geschiedenis klopt nog)
                {
                    int before = strokes.Count, undoBefore = undo.Count;
                    Stroke dot = new Stroke(); dot.Tool = Tool.Pen; dot.Color = Color.Red; dot.Width = 26; dot.Pts.Add(new PointF(300, 300));
                    Checkpoint(); List<Stroke> snap = undo[undo.Count - 1]; strokes.Add(dot); tapDot = dot; tapDotAt = DateTime.Now; tapUndoTop = snap;
                    DropTapDot("zelftest");
                    bool ok = strokes.Count == before && undo.Count == undoBefore && !strokes.Contains(dot);
                    // gumde je intussen iets (een eigen stap), dan blijft de stip staan en de stap van het gummen ook
                    Stroke dot2 = dot.Clone(); Checkpoint(); List<Stroke> snap2 = undo[undo.Count - 1]; strokes.Add(dot2); tapDot = dot2; tapDotAt = DateTime.Now; tapUndoTop = snap2;
                    Checkpoint(); int undoMid = undo.Count;   // zoals gummen of verplaatsen: een stap zonder nieuwe streep
                    DropTapDot("zelftest");
                    ok = ok && strokes.Contains(dot2) && undo.Count == undoMid;
                    strokes.Remove(dot2); undo.RemoveAt(undo.Count - 1); undo.RemoveAt(undo.Count - 1);
                    // een echte stip waar je daarna nog iets bij tekende, blijft staan
                    Stroke keep = new Stroke(); keep.Tool = Tool.Pen; keep.Color = Color.Red; keep.Width = 26; keep.Pts.Add(new PointF(320, 300));
                    Stroke after = new Stroke(); after.Tool = Tool.Pen; after.Color = Color.Red; after.Width = 4; after.Pts.Add(new PointF(340, 300)); after.Pts.Add(new PointF(380, 320));
                    strokes.Add(keep); tapDot = keep; tapDotAt = DateTime.Now; strokes.Add(after);
                    DropTapDot("zelftest");
                    ok = ok && strokes.Contains(keep);
                    strokes.Remove(keep); strokes.Remove(after); tapDot = null;
                    Console.WriteLine("Misklik-stip weggehaald, echte stip blijft: " + ok);
                    if (!ok) { Program.SelfTestErrors++; Console.Error.WriteLine("Misklik-stip wordt niet goed weggehaald"); }
                }
                // klopt het streepje met de getekende letters? per lettertype: verschil tussen de positie na elke letter en de inkt
                foreach (string fn in new string[] { "Nunito", "Andika", "Lexend", "Segoe UI" })
                {
                    Stroke ms = new Stroke(); ms.Tool = Tool.Text; ms.Text = "Het boek is echt niet gescand."; ms.FontName = fn; ms.FontSize = 64; ms.Outline = true; ms.OutlineWidth = 1; ms.Pts.Add(new PointF(0, 0));
                    float worst = 0, worstOld = 0;
                    using (TextLayout lay = new TextLayout(ms))
                    {
                        string l = ms.Text;
                        for (int k = 1; k <= l.Length; k++)
                        {
                            if (l[k - 1] == ' ') continue;
                            using (GraphicsPath gp = new GraphicsPath())
                            {
                                gp.AddString(l.Substring(0, k), lay.Family, (int)lay.Style, lay.Size, lay.Origin, StringFormat.GenericTypographic);
                                float ink = gp.GetBounds().Right;
                                float now = lay.X(0, k), old = lay.Origin.X + lay.Width(l.Substring(0, k));
                                worst = Math.Max(worst, Math.Abs(ink - now)); worstOld = Math.Max(worstOld, Math.Abs(ink - old));
                            }
                        }
                    }
                    Console.WriteLine("Streepje na letters, " + fn + ": grootste afstand tot de inkt " + worst.ToString("0.0") + " px (oude manier " + worstOld.ToString("0.0") + " px, letters 64 px)");
                }
                // tekst met rand in alle lettertypes: geen zwarte vakjes in letters als de t
                float ty = 40;
                foreach (string fn in new string[] { "Andika", "Nunito", "Lexend", "Atkinson Hyperlegible", "Patrick Hand", "Segoe UI", "Arial", "Calibri", "Verdana" })
                {
                    Stroke ts = new Stroke(); ts.Tool = Tool.Text; ts.Text = "testen " + fn; ts.FontName = fn; ts.FontSize = 40;
                    ts.Color = ColorTranslator.FromHtml("#FF8000"); ts.Outline = true; ts.OutlineWidth = 2; ts.OutlineColor = 0;
                    ts.Pts.Add(new PointF(40, 120 + ty)); ty += 52;
                    strokes.Add(ts);
                }
                Rebuild();
            }
            catch (Exception ex) { Program.SelfTestErrors++; Log.Error("Zelftest typen", ex); Console.Error.WriteLine(ex); }
        }

        void SetupTray()
        {
            tray = new NotifyIcon();
            UpdateTrayIcon();
            SetupTrayMenu();
            tray.DoubleClick += delegate { if (allHidden) ExpandAll(); else ToggleDraw(); };
            tray.BalloonTipClicked += OnBalloonClicked;
            tray.Visible = true;
        }

        void SetupTrayMenu()
        {
            if (tray == null) return;
            string tt = App.Name + "  (" + Cfg.HotkeyDraw + " = " + L.T("tekenen aan of uit") + ")";
            tray.Text = tt.Length > 63 ? tt.Substring(0, 63) : tt;   // Windows staat niet meer dan 63 tekens toe
            ContextMenu m = new ContextMenu();
            m.MenuItems.Add(L.T("Tekenen aan of uit") + "\t" + Cfg.HotkeyDraw, delegate { ToggleDraw(); });
            m.MenuItems.Add(L.T("Alles in- of uitklappen") + "\t" + Cfg.HotkeyHide, delegate { ToggleAllHidden(); });
            m.MenuItems.Add(L.T("Opslaan voor de volgende keer") + (Shortcuts.Combo("opslaan").Length > 0 ? "\t" + Shortcuts.Combo("opslaan") : ""), delegate { if (SaveExplicit() && toolbar != null) toolbar.SavedFeedback(); });
            m.MenuItems.Add(L.T("Schermafbeelding maken"), delegate { Screenshot(); });
            if (PendingUpdate != null && !StorePackage.Active) m.MenuItems.Add(L.F("Bijwerken naar {0}", PendingUpdate.Version), delegate { InstallUpdate(); });
            m.MenuItems.Add(L.T("Instellingen..."), delegate { ShowSettings(null); });
            m.MenuItems.Add(L.T("Werkbalk terugzetten"), delegate { if (allHidden) ExpandAll(); toolbar.ResetPosition(); });
            m.MenuItems.Add(L.T("Vorige tekening terughalen"), delegate { RestorePrevious(); });
            m.MenuItems.Add("-");
            m.MenuItems.Add(L.T("Noodstop: terug naar de muis"), delegate { EmergencyMouseMode(); });
            m.MenuItems.Add(L.T("Foutlog openen"), delegate
            {
                if (!File.Exists(Log.FilePath)) { MessageBox.Show(L.T("Er zijn nog geen fouten gelogd."), App.Name); return; }
                try { Process.Start(StorePackage.RealPath(Log.FilePath)); }
                catch { try { Process.Start(SettingsForm.Explorer, "/select,\"" + StorePackage.RealPath(Log.FilePath) + "\""); } catch (Exception ex) { Log.Error("Foutlog openen", ex); } }
            });
            m.MenuItems.Add(L.T("Afsluiten"), delegate { Close(); });
            ContextMenu old = tray.ContextMenu;
            tray.ContextMenu = m;
            if (old != null) old.Dispose();
        }

        Icon trayIcon, barIcon;

        void UpdateTrayIcon()
        {
            if (tray == null) return;
            try
            {
                Theme t = Theme;
                int size = SystemInformation.SmallIconSize.Width;
                Icon ic = Logo.MakeIcon(Math.Max(16, size), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
                tray.Icon = ic;
                // ook het logo voor de werkbalk, als die in de taakbalk staat (anders zie je het standaard-icoon van Windows)
                Icon big = Logo.MakeIcon(Math.Max(32, SystemInformation.IconSize.Width), t.Accent, Logo.LetterColor(t.Accent, t.OnAccent));
                if (toolbar != null) { Icon old = toolbar.Icon; toolbar.Icon = big; if (old != null && old != big && barIcon == old) old.Dispose(); }
                barIcon = big;
                if (trayIcon != null) trayIcon.Dispose();
                trayIcon = ic;
            }
            catch (Exception ex) { Log.Error("Icoon maken", ex); }
        }

        void SyncCfg()
        {
            Cfg.ColorIndex = ColorIndex; Cfg.PaletteIndex = PaletteIndex; Cfg.Width = PenWidth;
            Cfg.Tool = (LastDrawTool == Tool.Focus || LastDrawTool == Tool.Select || LastDrawTool == Tool.Loupe || LastDrawTool == Tool.Pixel) ? Tool.Pen : LastDrawTool;
            if (toolbar != null && toolbar.Visible) { Cfg.ToolbarX = toolbar.Left; Cfg.ToolbarY = toolbar.Top; }
        }

        bool makerBefore;
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Program.Quitting = true;   // de waakhond laat ons rustig afsluiten (bewaren kan op een schoolnetwerk even duren)
            try { CloseAllLoupes(); if (lesTimer != null && !lesTimer.IsDisposed) lesTimer.Dispose(); } catch { }
            try { CloseTextInput(true); } catch (Exception ex) { Log.Error("Tekst afmaken bij afsluiten", ex); }   // getypte tekst niet kwijtraken
            try { FinishRecordingNow(); } catch (Exception ex) { Log.Error("Opname afmaken bij afsluiten", ex); }   // een lopende opname netjes afmaken
            for (int i = 1; i <= 3; i++) W.UnregisterHotKey(Handle, i);
            RemoveKeyHook();
            SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            timer.Stop();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            // keek je als een klant: je eigen instellingen terug (die waren al bijgewerkt, ook waar je balk stond)
            if (Viewing.On) ViewOwn(true); else SyncCfg();
            if (Program.SelfTest) Cfg.MakerView = makerBefore;
            Cfg.Save();
            SaveNow();
            // "Tekening bewaren: Nooit": dan ook echt niets laten staan (niet bij bijwerken: dan komt je tekening na de update terug)
            if (Cfg.KeepDrawing == 0 && !File.Exists(Updates.FlagPath)) { try { StrokeStore.WipeDrawings(); } catch (Exception ex) { Log.Error("Tekening wissen bij afsluiten", ex); } }
            Usage.ToolChanged(null);
            Usage.Log("stop", "", "");
            Usage.Flush();
            try { File.Delete(StrokeStore.LockPath); } catch { }
            if (Cfg.Usage || Program.SelfTest) Perf.LogSummary();   // ook tellingen in de foutlog alleen als je bijhouden aan hebt
            Log.Info("Netjes afgesloten");
            FreeBuffers();
            base.OnFormClosed(e);
        }

        // De cursor van de tekenlaag. We zetten hem alleen als de muis echt boven de tekenlaag is,
        // anders flitst bij een klik op de werkbalk heel even de stempel of de pen op de knop.
        Cursor overlayCursor = Cursors.Cross;

        void SetOverlayCursor(Cursor c)
        {
            if (c == null) return;
            overlayCursor = c;
            try
            {
                Point mp = Control.MousePosition;
                if (IsHandleCreated && W.WindowFromPoint(new W.POINT(mp.X, mp.Y)) == Handle) W.SetCursor(c.Handle);
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0020 && (m.LParam.ToInt64() & 0xFFFF) == 1)   // WM_SETCURSOR boven de tekenlaag
            {
                W.SetCursor(overlayCursor.Handle); m.Result = new IntPtr(1); return;
            }
            if (m.Msg == W.WM_DPICHANGED) { m.Result = IntPtr.Zero; BeginInvoke((MethodInvoker)delegate { FitToScreens(false); }); return; } // de tekenlaag zelf nooit laten schalen, wel weer passend maken
            if (m.Msg >= 0x0245 && m.Msg <= 0x0247) ReadPenPressure(m.WParam);   // pen bewogen, neergezet of opgetild: druk onthouden (daarna maakt Windows er gewone muis van)
            if (m.Msg == W.WM_TABLET_QUERYSYSTEMGESTURESTATUS) { m.Result = new IntPtr(W.TABLET_FLAGS); return; }
            if (m.Msg == W.WM_DISPLAYCHANGE) OnDisplayChanged(this, EventArgs.Empty);
            if (m.Msg == W.WM_HOTKEY)
            {
                switch (m.WParam.ToInt32())
                {
                    case 1: ToggleDraw(); break;
                    case 2: ToggleAllHidden(); break;
                    case 3: ToggleRecording(); break;
                }
                return;
            }
            base.WndProc(ref m);
        }
    }
}
