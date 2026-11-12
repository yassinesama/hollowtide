using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hollowtide.World.Editor
{
    // RULE: a character animation is in the game only if it is listed in World/Core/Clips.cs, which is
    // also how code names one. A new clip goes there, and GetVersion below goes up.
    //
    // Keeps the phone download small. A file under Resources goes into the build whole, loaded or not,
    // so each character model carried 76 to 95 animations of which the game plays a handful: animations
    // were 36.5 MB of the 79 MB of game data. Sounds get a lower quality for the web only; the Mac app
    // keeps the full ones.
    public sealed class SmallerImports : AssetPostprocessor
    {
        // Raising this number makes Unity import the models and sounds again.
        public override uint GetVersion() => 5;   // 12 Nov: walking backwards and the two strafes (feel's AimLegs)

        static readonly HashSet<string> KeptClips = new HashSet<string>(Clips.All);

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
