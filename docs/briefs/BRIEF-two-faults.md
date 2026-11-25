# Brief: two faults in his 25 Nov 18:23 game (feed-the-towers-core, then world)

Log: ~/Library/Logs/hollowtide/Hollowtide/Player.log
1. (core) 2,219 times from tick 42170 (18 ticks after dawn 9, night 8 retried twice): NullReference in State.Boosts (sim/Game/State.cs 605, il 0x0), called by FillBuildingCard (State.Cards.cs 51) from SnapshotFiller.FillCards. While it throws the picture of that step is not filled. Also 8 in Sim.BeltBlockers > World.LineBlockers (a belt order). Looks like an inner list or the tables missing on a game put back from a snapshot or after a fire dies (first one that is not a compile time accident): find the cause, failing test first, fix the shared cause.
2. (world) WorldGame step 23, ShowDomes: NullReference at the start of a new game after a lost one (line about 18775, tick 13): a dome object kept over from the old game, its per game reset missing. Test: start, lose, new game.
