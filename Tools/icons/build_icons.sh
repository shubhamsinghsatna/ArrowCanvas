#!/bin/sh
# Rasterises the hand-authored icon sources in this folder to 192 px white masks in
# Assets/ArrowCanvas/Art/Generated/Icons (macOS: uses sips). Existing .meta files are kept.
set -e
cd "$(dirname "$0")"
OUT=../../Assets/ArrowCanvas/Art/Generated/Icons
for f in *.svg; do
  sips -s format png -Z 192 "$f" --out "$OUT/icon_${f%.svg}.png" >/dev/null
done
echo "Icons written to $OUT"
