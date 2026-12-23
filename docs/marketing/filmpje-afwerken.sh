# $1 bron, $2 naam, $3 begin, $4 eind, $5 seconden "klaar"-beeld vooraan
S=$1; N=$2; A=$3; B=$4; R=$5; X=0.3
C="fps=30,format=yuv420p,lutyuv=y=val-2:u=val-1:v=val-1,scale=1280:-2:flags=lanczos:in_color_matrix=bt709:out_color_matrix=bt709,format=yuv420p,setsar=1"
M=$(python3 -c "print($B-$R)")
# deel 1: klaar (R sec), loopt over in het begin; deel 2: vanaf het begin tot aan deel 1
ffmpeg -v error -y -i $S -an -filter_complex "[0:v]$C,split[a][b];[a]trim=$M:$B,setpts=PTS-STARTPTS[k];[b]trim=$A:$M,setpts=PTS-STARTPTS[v];[k][v]xfade=transition=fade:duration=$X:offset=$(python3 -c "print($R-$X)"),format=yuv420p[o]" -map "[o]" -r 30 -c:v libx264 -preset veryslow -crf 19 -profile:v high -color_primaries bt709 -color_trc bt709 -colorspace bt709 -color_range tv -movflags +faststart emb/$N.mp4
ffmpeg -v error -y -i emb/$N.mp4 -frames:v 1 -vf "scale=in_color_matrix=bt709:out_color_matrix=bt601:out_range=pc" -q:v 3 emb/$N.jpg
ls -la emb/$N.*; ffprobe -v error -show_entries format=duration -of csv=p=0 emb/$N.mp4
