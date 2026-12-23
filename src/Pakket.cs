using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace NexusPen
{
    // ------------------------------------------------------------------ De versie uit de Microsoft Store
    // Uit de Store draait NexusPen in een pakket van Windows. Dan zorgt de Store voor nieuwe versies en kijkt NexusPen
    // zelf nooit op GitHub. De gewone installer heeft geen pakket: daar blijft alles zoals het was.
    static class StorePackage
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFullName(ref int length, IntPtr name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetCurrentPackageFamilyName(ref int length, StringBuilder name);

        public static bool ForTest;   // voor de tests: doen alsof
        static readonly bool packaged = Look();

        public static bool HasName { get { int len = 0; try { return GetCurrentPackageFullName(ref len, IntPtr.Zero) == 122; } catch { return false; } } }
        // Doen we alles zoals in de Store? Ook als je in je eigen versie kijkt als een klant (zie Viewing).
        public static bool Active { get { return Managed || Viewing.On; } }
        // Echt uit de Store
        public static bool Managed { get { return packaged || ForTest; } }

        static bool Look()
        {
            try
            {
                int len = 0;
                int r = GetCurrentPackageFullName(ref len, IntPtr.Zero);
                if (r == 122 || r == 0) return true;   // 122: er is een naam (maar geen ruimte om hem in te zetten); 15700: geen pakket
                // opnieuw gestart door NexusPen zelf: misschien zonder die naam, maar wel vanuit de map van de Store
                return Assembly.GetExecutingAssembly().Location.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }          // heel oud Windows: dat kent geen pakketten
        }

        // De plek in de Store waar je bijwerkt
        public static void OpenUpdates()
        {
            try { System.Diagnostics.Process.Start("ms-windows-store://downloadsandupdates"); }
            catch (Exception ex) { Log.Error("Microsoft Store openen", ex); }
        }

        // In een pakket bewaart Windows onze gegevens op een eigen plek. NexusPen zelf merkt daar niets van, maar Verkenner en
        // Kladblok zien die niet via de gewone weg: hun geven we de echte plek.
        public static string RealPath(string path)
        {
            if (!packaged) return path;
            try
            {
                string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).TrimEnd('\\') + "\\";
                if (!path.StartsWith(roaming, StringComparison.OrdinalIgnoreCase)) return path;
                int len = 300; StringBuilder fam = new StringBuilder(len);
                if (GetCurrentPackageFamilyName(ref len, fam) != 0) return path;
                string real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", fam.ToString(), "LocalCache", "Roaming", path.Substring(roaming.Length));
                return File.Exists(real) || Directory.Exists(real) ? real : path;
            }
            catch { return path; }
        }

        // ---- Starten met Windows: in een pakket regelt Windows dat (ook te zien bij Windows-instellingen > Apps > Opstarten)
        const string StartId = "NexusPenStart";

        // Staat het aan? Kan even duren: niet op de schermdraad
        public static bool StartsWithWindows()
        {
            object s = WinRt.Get(StartTask(), "State");
            return s.ToString().StartsWith("Enabled", StringComparison.Ordinal);
        }

        // Aan of uit; geeft terug hoe het nu staat (aan lukt niet als je het in Windows zelf hebt uitgezet)
        public static bool SetStartsWithWindows(bool on)
        {
            object t = StartTask();
            if (on) WinRt.Wait(WinRt.Ask(t, "RequestEnableAsync", Type.EmptyTypes, null));
            else WinRt.Unwrap(delegate { return t.GetType().GetMethod("Disable", Type.EmptyTypes).Invoke(t, null); });
            return StartsWithWindows();
        }

        static object StartTask()
        {
            return WinRt.Wait(WinRt.Ask(WinRt.Find("Windows.ApplicationModel.StartupTask"), null, "GetAsync", new[] { typeof(string) }, new object[] { StartId }));
        }

        // Alleen voor de testcomputer (tests/store-pakket.ps1): werkt alles wat we aan Windows vragen ook echt binnen het pakket?
        public static int ProveForTest()
        {
            if (!packaged) return 2;
            StringBuilder sb = new StringBuilder(); bool ok = true;
            Action<string, Func<string>> look = delegate(string what, Func<string> f)
            {
                try { string r = f(); if (r == null) { ok = false; sb.AppendLine("FOUT " + what); } else sb.AppendLine("goed " + what + ": " + r); }
                catch (Exception ex) { ok = false; sb.AppendLine("FOUT " + what + ": " + ex); }
            };
            string dir = StrokeStore.Dir;
            Directory.CreateDirectory(dir);
            look("starten met Windows staat uit", delegate { return StartsWithWindows() ? null : "uit"; });
            look("aanzetten", delegate { return SetStartsWithWindows(true) ? "aan" : null; });
            look("uitzetten", delegate { return SetStartsWithWindows(false) ? null : "uit"; });
            look("hoe gestart", delegate { string k = StartKind(); return k == "StartupTask" ? null : k; });
            look("echte map", delegate { File.WriteAllText(Path.Combine(dir, "proef.txt"), "x"); string r = RealPath(Path.Combine(dir, "proef.txt")); return r.IndexOf("\\LocalCache\\Roaming\\", StringComparison.Ordinal) > 0 && File.Exists(r) ? r : null; });
            look("veilig bewaren", delegate { string f = Path.Combine(dir, "proef.ini"); SafeFile.Write(f, "a", true); SafeFile.Write(f, "b", true); return SafeFile.ReadLines(f)[0] == "b" && File.Exists(f + ".bak") ? "met reservekopie" : null; });
            look("lijst van Windows lezen", delegate { return StoreShop.ProveForTest(Path.Combine(dir, "proef.txt")) == 1 ? "1 byte" : null; });
            StoreShop shop = new StoreShop();
            look("de Store vragen", delegate { return shop.Owned().Answer + " " + shop.LastError; });
            look("prijs vragen", delegate { return shop.Offers() == null ? "geen" : "ja"; });
            // opnieuw starten door NexusPen zelf: hoort die nog bij het pakket?
            look("tweede NexusPen", delegate
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--pakketkind"); psi.UseShellExecute = false;
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi)) { p.WaitForExit(20000); return p.ExitCode == 7 ? "hoort bij het pakket" : null; }
            });
            sb.AppendLine(ok ? "KLAAR" : "MISLUKT");
            string tmp = Path.Combine(dir, "pakkettest.tmp"); File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            string done = Path.Combine(dir, "pakkettest.txt"); if (File.Exists(done)) File.Delete(done);
            File.Move(tmp, done);
            return ok ? 0 : 1;
        }

        static string StartKind()
        {
            Type t = WinRt.Find("Windows.ApplicationModel.AppInstance");
            object a = WinRt.Unwrap(delegate { return t.GetMethod("GetActivatedEventArgs", Type.EmptyTypes).Invoke(null, null); });
            return a == null ? "onbekend" : WinRt.Get(WinRt.Find("Windows.ApplicationModel.Activation.IActivatedEventArgs"), a, "Kind").ToString();
        }

        // Heeft Windows NexusPen net zelf gestart (bij het aanmelden)? Dan beginnen we ingeklapt.
        public static bool StartedByWindows()
        {
            if (!packaged) return false;
            try { return StartKind() == "StartupTask"; }
            catch (Exception ex) { Log.Info("Hoe gestart: niet bekend (" + WinRt.Short(ex) + ")"); return false; }
        }
    }

    // ------------------------------------------------------------------ Nieuwere onderdelen van Windows, op naam gevraagd
    // NexusPen wordt gebouwd met de compiler die in Windows zit, zonder extra bestanden.
    static class WinRt
    {
        const int Patience = 20000;

        public static Type Find(string name)
        {
            string ns = name.Substring(0, name.LastIndexOf('.'));
            return Type.GetType(name + ", " + ns + ", ContentType=WindowsRuntime", true);
        }

        public static object Unwrap(Func<object> f)
        {
            try { return f(); } catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        public static object Get(object o, string name) { return Get(o.GetType(), o, name); }
        public static object Get(Type t, object o, string name) { return Unwrap(delegate { return t.GetProperty(name).GetValue(o, null); }); }

        // Een vraag aan Windows die later antwoord geeft: als gewone taak van .NET
        public static System.Threading.Tasks.Task Ask(object o, string method, Type[] types, object[] args) { return Ask(o.GetType(), o, method, types, args); }
        public static System.Threading.Tasks.Task Ask(Type on, object o, string method, Type[] types, object[] args)
        {
            MethodInfo m = on.GetMethod(method, types);
            if (m == null) throw new MissingMethodException(method);
            object op = Unwrap(delegate { return m.Invoke(o, args); });
            Type result = m.ReturnType.GetGenericArguments()[0];
            Assembly rt = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            foreach (MethodInfo a in rt.GetType("System.WindowsRuntimeSystemExtensions", true).GetMethods())
            {
                if (a.Name != "AsTask" || !a.IsGenericMethodDefinition || a.GetGenericArguments().Length != 1) continue;
                ParameterInfo[] ps = a.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.Name == "IAsyncOperation`1")
                    return (System.Threading.Tasks.Task)Unwrap(delegate { return a.MakeGenericMethod(result).Invoke(null, new object[] { op }); });
            }
            throw new MissingMethodException("AsTask");
        }

        public static object Wait(System.Threading.Tasks.Task t)
        {
            if (!t.Wait(Patience)) throw new TimeoutException("Windows antwoordt niet");
            return t.GetType().GetProperty("Result").GetValue(t, null);
        }

        // Alles in een lijst van Windows (met namen erbij): alleen de dingen zelf
        public static List<object> Values(PropertyInfo p, object owner)
        {
            return Values(p.PropertyType, Unwrap(delegate { return p.GetValue(owner, null); }));
        }

        public static List<object> Values(Type mapType, object map)
        {
            Type[] kv = mapType.GetGenericArguments();
            Type pair = typeof(KeyValuePair<,>).MakeGenericType(kv);
            object en = Unwrap(delegate { return typeof(IEnumerable<>).MakeGenericType(pair).GetMethod("GetEnumerator").Invoke(map, null); });
            List<object> l = new List<object>();
            System.Collections.IEnumerator e = (System.Collections.IEnumerator)en;
            PropertyInfo value = pair.GetProperty("Value");
            while (e.MoveNext()) l.Add(value.GetValue(e.Current, null));
            return l;
        }

        // Een gewone lijst van Windows
        public static List<object> Items(PropertyInfo p, object owner)
        {
            object list = Unwrap(delegate { return p.GetValue(owner, null); });
            List<object> l = new List<object>();
            if (list == null) return l;
            Type of = typeof(IEnumerable<>).MakeGenericType(p.PropertyType.GetGenericArguments());
            System.Collections.IEnumerator e = (System.Collections.IEnumerator)Unwrap(delegate { return of.GetMethod("GetEnumerator").Invoke(list, null); });
            while (e.MoveNext()) l.Add(e.Current);
            return l;
        }

        public static string Short(Exception ex) { while (ex is AggregateException && ex.InnerException != null) ex = ex.InnerException; return ex.GetType().Name + " " + ex.HResult.ToString("X8"); }
    }
}
