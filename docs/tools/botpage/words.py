"""Plain words of the brain's nodes. A tooltip is "what it is||one tiny example". Read by brain.py."""
NEW = " Not used yet: the saved brain was trained before this was measured."

# a choice renamed in the code: a brain saved before still speaks the old name
RENAMED = {"need:towers": "need:damage", "acted:need:towers": "acted:need:damage", "spots:towers": "spots:damage"}

ITEMS = {"wood": "wood", "stone": "stone", "iron_ore": "iron ore", "coal": "coal", "copper": "copper", "silver": "silver", "iron": "iron",
         "plank": "planks", "block": "stone blocks", "arrow": "arrows", "skull": "skulls", "stone_arrow": "stone arrows",
         "iron_arrow": "iron arrows", "stick": "sticks", "stone_point": "stone points", "arrow_bundle": "arrow bundles"}

# what the brain can choose: the base's needs, then the hero's choices. name -> (plain name, what the script then does||example)
NEEDS = {
    "damage": ("Add damage for tonight", "The bot closes the biggest gap in damage for the coming night. A script picks the cheapest way: today a new tower of the best kind, later also an upgrade.||25 is missing against a crowd: it picks the tower that hits crowds best for its price."),
    "supply": ("Feed a starving line", "Adds one lumber camp to a belt whose towers shoot more wood than its camps bring.||Towers use 60 wood a minute and the camps bring 40: one more camp joins that belt."),
    "walls": ("Build a wall", "Builds a wall across the monsters' road, where towers can shoot what it stops.||8 m of wall, 10 m from a tower that reaches 20 m."),
    "income": ("Add a lumber camp", "Builds one more lumber camp for the base's own pile, in a safe place with trees.||A camp by 4 trees of its own, with a belt to the fire."),
    "planks": ("Build a sawmill", "Puts a sawmill next to a belt that brings wood to the base, so it makes planks.||1 belt of wood passing, 1 sawmill beside it."),
    "repair": ("Repair by day", "Mends the most damaged building, during the day.||A wall at 50 percent of its life is mended. One at 80 percent is left alone."),
    "rebuild": ("Rebuild what was destroyed", "Puts back buildings the monsters destroyed.||2 wall pieces fell last night: they are built again."),
    "grow": ("Grow the fire", "Spends materials to raise the fire by one level, which allows more buildings.||Level 1 to level 2."),
    "upgrade": ("Upgrade a tower", "Makes a standing tower one step stronger, with wood or planks to spare.||A tower on step 1 goes to step 2."),
    "stone": ("Build a stone chain", "Plans and builds everything that brings stone blocks to the pile: a mine on a safe quarry, a mason that cuts the stone, and belts to the fire.||1 mine, 1 mason and the belts, planned whole before the first piece."),
    "reinforce": ("Make the road stronger", "Puts a wall or tower on the monsters' road into a stronger material, with goods left over. What burns goes first.||A wooden wall piece on the road becomes stone."),
}
HERO_DO = {
    "stand": ("Hero: stand behind the wall", "The hero stands on the road just inside the wall and fights from there.||5 m behind the innermost wall."),
    "guard": ("Hero: guard the fire", "Once a monster is past the wall, the hero stands between it and the fire.||A monster is 10 m from the fire: he stands 3 m in front of it."),
    "back": ("Hero: step back", "The hero goes to the safe side of the fire, away from the road.||The crowd comes from the north: he stands south of the fire."),
    "forward": ("Hero: go out on the road", "The hero goes out past the towers to hit monsters first. No wall protects him.||Towers reach 20 m: he stands just beyond that."),
    "wall": ("Hero: fight at the wall", "The hero stands behind the wall piece where the most monsters are piled up.||6 monsters hit one piece: he fights right behind it."),
    "carry": ("Hero: carry to a tower", "The hero takes what he holds to the tower with the fewest shots.||One tower has 2 shots left, another 30: he goes to the first."),
    "gather": ("Hero: gather wood by hand", "By day, the hero collects wood himself and brings it to the pile.||He fills his hands, walks to the fire and empties them."),
    "sword": ("Hero: take the sword", "The hero switches to the sword, which hits every monster close in front of him.||4 monsters in front: one swing hits all 4."),
    "bow": ("Hero: take the bow", "The hero switches to the bow, which hits one monster from far away.||4 monsters far away: one arrow hits 1 of them."),
    "strike": ("Hero: strike with the sword", "The hero hits the nearest walking monster with the sword: he steps in when the blade is ready, and out before its blow lands.||The blade is ready: he steps in, hits once and steps back out."),
    "behind": ("Hero: go behind a big monster", "Some big monsters are protected from the front. The hero goes behind the biggest one whose back is weaker and shoots it with the bow.||A giant with a shield walks to the wall: he goes round and shoots its back."),
    "heal": ("Hero: go to the fire to heal", "The hero walks to a calm place in the fire's warmth, by the way where the fewest monsters can hit him, and heals.||He has half his life left: he goes to the fire and stays until he is whole."),
}
PLACES = {
    "stand": ("behind the wall", "just inside the wall"),
    "wall": ("at the wall", "right behind the wall piece with the most monsters"),
    "guard": ("guarding the fire", "between the fire and the nearest monster"),
    "back": ("behind the fire", "on the safe side of the fire"),
    "forward": ("out on the road", "out on the road, past the towers"),
}
PLACE_MEASURES = {
    "in-sword": ("monsters in sword reach", "How many monsters his sword could hit if he stood {where}.||6 monsters close enough reads 6."),
    "in-bow": ("monsters in bow reach", "How many monsters his bow could reach if he stood {where}.||12 monsters near enough reads 12."),
    "dps-sword": ("sword damage a second", "The damage his sword would do each second if he stood {where}.||Twice as many monsters close by, twice the damage."),
    "dps-bow": ("bow damage a second", "The damage his bow would do each second if he stood {where}.||It hits 1 monster at a time, so 10 monsters there change nothing."),
    "reach": ("can he walk there", "From dusk to dawn, can the hero walk to that place ({where})?||Yes reads 1, no reads 0. By day it always reads 1."),
    "taken": ("damage he would take", "The damage the hero would take each second if he stood {where}.||0 means nothing can hit him there. 20 means he loses 20 life a second."),
}
ITEM_MEASURES = {
    "pile": ("in the pile", "The {item} in the base's pile.||Going from 0 to 50 changes this more than going from 900 to 950."),
    "supply": ("made against used", "The {item} made each minute, divided by what the towers shoot.||40 made and 20 used a minute reads 2. Nothing made and nothing used reads 1."),
    "projected": ("made against used, later", "Made divided by used for {item}, once everything being built is ready.||Reads 1 today, but 2 once the new maker stands."),
    "lands": ("minutes until orders stand", "How many minutes until what was ordered for {item} is built.||0 when nothing is on its way. 0.5 means half a minute."),
    "covers": ("minutes the pile lasts", "How many minutes the pile of {item} lasts if the towers use more than is made.||A pile of 60, short by 20 a minute: 3 minutes. 99 means nothing is short."),
}
COVER_KINDS = {"single": "one target", "blast": "a blast on a crowd", "air": "flyers"}

