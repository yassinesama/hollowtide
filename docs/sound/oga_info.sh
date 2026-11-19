#!/bin/bash
# Print the page name and licence of OpenGameArt pages, given node numbers or page names, one line each.
# Usage: oga_info.sh 147410 hurt-sound-effects ...
for a in "$@"; do
  case "$a" in
    *[!0-9]*) url="https://opengameart.org/content/$a" ;;
    *) url="https://opengameart.org/node/$a" ;;
  esac
  page=$(curl -sL -A Mozilla/5.0 "$url")
  name=$(printf '%s' "$page" | grep -o 'rel="canonical" href="[^"]*"' | sed 's/.*content\///; s/"$//')
  lic=$(printf '%s' "$page" | grep -o "license-name'>[^<]*" | sed 's/.*>//' | tr '\n' ' ')
  echo "$a  $name  [$lic]"
done
