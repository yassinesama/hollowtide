# GalleryLabels

1. Name: unity/Assets/Hollowtide/World/Game/GalleryLabels.cs (FTT-424).
2. Job: draws the name of each bay over it on a review map that lists its bays, and frames the camera on all of them once at the start.
3. Why not an existing one: BuildingRenderer and the site bars draw per building from the snapshot and know no review map or its bay names; the bay names are map data (MapRow.Gallery, typed by the rules), so a small world component that reads that row was the least that fits. No second reader of the map file: it asks ContentSource.Map.
4. Who plugs in: WorldGame calls GalleryLabels.For once per run with the map name and the camera rig; any map file with a "gallery" list gets it, no kind or map is named in code.
5. Check: sim-tests GalleryMapTests reads the typed Gallery list; a map with no list draws nothing; the B5b count (JSON parsed by hand in drawing code) stays at its ceiling.

Approved: shift-audit, 28 Nov 2026 (FTT-424: one small component for a map's "gallery" list, read from the rules' typed MapRow through ContentSource.Map; no second reader of the map file, no map or kind named in code)
