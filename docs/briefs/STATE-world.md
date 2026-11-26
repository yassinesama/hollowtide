# STATE-world (feed-the-towers-world), 26 Nov 2026

Last job: card FTT-093 meteor-look (brief BRIEF-meteor.md), commit 2dd35b84. The earlier job (FTT-058 towers-rock, peaks drawn at the rules' heights, scene rockheights) is landed and its notes are on its card.

What the meteor look is now, all values on the "meteor" row of unity/Assets/Hollowtide/World/Resources/World/Looks.json:
- Flight: "modelScale" 1.8 makes the model bigger, "fireball" 3.2 draws the white-yellow fire picture with its six-piece tail on the model (before, only plain balls had it), and "heat": "hot" lights the ground it flies over. "modelScale" and the fireball/light on model shots are new general options in ShotLook (WorldGame.Looks.cs), no kind name in code.
- Landing: a new "blast" block on the row, read by Landing.Blast (Landing.cs) when the landing is "crater": flash, swelling fireball, scorch with its seconds, smoke puffs, flame tongues flying out, sized from the shot's splash radius (3 tiles for the meteor). "shake" is 1.2 (was 0.5). Rock and skull rock are untouched.
- Proof: scene "meteor" in Parade.cs now takes four pictures of one throw at the playing height (16 m), game paused for each: 1-hands, 2-mid-flight, 3-impact, 4-after, in the scene's ShotDir.

Verified: make compile-light is green, make health shows only the PlanBot count B1m (not mine) and the facts list of other sessions (planks and iron rows). Not verified: nothing ran in Unity (his game is open), so the look is untested by eye. shift-audit's run of scene "meteor" is what shows it.
Watch: the numbers (modelScale 1.8, fireball 3.2, blast values, shake 1.2) are a first guess. If the pictures read too small or too wild, change them in the row only. The Fireball mark and the smoke marks share the GroundMarks cap, so a very busy night may drop older marks early.

Follow-up 26 Nov (his "make it shoot on an empty grass"): scene "meteor" in Parade.cs now looks for an empty patch (first of 8 directions at 45, 60, 75 m from the fire with no building or wall within 20 m), stands one archer there as the bait and puts the necromancer 16 m further out, so the meteor lands on bare ground. The scene checks "an empty patch of grass found" and says where. Not verified in Unity: I assumed the necromancer throws at a lone unit in its reach (the rules do hit units in EnemyAttacks), and that a flat grass patch exists in the run's map. If the pictures show it walked on to the base, the fix is the bait's place, not the look. Trees and props are left out of the camera while a proof scene runs (CLAUDE.md).
