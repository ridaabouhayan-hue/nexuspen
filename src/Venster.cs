using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace NexusPen
{
    // ------------------------------------------------------------------ Eén venster opnemen, en niets anders
    // Met de opnametechniek van Windows zelf (Windows Graphics Capture, vanaf Windows 10 versie 1903): je krijgt
    // alleen wat er in dat venster staat. De taakbalk, meldingen of een ander venster dat ervoor schuift komen er niet in.
    // NexusPen legt je tekening er zelf overheen (zie ScreenRecorder). Lukt dit niet (oude Windows), dan neemt
    // NexusPen het stuk scherm op waar het venster staat.
    // De methodes worden via hun plek in de tabel van Windows aangeroepen; de plekken en codes komen uit de
    // metadata van Windows (Windows.Graphics.Capture en windows.graphics.capture.interop.h).
    sealed class WindowCapture : IDisposable
    {
        IntPtr device, context, winrtDevice, item, pool, session, staging;
        readonly IntPtr hwnd;
        Size poolSize, stagingSize;
        Size content;                 // de maat van het laatste beeld van het venster
        bool hasFrame;
        public int Updates;           // hoe vaak er een nieuw beeld kwam
        public volatile bool Closed;  // het venster is dicht

        const int QI = 0, ReleaseSlot = 2;
        const int InteropCreateForWindow = 3, AccessGetInterface = 3;
        const int ItemSize = 7;
        const int StaticsCreateFreeThreaded = 6;
        const int PoolRecreate = 6, PoolTryGetNextFrame = 7, PoolCreateCaptureSession = 10;
        const int FrameSurface = 6, FrameContentSize = 8;
        const int SessionStartCapture = 6, Session2SetCursor = 7, Session3SetBorder = 7;
        const int ClosableClose = 6;
        const int DeviceCreateTexture2D = 5, ContextMap = 14, ContextUnmap = 15, ContextCopySubresourceRegion = 46;
        const int PixelFormatBgra8 = 87;
        const int TextureGetDesc = 10;   // ID3D11Texture2D: IUnknown (3), DeviceChild (4), Resource (3), dan GetDesc

        static readonly Guid IID_Interop = new Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356");
        static readonly Guid IID_Item = new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760");
        static readonly Guid IID_Statics2 = new Guid("589b103f-6bbc-5df5-a991-02e28b3b66d5");
        static readonly Guid IID_Session2 = new Guid("2c39ae40-7d2e-5044-804e-8b6799d4cf9e");
        static readonly Guid IID_Session3 = new Guid("f2cdd966-22ae-5ea1-9596-3a289344c3be");
        static readonly Guid IID_Closable = new Guid("30d5a829-7fa4-4026-83bb-d75bae4ea99e");
        static readonly Guid IID_Access = new Guid("a9b3d012-3df2-4ee3-b8d1-8695f457d3c1");
        static readonly Guid IID_Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        static readonly Guid IID_Direct3DDevice = new Guid("a37624ab-8d5f-4650-9d3e-9eae3d9bc670");
        static readonly Guid IID_DXGIDevice = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, int flags, IntPtr levels, int nLevels, int sdk, out IntPtr device, out int level, out IntPtr context);
        [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);
        [DllImport("combase.dll")] static extern int RoInitialize(int type);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out IntPtr hstring);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);

        [StructLayout(LayoutKind.Sequential)] struct SizeInt32 { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential)] struct TexDesc { public int Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags; }
        [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr Data; public int RowPitch, DepthPitch; }
        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Front, Right, Bottom, Back; }

        delegate int QIFn(IntPtr self, ref Guid iid, out IntPtr obj);
        delegate int ReleaseFn(IntPtr self);
        delegate int NoArgFn(IntPtr self);
        delegate int CreateForWindowFn(IntPtr self, IntPtr hwnd, ref Guid iid, out IntPtr result);
        delegate int GetSizeFn(IntPtr self, out SizeInt32 size);
        delegate int CreateFreeThreadedFn(IntPtr self, IntPtr device, int format, int buffers, SizeInt32 size, out IntPtr pool);
        delegate int RecreateFn(IntPtr self, IntPtr device, int format, int buffers, SizeInt32 size);
        delegate int OutFn(IntPtr self, out IntPtr result);
        delegate int CreateSessionFn(IntPtr self, IntPtr item, out IntPtr session);
        delegate int SetBoolFn(IntPtr self, [MarshalAs(UnmanagedType.U1)] bool value);
        delegate int GetInterfaceFn(IntPtr self, ref Guid iid, out IntPtr obj);
        delegate int CreateTexFn(IntPtr self, ref TexDesc desc, IntPtr init, out IntPtr tex);
        delegate int MapFn(IntPtr self, IntPtr res, int sub, int type, int flags, out Mapped mapped);
        delegate void UnmapFn(IntPtr self, IntPtr res, int sub);
        delegate void GetDescFn(IntPtr self, out TexDesc desc);
        delegate void CopyRegionFn(IntPtr self, IntPtr dst, int dstSub, int x, int y, int z, IntPtr src, int srcSub, ref Box box);

        static T Fn<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size), typeof(T));
        }
        static void Release(ref IntPtr p) { if (p != IntPtr.Zero) { Fn<ReleaseFn>(p, ReleaseSlot)(p); p = IntPtr.Zero; } }
        static IntPtr Query(IntPtr obj, Guid iid) { IntPtr r; return Fn<QIFn>(obj, QI)(obj, ref iid, out r) >= 0 ? r : IntPtr.Zero; }
        static void Close(IntPtr obj)
        {
            if (obj == IntPtr.Zero) return;
            IntPtr c = Query(obj, IID_Closable);
            if (c != IntPtr.Zero) { try { Fn<NoArgFn>(c, ClosableClose)(c); } catch { } Release(ref c); }
        }

        static IntPtr Factory(string cls, Guid iid)
        {
            IntPtr h;
            if (WindowsCreateString(cls, cls.Length, out h) < 0) return IntPtr.Zero;
            try { IntPtr f; return RoGetActivationFactory(h, ref iid, out f) >= 0 ? f : IntPtr.Zero; }
            finally { WindowsDeleteString(h); }
        }

        WindowCapture(IntPtr hwnd) { this.hwnd = hwnd; }

        // Klaarzetten voor dit venster (op de draad die het beeld ophaalt). null = kan niet op deze computer.
        public static WindowCapture Create(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return null;
            Version v = Environment.OSVersion.Version;
            if (v.Major < 10 || (v.Major == 10 && v.Build < 18362)) return null;   // Windows 10 1903 of nieuwer
            WindowCapture c = new WindowCapture(hwnd);
            try { if (c.Open()) return c; }
            catch (Exception ex) { Log.Error("Opnemen: venster", ex); }
            c.Dispose();
            return null;
        }

        bool Open()
        {
            RoInitialize(1);   // de draad kan al klaar zijn: dan geeft dit alleen een melding terug
            int level;
            if (D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out device, out level, out context) < 0) return false;
            IntPtr dxgi = Query(device, IID_DXGIDevice);
            if (dxgi == IntPtr.Zero) return false;
            IntPtr insp = IntPtr.Zero;
            try { if (CreateDirect3D11DeviceFromDXGIDevice(dxgi, out insp) < 0) return false; }
            finally { Release(ref dxgi); }
            winrtDevice = Query(insp, IID_Direct3DDevice);
            Release(ref insp);
            if (winrtDevice == IntPtr.Zero) return false;

            IntPtr interop = Factory("Windows.Graphics.Capture.GraphicsCaptureItem", IID_Interop);
            if (interop == IntPtr.Zero) return false;
            try { Guid g = IID_Item; if (Fn<CreateForWindowFn>(interop, InteropCreateForWindow)(interop, hwnd, ref g, out item) < 0) return false; }
            finally { Release(ref interop); }
            SizeInt32 sz;
            if (Fn<GetSizeFn>(item, ItemSize)(item, out sz) < 0 || sz.Width <= 0 || sz.Height <= 0) return false;

            IntPtr statics = Factory("Windows.Graphics.Capture.Direct3D11CaptureFramePool", IID_Statics2);
            if (statics == IntPtr.Zero) return false;
            try { if (Fn<CreateFreeThreadedFn>(statics, StaticsCreateFreeThreaded)(statics, winrtDevice, PixelFormatBgra8, 2, sz, out pool) < 0) return false; }
            finally { Release(ref statics); }
            poolSize = new Size(sz.Width, sz.Height);
            if (Fn<CreateSessionFn>(pool, PoolCreateCaptureSession)(pool, item, out session) < 0) return false;
            // de muis tekenen we zelf (zoals bij de rest van NexusPen), en het gele randje van Windows liever niet (Windows 11)
            IntPtr s2 = Query(session, IID_Session2);
            if (s2 != IntPtr.Zero) { try { Fn<SetBoolFn>(s2, Session2SetCursor)(s2, false); } catch { } Release(ref s2); }
            IntPtr s3 = Query(session, IID_Session3);
            if (s3 != IntPtr.Zero) { try { Fn<SetBoolFn>(s3, Session3SetBorder)(s3, false); } catch { } Release(ref s3); }
            if (!MakeStaging(poolSize)) return false;
            return Fn<NoArgFn>(session, SessionStartCapture)(session) >= 0;
        }

        bool MakeStaging(Size s)
        {
            Release(ref staging);
            TexDesc t = new TexDesc();
            t.Width = s.Width; t.Height = s.Height; t.MipLevels = 1; t.ArraySize = 1;
            t.Format = PixelFormatBgra8; t.SampleCount = 1; t.Usage = 3; t.CPUAccessFlags = 0x20000;   // STAGING, lezen door ons
            if (Fn<CreateTexFn>(device, DeviceCreateTexture2D)(device, ref t, IntPtr.Zero, out staging) < 0) return false;
            stagingSize = s;
            return true;
        }

        // Het nieuwste beeld van het venster ophalen (hooguit 'waitMs' wachten). false = kan niet meer (venster dicht).
        public bool Grab(int waitMs)
        {
            if (!IsWindow(hwnd)) { Closed = true; if (waitMs > 0) Thread.Sleep(waitMs); return false; }
            long until = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency * waitMs / 1000;
            while (true)
            {
                IntPtr frame = IntPtr.Zero, newest = IntPtr.Zero;
                // alles wat er klaarstaat: alleen het laatste beeld telt
                if (tryNext == null) tryNext = Fn<OutFn>(pool, PoolTryGetNextFrame);
                while (tryNext(pool, out frame) >= 0 && frame != IntPtr.Zero)
                {
                    if (newest != IntPtr.Zero) { Close(newest); Release(ref newest); }
                    newest = frame; frame = IntPtr.Zero;
                }
                if (newest != IntPtr.Zero)
                {
                    try { Take(newest); }
                    finally { Close(newest); Release(ref newest); }
                    return true;
                }
                if (System.Diagnostics.Stopwatch.GetTimestamp() >= until) return true;   // niets nieuws: het vorige beeld blijft staan
                Thread.Sleep(1);   // (Windows slaapt soms langer dan 1 ms: daarom op de klok kijken)
            }
        }

        void Take(IntPtr frame)
        {
            SizeInt32 cs;
            if (Fn<GetSizeFn>(frame, FrameContentSize)(frame, out cs) < 0) return;
            IntPtr surface;
            if (Fn<OutFn>(frame, FrameSurface)(frame, out surface) < 0 || surface == IntPtr.Zero) return;
            IntPtr access = IntPtr.Zero, tex = IntPtr.Zero;
            try
            {
                access = Query(surface, IID_Access);
                if (access == IntPtr.Zero) return;
                Guid g = IID_Texture2D;
                if (Fn<GetInterfaceFn>(access, AccessGetInterface)(access, ref g, out tex) < 0) return;
                TexDesc src; Fn<GetDescFn>(tex, TextureGetDesc)(tex, out src);
                // het venster is groter geworden: eerst een groter vlak om in te kopieren
                if (cs.Width > stagingSize.Width || cs.Height > stagingSize.Height || staging == IntPtr.Zero)
                {
                    hasFrame = false;
                    MakeStaging(new Size(Math.Max(cs.Width, stagingSize.Width), Math.Max(cs.Height, stagingSize.Height)));
                }
                if (staging == IntPtr.Zero) return;   // lukte niet (videokaart weg): dit beeld overslaan
                int w = Math.Min(Math.Min(cs.Width, stagingSize.Width), src.Width), h = Math.Min(Math.Min(cs.Height, stagingSize.Height), src.Height);
                if (w > 0 && h > 0)
                {
                    Box b = new Box(); b.Right = w; b.Bottom = h; b.Back = 1;
                    Fn<CopyRegionFn>(context, ContextCopySubresourceRegion)(context, staging, 0, 0, 0, 0, tex, 0, ref b);
                    content = new Size(w, h);
                    hasFrame = true;
                    Updates++;
                }
            }
            finally { Release(ref tex); Release(ref access); Release(ref surface); }
            // het venster is groter of kleiner geworden: de volgende beelden op de nieuwe maat
            if (cs.Width > 0 && cs.Height > 0 && (cs.Width != poolSize.Width || cs.Height != poolSize.Height))
            {
                SizeInt32 ns; ns.Width = cs.Width; ns.Height = cs.Height;
                if (Fn<RecreateFn>(pool, PoolRecreate)(pool, winrtDevice, PixelFormatBgra8, 2, ns) >= 0) poolSize = new Size(cs.Width, cs.Height);
            }
        }

        OutFn tryNext;   // TryGetNextFrame: een keer opgezocht (wordt heel vaak aangeroepen)

        public bool HasFrame { get { return hasFrame; } }

        // Een stuk van het venster naar ons geheugen (van boven naar onder, 4 bytes per pixel). 'from' is linksboven
        // van het stuk binnen het venster. Wat buiten het venster valt, wordt zwart.
        public bool CopyTo(IntPtr dst, int dstStride, int w, int h, Point from)
        {
            if (!hasFrame || staging == IntPtr.Zero) return false;
            Mapped m;
            if (Fn<MapFn>(context, ContextMap)(context, staging, 0, 1, 0, out m) < 0) return false;   // 1 = READ
            try
            {
                for (int y = 0; y < h; y++)
                {
                    IntPtr row = new IntPtr(dst.ToInt64() + (long)y * dstStride);
                    int sy = from.Y + y;
                    int x0 = Math.Max(0, -from.X), x1 = Math.Min(w, content.Width - from.X);
                    if (sy < 0 || sy >= content.Height || x1 <= x0) { W.ZeroMemory(row, new UIntPtr((uint)(w * 4))); continue; }
                    if (x0 > 0) W.ZeroMemory(row, new UIntPtr((uint)(x0 * 4)));
                    W.CopyMemory(new IntPtr(row.ToInt64() + x0 * 4), new IntPtr(m.Data.ToInt64() + (long)sy * m.RowPitch + (from.X + x0) * 4), new UIntPtr((uint)((x1 - x0) * 4)));
                    if (x1 < w) W.ZeroMemory(new IntPtr(row.ToInt64() + x1 * 4), new UIntPtr((uint)((w - x1) * 4)));
                }
            }
            finally { Fn<UnmapFn>(context, ContextUnmap)(context, staging, 0); }
            return true;
        }

        public void Dispose()
        {
            try { Close(session); } catch { }
            try { Close(pool); } catch { }
            Release(ref session); Release(ref pool); Release(ref item); Release(ref staging);
            Release(ref winrtDevice); Release(ref context); Release(ref device);
        }
    }
}
