# $1 map met 06-magnifier.mp4 en mag-000.png tot mag-089.png. Opname tot het glas opengaat, daarna de foto's op 30 beelden per seconde.
D=$1; T=$2; X=0.3; R=1.2; LAST=$(ls $D/mag-*.png | tail -1)
. docs/marketing/kleur.sh
P="scale=1280:-2:flags=lanczos,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p,setsar=1,fps=30"
ffmpeg -v error -y -loop 1 -framerate 30 -t $R -i $LAST -i $D/06-magnifier.mp4 -framerate 30 -start_number 0 -i $D/mag-%03d.png -loop 1 -framerate 30 -t 0.8 -i $D/mag-023.png -loop 1 -framerate 30 -t 0.3 -i $LAST -filter_complex "[0:v]$P[k];[1:v]$C,trim=0.45:$T,setpts=PTS-STARTPTS[o];[2:v]$P,split[g1][g2];[g1]trim=end_frame=24,setpts=PTS-STARTPTS[l];[g2]trim=start_frame=24,setpts=PTS-STARTPTS[r];[3:v]$P[h];[4:v]$P[e];[k][o]xfade=transition=fade:duration=$X:offset=$(python3 -c "print($R-$X)"),setpts=PTS-STARTPTS[a];[a][l][h][r][e]concat=n=5:v=1,format=yuv420p[v]" -map "[v]" -r 30 -c:v libx264 -preset veryslow -crf 19 -profile:v high -color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv -movflags +faststart emb/06-magnifier.mp4 </dev/null
ffmpeg -v error -y -i emb/06-magnifier.mp4 -frames:v 1 -vf "scale=in_color_matrix=bt709:out_color_matrix=bt601:out_range=pc" -q:v 3 emb/06-magnifier.jpg </dev/null
ffprobe -v error -show_entries format=duration -of csv=p=0 emb/06-magnifier.mp4
