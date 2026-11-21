namespace Hollowtide.UI
{
    // Content's own vocabulary, typed ONCE for everything under unity/ (19 Nov, agreed with shift-audit): the words content's
    // files use as section names, shape words, role words and flag names. Some of them read like a kind's id; none of them is
    // one. Only constants in here, no logic. A word that really is a kind (a building or a monster picked for its picture or
    // its behaviour) does not belong here: that is a value on its row. The bridge reads these too and never types them again.
    public static class ContentWords
    {
        // Section names.
        public const string WallsSection = "walls";    // buildings.json: the key that holds the wall and gate rows

        // Shape words: the values of a building row's "shape".
        public const string ShapeBelt = "belt";         // "shape": "belt", a line drawn by dragging
        public const string ShapeJunction = "junction"; // "shape": "junction", one tile on a belt

        // Role words: the values of a building row's "kind" (the sim's building role).
        public const string RoleStore = "storehouse";   // "kind": "storehouse", it keeps the pile and takes anything
        public const string RoleOutpost = "outpost";    // "kind": "outpost", its sight is its job
        public const string RoleUnloader = "unloader";  // "kind": "unloader", it gives out the item picked on its card
        public const string RoleBarracks = "barracks";  // "kind": "barracks", its recipes make units

        // Material words: what a building is made of, as the rules name it on a ladder step (UiStep.material).
        public const string MaterialStone = "stone";
        public const string MaterialIron = "iron";

        // Flag names: keys of a building row whose value is true or false.
        public const string NodeCutSeconds = "cutSeconds";   // nodes.json: the hero cuts this node down (trees)
        public const string NodeItem = "item";              // nodes.json: the item a node gives
        public const string FlagWatcher = "watcher";    // "watcher": true, on while the belt in front of it is empty
    }
}
