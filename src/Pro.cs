using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace NexusPen
{
    // ------------------------------------------------------------------ Gratis of Pro: alles over de licentie staat hier
    // Alleen in de versie uit de Microsoft Store. De eigen installer is altijd volledig (StorePackage.Active is daar false).
    // Pro is aan door: gekocht in de Store, een code van Rida, of de proef van 14 dagen vanaf de eerste start.
    // Zonder internet geldt wat het laatst bekend was: een koper raakt Pro nooit kwijt omdat de Store niet te bereiken is.
    static class Pro
    {
        public const string ProductId = "nexuspen_pro";   // zo heet de aankoop in Partner Center
        public const int TrialDays = 14, CodeDays = 90;
        public enum Why { Own, Bought, Code, Trial, Free }

        public static ProShop Shop = new StoreShop();                                  // een andere verkoper later: hier wisselen
        public static Func<DateTime> Clock = delegate { return DateTime.Now; };     // voor de tests

        // Is er nu iets bezig (tekenen, een bord, een opname)? Dan komt er geen slot op, tot het klaar is.
        public static Func<bool> InUse = delegate { return false; };

        static Settings cfg;
        static Why state = Why.Own;
        static DateTime checkedAt = DateTime.MinValue, freeSince = DateTime.MinValue;

        // Bij het starten van NexusPen
        public static void Init(Settings c)
        {
            cfg = c;
            state = Why.Own; checkedAt = freeSince = DateTime.MinValue;
            if (!StorePackage.Active) return;
            DateTime now = Clock();
            if (Day(c.TrialStart) == DateTime.MinValue) c.TrialStart = Stamp(now);
            // stond de klok bij de eerste start of bij het invullen van een code ver vooruit, dan loopt de tijd vanaf nu
            if (now.AddDays(1) < Day(c.TrialStart)) { c.TrialStart = Stamp(now); c.TrialSeen = ""; }
            if (now.AddDays(1) < Day(c.ProCodeAt)) c.ProCodeAt = Stamp(now);
            // een grote sprong vooruit (lang niet gebruikt, of een foute klok) telt pas bij de tweede start
            DateTime seen = Day(c.TrialSeen), jump = Day(c.TrialJump);
            bool far = seen != DateTime.MinValue && now > seen.AddDays(BigJump);
            trust = !far || (jump != DateTime.MinValue && now >= jump && now < jump.AddDays(BigJump));
            c.TrialJump = far && !trust ? Stamp(now) : "";
            state = Compute();
            checkedAt = now;
        }
        const int BigJump = 45;
        static bool trust = true;

        static string Stamp(DateTime d) { return d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }
        static DateTime Day(string s)
        {
            DateTime d;
            return DateTime.TryParseExact(s ?? "", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
        }

        // De tijd die nooit teruggaat: de klok van de computer terugzetten maakt de proef niet langer
        static DateTime Latest()
        {
            DateTime now = Clock(), seen = Day(cfg.TrialSeen);
            if (!trust) return seen;
            if (now > seen.AddHours(1)) { cfg.TrialSeen = Stamp(now); return now; }
            return seen > now ? seen : now;
        }

        // Hoeveel dagen nog. Telt in hele dagen en loopt af om middernacht: nooit tijdens een les.
        static int Left(string from, int days)
        {
            DateTime a = Day(from);
            if (a == DateTime.MinValue) return 0;
            int gone = (int)(Latest().Date - a.Date).TotalDays;
            return Math.Max(0, Math.Min(days, days + 1 - gone));
        }

        static Why Compute()
        {
            if (!StorePackage.Active || cfg == null) return Why.Own;
            if (cfg.ProKnown) return Why.Bought;
            int kind = KindOf(cfg.ProCode);
            if (kind == 1 || (kind == 2 && Left(cfg.ProCodeAt, CodeDays) > 0)) return Why.Code;
            return Left(cfg.TrialStart, TrialDays) > 0 ? Why.Trial : Why.Free;
        }

        // Hoe het nu staat (hooguit eens per minuut opnieuw uitgerekend: dit wordt bij elke knop gevraagd)
        public static Why State
        {
            get
            {
                if (!StorePackage.Active) return Why.Own;
                DateTime now = Clock();
                if (Math.Abs((now - checkedAt).TotalSeconds) < 60) return state;
                checkedAt = now;
                Why w = Compute();
                if (w != Why.Free) freeSince = DateTime.MinValue;
                else if (state != Why.Free)
                {
                    // net voorbij, maar je bent bezig: wachten tot je klaar bent (hooguit een halve dag)
                    if (freeSince == DateTime.MinValue) freeSince = now;
                    if (InUse() && Math.Abs((now - freeSince).TotalHours) < 12) return state;
                }
                return state = w;
            }
        }
        public static bool Active { get { return State != Why.Free; } }
        public static void Recheck() { checkedAt = DateTime.MinValue; }

        // Dagen over (proef of code), of -1 als het niet afloopt
        public static int DaysLeft
        {
            get
            {
                Why w = State;
                if (w == Why.Trial) return Math.Max(1, Left(cfg.TrialStart, TrialDays));
                if (w == Why.Code && KindOf(cfg.ProCode) == 2) return Math.Max(1, Left(cfg.ProCodeAt, CodeDays));
                return -1;
            }
        }

        // ---- wat de Store zegt: 1 gekocht, 0 zeker niet, -1 niet te zeggen (geen internet, niet aangemeld)
        // Zeggen we eerder "gekocht", dan geloven we een "niet" pas na vijf verschillende dagen (bijv. geld teruggevraagd).
        public static void Heard(int owned)
        {
            if (cfg == null) return;
            if (owned == 1) { cfg.ProKnown = true; cfg.ProMissed = 0; cfg.ProMissedDay = ""; }
            else if (owned == 0 && cfg.ProKnown)
            {
                string today = Clock().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (cfg.ProMissedDay != today) { cfg.ProMissedDay = today; cfg.ProMissed++; }
                if (cfg.ProMissed >= 5) { cfg.ProKnown = false; cfg.ProMissed = 0; cfg.ProMissedDay = ""; Log.Info("Pro: de aankoop is er volgens de Store niet meer"); }
            }
            Recheck();
        }

        // ---- codes: in het programma zitten alleen controlegetallen (ProCodes.cs), de codes zelf niet
        public static string Clean(string code)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c0 in (code ?? "").ToUpperInvariant())
            {
                char c = c0 == 'O' ? '0' : c0 == 'I' || c0 == 'L' ? '1' : c0;   // deze letters zitten nooit in een code
                if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z')) sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Hash(string clean)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("NexusPen-Pro:" + clean))).Replace("-", "").ToLowerInvariant();
        }

        // 1 voor altijd, 2 voor 90 dagen, 0 bestaat niet (of ingetrokken)
        static string kindFor; static int kindIs;
        static int KindOf(string code)
        {
            if (string.IsNullOrEmpty(code)) return 0;
            if (code == kindFor) return kindIs;
            string h = Hash(code);
            kindIs = Array.IndexOf(ProCodes.Forever, h) >= 0 ? 1 : Array.IndexOf(ProCodes.Days90, h) >= 0 ? 2 : 0;
            kindFor = code;
            return kindIs;
        }

        // Een code invullen: 1 goed, 0 bestaat niet, -1 is al verlopen
        public static int UseCode(string typed)
        {
            string c = Clean(typed);
            int kind = c.Length == 16 ? KindOf(c) : 0;
            if (kind == 0) return 0;
            if (cfg.ProCode != c)
            {
                // een code voor altijd niet laten vervangen door een van 90 dagen
                if (KindOf(cfg.ProCode) == 1) return 1;
                if (KindOf(c) == 2 && (";" + cfg.ProCodesDone + ";").IndexOf(";" + Hash(c).Substring(0, 12) + ";", StringComparison.Ordinal) >= 0) return -1;
                cfg.ProCode = c; cfg.ProCodeAt = Stamp(Latest());
                if (KindOf(c) == 2) cfg.ProCodesDone = (string.IsNullOrEmpty(cfg.ProCodesDone) ? "" : cfg.ProCodesDone + ";") + Hash(c).Substring(0, 12);
            }
            Recheck();
            return KindOf(c) == 1 || Left(cfg.ProCodeAt, CodeDays) > 0 ? 1 : -1;
        }

        // ---- wat er bij Pro hoort. De knoppen in de werkbalk:
        static readonly string[] Keys = { "selecteer", "krijt", "kalligrafie", "laser", "tekst", "stempel", "focus", "loep", "pixel", "timer", "bord", "opnemen", "afbeelding" };   // (Opslaan is gratis: je tekening is altijd van jou)
        public static bool IsPro(string key) { return Array.IndexOf(Keys, key) >= 0; }

        public static string ToolKey(Tool t)
        {
            switch (t)
            {
                case Tool.Select: return "selecteer";
                case Tool.Laser: return "laser";
                case Tool.Text: return "tekst";
                case Tool.Stamp: return "stempel";
                case Tool.Focus: return "focus";
                case Tool.Loupe: return "loep";
                case Tool.Pixel: return "pixel";
                case Tool.Image: return "afbeelding";
            }
            return null;   // pen, markeerstift, gum, vormen en de muis zijn gratis
        }

        // De vijf vaste kleuren van de gratis versie: zwart, blauw, rood, groen en geel
        public static readonly System.Drawing.Color[] FreeColors = { Palette.Sets[0][0], Palette.Sets[0][1], Palette.Sets[0][2], Palette.Sets[0][3], Palette.Sets[0][4] };
    }

    // ------------------------------------------------------------------ De winkel waar Pro te koop is
    abstract class ProShop
    {
        public abstract int Owned();                               // 1 ja, 0 zeker niet, -1 niet te zeggen. Kan even duren: niet op de schermdraad
        public abstract string Price();                            // bijvoorbeeld "€ 24,99", of null
        public abstract void Buy(IntPtr window, Func<bool> wanted, Action<int> done); // vanaf de schermdraad; wanted: wil je het nog (venster niet gesloten). 1 gekocht, 0 niet gekocht, -1 lukte niet
    }

    // De Microsoft Store (Windows.Services.Store). NexusPen wordt gebouwd met de compiler die in Windows zit, zonder extra
    // bestanden; daarom vragen we deze onderdelen van Windows op naam op.
    sealed class StoreShop : ProShop
    {
        [ComImport, Guid("3E68D4BD-7135-4D10-8018-9FB6D9F33FA1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IInitializeWithWindow { void Initialize(IntPtr hwnd); }

        const int Patience = 20000;

        static object Context()
        {
            Type t = Type.GetType("Windows.Services.Store.StoreContext, Windows.Services.Store, ContentType=WindowsRuntime", true);
            return Unwrap(delegate { return t.GetMethod("GetDefault", Type.EmptyTypes).Invoke(null, null); });
        }

        static object Unwrap(Func<object> f)
        {
            try { return f(); } catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        static object Get(object o, string name) { return Unwrap(delegate { return o.GetType().GetProperty(name).GetValue(o, null); }); }

        // Een vraag aan Windows die later antwoord geeft: als gewone taak van .NET
        static System.Threading.Tasks.Task Ask(object o, string method, Type[] types, object[] args) { return Ask(o.GetType(), o, method, types, args); }
        static System.Threading.Tasks.Task Ask(Type on, object o, string method, Type[] types, object[] args)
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

        static object Wait(System.Threading.Tasks.Task t)
        {
            if (!t.Wait(Patience)) throw new TimeoutException("De Store antwoordt niet");
            return t.GetType().GetProperty("Result").GetValue(t, null);
        }

        static readonly Type[] OneList = { typeof(IEnumerable<string>) };
        static object[] Durable { get { return new object[] { new string[] { "Durable" } }; } }

        // Alles in een lijst van Windows (Store ID en wat erbij hoort)
        static List<object> Values(PropertyInfo p, object owner)
        {
            return Values(p.PropertyType, Unwrap(delegate { return p.GetValue(owner, null); }));
        }

        static List<object> Values(Type mapType, object map)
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

        static object Find(string method, out bool sure)
        {
            object r = Wait(Ask(Context(), method, OneList, Durable));
            sure = Get(r, "ExtendedError") == null;   // een fout (niet aangemeld, geen internet): dan weten we het niet
            foreach (object p in Values(r.GetType().GetProperty("Products"), r))
                if ((string)Get(p, "InAppOfferToken") == Pro.ProductId) return p;
            return null;
        }

        public override int Owned()
        {
            try
            {
                object lic = Wait(Ask(Context(), "GetAppLicenseAsync", Type.EmptyTypes, null));
                foreach (object a in Values(lic.GetType().GetProperty("AddOnLicenses"), lic))
                    if ((string)Get(a, "InAppOfferToken") == Pro.ProductId && (bool)Get(a, "IsActive")) return 1;
                bool sure;
                object p = Find("GetUserCollectionAsync", out sure);
                return p != null ? 1 : sure ? 0 : -1;
            }
            catch (Exception ex) { LastError = Short(ex); Log.Info("Pro: de Store geeft geen antwoord (" + LastError + ")"); return -1; }
        }
        public string LastError = "";

        // Voor de zelftest: dezelfde manier van vragen (later antwoord, een lijst doorgeven en een lijst teruglezen) bij een
        // ander onderdeel van Windows, dat ook werkt zonder de Store. Geeft de grootte van het bestand terug.
        public static ulong ProveForTest(string file)
        {
            Type t = Type.GetType("Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime", true);
            object f = Wait(Ask(t, null, "GetFileFromPathAsync", new[] { typeof(string) }, new object[] { file }));
            object props = Get(f, "Properties");
            MethodInfo m = props.GetType().GetMethod("RetrievePropertiesAsync", OneList);
            object map = Wait(Ask(props, "RetrievePropertiesAsync", OneList, new object[] { new string[] { "System.Size" } }));
            List<object> v = Values(m.ReturnType.GetGenericArguments()[0], map);
            return v.Count == 1 ? Convert.ToUInt64(v[0]) : 0;
        }

        static string Short(Exception ex) { while (ex is AggregateException && ex.InnerException != null) ex = ex.InnerException; return ex.GetType().Name + " " + ex.HResult.ToString("X8"); }

        string price, storeId;
        public override string Price()
        {
            try
            {
                if (price != null) return price;
                bool sure;
                object p = Find("GetAssociatedStoreProductsAsync", out sure);
                if (p == null) return null;
                storeId = (string)Get(p, "StoreId");
                return price = (string)Get(Get(p, "Price"), "FormattedPrice");
            }
            catch (Exception ex) { Log.Info("Pro: prijs opvragen lukt niet (" + Short(ex) + ")"); return null; }
        }

        public override void Buy(IntPtr window, Func<bool> wanted, Action<int> done)
        {
            SynchronizationContext ui = SynchronizationContext.Current;
            object ctx;
            try { ctx = Context(); ((IInitializeWithWindow)ctx).Initialize(window); }   // het venster van de Store hoort bij dit venster
            catch (Exception ex) { Log.Error("Pro kopen: de Store openen", ex); done(-1); return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (storeId == null) Price();
                if (storeId == null) { done(-1); return; }
                ui.Post(delegate
                {
                    if (!wanted()) { done(0); return; }
                    try
                    {
                        Ask(ctx, "RequestPurchaseAsync", new[] { typeof(string) }, new object[] { storeId }).ContinueWith(delegate(System.Threading.Tasks.Task t)
                        {
                            int r = -1;
                            try
                            {
                                if (t.IsFaulted) throw t.Exception;
                                object res = t.GetType().GetProperty("Result").GetValue(t, null);
                                string s = Get(res, "Status").ToString();
                                r = s == "Succeeded" || s == "AlreadyPurchased" ? 1 : s == "NotPurchased" ? 0 : -1;
                                Log.Info("Pro kopen: " + s);
                            }
                            catch (Exception ex) { Log.Error("Pro kopen", ex); }
                            done(r);
                        });
                    }
                    catch (Exception ex) { Log.Error("Pro kopen", ex); done(-1); }
                }, null);
            });
        }
    }
}
