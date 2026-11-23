#!/bin/bash
# Says whether anything heavy is running on this Mac, and refuses (exit 1) if so. Called by every build, shot, icon,
# click and check target of the Makefile (make quiet runs it alone). Two heavy things at once crashed the Mac on
# 6 Nov 2026 (two copies of the game); this is the systematic check Yassine asked for the same day.
busy=""
g=$(pgrep -fl "Hollowtide(UI)?[.]app/Contents/MacOS" | cut -c1-90)
[ -n "$g" ] && busy="$busy
  game:   $g"
u=$(pgrep -fl "Unity[.]app/Contents/MacOS/Unity" | cut -c1-90)
[ -n "$u" ] && busy="$busy
  unity:  $u"
# VBCSCompiler and MSBuild node servers idle for 10 minutes after a build; they do no work, so they do not count.
# 23 Nov: only programs that ARE dotnet (their program name), not every process whose command line mentions the word: a
# with-lock.sh wrapper waiting its turn, its machine recorder, or a session's shell running "make ... dotnet" counted as a run
# and kept the gate red for everyone.
# pgrep -x matches the program's own name (ps cuts it to 16 characters, so it is not read from ps).
dp=$(pgrep -x dotnet | tr '\n' ',' | sed 's/,$//')
d=""
[ -n "$dp" ] && d=$(ps -o pid=,args= -p "$dp" | grep -v "VBCSCompiler\|MSBuild.dll -nodemode\|MSBuild.dll.*nodeReuse" | cut -c1-90)
[ -n "$d" ] && busy="$busy
  dotnet: $d"
w=$(pgrep -fl "tools/sweep|playtest[.]py|feel_run[.]sh|mac_smoke[.]py|app_sample[.]sh" | grep -v pgrep | cut -c1-90)
[ -n "$w" ] && busy="$busy
  run:    $w"
if [ -n "$busy" ]; then
  echo "not quiet, something is still running:$busy"
  echo "Wait for it or ask its owner. Two heavy things at once crashed the Mac on 6 Nov."
  exit 1
fi
echo "quiet: nothing heavy is running"
exit 0
