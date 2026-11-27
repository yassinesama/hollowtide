# STATE-world (feed-the-towers-world), 27 Nov 2026

Landed this stretch: FTT-315 fishing machine (belt circle sized to belt speed, commit eca0c8a8), FTT-339 gather-machine-motion (lumber camp crane and axe, mine nodding pick, no walking workers), garrison-bridge for FTT-311 (commits 6f93d752 and 118063eb). Nothing was run in Unity by me; shift-audit's builds show the scenes. Build 26 was green for liverows, fishingdip and lumbermachine.

Gather machines (FTT-339): the look row words are maker "gather" and ownMotion true (OakMotion and WorkLayer skip them). Crane words: crane, craneRope, craneHook, craneReel, pullSeconds, treeHeight, ropeLong. Tap words: tapAxis, tapDelay. Piece words: pieceSeconds, hookDrop, mostHeld. Pieces reuse RodMade, RodOut and RodPlace in MakerPass.Rod.cs and end at the ItemOut belt place. Code: MakerPass.Gather.cs. Proof scenes lumbermachine and minemachine (Parade.GatherMachines.cs), setup proved first by sim-tests GatherMachineSetupTests. Lessons: the crane cycle must be shorter than the item interval; a feel-code look in BuildingLooks beats any oak model (CampLooks); the abbey has camps and mines of its own, so counters are per building id.

Garrison bridge (FTT-311): Bridge/GarrisonFill.cs copies the barracks card from RenderSnapshot.BuildingCards into UiBuilding (garrisonLines, fishLastMinute, fishFeeds, garrisonAlive, garrisonToCome); alertRing comes from the row (UiGameBridge.cs); SetGarrisonWanted is mapped in RealSim.cs. Tests: GarrisonFillTests in make ui-check. Why note: docs/why/GarrisonFill.md (approved). The garrisonday card picture comes in the final build run, the lead attaches it.

OPEN
- Two dark poles above the trees in the 1-rope-out-east picture of lumbermachine: not camp parts (no part over 4 m) and not the clear-view props; layer not found (looks like a ballista mast or flag poles). Note is on FTT-339.
- Mine rock ore tint (mine_rock per ore): the glTF tint property is unknown.
- The tree is not carried; only the crane rope reaches it.
- Green disc under the hero in herofishing: with art and core.
- FTT-246 blank heavy_runner icon, FTT-291 and FTT-292 frame times (older, see the board).
- Owed: docs/flow.d2 and make flow for the new scenes and tools (lumbermachine, minemachine, GatherMachineSetupTests, GarrisonFill); make data-model for the new look words.

Gotchas
- Commit by explicit path, one owner per commit (the gate refuses mixed owners, for example Bridge plus UI Check files). A new non-partial shared class needs a docs/why note with shift-audit's yes first.
- Never save under unity/ while shift-audit's build runs (they message done). Use make compile-light and make ui-compile only. Wait out .git/index.lock in a loop, never delete it.
- B5b: no JToken in drawing code, read rows through LookTable. Anything an Editor-assembly file calls must be public.
- Proof scenes: test setup in a rules test first, fixed accepted spots on the flat arena; no apostrophes in parade.sh rows.
- sim/ comes only from core through a sync.
