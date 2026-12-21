using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace NexusPen
{
    // ------------------------------------------------------------------ Het scherm rechtstreeks van de videokaart (Desktop Duplication)
    // Zo doen OBS en Windows zelf het ook: snel (60 beelden per seconde), zonder dat de muis knippert, en vensters die
    // niet in beeld mogen (de werkbalk, de opnamebalk) laat Windows zelf weg. Lukt het niet (oude videokaart, extern
    // bureaublad), dan neemt NexusPen het scherm op de oude manier op.
    // De methodes worden via hun plek in de tabel van Windows aangeroepen; de plekken komen uit de headers van Windows.
    sealed class DesktopDup : IDisposable
    {
        IntPtr device, context, output1, dup, staging;
        public readonly Rectangle Monitor;    // het scherm (schermpixels)
        readonly Rectangle part;              // het opgenomen stuk, binnen dat scherm (0,0 = linksboven van het scherm)
        bool hasFrame;

        // ---- de plekken in de tabellen (d3d11.h, dxgi.h, dxgi1_2.h)
        const int QueryInterfaceSlot = 0, ReleaseSlot = 2;
        const int FactoryEnumAdapters1 = 12, AdapterEnumOutputs = 7, OutputGetDesc = 7, Output1DuplicateOutput = 22;
        const int DupAcquireNextFrame = 8, DupReleaseFrame = 14;
        const int DeviceCreateTexture2D = 5, ContextMap = 14, ContextUnmap = 15, ContextCopySubresourceRegion = 46;
        static readonly Guid IID_IDXGIFactory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        static readonly Guid IID_IDXGIOutput1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc");
        static readonly Guid IID_ID3D11Texture2D = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        const int DXGI_ERROR_WAIT_TIMEOUT = unchecked((int)0x887A0027), DXGI_ERROR_ACCESS_LOST = unchecked((int)0x887A0026);

        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, int flags, IntPtr levels, int nLevels, int sdk, out IntPtr device, out int level, out IntPtr context);

        delegate int QIFn(IntPtr self, ref Guid iid, out IntPtr obj);
        delegate int ReleaseFn(IntPtr self);
        delegate int EnumFn(IntPtr self, int index, out IntPtr obj);
        delegate int OutDescFn(IntPtr self, out OutputDesc desc);
        delegate int DupOutFn(IntPtr self, IntPtr device, out IntPtr dup);
        delegate int AcquireFn(IntPtr self, int timeoutMs, out FrameInfo info, out IntPtr resource);
        delegate int NoArgFn(IntPtr self);
        delegate int CreateTexFn(IntPtr self, ref TexDesc desc, IntPtr init, out IntPtr tex);
        delegate int MapFn(IntPtr self, IntPtr res, int sub, int type, int flags, out Mapped mapped);
        delegate void UnmapFn(IntPtr self, IntPtr res, int sub);
        delegate void CopyRegionFn(IntPtr self, IntPtr dst, int dstSub, int x, int y, int z, IntPtr src, int srcSub, ref Box box);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OutputDesc { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; public int Left, Top, Right, Bottom; public int Attached; public int Rotation; public IntPtr Monitor; }
        [StructLayout(LayoutKind.Sequential)]
        struct FrameInfo { public long LastPresentTime, LastMouseUpdateTime; public int AccumulatedFrames, RectsCoalesced, ProtectedContentMaskedOut; public int PointerX, PointerY, PointerVisible; public int TotalMetadataBufferSize, PointerShapeBufferSize; }
        [StructLayout(LayoutKind.Sequential)]
        struct TexDesc { public int Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CPUAccessFlags, MiscFlags; }
        [StructLayout(LayoutKind.Sequential)]
        struct Mapped { public IntPtr Data; public int RowPitch, DepthPitch; }
        [StructLayout(LayoutKind.Sequential)]
        struct Box { public int Left, Top, Front, Right, Bottom, Back; }

        static T Fn<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr vtbl = Marshal.ReadIntPtr(obj);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size), typeof(T));
        }
        static void Release(ref IntPtr p) { if (p != IntPtr.Zero) { Fn<ReleaseFn>(p, ReleaseSlot)(p); p = IntPtr.Zero; } }

        DesktopDup(Rectangle monitor, Rectangle part) { Monitor = monitor; this.part = part; }

        // Klaarzetten voor dit stuk scherm. null = kan niet (dan de oude manier). Het stuk moet helemaal op een scherm liggen.
        public static DesktopDup Create(Rectangle region)
        {
            IntPtr factory = IntPtr.Zero;
            DesktopDup d = null;
            try
            {
                Guid g = IID_IDXGIFactory1;
                if (CreateDXGIFactory1(ref g, out factory) < 0) return null;
                for (int a = 0; a < 16 && d == null; a++)
                {
                    IntPtr adapter;
                    if (Fn<EnumFn>(factory, FactoryEnumAdapters1)(factory, a, out adapter) < 0) break;   // geen videokaarten meer
                    try
                    {
                        for (int o = 0; o < 16 && d == null; o++)
                        {
                            IntPtr output;
                            if (Fn<EnumFn>(adapter, AdapterEnumOutputs)(adapter, o, out output) < 0) break;
                            try
                            {
                                OutputDesc desc;
                                if (Fn<OutDescFn>(output, OutputGetDesc)(output, out desc) < 0) continue;
                                Rectangle mon = Rectangle.FromLTRB(desc.Left, desc.Top, desc.Right, desc.Bottom);
                                if (!mon.Contains(region)) continue;
                                if (desc.Rotation > 1) return null;   // gedraaid scherm (staand): dan de oude manier
                                Rectangle part = region; part.Offset(-mon.X, -mon.Y);
                                DesktopDup cand = new DesktopDup(mon, part);
                                if (cand.Open(adapter, output)) d = cand; else { cand.Dispose(); return null; }
                            }
                            finally { Release(ref output); }
                        }
                    }
                    finally { Release(ref adapter); }
                }
            }
            catch (Exception ex) { Log.Error("Opnemen: videokaart", ex); if (d != null) d.Dispose(); d = null; }
            finally { Release(ref factory); }
            return d;
        }

        bool Open(IntPtr adapter, IntPtr output)
        {
            int level;
            // het apparaat op dezelfde videokaart als het scherm (bij laptops met twee videokaarten moet dat)
            if (D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out device, out level, out context) < 0) return false;
            Guid g = IID_IDXGIOutput1;
            if (Fn<QIFn>(output, QueryInterfaceSlot)(output, ref g, out output1) < 0) return false;
            if (!Duplicate()) return false;
            TexDesc t = new TexDesc();
            t.Width = part.Width; t.Height = part.Height; t.MipLevels = 1; t.ArraySize = 1;
            t.Format = 87;            // B8G8R8A8: zoals het scherm en ons beeld
            t.SampleCount = 1; t.Usage = 3; t.CPUAccessFlags = 0x20000;   // STAGING, lezen door ons
            return Fn<CreateTexFn>(device, DeviceCreateTexture2D)(device, ref t, IntPtr.Zero, out staging) >= 0;
        }

        bool Duplicate()
        {
            Release(ref dup);
            return Fn<DupOutFn>(output1, Output1DuplicateOutput)(output1, device, out dup) >= 0;
        }

        // Het nieuwste beeld ophalen (hooguit 'waitMs' wachten). Niets veranderd: het vorige beeld blijft gewoon staan.
        // false = de opname van het scherm lukt niet meer (dan de oude manier).
        public bool Grab(int waitMs)
        {
            if (dup == IntPtr.Zero && !Duplicate()) return hasFrame;   // nog even niet (bijv. het aanmeldscherm): het vorige beeld
            FrameInfo info; IntPtr res;
            int hr = Fn<AcquireFn>(dup, DupAcquireNextFrame)(dup, waitMs, out info, out res);
            if (hr == DXGI_ERROR_WAIT_TIMEOUT) return true;
            if (hr == DXGI_ERROR_ACCESS_LOST) { Release(ref dup); Duplicate(); return true; }   // ander scherm voorop (UAC, volledig scherm): opnieuw beginnen
            if (hr < 0) return false;
            try
            {
                IntPtr tex; Guid g = IID_ID3D11Texture2D;
                if (Fn<QIFn>(res, QueryInterfaceSlot)(res, ref g, out tex) >= 0)
                {
                    Box b = new Box(); b.Left = part.Left; b.Top = part.Top; b.Right = part.Right; b.Bottom = part.Bottom; b.Front = 0; b.Back = 1;
                    Fn<CopyRegionFn>(context, ContextCopySubresourceRegion)(context, staging, 0, 0, 0, 0, tex, 0, ref b);
                    Release(ref tex);
                    hasFrame = true;
                    Updates++;
                }
            }
            finally
            {
                Release(ref res);
                Fn<NoArgFn>(dup, DupReleaseFrame)(dup);
            }
            return true;
        }

        public int Updates;   // hoe vaak Windows een nieuw beeld gaf (om te meten hoe soepel het is)
        public bool HasFrame { get { return hasFrame; } }

        // Het beeld naar ons eigen geheugen (van boven naar onder, 4 bytes per pixel)
        public bool CopyTo(IntPtr dst, int dstStride)
        {
            if (!hasFrame) return false;
            Mapped m;
            if (Fn<MapFn>(context, ContextMap)(context, staging, 0, 1, 0, out m) < 0) return false;   // 1 = READ
            try
            {
                int row = part.Width * 4;
                for (int y = 0; y < part.Height; y++)
                    W.CopyMemory(new IntPtr(dst.ToInt64() + (long)y * dstStride), new IntPtr(m.Data.ToInt64() + (long)y * m.RowPitch), new UIntPtr((uint)row));
            }
            finally { Fn<UnmapFn>(context, ContextUnmap)(context, staging, 0); }
            return true;
        }

        public void Dispose()
        {
            Release(ref staging); Release(ref dup); Release(ref output1); Release(ref context); Release(ref device);
        }
    }
}
