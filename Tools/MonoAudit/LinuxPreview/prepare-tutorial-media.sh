#!/usr/bin/env bash
set -euo pipefail
source_dir=${1:?Original VideoClip directory}
output=${2:?Private media destination}
mkdir -p "$output"
convert_tutorial() {
    local source="$source_dir/$1.mov" target="$output/$2.mp4"
    ffmpeg -loglevel error -nostdin -n -i "$source" -map 0:v:0 -map 0:a:0 -c:v copy -c:a "$3" -movflags +faststart "$target"
    ffmpeg -v error -xerror -nostdin -i "$target" -f null -
    for path in "$source" "$target"; do
        ffmpeg -v error -nostdin -i "$path" -map 0:v:0 -f hash -hash sha256 -
    done | awk 'NR==1 {h=$0} NR==2 {if ($0!=h) exit 1} END {if(NR!=2) exit 1}'
    ffprobe -v error -show_entries stream=codec_name,width,height -of compact "$target"
}
convert_tutorial "Pick up tutorial" pickup aac
convert_tutorial "Bodysearch tutorial video" search copy
