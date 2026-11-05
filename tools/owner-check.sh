#!/bin/bash
# For each commit since a date, list which owner areas it touched; print the ones touching more than one.
# Owner areas: sim (sim/, sim-tests/, tools/), ui (unity/.../UI), world (unity rest), content (content/), design (docs, CHANGELOG, Makefile, root).
REPO=${1:-/Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide}
SINCE=${2:-2026-11-03}
git -C "$REPO" log --since="$SINCE" --format='%h %s' --name-only | awk '
/^[0-9a-f]{7,} /{ if (hash!="") flush(); hash=$1; $1=""; msg=$0; delete areas; next }
NF==0{ next }
{
  f=$0; a="design";
  if (f ~ /^sim\// || f ~ /^sim-tests\// || f ~ /^tools\//) a="sim";
  else if (f ~ /^unity\/Assets\/Hollowtide\/UI\//) a="ui";
  else if (f ~ /^unity\//) a="world";
  else if (f ~ /^content\//) a="content";
  else if (f ~ /^docs\/playtest\//) a="playtest";
  areas[a]++;
}
function flush(   n,k,list){ n=0; list=""; for(k in areas){ n++; list=list k " " } if (n>1) print hash " [" list "]" msg }
END{ flush() }'
