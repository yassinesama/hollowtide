# Catalog

1. Name: sim/Game/Catalog.cs (and Catalog.Sounds.cs).
2. Job: The typed rows of the content that the bridge and the screens read: no other code outside the rules parses a content file.
3. Why not an existing one: The bridge and the drawing parsed content JSON by hand in 113 places; the rules' own loader had the data but no typed view of it.
4. Who plugs in: A new field a screen needs is added to the catalog row from the rules' typed kind.
5. Check: Checks B5a and B5b count hand parses of content outside the rules.

Approved: shift-audit, 20 Nov 2026 (written after the fact)
