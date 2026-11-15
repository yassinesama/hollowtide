using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // The Drawing block of the F4 panel (15 Nov, Yassine: "I want to see each level alone and combinations etc so I can
    // compare cause I'm not understanding 100% what we are talking about"). Each step of drawing one picture can be switched
    // on or off in any mix, or one hidden picture shown alone, with the frame time beside it and one plain line on what the
    // step is and what it adds. World owns the steps and their labels (LookHooks); here are only the plain explanations, by
    // world's ids, and the lists shown greyed before world fills its hooks. No Unity here, so make ui-check counts it.
    public static class DrawPlan
    {
        public const string Normal = "normal";

        // World's switch ids and labels (15 Nov), shown greyed until world fills LookHooks.
        public static readonly (string id, string label)[] DefaultSwitches =
        {
            ("corner_shading", "Soft corner shading"), ("shadows", "All shadows"), ("enemy_shadows", "Enemy shadows"),
            ("outlines", "Black outlines"), ("edge_smoothing", "Smooth edges"), ("full_size", "Full size picture (off draws at 75 percent)"),
        };
        public static readonly (string id, string label)[] DefaultViews =
        {
            (Normal, "The game as it is"), ("depth", "How far things are (near white, far black)"), ("facing", "Which way surfaces face (colours)"),
            ("sun_view", "What the sun sees (for shadows)"), ("shadows_fall", "Where shadows fall (white lit, black in shadow)"),
            ("colour", "Colour only (no outlines, no light, no shadows)"), ("outline", "Outlines only"), ("corner_shading", "Soft corner shading alone"),
        };

        // What each step is and what it adds to the look, after its label.
        static readonly Dictionary<string, string> switchWords = new Dictionary<string, string>
        {
            ["corner_shading"] = "the game first draws a hidden picture of how far each spot is from the camera, then darkens the corners and creases where things meet. It gives the ground and buildings depth.",
            ["shadows"] = "the whole scene is drawn once more, as the sun sees it, into a hidden picture. Every spot then looks there to know if it is in shade.",
            ["enemy_shadows"] = "the enemies are drawn into the sun's picture too, so they cast shadows. Many enemies means many extra drawings.",
            ["outlines"] = "every object is drawn a second time, slightly bigger and black, behind itself. That makes the dark edge around it.",
            ["edge_smoothing"] = "softens the stair steps on slanted edges by blending each edge dot with its neighbours.",
            ["full_size"] = "on, the picture is drawn at the screen's full size. Off, at three quarters, then stretched to fit: fewer dots to colour, a slightly softer look.",
        };
        static readonly Dictionary<string, string> viewWords = new Dictionary<string, string>
        {
            [Normal] = "every step together, the picture you play with.",
            ["depth"] = "the hidden picture soft corner shading reads: brightness tells how far each spot is from the camera.",
            ["facing"] = "each spot coloured by the way its surface faces. Soft corner shading uses it to find corners and creases.",
            ["sun_view"] = "the scene as the sun sees it. This hidden picture is what shadows are made from.",
            ["shadows_fall"] = "what every spot learns from the sun's picture: white where the sun reaches, black in shade.",
            ["colour"] = "the plain colour of everything, with no light, no shade and no outline.",
            ["outline"] = "just the black copies drawn behind each object.",
            ["corner_shading"] = "just the darkening of the corners, on white.",
        };

        // The plain line for a step: its label, then what it is. A step world added that has no words yet: its label alone.
        public static string Words(string id, string label, bool isSwitch)
        {
            var words = isSwitch ? switchWords : viewWords;
            return words.TryGetValue(id ?? "", out var w) ? label + ": " + w : label;
        }
        public static bool HasWords(string id, bool isSwitch) => (isSwitch ? switchWords : viewWords).ContainsKey(id ?? "");

        // The big line beside the buttons.
        public static string Numbers(float frameMs) =>
            frameMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms a picture";

        public const string NumbersTip = "Time to draw one picture, averaged over the last second. Switch a step off and watch it drop.";
        public const string NotYet = " (waiting for the game to offer it)";
        public const string Hint = "Click a step to switch it, point at one to read what it does. Watch the time above change.";
    }

    // World's look switches for the F4 panel (shape from shift-world, 15 Nov). All null until world fills them at the start of
    // the game. Nothing is saved between launches.
    public static class LookHooks
    {
        public static System.Func<System.Collections.Generic.List<(string id, string label, bool on)>> Switches;
        public static System.Action<string, bool> Set;
        public static System.Func<System.Collections.Generic.List<(string id, string label)>> Views;
        public static System.Action<string> Show;          // "normal" goes back to the game
        public static System.Func<string> Showing;         // the view on now
        public static System.Func<float> FrameMs;          // average over the last second, unlimited by vsync while the panel asks
    }
}
