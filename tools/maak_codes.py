"""Maakt Pro-codes om weg te geven. In het programma komen alleen de controlegetallen (src/ProCodes.cs), nooit de codes zelf.
Gebruik: python3 tools/maak_codes.py <map buiten de repo> [aantal voor altijd] [aantal voor 90 dagen]
De nieuwe codes komen er BIJ; de oude blijven werken. De lijst met codes komt in die map: bewaar hem zelf, hij staat nergens anders.
Een code intrekken: haal zijn regel weg uit src/ProCodes.cs (het nummer staat erachter); na de volgende update werkt hij niet meer.
"""
import hashlib, os, re, secrets, sys, datetime
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
out = os.path.abspath(sys.argv[1])
if out.startswith(root + os.sep) or out == root: raise SystemExit("Kies een map buiten de repo: de codes mogen niet op GitHub")
n = [int(a) for a in sys.argv[2:4]] or [100, 50]
ABC = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"   # zonder I, L, O en U: niet te verwarren
P = os.path.join(root, "src", "ProCodes.cs")
old = open(P, encoding="utf-8").read() if os.path.exists(P) else ""
rows = {"F": re.findall(r'"([0-9a-f]{64})", // (F\d+)', old), "T": re.findall(r'"([0-9a-f]{64})", // (T\d+)', old)}
lists = {}
for kind, count in zip("FT", n + [0] * (2 - len(n))):
    last = max([int(x[1][1:]) for x in rows[kind]] or [0])
    lists[kind] = []
    for i in range(count):
        c = "".join(secrets.choice(ABC) for _ in range(16))
        nr = "%s%03d" % (kind, last + i + 1)
        rows[kind].append((hashlib.sha256(("NexusPen-Pro:" + c).encode()).hexdigest(), nr))
        lists[kind].append((nr, "-".join(c[k:k + 4] for k in range(0, 16, 4))))
s = ["// Gemaakt door tools/maak_codes.py. Alleen controlegetallen: de codes zelf zijn hier niet uit te halen.",
     "// Een code intrekken: haal zijn regel weg (het nummer staat erachter).", "namespace NexusPen", "{", "    static class ProCodes", "    {"]
for kind, name in (("F", "Forever"), ("T", "Days90")):
    s += ["        public static readonly string[] %s = {" % name] + ['            "%s", // %s' % r for r in rows[kind]] + ["        };"]
s += ["    }", "}", ""]
open(P, "w", encoding="utf-8", newline="\n").write("\n".join(s))
os.makedirs(out, exist_ok=True)
f = os.path.join(out, "NexusPen-Pro-codes-%s.csv" % datetime.date.today().isoformat())
with open(f, "w", encoding="utf-8-sig", newline="") as w:
    w.write("Nummer;Code;Soort;Gegeven aan;Datum\r\n")
    for kind, name in (("F", "voor altijd"), ("T", "90 dagen")):
        for nr, c in lists[kind]: w.write("%s;%s;%s;;\r\n" % (nr, c, name))
print(f, len(rows["F"]), "voor altijd,", len(rows["T"]), "voor 90 dagen in totaal")
