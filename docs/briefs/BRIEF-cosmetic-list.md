# Brief: his cosmetic list (25 Nov). Second to balance work, no heavy run, no build

His exact words are in the last entry of docs/DESIGN.md: read it first. Do not start a file under unity/ while a build compiles (the lead says when). make ui-compile / ui-check / compile-light only when his game is closed. Per finished point: commit by explicit path. A proof scene or a still for each visible change, named in your report, to be run in the next build. If a point needs a number, it goes into a content or look row, never typed. If a point needs the other area or the rules, say it in one line and go on.

**feed-the-towers-screens (card cosmetic-screens)**
1. Build bar: the building's icon shows always, also when he cannot afford it (say how it is told: price in red or dimmed, not a missing icon).
2. Refiner card (sawmill, mason): the per minute number trembles and the progress bar moves oddly. Find the cause first (a rate computed on too short a window, a bar restarted by the snapshot). Show a steady rate and a bar that only goes forward, jumping back only at the end of an item.
3. Gatherer card (camp, mine): a progress bar like the refiner's. If the rules do not give progress for gatherers, say so with the file.

**feed-the-towers-world (card cosmetic-world), after the ShowDomes fault**
4. Hovering a resource the hero can collect changes the cursor to show the material (wood, stone ...). Use the item's own icon; if the cursor belongs to screens, agree with screens in one message.
5. The green flag (the building status mark): smaller. A size in the look table. Do not redesign the status; list one other idea in a line.
6. Resource with too low a level: the lock with "3" only on hover, with words that say what to do, such as "Needs fire level 3" (words row).
7. A selected tower's green range ring by a cliff edge: it must stay at the foot of the tower's height, not drop down over the edge. Look at how it samples the ground (MapView.HeightAt through Ground.At).

STATE-screens.md / STATE-world.md at the end, one line to feed-the-towers-lead.
