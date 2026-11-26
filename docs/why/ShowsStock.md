# ShowsStock (WorldGame.Stock.cs)

1. Name: WorldGame.Stock.cs, its per building StockView and the look row word "showsStock".
2. Job: draw what a store holds on its model, the held thing's own pieces laid on the model's shelf empties in proportion to the step's maximum, and its picture on the model's sign empty.
3. Why not an existing one: WorldGame.AmmoParts shows one of several named parts for a tower's last shot and cannot lay a count of pieces; UnloaderSign shows one picture and is reused here for the sign; the belt item looks (belts.Looks) are reused for the pieces. A count of pieces on named empties is a new job.
4. Who plugs in: a building row in Looks.json adds a "showsStock" block (shelf and sign empty names, perShelf, columns, reach); its model carries the empties. A new store kind needs a row and a model, no code. The step's maximum is read from the rules' tables, the stock from the snapshot's hoppers.
5. Check: the storehouse look scene (Parade "storehouselook") fails when the shown pieces do not grow with the stock; the things check and the data model list the row word; no kind or item name is typed in the file.

Approved: shift-audit, 26 Nov 2026 (after a6c1bd52: the most comes from the snapshot's BuildingHopperMax, the rules' own figure, and every look number from the row)
