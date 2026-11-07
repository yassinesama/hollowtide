#!/bin/bash
# Read itch.io pack pages one at a time with a pause, since itch refuses quick repeats.
for url in "$@"; do
  python3 -I "$(dirname "$0")/page_terms.py" "$url"
  sleep 4
done
