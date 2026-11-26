# STATE-lead (26 Nov, night)

The cards are the memory: `board hollowtide next` and `board hollowtide cards`. Only what is not on a card is here.

## In flight, waiting on a message

- shift-audit: make icons on the grant (plain storehouse, unloader_stone, unloader_iron, lumber camp, sawmill, mason, unloader). It then tells map to commit its staged FTT-112 row (content/buildings.json, unloader tiers) and tells me. Then I write the SECOND grant: side build at HEAD, sim synced to HEAD, smoke + usual scenes + "meteor" (FTT-093) + "unloaderlook" (FTT-119), pictures on those cards, swap if green and his game closed, then I launch the game for him (he asked: "run the game once build ready"): `open /Users/yassineboujida/workspace/game-jams/game-off-2026/hollowtide/unity/build/mac-mono/Hollowtide.app`.
- shift-audit also: change CLAUDE.md so the lead closes cards a test proves (his 26 Nov order), drop the "until the queue is on" line.
- core: FTT-106 shared height reach (Reaches, ThingsAround), content rows landed 9aa98da9. Then FTT-102, FTT-122, FTT-123, unloader-rate (FTT-136), and Fable's FTT-125 to FTT-133.
- fight: FTT-103 replay drift (its STATE committed a889033f, report not yet received). Then FTT-098 belt bug, FTT-097 cliff walls, FTT-120 wall facts, FTT-135.
- world: idle on Opus, kept until the meteor and unloader pictures are seen. Then back to sonnet (`compact_sessions.py --send "/model sonnet" feed-the-towers-world`), clear, then FTT-096 ring, FTT-100 labels, FTT-095 shelves, FTT-107 meteor circle (after FTT-106).
- map: idle, holds the staged FTT-112 row until the icons exist.
- Bot chain FTT-113 to FTT-118 plus FTT-120: starts when fight frees tools/headless.
- Waiting on him: FTT-124 hero at a storehouse (question), play checks.

## Rules I keep (also in BRIEF-lead.md)

- Never save under unity/ during a build: do not send world a unity job while shift-audit runs one.
- Briefs live in the card description; reviews write cards, not files.
- Codex review before every build: run `codex exec` on the code diff only (the codex_review.sh script fails on the big model files).
- Card links with titles, commit links https://github.com/yassinesama/hollowtide/commit/ID.
- The board wait: `board wait hollowtide; sleep 120` (project AFTER wait).
