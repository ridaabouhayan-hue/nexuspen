# alle filmpjes afwerken: $1 = map met de opnames. Regels: naam begin van-het-einde-af klaar-beeld
D=$1; while read n a e r; do [ -z "$n" ] && continue; (L=$(ffprobe -v error -show_entries format=duration -of csv=p=0 $D/$n.mp4); bash post/dichtbij.sh $D/$n.mp4 $n $a $(python3 -c "print(round($L-$e,2))") $r </dev/null 2>&1 | tail -1 | sed "s/^/$n /") & [ $(jobs -r | wc -l) -ge 4 ] && wait -n; done <<'L'
01-pen 0.45 0.1 1.1
02-highlighter 0.45 0.1 1.2
03-text 0.45 0.1 1.2
04-laser 0.45 0.1 2.2
05-spotlight 0.45 0.65 1.2
06-magnifier 0.45 0.65 1.2
07-board 0.45 0.1 1.3
08-timer 0.45 0.1 2.2
09-stamps 0.45 0.1 1.2
10-hide 0.45 0.1 1.0
11-record 0.45 0.1 1.8
12-themes 0.5 0.1 0.7
L
wait
