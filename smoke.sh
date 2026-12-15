#!/bin/sh
# Headless play-through in the Unity editor. Output: screenshots + report.txt in $1.
cd "$(dirname "$0")"
OUT="${1:-/tmp/bwa_smoke}"
rm -rf "$OUT"; mkdir -p "$OUT"
BWA_SMOKE="$OUT" BWA_ONLY="$2" /Applications/Unity/Hub/Editor/6000.0.85f2/Unity.app/Contents/MacOS/Unity -batchmode \
  -projectPath "$PWD/UnityProject" -executeMethod BookwormAdventures.Editor.SmokeRunner.Run -logFile "$OUT/unity.log"
echo "exit $?"; grep -E "error CS" "$OUT/unity.log" | sort -u | head; tail -40 "$OUT/report.txt" 2>/dev/null
