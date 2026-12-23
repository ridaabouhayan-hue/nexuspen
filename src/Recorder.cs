using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace NexusPen
{
    // ------------------------------------------------------------------ Opnemen: een stuk van het scherm als MP4-filmpje
    // Alles met wat er al in Windows zit: Windows Media Foundation maakt het filmpje (H.264, met de videokaart als die kan),
    // het scherm wordt met GDI gekopieerd (dan komt je tekening mee) en de microfoon via waveIn.
    // Alles gebeurt op eigen draden: NexusPen zelf blijft soepel tijdens het opnemen.
    sealed class ScreenRecorder
    {
        public readonly Rectangle Region;     // wat er wordt opgenomen (schermpixels)
        public IntPtr Window;                  // Een venster: alleen dit venster opnemen (Windows Graphics Capture)
        public Point WindowOffset = new Point(int.MinValue, 0);   // waar het stuk binnen het venster begint (bij het kiezen bepaald)
        public volatile Func<Rectangle, IntPtr, int, Rectangle> InkSource;
        public volatile bool InkExcluded;      // de tekenlaag staat buiten de opname van Windows (dan leggen wij hem erover)
        public volatile bool InkPaused;        // even niet (een schermafbeelding tijdens het opnemen)   // je tekening op een stuk scherm (van de tekenlaag), voor over het venster
        Rectangle current;                     // waar het opgenomen stuk nu op het scherm staat (een venster kan verschuiven)
        public Rectangle CurrentRect { get { lock (thumbLock) return current; } }
        public readonly string FilePath;
        public readonly int Width, Height;    // de maat van het filmpje (even getallen)
        public readonly int Fps;
        readonly int micDevice;                // -1: geen microfoon, anders het nummer (0x...FFFF = standaard van Windows)

        IMFSinkWriter writer;
        int videoStream = -1, audioStream = -1;
        readonly object writeLock = new object();
        Thread videoThread, audioThread;
        volatile bool running, paused;
        readonly Stopwatch clock = new Stopwatch();
        long pausedTicks;                      // hoe lang er in totaal op pauze is gedrukt (100 ns)
        long pauseStart;
        public volatile string Error;          // iets misgegaan: dan stopt de opname en staat hier waarom
        public volatile float MicLevel;        // 0..1, voor het metertje
        public volatile bool MicWorks;
        Bitmap thumb;                          // een klein plaatje van het laatste beeld (voor het kaartje na afloop)
        readonly object thumbLock = new object();
        public int FramesWritten, FramesSkipped;

        public ScreenRecorder(Rectangle region, string path, int maxHeight, int micDevice) : this(region, path, maxHeight, micDevice, 30) { }

        public ScreenRecorder(Rectangle region, string path, int maxHeight, int micDevice, int fps)
        {
            Fps = fps >= 60 ? 60 : 30;
            Region = region;
            FilePath = path;
            this.micDevice = micDevice;
            float k = maxHeight > 0 && region.Height > maxHeight ? maxHeight / (float)region.Height : 1f;
            // de H.264-maker van Windows: even maten, en niet groter dan 4096 breed
            k = Math.Min(k, 4096f / Math.Max(1, region.Width));
            Width = Math.Max(64, ((int)(region.Width * k)) & ~1);
            Height = Math.Max(64, ((int)(region.Height * k)) & ~1);
        }

        public bool Paused { get { return paused; } }
        public TimeSpan Elapsed { get { long t = clock.Elapsed.Ticks - pausedTicks - (paused ? clock.Elapsed.Ticks - pauseStart : 0); return TimeSpan.FromTicks(Math.Max(0, t)); } }

        // Kan deze computer filmpjes maken? (Windows N zonder mediapakket kan het niet)
        static int available = -1;
        public static bool Available
        {
            get
            {
                if (available >= 0) return available == 1;
                try { available = MF.MFStartup(0x20070, 0) == 0 ? 1 : 0; if (available == 1) MF.MFShutdown(); }
                catch (Exception) { available = 0; }
                return available == 1;
            }
        }

        // Starten. Alles van Media Foundation gebeurt op de beelddraad zelf (een object van Windows mag niet zomaar
        // van draad wisselen); hier wachten we alleen tot die draad klaarstaat of zegt wat er misging.
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        Exception startError;

        public void Start()
        {
            running = true;
            videoThread = new Thread(VideoMain); videoThread.IsBackground = true; videoThread.Name = "NexusPen opname beeld"; videoThread.Priority = ThreadPriority.BelowNormal;   // je pen gaat voor: tekenen moet altijd soepel blijven
            videoThread.SetApartmentState(ApartmentState.MTA);
            videoThread.Start();
            if (!ready.WaitOne(10000)) { running = false; throw new InvalidOperationException("Opnemen start niet (te traag)"); }
            if (startError != null) { running = false; videoThread.Join(2000); throw startError; }
        }

        void Setup()
        {
            if (MF.MFStartup(0x20070, 0) != 0) throw new InvalidOperationException("Media Foundation start niet");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                IMFAttributes attrs;
                MF.Check(MF.MFCreateAttributes(out attrs, 2));
                attrs.SetUINT32(MF.MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, 1);
                // in stukjes van een paar seconden: valt de stroom uit of crasht er iets, dan speelt alles tot dat moment gewoon af
                attrs.SetGUID(MF.MF_TRANSCODE_CONTAINERTYPE, MF.MFTranscodeContainerType_FMPEG4);
                MF.Check(MF.MFCreateSinkWriterFromURL(FilePath, IntPtr.Zero, attrs, out writer));
                Marshal.ReleaseComObject(attrs);

                // video: H.264 eruit, RGB32 erin (Windows zet het om)
                IMFMediaType outV, inV;
                MF.Check(MF.MFCreateMediaType(out outV));
                outV.SetGUID(MF.MF_MT_MAJOR_TYPE, MF.MFMediaType_Video);
                outV.SetGUID(MF.MF_MT_SUBTYPE, MF.MFVideoFormat_H264);
                outV.SetUINT32(MF.MF_MT_AVG_BITRATE, (int)Math.Min(20000000, Math.Max(1500000, (long)Width * Height * Fps / 14)));   // schermbeeld: ongeveer 4,5 Mbit bij 1080p
                outV.SetUINT32(MF.MF_MT_INTERLACE_MODE, 2);
                outV.SetUINT64(MF.MF_MT_FRAME_SIZE, ((long)Width << 32) | (uint)Height);
                outV.SetUINT64(MF.MF_MT_FRAME_RATE, ((long)Fps << 32) | 1);
                outV.SetUINT64(MF.MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1);
                outV.SetUINT32(MF.MF_MT_MAX_KEYFRAME_SPACING, Fps * 2);   // om de 2 seconden een heel beeld: dan is een afgebroken filmpje tot vlak voor het einde te zien
                MF.Check(writer.AddStream(outV, out videoStream));
                MF.MFCreateMediaType(out inV);
                inV.SetGUID(MF.MF_MT_MAJOR_TYPE, MF.MFMediaType_Video);
                inV.SetGUID(MF.MF_MT_SUBTYPE, MF.MFVideoFormat_RGB32);
                inV.SetUINT32(MF.MF_MT_INTERLACE_MODE, 2);
                inV.SetUINT64(MF.MF_MT_FRAME_SIZE, ((long)Width << 32) | (uint)Height);
                inV.SetUINT64(MF.MF_MT_FRAME_RATE, ((long)Fps << 32) | 1);
                inV.SetUINT64(MF.MF_MT_PIXEL_ASPECT_RATIO, (1L << 32) | 1);
                inV.SetUINT32(MF.MF_MT_DEFAULT_STRIDE, -(Width * 4));   // van onder naar boven, zoals Windows het verwacht
                MF.Check(writer.SetInputMediaType(videoStream, inV, null));
                Marshal.ReleaseComObject(outV); Marshal.ReleaseComObject(inV);

                // microfoon: AAC eruit, 48 kHz mono PCM erin
                // de microfoon eerst openen: lukt dat niet, dan een filmpje zonder geluid (in plaats van een mislukte opname)
                if (micDevice >= 0 && Mic.Count() > 0)
                {
                    try { mic = new Mic(micDevice); }
                    catch (Exception ex) { Log.Error("Opnemen: microfoon openen", ex); mic = null; }
                }
                if (mic != null)
                {
                    try
                    {
                        IMFMediaType outA, inA;
                        MF.Check(MF.MFCreateMediaType(out outA));
                        outA.SetGUID(MF.MF_MT_MAJOR_TYPE, MF.MFMediaType_Audio);
                        outA.SetGUID(MF.MF_MT_SUBTYPE, MF.MFAudioFormat_AAC);
                        outA.SetUINT32(MF.MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                        outA.SetUINT32(MF.MF_MT_AUDIO_SAMPLES_PER_SECOND, Mic.Rate);
                        outA.SetUINT32(MF.MF_MT_AUDIO_NUM_CHANNELS, 1);
                        outA.SetUINT32(MF.MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 16000);   // 128 kbit: helder genoeg voor spraak
                        MF.Check(writer.AddStream(outA, out audioStream));
                        MF.MFCreateMediaType(out inA);
                        inA.SetGUID(MF.MF_MT_MAJOR_TYPE, MF.MFMediaType_Audio);
                        inA.SetGUID(MF.MF_MT_SUBTYPE, MF.MFAudioFormat_PCM);
                        inA.SetUINT32(MF.MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
                        inA.SetUINT32(MF.MF_MT_AUDIO_SAMPLES_PER_SECOND, Mic.Rate);
                        inA.SetUINT32(MF.MF_MT_AUDIO_NUM_CHANNELS, 1);
                        inA.SetUINT32(MF.MF_MT_AUDIO_BLOCK_ALIGNMENT, 2);
                        inA.SetUINT32(MF.MF_MT_AUDIO_AVG_BYTES_PER_SECOND, Mic.Rate * 2);
                        MF.Check(writer.SetInputMediaType(audioStream, inA, null));
                        Marshal.ReleaseComObject(outA); Marshal.ReleaseComObject(inA);
                    }
                    catch (Exception ex) { Log.Error("Opnemen: microfoon", ex); audioStream = -1; mic.Dispose(); mic = null; }
                }
                MF.Check(writer.BeginWriting());
            }
            catch
            {
                if (mic != null) { mic.Dispose(); mic = null; }
                if (writer != null) { try { Marshal.ReleaseComObject(writer); } catch { } writer = null; }
                MF.MFShutdown();
                DeleteFile();   // geen leeg, kapot filmpje in je map
                throw;
            }
        }

        // De beelddraad: klaarzetten, opnemen tot Stop, en dan het bestand afmaken
        void VideoMain()
        {
            try { Setup(); }
            catch (Exception ex) { startError = ex; ready.Set(); return; }
            clock.Start();
            if (audioStream >= 0)
            {
                audioThread = new Thread(AudioLoop); audioThread.IsBackground = true; audioThread.Name = "NexusPen opname geluid";
                audioThread.SetApartmentState(ApartmentState.MTA);
                audioThread.Start();
            }
            ready.Set();
            VideoLoop();
            if (audioThread != null) audioThread.Join(3000);
            lock (writeLock)
            {
                try { if (FramesWritten > 0) { MF.Check(writer.DoFinalize()); finalized = true; } else if (Error == null) Error = "geen beeld"; }
                catch (Exception ex) { if (Error == null) Error = ex.Message; Log.Error("Opnemen: afsluiten", ex); }
                try { Marshal.ReleaseComObject(writer); } catch { }
                writer = null;
                MF.MFShutdown();
            }
            if (FramesWritten == 0 || discard) DeleteFile();   // niets opgenomen of weggegooid: geen bestand laten staan
        }
        volatile bool finalized, discard;

        void DeleteFile()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception ex) { Log.Error("Opname weghalen", ex); }
        }

        // Gestopt omdat de schijf bijna vol is (het filmpje tot dan toe is bewaard)
        public volatile bool DiskFull;

        public void SetPaused(bool p)
        {
            if (p == paused) return;
            if (p) { pauseStart = clock.Elapsed.Ticks; paused = true; }
            else { pausedTicks += clock.Elapsed.Ticks - pauseStart; paused = false; }
        }

        long Now { get { return clock.Elapsed.Ticks - pausedTicks; } }   // tijd in het filmpje (100 ns)

        // Klaar: stoppen en wachten tot de beelddraad het bestand heeft afgemaakt. Geeft false als er iets misging.
        // Het filmpje is goed als het afgemaakt is, ook als er onderweg iets misging (dan is het tot dat moment bewaard).
        public bool Stop() { return Stop(300000); }
        public bool Stop(int waitMs)
        {
            running = false;
            if (videoThread != null) videoThread.Join(waitMs);   // een lange opname afmaken kan even duren (dit gebeurt naast NexusPen)
            return finalized && FramesWritten > 0;
        }

        // Weggooien: stoppen en het bestand weghalen (ook als het afmaken nog bezig is: dan doet de beelddraad het straks)
        public void Discard()
        {
            discard = true;
            Stop();
            DeleteFile();
        }

        public Bitmap TakeThumbnail()
        {
            lock (thumbLock) { Bitmap t = thumb; thumb = null; return t; }
        }

        // ---- beeld: op een vaste maat (30 of 60 keer per seconde) het stuk scherm pakken, de muis erop tekenen en aan Windows geven.
        // Het beeld komt het liefst rechtstreeks van de videokaart (snel, de muis knippert niet); lukt dat niet, dan met GDI.
        public int ScreenUpdates;
        public int InkFrames;                  // hoeveel beelden met je tekening erover (om te meten)    // hoe vaak het scherm echt veranderde tijdens de opname (videokaart)
        public string Method = "";   // hoe het scherm werd opgenomen (voor het logboek en de zelftest)

        void VideoLoop()
        {
            IntPtr screen = IntPtr.Zero, mem = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero, bits;
            IntPtr srcMem = IntPtr.Zero, srcDib = IntPtr.Zero, srcOld = IntPtr.Zero, srcBits = IntPtr.Zero;
            DesktopDup dd = null;
            WindowCapture wc = null;
            Point winOff = Point.Empty;        // waar het opgenomen stuk binnen het venster begint
            IntPtr inkMem = IntPtr.Zero, inkDib = IntPtr.Zero, inkOld = IntPtr.Zero, inkBits = IntPtr.Zero;
            lock (thumbLock) current = Region;
            try
            {
                screen = W.GetDC(IntPtr.Zero);
                mem = W.CreateCompatibleDC(screen);
                dib = MakeDib(mem, Width, Height, out bits);
                old = W.SelectObject(mem, dib);
                bool scale = Width != Region.Width || Height != Region.Height;
                if (scale)
                {
                    // eerst op ware grootte, dan netjes kleiner (HALFTONE: geen kartels)
                    srcMem = W.CreateCompatibleDC(screen);
                    srcDib = MakeDib(srcMem, Region.Width, Region.Height, out srcBits);
                    srcOld = W.SelectObject(srcMem, srcDib);
                    W.SetStretchBltMode(mem, 4); W.SetBrushOrgEx(mem, 0, 0, IntPtr.Zero);
                }
                if (Window != IntPtr.Zero)
                {
                    // Een venster: alleen dat venster (niets van de taakbalk, meldingen of vensters die ervoor schuiven)
                    try { wc = WindowCapture.Create(Window); } catch (Exception ex) { Log.Error("Opnemen: venster", ex); wc = null; }
                    if (wc != null)
                    {
                        Rectangle wf = W.WindowFrame(Window);
                        if (WindowOffset.X != int.MinValue) winOff = WindowOffset;   // het venster kan tijdens het aftellen verschoven zijn
                        else if (!wf.IsEmpty) winOff = new Point(Region.X - wf.X, Region.Y - wf.Y);
                        if (!wf.IsEmpty) lock (thumbLock) current = new Rectangle(wf.X + winOff.X, wf.Y + winOff.Y, Region.Width, Region.Height);
                        wc.Grab(250);
                    }
                    else
                    {
                        // nooit stil het hele stuk scherm opnemen: dan kwamen meldingen, chat en andere vensters mee
                        Log.Info("Opnemen: alleen het venster lukt niet op deze computer");
                        throw new InvalidOperationException(L.T("Dit venster kan niet apart opgenomen worden. Kies Dit scherm of Een stuk."));
                    }
                }
                if (wc == null)
                {
                    try { dd = DesktopDup.Create(Region); } catch (Exception ex) { Log.Error("Opnemen: videokaart", ex); dd = null; }
                    if (dd != null) dd.Grab(250);   // het eerste beeld geeft de videokaart altijd meteen
                }
                Method = wc != null ? "venster" : dd != null ? "videokaart" : "gdi";
                // je tekening legt NexusPen zelf over elk beeld (60 keer per seconde); Windows geeft hem anders maar af en toe door
                if (InkSource != null)
                {
                    inkMem = W.CreateCompatibleDC(screen);
                    inkDib = MakeDib(inkMem, Region.Width, Region.Height, out inkBits);
                    inkOld = W.SelectObject(inkMem, inkDib);
                }
                Log.Info("Opnemen: " + Region.Width + "x" + Region.Height + " naar " + Width + "x" + Height + ", " + Fps + " per seconde, via " + Method);
                int bytes = Width * Height * 4, stride = Width * 4;
                long frameTicks = 10000000L / Fps;
                long next = Now / frameTicks * frameTicks;   // het klaarzetten kan even duren (een venster): niet als overgeslagen beelden tellen
                int n = 0;
                while (running)
                {
                    if (paused) { Thread.Sleep(15); next = Now; continue; }
                    long now = Now;
                    if (now < next)
                    {
                        int waitMs = (int)Math.Max(1, Math.Min(20, (next - now) / 10000));
                        // wachten op een nieuw beeld van de videokaart (dat is meteen ook het wachten tot de volgende beurt)
                        if (wc != null) wc.Grab(waitMs);
                        else if (dd != null) { if (!dd.Grab(waitMs)) { Log.Info("Opnemen: videokaart lukt niet meer, verder met GDI"); dd.Dispose(); dd = null; Method = "gdi"; } }
                        else Thread.Sleep(waitMs);
                        continue;
                    }
                    // achter geraakt (een trage computer): beurten overslaan in plaats van alles later te laten lopen
                    if (now - next > frameTicks * 3) { long behind = (now - next) / frameTicks; FramesSkipped += (int)behind; next += behind * frameTicks; }
                    long slot = next;
                    next += frameTicks;
                    IntPtr target = scale ? srcBits : bits;
                    int targetStride = (scale ? Region.Width : Width) * 4;
                    bool got = false;
                    if (wc != null)
                    {
                        // het venster, op de plek waar het nu staat; is het dicht of geminimaliseerd, dan blijft het laatste beeld staan
                        wc.Grab(0);
                        Rectangle wf = W.WindowFrame(Window);
                        if (!wf.IsEmpty && wf.X > -30000) { Rectangle cur = new Rectangle(wf.X + winOff.X, wf.Y + winOff.Y, Region.Width, Region.Height); lock (thumbLock) current = cur; }
                        if (!wc.CopyTo(target, targetStride, Region.Width, Region.Height, winOff))
                            for (int y = 0; y < Region.Height; y++) W.ZeroMemory(new IntPtr(target.ToInt64() + (long)y * targetStride), new UIntPtr((uint)(Region.Width * 4)));
                        ScreenUpdates = wc.Updates;
                        got = true;   // nooit terug naar het hele stuk scherm: dan kwam er toch weer van alles mee
                    }
                    else if (dd != null)
                    {
                        if (!dd.Grab(0)) { dd.Dispose(); dd = null; Method = "gdi"; }
                        else got = dd.CopyTo(target, targetStride);
                    }
                    if (!got)
                    {
                        // de oude manier: het scherm kopieren (CAPTUREBLT: ook doorzichtige vensters zoals de tekenlaag)
                        if (scale) W.BitBlt(srcMem, 0, 0, Region.Width, Region.Height, screen, Region.X, Region.Y, 0x00CC0020u | 0x40000000u);
                        else W.BitBlt(mem, 0, 0, Width, Height, screen, Region.X, Region.Y, 0x00CC0020u | 0x40000000u);
                    }
                    if (dd != null) ScreenUpdates = dd.Updates;
                    // je tekening erover (alleen als er iets op de tekenlaag staat)
                    Func<Rectangle, IntPtr, int, Rectangle> src = InkSource;   // kan tijdens het stoppen weg gaan
                    if (inkBits != IntPtr.Zero && src != null && !InkPaused && (wc != null || InkExcluded))
                    {
                        Rectangle ink = Rectangle.Empty;   // alleen het stuk waar iets getekend staat
                        try { ink = src(CurrentRect, inkBits, Region.Width * 4); } catch (Exception ex) { Log.Error("Opnemen: tekening erover", ex); }
                        if (ink.Width > 0 && ink.Height > 0)
                        {
                            W.GdiFlush();
                            W.BLENDFUNCTION bf = new W.BLENDFUNCTION(); bf.BlendOp = 0; bf.SourceConstantAlpha = 255; bf.AlphaFormat = 1;
                            W.AlphaBlend(scale ? srcMem : mem, ink.X, ink.Y, ink.Width, ink.Height, inkMem, ink.X, ink.Y, ink.Width, ink.Height, bf);
                            InkFrames++;
                        }
                    }
                    if (scale) W.StretchBlt(mem, 0, 0, Width, Height, srcMem, 0, 0, Region.Width, Region.Height, 0x00CC0020u);
                    DrawCursor(mem, scale);
                    W.GdiFlush();
                    WriteVideo(bits, bytes, stride, slot, frameTicks);   // vaste tijden: speelt gelijkmatig af
                    if (++n % 15 == 1) KeepThumb(mem);
                    if (n % (Fps * 3) == 0 && LowOnDisk()) { DiskFull = true; running = false; Log.Info("Opnemen: schijf bijna vol, gestopt"); }
                }
            }
            catch (Exception ex) { Error = ex.Message; Log.Error("Opnemen: beeld", ex); running = false; }
            finally
            {
                if (dd != null) dd.Dispose();
                if (wc != null) wc.Dispose();
                if (inkOld != IntPtr.Zero) W.SelectObject(inkMem, inkOld);
                if (inkDib != IntPtr.Zero) W.DeleteObject(inkDib);
                if (inkMem != IntPtr.Zero) W.DeleteDC(inkMem);
                if (srcOld != IntPtr.Zero) W.SelectObject(srcMem, srcOld);
                if (srcDib != IntPtr.Zero) W.DeleteObject(srcDib);
                if (srcMem != IntPtr.Zero) W.DeleteDC(srcMem);
                if (old != IntPtr.Zero) W.SelectObject(mem, old);
                if (dib != IntPtr.Zero) W.DeleteObject(dib);
                if (mem != IntPtr.Zero) W.DeleteDC(mem);
                if (screen != IntPtr.Zero) W.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        // Minder dan 300 MB vrij op de schijf van het filmpje? (bij een netwerkmap kunnen we dat niet zien: dan gewoon door)
        bool LowOnDisk()
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(FilePath));
                if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\")) return false;
                return new DriveInfo(root).AvailableFreeSpace < 300L * 1024 * 1024;
            }
            catch { return false; }
        }

        static IntPtr MakeDib(IntPtr dc, int w, int h, out IntPtr bits)
        {
            W.BITMAPINFOHEADER bi = new W.BITMAPINFOHEADER();
            bi.biSize = (uint)Marshal.SizeOf(typeof(W.BITMAPINFOHEADER));
            bi.biWidth = w; bi.biHeight = -h; bi.biPlanes = 1; bi.biBitCount = 32;
            return W.CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0);
        }

        void WriteVideo(IntPtr bits, int bytes, int stride, long time, long duration)
        {
            IMFMediaBuffer buf = null; IMFSample sample = null;
            try
            {
                MF.Check(MF.MFCreateMemoryBuffer(bytes, out buf));
                IntPtr dst; int max, cur;
                MF.Check(buf.Lock(out dst, out max, out cur));
                try
                {
                    // van boven naar onder (ons beeld) naar van onder naar boven (het filmpje)
                    for (int y = 0; y < Height; y++)
                        W.CopyMemory(new IntPtr(dst.ToInt64() + (long)(Height - 1 - y) * stride), new IntPtr(bits.ToInt64() + (long)y * stride), new UIntPtr((uint)stride));
                }
                finally { buf.Unlock(); }
                buf.SetCurrentLength(bytes);
                MF.Check(MF.MFCreateSample(out sample));
                sample.AddBuffer(buf);
                sample.SetSampleTime(time);
                sample.SetSampleDuration(duration);
                lock (writeLock) { if (writer != null) MF.Check(writer.WriteSample(videoStream, sample)); }
                FramesWritten++;
            }
            finally
            {
                if (sample != null) Marshal.ReleaseComObject(sample);
                if (buf != null) Marshal.ReleaseComObject(buf);
            }
        }

        // de muis in het beeld (Windows kopieert hem niet mee)
        // Alleen voor de filmpjes van de website: GitHub heeft geen muis, dus daar tekenen we hem zelf.
        // Boven de balk de pijl, daarbuiten de cursor van het gereedschap (zoals in het echt).
        public static IntPtr ArrowForTest, ToolForTest;
        public static int ArrowSize, ToolSize, ArrowTip;
        public static Rectangle ArrowArea;

        void DrawCursor(IntPtr dc, bool scale)
        {
            try
            {
                if (ArrowForTest != IntPtr.Zero)
                {
                    Point p = System.Windows.Forms.Cursor.Position; Rectangle on = CurrentRect;
                    bool tool = ToolForTest != IntPtr.Zero && !ArrowArea.Contains(p);
                    int off = tool ? ToolSize / 2 : ArrowTip, size = tool ? ToolSize : ArrowSize;
                    W.DrawIconEx(dc, p.X - on.X - off, p.Y - on.Y - off, tool ? ToolForTest : ArrowForTest, size, size, 0, IntPtr.Zero, 3);
                    return;
                }
                W.CURSORINFO ci = new W.CURSORINFO(); ci.cbSize = Marshal.SizeOf(typeof(W.CURSORINFO));
                if (!W.GetCursorInfo(ref ci) || (ci.flags & 1) == 0 || ci.hCursor == IntPtr.Zero) return;
                W.ICONINFO ii;
                if (!W.GetIconInfo(ci.hCursor, out ii)) return;
                if (ii.hbmMask != IntPtr.Zero) W.DeleteObject(ii.hbmMask);
                if (ii.hbmColor != IntPtr.Zero) W.DeleteObject(ii.hbmColor);
                Rectangle at = CurrentRect;   // waar het stuk nu staat (een venster kan verschuiven)
                int x = ci.ptScreenPos.X - ii.xHotspot - at.X, y = ci.ptScreenPos.Y - ii.yHotspot - at.Y;
                if (scale) { x = (int)(x * (Width / (float)Region.Width)); y = (int)(y * (Height / (float)Region.Height)); }
                if (x < -64 || y < -64 || x > Width || y > Height) return;
                W.DrawIconEx(dc, x, y, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3);
            }
            catch { }
        }

        void KeepThumb(IntPtr dc)
        {
            try
            {
                int tw = 264, th = Math.Max(2, (int)(264f * Height / Width));
                Bitmap b = new Bitmap(tw, th);
                using (Graphics g = Graphics.FromImage(b))
                {
                    IntPtr hdc = g.GetHdc();
                    try { W.SetStretchBltMode(hdc, 4); W.StretchBlt(hdc, 0, 0, tw, th, dc, 0, 0, Width, Height, 0x00CC0020u); }
                    finally { g.ReleaseHdc(hdc); }
                }
                lock (thumbLock) { if (thumb != null) thumb.Dispose(); thumb = b; }
            }
            catch { }
        }

        // ---- geluid: de microfoon in stukjes van 100 ms, met een tijd die bij het beeld past
        Mic mic;
        void AudioLoop()
        {
            try
            {
                MicWorks = true;
                long samples = 0;
                long startAt = -1;
                // wat de microfoon al opnam voordat het filmpje begon: weg (anders liep het geluid achter op het beeld)
                for (int i = 0; i < 12 && mic.Read(0) != null; i++) { }
                while (running)
                {
                    byte[] chunk = mic.Read(200);
                    if (chunk == null) continue;
                    // hoe hard: voor het metertje (ook op pauze)
                    int peak = 0;
                    for (int i = 0; i + 1 < chunk.Length; i += 2) { int v = Math.Abs((short)(chunk[i] | (chunk[i + 1] << 8))); if (v > peak) peak = v; }
                    MicLevel = Math.Min(1f, peak / 22000f);
                    if (paused) continue;   // eerst: op pauze loopt de klok van het filmpje niet mee, dan ook niet gelijkzetten
                    long now = Now, len = (chunk.Length / 2) * 10000000L / Mic.Rate;
                    if (startAt < 0) startAt = Math.Max(0, now - len);   // dit stukje begon net (het is net klaar)
                    // stukjes kwijt (de computer had het even te druk) of de klok van de microfoon loopt anders: weer gelijk zetten
                    long end = startAt + (samples * 10000000L / Mic.Rate) + len;
                    if (now - end > 7000000L) samples = Math.Max(0, (now - len - startAt) * Mic.Rate / 10000000L);
                    long t = startAt + samples * 10000000L / Mic.Rate;
                    long d = (chunk.Length / 2) * 10000000L / Mic.Rate;
                    samples += chunk.Length / 2;
                    WriteAudio(chunk, t, d);
                }
            }
            catch (Exception ex) { MicWorks = false; Log.Error("Opnemen: microfoon", ex); }   // zonder geluid gaat de opname gewoon door
            finally { if (mic != null) { mic.Dispose(); mic = null; } }
        }

        void WriteAudio(byte[] data, long time, long duration)
        {
            IMFMediaBuffer buf = null; IMFSample sample = null;
            try
            {
                MF.Check(MF.MFCreateMemoryBuffer(data.Length, out buf));
                IntPtr dst; int max, cur;
                MF.Check(buf.Lock(out dst, out max, out cur));
                try { Marshal.Copy(data, 0, dst, data.Length); } finally { buf.Unlock(); }
                buf.SetCurrentLength(data.Length);
                MF.Check(MF.MFCreateSample(out sample));
                sample.AddBuffer(buf);
                sample.SetSampleTime(time);
                sample.SetSampleDuration(duration);
                lock (writeLock) { if (writer != null) MF.Check(writer.WriteSample(audioStream, sample)); }
            }
            finally
            {
                if (sample != null) Marshal.ReleaseComObject(sample);
                if (buf != null) Marshal.ReleaseComObject(buf);
            }
        }
    }

    // ------------------------------------------------------------------ Microfoon via waveIn (zit in elke Windows)
    sealed class Mic : IDisposable
    {
        public const int Rate = 48000;
        const int Chunk = Rate / 10 * 2;   // 100 ms, 16 bit mono
        const int Bufs = 6;
        IntPtr handle;
        readonly IntPtr[] headers = new IntPtr[Bufs], datas = new IntPtr[Bufs];
        int nextBuf;
        static readonly int HdrSize = Marshal.SizeOf(typeof(W.WAVEHDR));

        public static int Count() { try { return W.waveInGetNumDevs(); } catch { return 0; } }

        // Namen van de microfoons (zoals Windows ze geeft; kort, hooguit 31 tekens)
        public static List<string> Names()
        {
            List<string> list = new List<string>();
            int n = Count();
            for (int i = 0; i < n; i++)
            {
                W.WAVEINCAPS caps;
                if (W.waveInGetDevCaps(new IntPtr(i), out caps, Marshal.SizeOf(typeof(W.WAVEINCAPS))) == 0) list.Add(caps.szPname ?? ("Microfoon " + (i + 1)));
            }
            return list;
        }

        // Het nummer van de microfoon met deze naam; niet gevonden of leeg: de standaard van Windows
        public static int Find(string name)
        {
            if (!string.IsNullOrEmpty(name)) { List<string> all = Names(); int i = all.IndexOf(name); if (i >= 0) return i; }
            return 0xFFFF;   // WAVE_MAPPER
        }

        public Mic(int device)
        {
            W.WAVEFORMATEX f = new W.WAVEFORMATEX();
            f.wFormatTag = 1; f.nChannels = 1; f.nSamplesPerSec = Rate; f.wBitsPerSample = 16; f.nBlockAlign = 2; f.nAvgBytesPerSec = Rate * 2; f.cbSize = 0;
            IntPtr id = device == 0xFFFF ? (IntPtr.Size == 8 ? new IntPtr(0xFFFFFFFFL) : new IntPtr(-1)) : new IntPtr(device);   // WAVE_MAPPER = de standaard van Windows
            int r = W.waveInOpen(out handle, id, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (r != 0) throw new InvalidOperationException("Microfoon openen lukt niet (" + r + ")");
            for (int i = 0; i < Bufs; i++)
            {
                datas[i] = Marshal.AllocHGlobal(Chunk);
                headers[i] = Marshal.AllocHGlobal(HdrSize);
                W.WAVEHDR h = new W.WAVEHDR(); h.lpData = datas[i]; h.dwBufferLength = Chunk;
                Marshal.StructureToPtr(h, headers[i], false);
                W.waveInPrepareHeader(handle, headers[i], HdrSize);
                W.waveInAddBuffer(handle, headers[i], HdrSize);
            }
            W.waveInStart(handle);
        }

        // Het volgende stukje geluid, of null als het er na 'wait' ms nog niet is
        public byte[] Read(int wait)
        {
            IntPtr hp = headers[nextBuf];
            int waited = 0;
            W.WAVEHDR h = (W.WAVEHDR)Marshal.PtrToStructure(hp, typeof(W.WAVEHDR));
            while ((h.dwFlags & 1) == 0)   // WHDR_DONE
            {
                if (waited >= wait) return null;
                Thread.Sleep(10); waited += 10;
                h = (W.WAVEHDR)Marshal.PtrToStructure(hp, typeof(W.WAVEHDR));
            }
            byte[] data = new byte[h.dwBytesRecorded];
            Marshal.Copy(h.lpData, data, 0, data.Length);
            W.waveInUnprepareHeader(handle, hp, HdrSize);
            h.dwFlags = 0; h.dwBytesRecorded = 0;
            Marshal.StructureToPtr(h, hp, false);
            W.waveInPrepareHeader(handle, hp, HdrSize);
            W.waveInAddBuffer(handle, hp, HdrSize);
            nextBuf = (nextBuf + 1) % Bufs;
            return data;
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            try { W.waveInStop(handle); W.waveInReset(handle); } catch { }
            for (int i = 0; i < Bufs; i++) { try { W.waveInUnprepareHeader(handle, headers[i], HdrSize); } catch { } }
            try { W.waveInClose(handle); } catch { }
            for (int i = 0; i < Bufs; i++) { Marshal.FreeHGlobal(headers[i]); Marshal.FreeHGlobal(datas[i]); }
            handle = IntPtr.Zero;
        }
    }

    // ------------------------------------------------------------------ Windows Media Foundation (alleen wat het opnemen nodig heeft)
    static class MF
    {
        [DllImport("mfplat.dll")] public static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] public static extern int MFShutdown();
        [DllImport("mfplat.dll")] public static extern int MFCreateMediaType(out IMFMediaType t);
        [DllImport("mfplat.dll")] public static extern int MFCreateSample(out IMFSample s);
        [DllImport("mfplat.dll")] public static extern int MFCreateMemoryBuffer(int max, out IMFMediaBuffer b);
        [DllImport("mfplat.dll")] public static extern int MFCreateAttributes(out IMFAttributes a, int size);
        [DllImport("mfreadwrite.dll")] public static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr stream, IMFAttributes attrs, out IMFSinkWriter writer);

        public static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

        public static readonly Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
        public static readonly Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        public static readonly Guid MF_MT_AVG_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        public static readonly Guid MF_MT_INTERLACE_MODE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
        public static readonly Guid MF_MT_FRAME_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
        public static readonly Guid MF_MT_FRAME_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        public static readonly Guid MF_MT_PIXEL_ASPECT_RATIO = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
        public static readonly Guid MF_MT_DEFAULT_STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
        public static readonly Guid MF_MT_AUDIO_NUM_CHANNELS = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
        public static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
        public static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
        public static readonly Guid MF_MT_AUDIO_AVG_BYTES_PER_SECOND = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731");
        public static readonly Guid MF_MT_AUDIO_BLOCK_ALIGNMENT = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d");
        public static readonly Guid MF_MT_MAX_KEYFRAME_SPACING = new Guid("c16eb52b-73a1-476f-8d62-839d6a020652");
        public static readonly Guid MF_TRANSCODE_CONTAINERTYPE = new Guid("150ff23f-4abc-478b-ac4f-e1916fba1cca");
        public static readonly Guid MFTranscodeContainerType_FMPEG4 = new Guid("9ba876f1-419f-4b77-a1e0-35959d9d4004");
        public static readonly Guid MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
        public static readonly Guid MF_SINK_WRITER_DISABLE_THROTTLING = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");
        public static readonly Guid MFMediaType_Video = new Guid("73646976-0000-0010-8000-00AA00389B71");
        public static readonly Guid MFMediaType_Audio = new Guid("73647561-0000-0010-8000-00AA00389B71");
        public static readonly Guid MFVideoFormat_H264 = new Guid("34363248-0000-0010-8000-00AA00389B71");
        public static readonly Guid MFVideoFormat_RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71");
        public static readonly Guid MFAudioFormat_AAC = new Guid("00001610-0000-0010-8000-00AA00389B71");
        public static readonly Guid MFAudioFormat_PCM = new Guid("00000001-0000-0010-8000-00AA00389B71");
    }

    // De lijst van methodes moet precies kloppen met Windows (volgorde = plek in de tabel). Wat we niet gebruiken heet Rn.
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes
    {
        void R0(); void R1(); void R2(); void R3(); void R4(); void R5(); void R6(); void R7(); void R8(); void R9(); void R10(); void R11(); void R12(); void R13(); void R14(); void R15(); void R16(); void R17();
        [PreserveSig] int SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, int value);
        [PreserveSig] int SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, long value);
        void R20();
        [PreserveSig] int SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, [In, MarshalAs(UnmanagedType.LPStruct)] Guid value);
        void R22(); void R23(); void R24(); void R25(); void R26(); void R27(); void R28(); void R29();
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType
    {
        void R0(); void R1(); void R2(); void R3(); void R4(); void R5(); void R6(); void R7(); void R8(); void R9(); void R10(); void R11(); void R12(); void R13(); void R14(); void R15(); void R16(); void R17();
        [PreserveSig] int SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, int value);
        [PreserveSig] int SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, long value);
        void R20();
        [PreserveSig] int SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, [In, MarshalAs(UnmanagedType.LPStruct)] Guid value);
        void R22(); void R23(); void R24(); void R25(); void R26(); void R27(); void R28(); void R29();
        void T0(); void T1(); void T2(); void T3(); void T4();
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample
    {
        void R0(); void R1(); void R2(); void R3(); void R4(); void R5(); void R6(); void R7(); void R8(); void R9(); void R10(); void R11(); void R12(); void R13(); void R14(); void R15(); void R16(); void R17();
        void R18(); void R19(); void R20(); void R21(); void R22(); void R23(); void R24(); void R25(); void R26(); void R27(); void R28(); void R29();
        void S0(); void S1(); void S2();
        [PreserveSig] int SetSampleTime(long time);
        void S4();
        [PreserveSig] int SetSampleDuration(long duration);
        void S6(); void S7(); void S8();
        [PreserveSig] int AddBuffer(IMFMediaBuffer buffer);
        void S10(); void S11(); void S12(); void S13();
    }

    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer
    {
        [PreserveSig] int Lock(out IntPtr buffer, out int maxLength, out int currentLength);
        [PreserveSig] int Unlock();
        void B2();
        [PreserveSig] int SetCurrentLength(int length);
        void B4();
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSinkWriter
    {
        [PreserveSig] int AddStream(IMFMediaType type, out int index);
        [PreserveSig] int SetInputMediaType(int index, IMFMediaType type, IMFAttributes encodingParameters);
        [PreserveSig] int BeginWriting();
        [PreserveSig] int WriteSample(int index, IMFSample sample);
        void W4(); void W5(); void W6(); void W7();
        [PreserveSig] int DoFinalize();
        void W9(); void W10();
    }
}
