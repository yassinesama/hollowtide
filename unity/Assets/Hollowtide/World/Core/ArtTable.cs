using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.World
{
    // Models and textures by name, so the scene can find shift-content's picked art in Art/Models
    // (which is not a Resources folder). The editor fills it (Hollowtide > Make Main scene) and it
    // lives in World/Resources/World/ArtTable.asset.
    public sealed class ArtTable : ScriptableObject
    {
        public List<string> ModelNames = new List<string>();
        public List<GameObject> Models = new List<GameObject>();
        public List<string> TextureNames = new List<string>();
        public List<Texture2D> Textures = new List<Texture2D>();
        public List<string> ClipNames = new List<string>();
        public List<AudioClip> Clips = new List<AudioClip>();

        static ArtTable loaded;
        static Dictionary<string, GameObject> models;
        static Dictionary<string, Texture2D> textures;
        static Dictionary<string, AudioClip> clips;

        static void Load()
        {
            if (models != null) return;
            loaded = Resources.Load<ArtTable>("World/ArtTable");
            models = new Dictionary<string, GameObject>();
            textures = new Dictionary<string, Texture2D>();
            clips = new Dictionary<string, AudioClip>();
            if (loaded == null) return;
            for (int i = 0; i < loaded.ClipNames.Count; i++) clips[loaded.ClipNames[i]] = loaded.Clips[i];
            for (int i = 0; i < loaded.ModelNames.Count; i++) models[loaded.ModelNames[i]] = loaded.Models[i];
            for (int i = 0; i < loaded.TextureNames.Count; i++) textures[loaded.TextureNames[i]] = loaded.Textures[i];
        }

        public static GameObject Model(string name) { Load(); return models.TryGetValue(name, out var g) ? g : null; }
        // A sound by its file name with the extension, as content/sounds.json names it.
        public static AudioClip Clip(string fileName) { Load(); return clips.TryGetValue(fileName, out var c) ? c : null; }
        public static Texture2D Texture(string name) { Load(); return textures.TryGetValue(name, out var t) ? t : null; }
    }
}
