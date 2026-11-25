# STATE-world (feed-the-towers-world), 25 Nov 2026

Job: red proof scene "shots" ("18 of 19 hero shots leave his crossbow tip: no weapon point found"), brief BRIEF-hero-tip.md.

Found: CrowdRenderer.Show only asks for a weapon point while a shot is within BlendMetres (3 m) of where the sim first showed it. A shot first drawn later (fired off screen or under fog, then flown into view) is past the blend, so hasMuzzle stays false and the Launched report said "no weapon point found". The scene was counting shots that never needed a point.

Fixed: the scene was stale, not the game. unity/Assets/Hollowtide/World/Core/CrowdRenderer.cs now reports Launched only for blended shots (comment at the line says why). A blended shot with no point still reports red.

Not verified: no scene run (no heavy run asked). Only make compile-light passed. If "shots" is still red on the next side build, the cause is the hero crossbow being inactive or hero.Model null at fire time (WorldGame.cs ShooterMuzzle / Tip).