SINGLES = {
    # the moment
    "always": ("moment", "Its own leaning", "How much the bot likes a choice before it looks at anything.||Always reads 1, like a starting mood."),
    "night": ("moment", "Which day it is", "The number of the day, so the bot can act differently early and late.||Day 3 reads 0.3. Day 10 reads 1."),
    "to night": ("moment", "Time left before the night", "How long until the night starts.||10 minutes reads 1, 5 minutes reads 0.5, at night 0."),
    "dusk": ("moment", "Minutes to the next dusk", "How many minutes until the sky turns dark.||2 minutes reads 2. At dusk and at night it reads 0."),
    "nightfall": ("moment", "Seconds to nightfall", "How many seconds until the monsters come.||30 seconds reads 30. At night it reads 0."),
    "fire": ("moment", "The fire's life", "How much life the fire has left. When it reaches zero the game is lost.||Full life reads 1, half reads 0.5."),
    "hurt": ("moment", "Buildings badly hurt", "How many buildings have lost a big part of their life (under 60 percent left).||2 hurt buildings read 0.4. 5 or more read 1."),
    # what comes
    "runners": ("coming", "A crowd of fast small monsters tonight", "Does a crowd of fast small monsters come tonight?||Yes reads 1, no reads 0."),
    "tank": ("coming", "A tank by the next night", "Does a very tough monster come, one that only the big bolt tower beats?||Yes, tonight or tomorrow, reads 1. No reads 0."),
    "burners": ("coming", "Wood burners from tomorrow", "Do monsters that burn wooden walls come from tomorrow on?||Yes reads 1, no reads 0."),
    "boss": ("coming", "A boss tonight", "Does a boss come on the coming night?||Yes reads 1, no reads 0."),
    "crowd": ("coming", "How many monsters tonight", "How many monsters come tonight, all kinds together.||25 monsters read 0.5. 50 or more read 1."),
    # towers and lines
    "towers": ("towers", "Towers standing", "How many towers stand, with or without shots.||3 towers read 3."),
    "towers:ready": ("towers", "Towers holding shots", "How many towers have something to shoot with.||3 towers, one of them empty, read 2."),
    "towers:fighting": ("towers", "Towers shooting now", "How many towers have a monster in reach and something to shoot with.||2 of 3 towers shooting read 2."),
    "towers:firstshot": ("towers", "Seconds until a new tower could shoot", "If a tower were ordered now, how long until it fires: walk, build, and wood arriving.||60 seconds reads 60. With 40 seconds left before night, that is too late."),
    "lines": ("towers", "Supply lines standing", "How many belts carry wood from lumber camps to towers.||2 belts read 2."),
    "line:balance:worst": ("towers", "Worst line: made against used", "On the belt that does worst: wood brought, divided by wood its towers use.||20 brought and 40 used reads 0.5: its towers will run dry."),
    "line:balance:mean": ("towers", "Average line: made against used", "Wood brought divided by wood used, averaged over all belts to towers.||One belt at 0.5 and one at 1.5 read 1."),
    "line:full:worst": ("towers", "Worst line: share of towers full", "On the belt that does worst: the share of its towers that are full of shots.||1 full tower out of 2 reads 0.5."),
    "line:full:mean": ("towers", "Average line: share of towers full", "The share of towers full of shots, averaged over all belts to towers.||One belt with all full and one with none read 0.5."),
    "line:stuck:worst": ("towers", "Worst line: share of makers blocked", "On the belt that does worst: the share of camps standing idle because the belt is full.||1 idle camp out of 2 reads 0.5."),
    "line:stuck:mean": ("towers", "Average line: share of makers blocked", "The share of camps idle because the belt is full, averaged over all belts to towers.||One belt with 1 idle camp of 2 and one with none idle read 0.25."),
    "upgrade:adds": ("towers", "Damage a tower's next step would add", "How much damage each second the next upgrade of a standing tower adds tonight, with the goods left over.||A tower goes from 10 to 15: 5. Nothing to upgrade or no goods: 0."),
    "built:red": ("towers", "Buildings showing the red light", "How many buildings the bot added show the red light now.||2 of its 8 buildings show red: 2. None: 0."),
    "mill:dry": ("towers", "Seconds the sawmill had no wood", "How many seconds the worst sawmill has stood without wood.||30 seconds without wood reads 30. All getting wood, or no sawmill: 0."),
    # last night
    "night:empty:worst": ("lastnight", "Longest a tower stood empty", "The longest time one tower had nothing to shoot, this night or the last.||40 seconds empty reads 40."),
    "night:empty:mean": ("lastnight", "Average time towers stood empty", "How long towers had nothing to shoot, on average, this night or the last.||One tower 0 seconds and one 20 seconds read 10."),
    "night:ammo": ("lastnight", "Items the towers shot", "How many items (wood, arrows) the towers shot, this night or the last.||60 items read 60."),
    "night:dealt": ("lastnight", "Damage the towers dealt", "How much damage all towers did, this night or the last.||Two towers with 500 each read 1,000."),
    "night:walls:taken": ("lastnight", "Damage the walls took", "How much damage the walls took, this night or the last.||Two pieces hit for 400 each read 800."),
    "night:walls:lost": ("lastnight", "Wall pieces lost", "How many wall pieces were destroyed, this night or the last.||3 pieces gone read 3."),
    "night:repair": ("lastnight", "What repairs cost", "What the day's repairs cost, in wood, planks and stone together.||20 wood and 5 planks read 25."),
    "night:hero:dealt": ("lastnight", "Damage the hero dealt", "How much damage the hero did, this night or the last.||10 hits of 20 read 200."),
    # the planner
    "plan:camps": ("plan", "Camps still worth adding today", "A small calculation says how many more lumber camps pay off before tonight.||2 more camps read 2."),
    "plan:camp:net": ("plan", "What one more camp nets before the night", "The wood one more camp would bring before tonight, after paying for it.||Brings 120, costs 80: reads 40. Below 0 means too late."),
    "plan:towers:best": ("plan", "Fed towers reachable with the best plan", "How many towers could stand with shots tonight, if the right camps are added.||4 towers read 4."),
    "plan:towers:none": ("plan", "Fed towers reachable with no more camps", "How many towers could stand with shots tonight, with no new camp.||3 towers read 3. If the best plan gives 4, camps are worth 1 tower."),
    # the hero now
    "hero:life": ("hero", "The hero's life", "How much life the hero has left.||100 life points read 100."),
    "hero:sword": ("hero", "Sword in hand", "Does the hero hold his sword?||Sword reads 1, bow reads 0."),
    "hero:in-sword": ("hero", "Monsters in his sword's reach", "How many monsters his sword can hit from where he stands.||4 close monsters read 4."),
    "hero:in-bow": ("hero", "Monsters in his bow's reach", "How many monsters his bow can reach from where he stands.||12 monsters read 12."),
    "hero:nearest-to-fire": ("hero", "How close a monster is to the fire", "How far the nearest monster is from the fire, in metres.||8 means one is 8 m away. 99 means there is none."),
    "hero:to-nearest": ("hero", "His distance to that monster", "How far the hero is from the monster nearest the fire, in metres.||5 means 5 m. 99 means there is none."),
    "hero:to-fire": ("hero", "His distance to the fire", "How far the hero is from the fire, in metres.||12 means 12 m."),
    "hero:dps:sword": ("hero", "Sword damage a second, here", "The damage his sword would do each second where the monsters are now.||3 monsters close together take 3 times the damage of 1."),
    "hero:dps:bow": ("hero", "Bow damage a second, here", "The damage his bow would do each second where the monsters are now.||It hits 1 monster at a time."),
    "hero:past-wall": ("hero", "A monster is past the wall", "Has a walking monster got past the innermost wall?||Yes reads 1, no reads 0."),
    "hero:carrying": ("hero", "Items in his hands", "How many items the hero carries.||6 wood reads 6."),
    "hero:room": ("hero", "Room left in his hands", "How many more items the hero can pick up.||He holds 6 and can hold 10: reads 4."),
    "hero:hp-missing": ("hero", "Share of his life missing", "How much of his full life the hero has lost.||Whole reads 0. Half lost reads 0.5. Down reads 1."),
    "hero:heal:seconds": ("hero", "Seconds at the fire to heal fully", "How many seconds by the fire the hero needs to be whole again.||20 seconds reads 20. Whole reads 0. 99 means the fire heals nothing."),
    "hero:big:lets": ("hero", "Share of his hit that hurts the biggest monster", "Some big monsters are protected from the front. Of one hit from where he stands, how much gets through to the biggest one in his bow's reach.||A quarter gets through: 0.25. No big one near: 1."),
    "hero:big:lets-behind": ("hero", "The same hit, from behind it", "How much of the same hit would get through if the hero stood behind that monster.||All of it: 1. With 0.25 from the front, going behind is worth it."),
    "tower:emptiest:shots": ("hero", "Shots in the emptiest tower", "How many shots the emptiest tower has left.||2 shots read 2. With no tower it reads 0."),
    "tower:emptiest:walk": ("hero", "His walk to the emptiest tower", "How many seconds the hero needs to walk to the emptiest tower.||5 seconds read 5. 99 means there is no tower."),
    "wood:near:walk": ("hero", "His walk to the nearest wood", "How many seconds the hero needs to walk to wood he can pick by hand.||4 seconds read 4. 99 means there is none."),
}
# how far each base choice is answered: key -> (name after the choice, what||example)
MET = {
    "damage": ("share of tonight's damage already covered", "Of the damage needed tonight, the share the towers can already do, for the kind that is worst covered.||50 damage a second needed and 25 ready reads 0.5."),
    "supply": ("wood brought against used on the worst belt", "On the belt that does worst: wood brought, divided by wood its towers use.||20 brought and 40 used reads 0.5."),
    "walls": ("a wall already helps", "Does a wall stand across the road where a tower can shoot?||Yes reads 1, no reads 0."),
    "income": ("wood made against used", "All the wood the base makes, divided by all the wood its towers use.||40 made and 20 used reads 2."),
    "planks": ("a sawmill works", "Is there a sawmill, standing or ordered, that gets wood?||Yes reads 1. None, or one that has been without wood for 30 seconds, reads 0."),
    "repair": ("share of buildings in good shape", "The share of our buildings that are not badly hurt.||9 good ones out of 10 read 0.9."),
    "rebuild": ("share of buildings standing", "The share of our buildings that still stand.||9 standing out of 10 read 0.9."),
    "grow": ("nothing to pay for now", "Can the fire be grown right now?||It can: reads 0. It cannot: reads 1."),
    "stone": ("how far the chain is", "How far the stone chain is.||Nothing laid reads 0, begun reads 0.5, done reads 1."),
    "reinforce": ("share that does not burn", "Of the wall pieces on the road and the towers there that can, the share that does not burn.||2 of 8: 0.25."),
    "upgrade": ("share of towers fully upgraded", "The share of towers already at their last step.||1 of 4 towers reads 0.25."),
}
# the walls and towers on the monsters' road, and the fire that burns wood. "{night}" is tonight or the night after
FIRE = {
    "need": ("what it can burn", "How much damage the fire breathing monsters of {night} can do to wood.||3 of them, 200 each: 600. None coming: 0."),
    "have": ("what the road can take", "How much life the walls and towers on the road have against it. Life that does not burn counts for more.||Walls with 800 life and a tower with 200, all in wood: 1,000."),
    "share": ("share covered", "Of what that fire can burn, the share the road can take.||It can burn 1,000 and the road takes 500: 0.5. Enough, or no fire coming: 1."),
    "stone-walls": ("share of walls that do not burn", "Of the wall pieces on the road, the share that does not burn.||2 stone pieces out of 8: 0.25. With no fire coming on {night} it reads 1."),
    "stone-towers": ("share of towers that do not burn", "Of the towers on the road that can be made so they do not burn, the share that already is.||1 of 2: 0.5. With no fire coming on {night}, or no such tower, it reads 1."),
}
ROAD = {
    "walls:road:wood": ("Walls on the road: in plain wood", "How many wall pieces in plain wood stand where the monsters walk.||6 pieces read 6."),
    "walls:road:plank": ("Walls on the road: in wood mended with planks", "How many wall pieces on the road are the wood kind that is mended with planks.||4 pieces read 4."),
    "walls:road:stone": ("Walls on the road: in stone", "How many wall pieces in stone stand where the monsters walk.||2 pieces read 2."),
    "walls:road:iron": ("Walls on the road: in iron", "How many wall pieces in iron stand where the monsters walk.||None reads 0."),
    "walls:road:closed": ("Walls on the road: the road is closed", "Does every road the monsters take run into a standing wall?||Yes reads 1. One road open reads 0."),
    "walls:gate-missing": ("Walls on the road: lines with no gate", "How many wall lines across the road have no gate, so the hero cannot cross them.||2 lines, one without a gate: 1."),
    "fire:road:towers": ("Towers on the road: can be made not to burn", "How many towers on the road are of a kind that can be upgraded so it does not burn.||3 such towers read 3."),
    "fire:road:stone-towers": ("Towers on the road: do not burn now", "How many of those towers do not burn any more.||1 of the 3 is upgraded: 1."),
}
