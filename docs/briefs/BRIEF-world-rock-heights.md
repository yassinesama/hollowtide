# Brief for feed-the-towers-world: draw rock at the rules' heights (card towers-rock, FTT-058, from feed-the-towers-fight, 25 Nov)

His words: "We have to know the height of a rock. And depending on if it makes sense that it passes, it passes." The rules now own the height of every rock tile (rules 122, f20d8728). The drawing must draw those heights and choose none of its own. Change only what is below; re-tune nothing.

What the rules give (after the next sim sync to f20d8728 or newer):
- MapView.RockPeaks: every peak, as X, Y (its middle, metres), Wide (its square footprint across, metres) and Tall (metres over the ground).
- MapView.RockTopAt(x, y): how high the rock tile under a point stands over its ground (0 off rock). The flat floor is limits.json rocks.floorMetres, 0.5, the same as WorldGame.MassHeight today.

What to change in unity/Assets/Hollowtide/World/Game/WorldGame.Terrain.cs:
1. BuildMountains: stop choosing peaks. Delete the depth sweep and the peak loop (the staggered grid, deep, and the height from rng). For each map.RockPeaks entry, lay one peak model (mountain_A or mountain_C, the pick and the turn may stay random, they change no height) centred on (X, Y), scaled so its footprint is Wide across and its height is exactly Tall. Seat it on the ground as today.
2. BuildRockMass: the floor's height is map.RockTopAt's floor: read rocks.floorMetres through MapView (or RockTopAt of a rock tile with no peak) instead of the MassHeight constant, so one number lives in limits.json.
3. BuildRockTops and RockTopAt (what lifts flyers and the crowd over rock): take the height from map.RockTopAt plus the ground, not from the rock meshes' boxes.
4. Leave edge rocks and corner rocks off, as they are.

How to check it: a proof scene shot of one ridge from the side, with an arrow tower shooting across it. The peaks stand where the rules put them and are as tall. One shot passes over the low floor or a peak's lower edge, and one is stopped by a peak, the same in the picture and in the rules. Four sides, one square to the ridge. The rules' numbers for the abbey: 149 peaks, 5.4 to 10.8 m tall, 6 m across.
