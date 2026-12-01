using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The game's short refusal reasons, like not_enough_wood, in words a player reads. No Unity in
    // here so a plain dotnet test can check it (make ui-check).
    public class ReasonWords
    {
        static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            ["under_attack"] = "Under attack",
            ["blocked"] = "Something is in the way here: pick a free tile",   // says what to do (13 Nov); the placement tool names the thing when it can
            ["target_full"] = "It is full",
            ["needs_gate"] = "A belt crosses here, build the gate first",
            ["night_no_build"] = "No building at night",
            ["night_walls"] = "Walls are mended by day only",   // 24 Nov, core 50c314e5
            ["stack_full"] = "The hero's back is full",
            ["wrong_item"] = "It does not take that",
            ["bad_shape"] = "Lines run north, south, east or west only",
            ["no_door"] = "The base has no door here: use one of its doors",
            ["too_long"] = "That row is too long",
            ["one_step"] = "Walls go up one level at a time: build the next level first",   // 18 Nov, sim a8c0875d: stone drawn straight over wood
            ["trap_here"] = "A trap is already here, pick another tile",   // 18 Nov, sim rules 37, content's words
            ["building_here"] = "A building stands here, pick another tile",
            ["out_of_map"] = "That is past the edge of the map",
            ["no_dusk_kept"] = "That night was never reached in this game: pick one from the list",   // GotoNight (sim, 17 Nov)
            ["internal_error"] = "Something went wrong inside the game, so that was not done. It was reported",   // a command that threw (sim 3fe485a)
            ["top_level"] = "It is already at its top level",
            ["not_a_gate"] = "That is not a belt gate",
            ["not_a_filter"] = "That is not a belt filter",
            ["not_a_lever"] = "That is not a lever",   // the lever is gone from content; kept while sim still lists it
            ["not_a_switch"] = "That is not a belt switch",
            ["enemy_in_the_way"] = "An enemy stands there: wait for it to move",
            ["unknown_kind"] = "The game does not know this building",
            ["not_removable"] = "This cannot be taken down",
            ["hero_dead"] = "The hero is down, he comes back soon",
            ["stack_empty"] = "The hero carries nothing",
            ["not_a_storehouse"] = "Load from a storehouse",
            ["no_target"] = "Nothing to aim at there",
            // Make gate (sim c1a1efcd, 19 Nov).
            ["already_a_gate"] = "That is already a gate",
            ["no_wall_for_this_gate"] = "This gate has no wall to turn back into",
            ["make_gate_instead"] = "Gates are not placed: click a piece of your wall, then Make gate on its card",
            ["no_gate_for_this_wall"] = "This wall has no gate of its own",
            ["too_short"] = "A gate needs a long enough straight run of this wall: not at a corner, an end or a ruin",   // its width is content's, not typed here
            ["cannot_hit_air"] = "They cannot hit a flyer",
            ["not_a_ruin"] = "That is not a ruin",
            ["rock"] = "That is solid rock",
            ["forest"] = "Trees in the way here: take them down or go around",   // "That is a wall of trees" rejected 12 Nov ("WTf is that")
            ["occupied"] = "A camp works this one already",
            ["no_stone"] = "Not enough stone",
            ["no_fit"] = "Nothing fits here: turn it (" + BarKeyMap.RotateKey + ") or move it",
            ["belt_crossing"] = "Crosses your belt, use a junction",
            ["no_cross"] = "Cannot cross here",
            ["already_stone"] = "Already stone",
            ["no_node"] = "Nothing to work within reach",
            ["cliff"] = "A cliff edge: build on the flat",   // 26 Nov: rules 127 refuse a building on a ramp too (see slope), so no "or on a ramp"
            ["slope"] = "A slope: build on the flat",   // 26 Nov, rules 127 (0998282c): a building on a sloped ramp tile
            ["no_store"] = "It must touch a storehouse",
            ["not_enough_item"] = "Not enough in your pile",
            ["too_far"] = "Too far: walk closer",
            ["walk_to_build"] = "Out of reach: the hero walks there and builds it",   // 17 Nov, sim: a far order is queued, he walks to it
            ["too_far_at_night"] = "Too far from the hero at night: build closer to him",
            ["too_far_in_winter"] = "Too far from the hero in winter: build closer to him",   // sim c7d278a, 14 Nov: winter keeps the night circle by day   // sim, 13 Nov: the build circle is his bow range at night
            ["deposit_full"] = "This deposit already has 4 mines: build on another one",   // sim, 13 Nov: the 4 mines cap
            ["busy"] = "Still building",
            ["no_night_coming"] = "No night is left to come on this map",
            ["no_night_to_retry"] = "There is no night to replay yet",   // RetryNight with no dusk kept (sim, 16 Nov)
            ["night_started"] = "This night has started: replay it to change its wave",   // a wave set on a running night (sim, 16 Nov)
            ["bad_wave"] = "That wave cannot be used",   // a wave row the sim cannot read (sim, 16 Nov)   // DebugSetNextNight once the last night has begun (sim, 16 Nov)
            ["already_coming_down"] = "Already coming down",   // a second Take down is ignored (sim, 12 Nov)
            ["not_coming_down"] = "It is not coming down",   // Keep it after the take down ended (sim e1dbc97)
            ["no_ember"] = "No ember to spend: level up the main base",
            ["fire_cannot_be_mended"] = "The fire cannot be mended",   // RepairBuilding on the Hearthfire (sim 0cdd390d, rules 105)
            ["already"] = "Already learnt",
            ["needs_first"] = "Learn the one above it first",
            ["not_water"] = "A water belt lays only over water",
            ["water"] = "Belts cannot cross water: use a water belt",
            ["belt_in_the_way"] = "A belt is in the way, take it down first",
            ["nothing_left"] = "Nothing left to gather here: pick other trees or rocks",   // sim bd47290
            ["no_route"] = "No way through: draw the belt by hand, round what is in the way",   // 12 Nov newcomer run: "No route" said nothing to do
            ["guided_spot"] = "Not here: build it on the glowing spot",
            ["guided_step"] = "Not this step: do what the card says",
            ["few_trees"] = "Few trees in reach: they will run out before they grow back",
            ["cannot_pause"] = "This one cannot be paused",
            ["already_recalling"] = "The hero is already on his way back",
            ["run_over"] = "This game is over",
            ["max_level"] = "Already at its top level",
            ["not_damaged"] = "Not damaged",
            ["not_movable"] = "This one cannot be moved",
            // MoveGroup (sim 5db6a84): a bridge in the box whose belt underneath is not in the group.
            ["bridge"] = "A bridge would be left over a belt that stays: take that belt into the box too",
            ["not_on_belt"] = "It must sit on a belt",
            ["not_shore"] = "A water belt ends on the shore",
            ["wrecked"] = "It is wrecked: rebuild it first",
            ["output_blocked"] = "Its output faces a building: leave one free tile for a belt, or turn it with R",   // a warning, still placed (sim; design's words)
            ["no_branch"] = "No junction on its belts can reach there: move one of them",   // sim 26c9b3c
            ["no_room"] = "No room for a belt: they touch",   // sim 9bf7d39
            ["already_linked"] = "Already connected here: nothing to lay",   // sim a08df40; the join pulses green (13 Nov)
            ["too_far_from_road"] = "That tower reaches neither the monsters' road nor a wall: build it closer to where they walk",   // 19 Nov, sim 2f27839e
            ["outside_garrison"] = "A barracks keeps from none up to its most of each soldier: pick a number in that range",   // 27 Nov, sim FTT-307 (SetGarrisonWanted)
            ["garrison_soldier"] = "A garrison soldier takes no orders: it fights on its own around its barracks",   // 27 Nov, sim FTT-323
            ["not_endless_ammo"] = "Ammo is picked like this only on the Range",   // 19 Nov, sim 33b4812a (SetTowerAmmo)
            ["not_its_ammo"] = "This tower does not fire that",
            ["not_a_tower"] = "Only a tower can be upgraded",   // 19 Nov, sim; since the one upgrade order (20 Nov) only SetTowerAmmo gives it
            ["top_tier"] = "This tower is at its best already",
            // FTT-385 (rules 147): without the row's numbers (ElevatorRefused has them); the cliff is crossed by an elevator now, so none says never.
            ["elevator_level"] = "A belt elevator needs a higher fire level",
            ["elevator_too_tall"] = "This cliff is too tall for a belt elevator",
            ["elevator_needs_flat"] = "A belt elevator needs flat ground at the foot and on top",
            ["elevator_straight"] = "Cross the cliff edge in a straight line",
            ["belt_meets_no_port"] = "A belt meets it only at its one in tile or its one out tile: lead it there",   // 27 Nov, rules 150 (FTT-406, FTT-418)
            ["too_steep"] = "Too steep for a belt: go round by a ramp",   // 19 Nov, sim 8d6e0367 (rules 83)
            ["into_out_side"] = "That is its out side: bring the belt in at another side, or turn it",   // 19 Nov, a refiner's one out side (sim)
            ["out_of_in_side"] = "That is its in side: lead the belt out from the out side, or turn it",
            ["boxed_in"] = "No free tile beside it for a belt: leave room round it",   // a warning, it is still placed (sim, 12 Nov)
            ["at_limit"] = "You have as many of these as this map allows",
            ["locked"] = "Not unlocked yet"
        };

        // 28 Nov (card gather-place-help): a refusal whose sentence content writes, words.json "reasons" (not_a_node first), handed
        // in with the rest of the words (ContentData.HandWords). Content's line is the only home of that sentence: the table above has
        // none for it.
        static readonly Dictionary<string, string> fromContent = new Dictionary<string, string>();
        public static void HandContent(IDictionary<string, string> lines)
        {
            fromContent.Clear();
            if (lines != null) foreach (var kv in lines) if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value)) fromContent[kv.Key] = kv.Value;
        }

        // For the check: whether a code has a sentence of its own, in content or the table (not the made-up fallback).
        public static bool Knows(string reason) => fromContent.ContainsKey(reason) || Table.ContainsKey(reason);
        public static IEnumerable<KeyValuePair<string, string>> All
        {
            get { foreach (var kv in fromContent) yield return kv; foreach (var kv in Table) if (!fromContent.ContainsKey(kv.Key)) yield return kv; }
        }

        readonly Func<string, string> itemName;

        public ReasonWords(Func<string, string> itemName) { this.itemName = itemName; }

        // One refusal on its own.
        // Words for a no: never empty, so a refusal is never silent (9 Nov).
        public const string NoReason = "Cannot do that here";
        // A rock whose ore the fire has not opened yet (25 Nov, cosmetic-world): what to do, in words, over the rock under the pointer.
        public static string NodeLock(int level) => "Needs fire level " + level;
        public string Refused(string reason) { var t = Text(reason); return t.Length > 0 ? t : NoReason; }

        public string Text(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "";
            if (fromContent.TryGetValue(reason, out var t) || Table.TryGetValue(reason, out t)) return t;
            // resource_locked_iron_ore: a rock whose item the map has not opened yet (sim, 8 Nov).
            if (reason.StartsWith("resource_locked"))
            {
                if (reason.Length <= "resource_locked_".Length) return "This rock is not open on this map yet";
                var item = itemName(reason.Substring("resource_locked_".Length));
                return char.ToUpper(item[0]) + item.Substring(1) + " is not open on this map yet";
            }
            // belt_crosses_mason: a belt passes a building sideways and cannot feed it (sim, 9 Nov).
            if (reason.StartsWith("belt_crosses_")) return "A belt crosses here sideways, it cannot feed the " + reason.Substring("belt_crosses_".Length).Replace('_', ' ');
            // belt_item_not_taken_stone: a warning, the building is still placed (sim, 9 Nov).
            if (reason.StartsWith("belt_item_not_taken_"))
            {
                string what = itemName(reason.Substring("belt_item_not_taken_".Length));
                return "This belt carries " + what + ", the building does not take it";
            }
            // ruin_in_the_way_arrow_tower: a ruin under a belt drag (sim, 9 Nov).
            if (reason.StartsWith("ruin_in_the_way"))
            {
                var kind = reason.Length > "ruin_in_the_way_".Length ? reason.Substring("ruin_in_the_way_".Length).Replace('_', ' ') : "building";
                return "A ruined " + kind + " is in the way: rebuild or take it down";
            }
            // slope_needs_stone_2 (rules c67de2c5): on a ramp the price carries an extra this item pays, not unlocked yet.
            if (reason.StartsWith("slope_needs_"))
            {
                var rest = reason.Substring("slope_needs_".Length);
                int cut = rest.LastIndexOf('_');
                if (cut > 0) return "On a slope it needs " + itemName(rest.Substring(0, cut)) + ", unlocked at level " + rest.Substring(cut + 1);
                return "On a slope it needs " + itemName(rest);
            }
            if (reason.StartsWith("locked")) return reason.Length > 7 ? "Needs level " + reason.Substring(7) : "Not unlocked yet";   // locked_2
            if (reason.StartsWith("not_enough_")) return "Not enough " + itemName(reason.Substring("not_enough_".Length));
            var s = reason.Replace('_', ' ');
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        // The slope extra as its own line beside a price (rules c67de2c5): "On a slope: +8 stone"; null when there is none.
        public string SlopeLine(IDictionary<string, int> extra) => extra == null || extra.Count == 0 ? null : "On a slope: +" + Bill(extra);

        // Why part of a drawn wall is skipped, in the middle of a sentence.
        public string Wall(string reason) => reason != null && reason.StartsWith("not_enough_") ? "not enough " + itemName(reason.Substring(11))
            : reason == "bad_shape" ? "walls run straight: north, south, east or west"
            : reason == "same_or_better" ? "that wall is already as strong or stronger"
            : reason == "blocked" || reason == null ? "something is already there, like water or another wall"
            : Text(reason).ToLower();

        // Why the hero cannot mend the wall he was sent to: it is whole, or he lacks its own material.
        public string NoMend(bool whole, string repairItem) => whole ? "Not damaged" : "Bring " + itemName(repairItem) + " to mend it";

        // The tag over a thing on its way out, and the line on its card: "Coming down 40%" (12 Nov).
        public static string ComingDown(float progress)
        {
            int pct = (int)System.Math.Round(System.Math.Max(0f, System.Math.Min(1f, progress)) * 100f);
            return pct > 0 ? "Coming down " + pct + "%" : "Coming down";
        }

        // The game says "busy" for both: a frame still rising, or a thing on its way down.
        public static string Busy(bool comingDown) => comingDown ? "Coming down" : "Still building";

        // A kind with a cap (rules 109, State.BuildCap): "2/4" on its build button, nothing without a cap (cap -1).
        public static string CapCount(int have, int cap) => cap >= 0 ? have + "/" + cap : "";

        // The game's "at_limit" for a kind with a cap: "4 of 4 built, grow the fire for more" when the next fire level allows
        // more, else "4 of 4 built".
        public static string CapFull(int have, int cap, int next) => have + " of " + cap + " built" + (next > cap ? ", grow the main base for more" : "");

        // Beside the placing ghost of a kind at its cap: "Lumber camp 4/4: grow the fire for more", else "...: no more can be built".
        public static string CapGhost(string label, int have, int cap, int next) => label + " " + CapCount(have, cap) + (next > cap ? ": grow the main base for more" : ": no more can be built");

        // "Builds in 4 s", or nothing while the row has no time.
        public static string BuildTime(float seconds) => seconds > 0f ? "Builds in " + System.Math.Ceiling(seconds) + " s" : "";

        // A price from the game: "3 blocks" or "3 blocks, 2 wood".
        public string Bill(IDictionary<string, int> cost)
        {
            var parts = new List<string>();
            if (cost != null) foreach (var kv in cost) parts.Add(kv.Value + " " + itemName(kv.Key));
            return string.Join(", ", parts);
        }

        // What the pile lacks, the core bill's words: "2 blocks short".
        public string Short(IDictionary<string, int> missing) => Bill(missing) + " short";

        // What the bridges of a belt add to its price: "Bridge 2 wood", "2 bridges 4 wood"; nothing with none.
        public string Bridges(int count, IDictionary<string, int> cost)
        {
            if (count <= 0) return "";
            return ((count == 1 ? "Bridge " : count + " bridges ") + Bill(cost)).TrimEnd();
        }

        // FTT-385 (rules 147): what the elevators of a dragged belt add to its price, the bridge's way. The cost is all of them together.
        // "Elevator up 20 wood, 10 planks", "2 elevators 40 wood, 20 planks"; nothing with none. The way is said for one only.
        public string Elevators(int count, bool up, IDictionary<string, int> cost)
        {
            if (count <= 0) return "";
            string head = count == 1 ? "Elevator " + (up ? "up " : "down ") : count + " elevators ";
            return (head + Bill(cost)).TrimEnd();
        }

        // FTT-385: the sentence of an elevator refusal, its numbers read from the row (the fire level, the tiles it climbs).
        public string ElevatorRefused(string reason, int level, int maxRise)
        {
            switch (reason)
            {
                case "elevator_level": return "A belt elevator needs fire level " + level;
                case "elevator_too_tall": return "This cliff is too tall for a belt elevator: it climbs " + maxRise + " tiles at most";
                default: return Text(reason);
            }
        }

        // A belt refused for lack of something while it crosses other belts: the bridges are why (12 Nov,
        // newcomer run: "Not enough wood" never said a bridge was the reason). Null when it is not that case.
        public string BridgeShort(string reason, int bridges, IDictionary<string, int> bridgeCost)
        {
            if (bridges <= 0 || reason == null || !reason.StartsWith("not_enough_")) return null;
            string item = reason.Substring("not_enough_".Length);
            if (bridgeCost != null && bridgeCost.Count > 0 && !bridgeCost.ContainsKey(item)) return null;
            var parts = new List<string>();
            if (bridgeCost != null)
                foreach (var kv in bridgeCost)
                {
                    string n = itemName(kv.Key);
                    parts.Add(kv.Value + " " + (kv.Value == 1 && n.EndsWith("s") ? n.Substring(0, n.Length - 1) : n));   // "1 block", "2 blocks"
                }
            string price = parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : "";
            // The junction is offered: joining two belts is often what the player meant (12 Nov, design).
            return bridges == 1
                ? "Crossing a belt needs a bridge" + price + ". To join them, put a junction here"
                : "Crossing " + bridges + " belts needs " + bridges + " bridges" + price + ". To join belts, put a junction where they meet";
        }

        // Why the game has no road for a hand drawn line.
        public string Road(string reason) => reason == "no_route" ? "No way through, even round the obstacles" : Text(reason);

        // A taken output whose belt already has a junction with a free side toward the target (sim 26c9b3c).
        public static string FromJunction(string fromName) => "The " + fromName.ToLower() + "'s output is taken: draw the belt from the junction on its belt";

        // Why the game could not plan a belt between two buildings.
        public string Route(string reason, string fromName, string toName) => reason == "no_input" ? "No free input on the " + toName.ToLower()
            : reason == "no_output" ? "The " + fromName.ToLower() + "'s output is taken: put a junction on its belt"   // sim 9bf7d39 points at the belt
            : reason == "no_room" ? "No room for a belt: they touch"
            : reason == "no_branch" ? "No junction on the " + fromName.ToLower() + "'s belts can reach the " + toName.ToLower() + ": move one of them"
            : reason == "no_route" ? "No way through from the " + fromName.ToLower() + " to the " + toName.ToLower()
            : reason == "unchecked" ? "The game cannot plan a belt here yet. Draw it by hand"
            : reason == "not_found" ? "Start and end the belt on a building or a belt"   // an end on neither (sim World.Tiles RouteBelt)
            : Text(reason);
    }
}
