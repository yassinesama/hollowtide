# Sweep

`python3 -I -B tools/sweep/sweep.py --sizes 8,10,12 --gaps 20` plays Mountain hold with nobody at the controls, on a temporary copy of content, and prints the fire's health at each dawn and the wall edges broken that night, for each mix of towers, batch size and gap. `--caps 4,0` runs each attacker cap on an edge (0 is no cap) and `--spacings 1,1.5` each crowd spacing.

The base is written in sweep.py: camps feed the towers by belt, a wooden wall closes the neck, and Program.cs rebuilds broken wall edges each dawn. No leveling, no stone arrows, the hero idle, so a real player should do better. Each run takes under a second, but it is still a heavy run: ask for the grant, and not on battery.

The results on docs/balance.html are fixed numbers in content/balance_page.py (SWEEP). Paste new ones there after a sweep.
