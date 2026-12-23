using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NexusPen
{
    // Deel van de tekenlaag (Overlay): opnemen. Kiezen wat (dit scherm, een venster of een stuk), aftellen, opnemen, bewaren.
    partial class Overlay
    {
        ScreenRecorder recorder;
        RecordPill recordPill;
        RecordShade recordShade;
        RecordCountdown recordCountdown;
        RecordDone recordDone;
        RecordFrame recordFrame;   // rode rand om wat er wordt opgenomen (komt zelf niet in beeld)
        bool recordStopping;

        public bool Recording { get { return recorder != null; } }

        public static string RecordDirDefault { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "NexusPen"); } }
        public string RecordDir { get { return string.IsNullOrEmpty(Cfg.RecordFolder) ? RecordDirDefault : Cfg.RecordFolder; } }

        // Vragen waar een bestand heen moet: het venster van Windows, altijd boven de tekenlaag en het bord. null = toch niet.
        public string AskSavePath(string title, string dir, string name, string filter)
        {
            if (ChoosingImage) return null;
            ChoosingImage = true;   // de waakhond en het bovenop houden laten Windows even met rust
            Form owner = null;
            try
            {
                owner = new Form();
                owner.FormBorderStyle = FormBorderStyle.None; owner.ShowInTaskbar = false; owner.TopMost = true;
                owner.StartPosition = FormStartPosition.Manual; owner.Size = new Size(1, 1); owner.Opacity = 0;
                Point m = Control.MousePosition; owner.Location = new Point(m.X, m.Y);
                owner.Show();
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Title = title; d.FileName = name; d.Filter = filter; d.OverwritePrompt = true; d.AddExtension = true;
                    try { Directory.CreateDirectory(dir); d.InitialDirectory = dir; } catch { }
                    if (d.ShowDialog(owner) == DialogResult.OK) return d.FileName;
                }
            }
            catch (Exception ex) { Log.Error("Vragen waar bewaren", ex); }
            finally
            {
                ChoosingImage = false;
                if (owner != null) { try { owner.Close(); owner.Dispose(); } catch { } }
            }
            return null;
        }

        // De knop en de sneltoets: starten (met het venstertje) of stoppen
        public void ToggleRecording()
        {
            if (recorder != null) { StopRecording(true); return; }
            if (recordShade != null || recordCountdown != null) { CancelRecordSetup(); return; }
            BeginRecording(Cfg.RecordArea);
        }

        // Kiezen wat er wordt opgenomen: dit scherm meteen, een venster of een stuk eerst aanwijzen
        Point recordWindowOffset;
        public bool InkOutOfCapture { get { return inkExcluded; } }   // voor het glas: dan leggen we de tekening er zelf in
        bool inkExcluded;   // de tekenlaag staat tijdens de opname buiten de opname van Windows (we leggen hem er zelf in)

        // na de opname: de tekenlaag weer gewoon zichtbaar voor schermdelen en opnames
        void RestoreInkCapture()
        {
            if (!inkExcluded) return;
            // eerst de opname laten ophouden met erover leggen (anders een paar beelden met de tekening dubbel)
            if (recorderForInk != null) { recorderForInk.InkExcluded = false; recorderForInk.InkSource = null; recorderForInk = null; }
            inkExcluded = false;
            if (IsHandleCreated) W.ExcludeFromCapture(Handle, false);
        }

        // voor een schermafbeelding tijdens het opnemen: de tekenlaag even weer meenemen
        public void WithInkCapturable(Action a)
        {
            if (!inkExcluded || !IsHandleCreated) { a(); return; }
            ScreenRecorder rec = recorderForInk;
            if (rec != null) rec.InkPaused = true;   // de opname ziet de tekenlaag nu zelf: niet dubbel erover
            W.ExcludeFromCapture(Handle, false);
            try { try { W.DwmFlush(); } catch { } a(); }
            finally
            {
                if (inkExcluded) W.ExcludeFromCapture(Handle, true);
                if (rec != null) { try { W.DwmFlush(); } catch { } rec.InkPaused = false; }
            }
        }
        ScreenRecorder recorderForInk;

        // welke vensters van NexusPen op je scherm boven de tekenlaag liggen (en in het filmpje horen)
        void UpdateInkCovers()
        {
            System.Collections.Generic.List<Rectangle> l = new System.Collections.Generic.List<Rectangle>();
            if (TimerVisible) l.Add(lesTimer.Bounds);
            foreach (Loupe lp in pinnedLoupes)
            {
                if (lp == null || lp.IsDisposed) continue;
                if (lp.Visible) l.Add(lp.Bounds);
                if (lp.Strip != null && !lp.Strip.IsDisposed && lp.Strip.Visible) l.Add(lp.Strip.Bounds);
            }
            if (Cfg.RecordShowBar && toolbar != null && toolbar.Visible) { if (W.ScaleForTest > 0) AdBarCovers(l); else l.Add(toolbar.Bounds); }
            inkCovers = l.ToArray();
        }

        public void BeginRecording(int area)
        {
            if (recorder != null || recordStopping) return;
            if (NeedPro(Toolbar.NameOf("opnemen"))) return;
            if (!ScreenRecorder.Available)
            {
                if (toolbar != null) toolbar.ShowToast(L.T("Opnemen lukt niet op deze computer: het mediapakket van Windows ontbreekt."), "", null, "info");
                return;
            }
            CloseTextInput(true);
            if (toolbar != null) toolbar.ClosePopups();
            Usage.Log("opnemen", "kiezen", area == 1 ? "venster" : area == 2 ? "stuk" : "scherm");
            // altijd eerst laten zien wat er wordt opgenomen, met Start (ook bij Dit scherm)
            recordShade = new RecordShade(this, Math.Max(0, Math.Min(2, area)), delegate(Rectangle r) { IntPtr hw = recordShade != null ? recordShade.PickedWindow : IntPtr.Zero; if (recordShade != null) recordWindowOffset = recordShade.PickedOffset; recordShade = null; StartCountdown(r, hw); }, delegate { recordShade = null; });
            recordShade.Owner = this;   // eigendom van de tekenlaag: dan houdt Windows hem er altijd boven (ook boven het bord)
            recordShade.Show();
        }

        void CancelRecordSetup()
        {
            if (recordShade != null && !recordShade.IsDisposed) recordShade.Close();
            recordShade = null;
            if (recordCountdown != null && !recordCountdown.IsDisposed) recordCountdown.Close();
            recordCountdown = null;
            CloseRecordFrame();
        }

        void ShowRecordFrame(Rectangle r)
        {
            CloseRecordFrame();
            recordFrame = new RecordFrame(r);
            recordFrame.Owner = this;
            recordFrame.Show();
        }

        void CloseRecordFrame() { if (recordFrame != null && !recordFrame.IsDisposed) recordFrame.Close(); recordFrame = null; }

        void StartCountdown(Rectangle r, IntPtr window)
        {
            r.Intersect(SystemInformation.VirtualScreen);
            if (r.Width < 40 || r.Height < 40) return;
            int secs = Cfg.RecordCountdown == 0 ? 0 : Cfg.RecordCountdown == 2 ? 5 : 3;
            ShowRecordFrame(r);   // je ziet meteen wat er straks in beeld is
            if (secs == 0) { StartRecording(r, window); return; }
            recordCountdown = new RecordCountdown(this, secs, delegate { recordCountdown = null; StartRecording(r, window); }, delegate { recordCountdown = null; CloseRecordFrame(); });
            recordCountdown.Owner = this;
            recordCountdown.ShowAt(new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
        }

        void StartRecording(Rectangle r, IntPtr window)
        {
            if (recorder != null) return;
            // de map: de gekozen map, en lukt die niet, dan Video's\NexusPen
            string dir = RecordDir;
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex) { Log.Error("Opnamemap", ex); dir = RecordDirDefault; try { Directory.CreateDirectory(dir); } catch { } }
            string path = Path.Combine(dir, L.T("Opname") + " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".mp4");
            int maxH = Cfg.RecordQuality == 0 ? 720 : Cfg.RecordQuality == 1 ? 1080 : 0;
            int mic = Cfg.RecordMic ? Mic.Find(Cfg.RecordMicName) : -1;
            ScreenRecorder rec = new ScreenRecorder(r, path, maxH, mic, Cfg.RecordFps);
            // (deel je ook je scherm, dan niet: anders zien je cursisten in Teams of Zoom je tekening niet zolang je opneemt)
            if (window == IntPtr.Zero && !Cfg.RecordWhileSharing && W.ExcludeFromCapture(Handle, true))
            {
                // Dit scherm of een stuk: Windows geeft de tekenlaag maar af en toe door aan de opname (schokkerig).
                // Daarom laat de opname de tekenlaag weg en legt NexusPen je tekening zelf over elk beeld.
                inkExcluded = true;
                inkHwnd = Handle;
                rec.InkSource = CopyInk;
                rec.InkExcluded = true;
                UpdateInkCovers();
                recorderForInk = rec;
            }
            if (window != IntPtr.Zero)
            {
                // Een venster: alleen dat venster in het filmpje, met je tekening erover (die geeft de tekenlaag zelf)
                rec.Window = window;
                rec.WindowOffset = recordWindowOffset;
                inkHwnd = Handle;
                rec.InkSource = CopyInk;
            }
            // de werkbalk en zijn venstertjes niet in het filmpje (tenzij je dat anders koos)
            BarForm.RecordingHides = !Cfg.RecordShowBar;
            ApplyCaptureAll();
            Program.Busy(15);   // microfoon en videokaart klaarzetten kan even duren (een bluetooth-headset): dat is geen vastlopen
            try { rec.Start(); }
            catch (Exception ex)
            {
                Log.Error("Opnemen starten", ex);
                RestoreInkCapture();
                BarForm.RecordingHides = false; ApplyCaptureAll();
                CloseRecordFrame();
                if (toolbar != null) toolbar.ShowToast(L.T("Opnemen lukt niet") + ": " + ex.Message, "", null, "info");
                return;
            }
            recorder = rec;
            recordPill = new RecordPill(this, rec);
            recordPill.S = W.UiScaleAt(new Point(r.X + r.Width / 2, r.Y));
            recordPill.Rebuild();
            recordPill.Location = PillPlace(r, recordPill.Size);
            recordPill.Owner = this;
            recordPill.Show();
            if (toolbar != null) toolbar.Invalidate();
            Usage.Log("opnemen", "start", rec.Width + "x" + rec.Height + (mic >= 0 ? " met microfoon" : ""));
        }

        // De opnamebalk: buiten wat er wordt opgenomen als dat kan (erboven, anders eronder), anders bovenin of onderin het stuk.
        // Nooit over de werkbalk of het logo heen, en altijd helemaal op het scherm. (Hij komt zelf nooit in de opname.)
        public Point PillPlace(Rectangle r, Size s)
        {
            Rectangle wa = Screen.FromRectangle(r).WorkingArea;
            int gap = 10;
            Rectangle bar = Rectangle.Empty;
            if (toolbar != null && toolbar.Visible) bar = toolbar.Bounds;
            int cx = r.X + (r.Width - s.Width) / 2;
            Point[] tries =
            {
                new Point(cx, r.Top - s.Height - gap),         // boven het stuk
                new Point(cx, r.Bottom + gap),                 // onder het stuk
                new Point(cx, r.Bottom - s.Height - gap * 3),  // onderin het stuk (hele scherm: boven de taakbalk)
                new Point(cx, r.Top + gap * 3),                // bovenin het stuk
                new Point(r.Right - s.Width - gap * 3, r.Bottom - s.Height - gap * 3),
                new Point(r.X + gap * 3, r.Bottom - s.Height - gap * 3),
            };
            foreach (Point p in tries)
            {
                Rectangle pr = new Rectangle(p, s);
                if (!wa.Contains(pr)) continue;
                if (!bar.IsEmpty && pr.IntersectsWith(Rectangle.Inflate(bar, gap, gap))) continue;
                return p;
            }
            return new Point(Math.Max(wa.Left, Math.Min(wa.Right - s.Width, cx)), wa.Bottom - s.Height - gap);
        }

        public void PauseRecording()
        {
            if (recorder == null) return;
            recorder.SetPaused(!recorder.Paused);
            if (recordPill != null) recordPill.Invalidate();
        }

        // Elke kwartseconde vanuit de opnamebalk: is er iets misgegaan (bijv. een vol station)? Dan netjes stoppen en bewaren wat er is.
        public void CheckRecording()
        {
            if (recorder != null && (recorder.Error != null || recorder.DiskFull) && !recordStopping) { StopRecording(true); return; }
            if (recorder != null) UpdateInkCovers();
            // een venster dat je verschuift: de rode rand gaat mee
            if (recorder != null && recorder.Window != IntPtr.Zero && recordFrame != null && !recordFrame.IsDisposed) recordFrame.MoveTo(recorder.CurrentRect);
        }

        // Stoppen: bewaren (save) of weggooien. Het afronden gebeurt naast NexusPen, dan blijft alles soepel.
        public void StopRecording(bool save)
        {
            ScreenRecorder rec = recorder;
            if (rec == null || recordStopping) return;
            recordStopping = true;
            recorder = null;
            if (recordPill != null) { recordPill.Close(); recordPill = null; }
            CloseRecordFrame();
            RestoreInkCapture();
            BarForm.RecordingHides = false;
            ApplyCaptureAll();
            if (toolbar != null) toolbar.Invalidate();
            TimeSpan len = rec.Elapsed;
            Rectangle where = rec.Region;
            Thread t = new Thread(delegate()
            {
                bool ok = false;
                try { if (save) ok = rec.Stop(); else rec.Discard(); }
                catch (Exception ex) { Log.Error("Opnemen stoppen", ex); }
                Bitmap thumb = rec.TakeThumbnail();
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        recordStopping = false;
                        if (!save) { if (thumb != null) thumb.Dispose(); Usage.Log("opnemen", "weggegooid", ""); return; }
                        string final = rec.FilePath;
                        if (ok && File.Exists(final) && Cfg.RecordAsk)
                        {
                            // elke keer vragen waar het filmpje heen moet (annuleren: het blijft in de gewone map)
                            string to = AskSavePath(L.T("Opname bewaren"), Path.GetDirectoryName(final), Path.GetFileName(final), "MP4|*.mp4");
                            if (to != null && !string.Equals(Path.GetFullPath(to), Path.GetFullPath(final), StringComparison.OrdinalIgnoreCase))
                            {
                                // verplaatsen kan even duren (een USB-stick of netwerkmap): dat gebeurt naast NexusPen, dan blijft tekenen soepel
                                string from = final; Bitmap th = thumb;
                                Thread mv = new Thread(delegate()
                                {
                                    string got = MoveRecording(from, to);
                                    try { BeginInvoke((MethodInvoker)delegate { RecordSaved(rec, got ?? from, th, len, where, got == null); }); }
                                    catch (Exception) { if (th != null) th.Dispose(); }
                                });
                                mv.IsBackground = false; mv.Name = "NexusPen opname verplaatsen"; mv.Start();
                                return;
                            }
                        }
                        RecordSaved(rec, ok ? final : null, thumb, len, where, false);
                    });
                }
                catch (Exception) { recordStopping = false; }   // NexusPen is al dicht
            });
            t.IsBackground = false;   // het filmpje altijd afmaken, ook als NexusPen intussen sluit
            t.Name = "NexusPen opname afronden";
            t.Start();
        }

        // Het filmpje naar de gekozen plek: eerst als kopie met een tijdelijke naam, pas als die er helemaal staat
        // komt hij op zijn plek en gaat het origineel weg. Zo raak je nooit je opname kwijt. null = niet gelukt.
        static string MoveRecording(string from, string to)
        {
            string tmp = to + ".nexuspen-tmp";
            try
            {
                File.Copy(from, tmp, true);
                if (File.Exists(to)) File.Delete(to);
                File.Move(tmp, to);
                try { File.Delete(from); } catch (Exception ex) { Log.Error("Opname origineel weghalen", ex); }
                return to;
            }
            catch (Exception ex)
            {
                Log.Error("Opname verplaatsen", ex);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return null;
            }
        }

        // Klaar: het kaartje met het filmpje (of een melding als het mislukt is)
        void RecordSaved(ScreenRecorder rec, string final, Bitmap thumb, TimeSpan len, Rectangle where, bool moveFailed)
        {
            bool ok = final != null && File.Exists(final);
            if (rec.DiskFull && toolbar != null) toolbar.ShowToast(L.T("De opname is gestopt: de schijf is bijna vol"), "", null, "info");
            if (moveFailed && toolbar != null) toolbar.ShowToast(L.T("Verplaatsen lukte niet"), L.T("de opname staat in de gewone map"), Path.GetDirectoryName(final), "info");
            if (ok)
            {
                if (recordDone == null || recordDone.IsDisposed) { recordDone = new RecordDone(this); recordDone.Owner = this; }
                recordDone.ShowFor(final, thumb, len, where);
                Usage.Log("opnemen", "bewaard", ((int)len.TotalSeconds) + " s, " + rec.FramesWritten + " beelden, " + rec.FramesSkipped + " overgeslagen");
            }
            else
            {
                if (thumb != null) thumb.Dispose();
                if (toolbar != null) toolbar.ShowToast(L.T("De opname is mislukt") + (rec.Error != null ? ": " + rec.Error : "."), "", null, "info");
            }
        }

        // NexusPen sluit tijdens een opname: eerst het filmpje afmaken (anders is het bestand kapot)
        void FinishRecordingNow()
        {
            CancelRecordSetup();
            ScreenRecorder rec = recorder;
            if (rec == null) return;
            recorder = null;
            RestoreInkCapture();
            BarForm.RecordingHides = false;
            try { rec.Stop(30000); } catch (Exception ex) { Log.Error("Opnemen afronden bij sluiten", ex); }   // bij afsluiten niet eindeloos wachten (het filmpje is in stukjes al bewaard)
        }

        // Schermen veranderd (beamer los, andere resolutie): wat er is opgenomen bewaren
        void RecordingScreensChanged()
        {
            if (recorder != null)
            {
                StopRecording(true);
                if (toolbar != null) toolbar.ShowToast(L.T("De schermen veranderden: de opname is gestopt en bewaard."), "", null, "info");
            }
            CancelRecordSetup();
        }

        void ApplyCaptureAll()
        {
            if (toolbar != null) toolbar.ApplyCaptureToAll();
        }

        // de opnamebalk, het aftellen en het kaartje boven de tekenlaag houden
        public void KeepRecordingOnTop()
        {
            foreach (Form f in new Form[] { recordShade, recordFrame, recordPill, recordCountdown, recordDone })
                if (f != null && !f.IsDisposed && f.Visible && f.IsHandleCreated) W.KeepOnTop(f.Handle);
        }
    }
}
