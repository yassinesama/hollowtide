# The shot that grows over its thrower (WorldGame.Windup)

1. Name: WorldGame.Windup.cs, a part of WorldGame, with its two private holders GrownShot (one grown shot's parts read once from its model, and its row's "grows" numbers) and Piece (one part thrown out where the shot lands).
2. Job: while an enemy winds up (the rules' Charge01, 0 to 1), draw the shot its look row names growing over it from that shot's model parts, let the flying shot leave from that ball, and throw the parts out burning where it lands.
3. Why not an existing one: the shot drawer (ProjectileRenderer) draws shots that already fly, one mesh each, from the rules' projectile list; a wind-up has no projectile yet and needs the model in its parts. The landings (WorldGame.Events) and the release point (ShooterMuzzle) were extended rather than copied: they call into this part.
4. Who plugs in: look rows only. An enemy row's "windupShot" names the shot; that shot's row in "shots" holds a "grows" block (ring, swirl, piecesUntil, core, coreFrom, coreStart, height, ahead, glow, glowFloor) and "debris". No kind is named in the code; a second grown shot is a second row.
5. Check: the proof scene "meteor" (Parade.cs) pictures the growth at four moments, the flight and the impact and fails when nothing grows, nothing is thrown or no parts fly out; health B5b refuses a hand read of the look table outside LookTable.

Approved: shift-audit, 22 Nov 2026
