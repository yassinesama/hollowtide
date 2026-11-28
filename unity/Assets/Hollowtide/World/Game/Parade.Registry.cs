using System;
using System.Collections;
using System.Collections.Generic;

namespace Hollowtide.World
{
    // The proof scenes list themselves (FTT-461, 28 Nov). A scene is ONE registration line in its own file, Parade.<Name>.cs, inside the class:
    //   internal static readonly bool Scene_beltlab = Scene("beltlab", "maps/abbey", "proof", "-", "400", p => p.BeltLabScene());  // why
    // The words after the name are the row parade.sh used to hold (map, window, front, limit); unity/tools/parade_registry.py says what each
    // means and checks them, and parade.sh reads them from the scene files through it. Nothing per scene is kept in Parade.cs or parade.sh.
    // A static field of a partial class runs with the class's other static fields the first time one is read, so no list and no reflection.
    public sealed partial class Parade
    {
        static Dictionary<string, Func<Parade, IEnumerator>> sceneBodies;
        static Dictionary<string, Func<Parade, IEnumerator>> SceneBodies => sceneBodies ??= new Dictionary<string, Func<Parade, IEnumerator>>();

        // map, window, front and limit are read from the text of this line by parade.sh (through unity/tools/parade_registry.py), not by the game.
        static bool Scene(string name, string map, string window, string front, string limit, Func<Parade, IEnumerator> body)
        {
            if (SceneBodies.ContainsKey(name)) throw new InvalidOperationException("parade scene " + name + " is registered twice");
            SceneBodies[name] = body;
            return true;
        }

        /// <summary>The scene's coroutine: its own name first, then a registered pattern ending in * ("edges-*" takes edges-<map>); null when there is none.</summary>
        IEnumerator SceneBody(string name)
        {
            if (SceneBodies.TryGetValue(name, out var body)) return body(this);
            foreach (var kv in SceneBodies) if (kv.Key.EndsWith("*") && name.StartsWith(kv.Key.Substring(0, kv.Key.Length - 1), StringComparison.Ordinal)) return kv.Value(this);
            return null;
        }

        // Scenes whose function still sits in Parade.cs, or whose file another session was changing on 28 Nov. A line moves into its scene's own
        // file whenever its owner next works there (a name registered twice fails at once, on the first scene run). Nothing new is added here.
        internal static readonly bool Scene_beltwatch = Scene("beltwatch", "maps/abbey", "proof", "-", "400", p => p.BeltWatchScene());
        internal static readonly bool Scene_elevator = Scene("elevator", "maps/abbey", "proof", "-", "400", p => p.ElevatorScene());
        internal static readonly bool Scene_pile = Scene("pile", "maps/test-flat-arena", "proof", "-", "-", p => p.PileScene());
        internal static readonly bool Scene_pileiron = Scene("pileiron", "maps/test-flat-arena", "proof", "-", "-", p => p.PileIronScene());
        internal static readonly bool Scene_saveplay = Scene("saveplay", "maps/valley", "proof", "front", "300", p => p.SavePlayScene());
        internal static readonly bool Scene_savenight6 = Scene("savenight6", "maps/valley", "proof", "front", "480", p => p.SaveNight6Scene());
        internal static readonly bool Scene_gallery = Scene("gallery", "maps/test-gallery", "proof", "front", "-", p => p.GalleryScene());  // 28 Nov (FTT-455): the gallery at his starting camera, then after 8 s of play
        internal static readonly bool Scene_edges = Scene("edges", "maps/valley", "small", "front", "-", p => p.EdgesScene());
        internal static readonly bool Scene_edges_any = Scene("edges-*", "maps/*", "small", "front", "-", p => p.EdgesScene());  // maps/<what follows edges->
    }
}
