# Brief: the necromancer's meteor (26 Nov, his order after losing night 9)

## Card meteor-nerf: damage

His words: "His meteor shouldn't one shot stone towers", "nerf his meteor dmg".

- Decision: necromancer "damage" 300 to 150 in content/enemies.json. Nothing else on the row changes.
- Facts read by the brain: a stone tower has 400 life (200 x 1.25 plank x 1.6 stone), the meteor does 300, and the moon rows in content/limits.json raise monster damage up to x1.5 (450). That is the guessed cause of the one shot. Confirm the real cause in his night 9 and say it on the card if it is something else: a double hit would be a bug to fix, not a number.
- Guard so it cannot come back: a rules test in sim-tests/Game/NecroMeteorTests.cs that a full life stone tower still stands after one meteor under the strongest moon in limits.json.
- With 150: 3 meteors kill a stone tower on a plain night, 2 under a blood moon.

## Card meteor-look: flight and explosion

His words: "we can see him gathering it and throw but I can't see the meteor properly firing and see the impact explosion".

- Keep the gathering as it is.
- Wanted: the meteor is clearly seen leaving his hands and flying the whole way (big enough, bright, a fire trail that reads from the playing camera), and a real explosion where it lands (flash, fireball, flying stones, smoke, a scorch mark, the shake), sized to its 3 tile blast.
- Today's row is "meteor" in unity/Assets/Hollowtide/World/Resources/World/Looks.json (size 1, landing "crater", throw 0.3). The fix is values and general options on that row and on the landing. No kind name in code.
- Review as a look check: pictures across the frames of one throw (leaving the hands, mid flight, the moment of impact, just after), from the playing camera height. Unity pictures come from a proof scene that shift-audit runs; write the scene, ask the lead for the run.
