#!/usr/bin/env bash
# 18 Nov (his Mac froze at 23:29 under a build plus test games; he: "add measurements so next time we know what caused it").
# Writes one line every 5 s about the whole Mac to ~/Library/Logs/hollowtide/machine/<date>.log, each line appended and closed at once
# so it survives a restart. Started by with-lock.sh for every granted run and stopped when the run ends.
# Usage: machine-recorder.sh <what this run is>   (stops by itself when its parent with-lock.sh is gone)
set -u
# 23 Nov: HT_RECORDER_WATCH is the process number of the with-lock.sh run to follow (its parent when unset), HT_RECORDER_DIR the
# folder to write to (tests point it at their own lock folder).
DIR="${HT_RECORDER_DIR:-$HOME/Library/Logs/hollowtide/machine}"
mkdir -p "$DIR"
OUT="$DIR/$(date +%Y-%m-%d).log"
PARENT="${HT_RECORDER_WATCH:-$PPID}"
echo "$(date +%H:%M:%S) recorder started for: $*" >> "$OUT"
trap 'echo "$(date +%H:%M:%S) recorder stopped" >> "$OUT"; exit 0' TERM

step() {
  # What is running, read from the processes: the Unity build, its shader step, the smoke or a scene of the test game.
  local s=""
  pgrep -f "Unity.app/Contents/MacOS/Unity -batchmode" > /dev/null && s="build"
  pgrep -f "UnityShaderCompiler" > /dev/null && s="${s:+$s+}shader step"
  local scenes
  scenes=$(ps -Ao args= | grep "build/mac-side.*/Hollowtide" | grep -v grep | grep -o "\-parade [a-z0-9]*" | awk '{print $2}' | sort -u | tr '\n' ' ')
  [ -n "$scenes" ] && s="${s:+$s+}scene ${scenes% }"
  ps -Ao args= | grep "build/mac-side.*/Hollowtide.*-nographics" | grep -v grep | grep -vq "\-parade" && s="${s:+$s+}smoke"
  echo "${s:-idle}"
}

while kill -0 "$PARENT" 2> /dev/null; do
  now=$(date +%H:%M:%S)
  level=$(sysctl -n kern.memorystatus_vm_pressure_level 2> /dev/null)   # 1 normal, 2 warning, 4 critical
  case "$level" in 1) lv=normal ;; 2) lv=WARNING ;; 4) lv=CRITICAL ;; *) lv="?$level" ;; esac
  free=$(memory_pressure -Q 2> /dev/null | awk -F': ' '/free percentage/ {print $2}')
  swap=$(sysctl -n vm.swapusage | awk '{print $6}')
  gpu=$(ioreg -r -c IOAccelerator -d 1 | grep -o '"PerformanceStatistics" = {[^}]*}' | head -1)
  gutil=$(echo "$gpu" | grep -o '"Device Utilization %"=[0-9]*' | cut -d= -f2)
  gmem=$(echo "$gpu" | grep -o '"In use system memory"=[0-9]*' | cut -d= -f2)
  galloc=$(echo "$gpu" | grep -o '"Alloc system memory"=[0-9]*' | cut -d= -f2)
  holl=$(pgrep -f "Hollowtide.app/Contents/MacOS/Hollowtide" | wc -l | tr -d ' ')
  unity=$(pgrep -f "Unity.app/Contents/MacOS/Unity" | wc -l | tr -d ' ')
  topmem=$(ps -Ao rss=,comm= | sort -rn | head -5 | awk '{n=$2; sub(".*/","",n); printf "%s %dMB, ", n, $1/1024}')
  topcpu=$(ps -Ao pcpu=,comm= | sort -rn | head -5 | awk '{n=$2; sub(".*/","",n); printf "%s %s%%, ", n, $1}')
  echo "$now step: $(step) | pressure $lv, free $free, swap used $swap | gpu busy ${gutil:-?}%, gpu memory in use $(( ${gmem:-0} / 1048576 ))MB of $(( ${galloc:-0} / 1048576 ))MB | Hollowtide $holl, Unity $unity | memory: ${topmem%, } | cpu: ${topcpu%, }" >> "$OUT"
  sleep 5
done
echo "$(date +%H:%M:%S) recorder stopped" >> "$OUT"
