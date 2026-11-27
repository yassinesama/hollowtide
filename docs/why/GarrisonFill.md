1. Name: GarrisonFill (unity/Assets/Hollowtide/Bridge/GarrisonFill.cs).
2. Job: copies a garrison barracks's card from the rules' picture (RenderSnapshot.BuildingCards) into the screens' garrison fields (lines, fish, still to come), renaming unit and item numbers to names and working nothing out.
3. Why not an existing one: StatsInto in UiGameBridge fills UiBuildingStats for the hover card from the same picture, but the barracks card reads UiBuilding fields every frame and the mapping has no Unity in it, so it sits in its own file where make ui-check can run it; StatsInto stays untouched.
4. Who plugs in: UiGameBridge.Frame (GarrisonOfCard, once per building per frame); a new garrison field on the card is one more line in Fill.
5. Check: GarrisonFillTests in make ui-check (a garrison card, a plain card, an unfed barracks) and the B5b rule against hand-parsed JSON in bridge code.

Approved: shift-audit, 27 Nov 2026 (FTT-311: copies the rules' card only, works nothing out, no Unity, no kind named; StatsInto stays the hover card's filler)
