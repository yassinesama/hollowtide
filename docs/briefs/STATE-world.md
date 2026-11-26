# STATE-world (feed-the-towers-world), 25 Nov 2026

Job: card FTT-058 towers-rock, draw rock at the rules' heights (brief BRIEF-world-rock-heights.md).

Done, in unity/Assets/Hollowtide/World/Game/WorldGame.Terrain.cs:
- BuildMountains no longer chooses peaks. The depth sweep and the staggered peak loop are gone. It lays one peak model per MapView.RockPeaks entry, centred on (X, Y), footprint Wide across, height exactly Tall. Model pick and turn stay random.
- The floor's height is read from the rules: WorldGame.MassHeight is now set from the lowest rock tile of the map (MapView.RockTopAt), which is limits.json rocks.floorMetres (0.5).
- BuildRockTops (and so WorldGame.RockTopAt, which lifts flyers and the crowd) is ground plus map.RockTopAt per 1 m point. The meshes' boxes are not used any more.
- Edge rocks and corner rocks are as before.
- New check: scene "rockheights" in Parade.cs holds every drawn peak's height against the rules' Tall and shoots the tallest peak from four sides. WorldGame.DrawnPeakHeights feeds it.

Also: the rules copy in Unity was synced to 9e1cc2ca (it lacked RockPeaks; make sim-sync SIM_REF=HEAD). That sync needed one fix outside the card: FeelHooks.cs line 518, RenderSnapshot.CorpseLifetime is now per snapshot (s.CorpseLifetime).

Not verified: make compile-check passes, nothing ran in Unity (not open, no build). Still to do: a side build and the scenes rockheights and (for the arrow over a peak and one stopped by a peak) a ridge scene with an arrow tower. I did not write that arrow scene; rockheights only compares heights and shoots the peak. The brief's arrow proof needs a scene beside the existing arrow ones.
Watch: the peak model is scaled in height to Tall, so a mountain_A or mountain_C that is steep or flat now looks stretched or squashed against its width. If it reads badly, the fix is the rules' peakTallPerWide, not the drawing.
