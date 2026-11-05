using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hollowtide.World.Editor
{
    // RULE: a character animation is in the game only if its name is in KeptClips below. Using a new
    // clip name in code means adding it there too and raising GetVersion, or the clip is missing from
    // every build: the hero then ignores it and a crowd model falls back to its walk, with no error.
    //
    // Keeps the phone download small. A file under Resources goes into the build whole, loaded or not,
    // so each character model carried 76 to 95 animations of which the game plays a handful: animations
    // were 36.5 MB of the 79 MB of game data. Sounds get a lower quality for the web only; the Mac app
    // keeps the full ones.
    public sealed class SmallerImports : AssetPostprocessor
    {
        // Raising this number makes Unity import the models and sounds again.
        public override uint GetVersion() => 2;

        // Every clip named in World/Game/HeroLook.cs and in the Bake calls of World/Game/WorldGame.cs.
        static readonly HashSet<string> KeptClips = new HashSet<string>
        {
            "Idle", "Idle_B", "Interact", "Cheer", "Sit_Floor_Idle", "Walking_A", "Running_A", "Running_C", "Walking_D_Skeletons",
            "1H_Melee_Attack_Chop", "2H_Melee_Attack_Chop", "1H_Melee_Attack_Slice_Horizontal", "1H_Melee_Attack_Slice_Diagonal",
            "2H_Ranged_Shoot", "Spellcast_Shoot", "Death_A",
        };

        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Resources/Characters/")) return;
            ((ModelImporter)assetImporter).animationCompression = ModelImporterAnimationCompression.KeyframeReductionAndCompression;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.Contains("/Resources/Characters/")) return;
            var importer = (ModelImporter)assetImporter;
            var all = importer.defaultClipAnimations;
            var kept = all.Where(c => KeptClips.Contains(c.name)).ToArray();
            Debug.Log($"smaller imports: {assetPath} keeps {kept.Length} of {all.Length} clips");
            // A model with none of these names keeps everything, so nothing silently loses its walk.
            if (kept.Length > 0) importer.clipAnimations = kept;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Art/Audio/")) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.quality = assetPath.Contains("music_") ? 0.3f : 0.5f;
            importer.SetOverrideSampleSettings("WebGL", s);
        }
    }
}
