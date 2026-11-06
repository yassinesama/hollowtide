# Sweep

`python3 -I -B tools/sweep/sweep.py --sizes 8,10,12 --gaps 20` plays Mountain hold with nobody at the controls, on a temporary copy of content, and prints the fire's health at each dawn and the wall edges broken that night, for each mix of scenario, batch size and gap. `--caps 4,0` runs each attacker cap on an edge (0 is no cap) and `--spacings 1,1.5` each crowd spacing.

The base is the map's own hold. Each scenario adds to it: hold is the map untouched, belt lays the camp's belt to both towers, t3 and t4 add towers, and a name with Mend means broken wall edges are rebuilt each dawn. No leveling, no stone arrows, the hero idle, so a real player should do better. Each run takes under a second, but it is still a heavy run: ask for the grant, and not on battery. `--write-only FOLDER` writes the maps only, so check-maps can load them.

Each game prints a line when it starts and when it ends, and every line is also forced to disk in ~/Library/Logs/hollowtide-sweep.log, so a crash shows which game it hit.

The results on docs/balance.html are fixed numbers in content/balance_page.py (SWEEP). Paste new ones there after a sweep.
