# GarrisonTemplate and GarrisonParts (WorldGame.Barracks.cs)

1. Name: GarrisonTemplate and GarrisonParts, two small private classes inside the partial WorldGame.Barracks.cs (FTT-310).
2. Job: show a barracks's garrison from the rules' picture: a model part for each soldier inside (the counting wall), the doors and wheels while a soldier is at the door, the bell in the night call.
3. Why not an existing one: MakerPass moves the parts of makers from their produced and progress words, and TowerMotion those of towers from shots; neither reads garrison counts, and the garrison is per building kind not per maker. It is one more block on the building look row, read the same way (LookTable), not a second table reader.
4. Who plugs in: a building look row with a "garrisonLook" block (counts, doors, wheels, bell as part names); any other building that keeps a count of things inside can use the same words. WorldGame.ShowDomes calls ShowGarrisons each frame.
5. Check: scenes garrisonday, garrisondusk and garrisonnight (the wall shows exactly the rules' count, the doors open and shut, the bell swings); the look table check refuses a kind named in code.

Approved: shift-audit, 27 Nov 2026 (FTT-310: read through LookTable only, no kind named in code, private to the WorldGame partial)
