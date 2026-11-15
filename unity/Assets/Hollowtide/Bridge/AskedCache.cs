using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // Answers the sim gives on its own thread, kept for the UI, which asks every frame. An answer older
    // than a second is not shown any more (the world moved on); one older than 0.3 s is asked again in
    // the background while it is still shown. An answer from an earlier run is dropped.
    public sealed class AskedCache<TKey, TValue>
    {
        const float ShownFor = 1f, AskAgainAfter = 0.3f;
        readonly SimRunner runner;
        readonly int most;
        readonly Dictionary<TKey, (TValue value, float at)> answers = new Dictionary<TKey, (TValue, float)>();
        readonly HashSet<TKey> asked = new HashSet<TKey>();

        public AskedCache(SimRunner runner, int most)
        {
            this.runner = runner;
            this.most = most;
        }

        // The answer still fit to show, if any. askNow: call Ask, none is on its way and this one is old.
        public bool Get(TKey key, out TValue value, out bool askNow)
        {
            bool found = answers.TryGetValue(key, out var hit);
            float age = found ? Time.unscaledTime - hit.at : float.MaxValue;
            value = hit.value;
            askNow = age > AskAgainAfter && !asked.Contains(key);
            return age < ShownFor;
        }

        // question runs on the sim thread; read makes the kept value from its answer, on the main thread.
        public void Ask<TAnswer>(TKey key, Func<object> question, Func<TAnswer, TValue> read)
        {
            asked.Add(key);
            int run = runner.RunNumber;
            runner.Ask(question, answer =>
            {
                asked.Remove(key);
                if (run != runner.RunNumber || !(answer is TAnswer typed)) return;
                if (answers.Count > most) Trim();
                answers[key] = (read(typed), Time.unscaledTime);
            });
        }

        // Over its size: the answers too old to be shown go, then the oldest half if still over. Never all at once (15 Nov, the
        // groupshake proof: every member of his selected group went back to "no answer yet" for one frame every 3 to 6 frames, the
        // panel's prices blinking, while the panel itself never moved; a full Clear here empties every answer the UI shows at once).
        public int Count => answers.Count;
        public int Trims { get; private set; }
        readonly List<TKey> drop = new List<TKey>();
        readonly List<float> ages = new List<float>();
        void Trim()
        {
            Trims++;
            float now = Time.unscaledTime;
            drop.Clear();
            foreach (var kv in answers) if (now - kv.Value.at >= ShownFor) drop.Add(kv.Key);
            foreach (var k in drop) answers.Remove(k);
            if (answers.Count <= most / 2) return;
            ages.Clear();
            foreach (var kv in answers) ages.Add(kv.Value.at);
            ages.Sort();
            float cut = ages[ages.Count / 2];
            drop.Clear();
            foreach (var kv in answers) if (kv.Value.at < cut) drop.Add(kv.Key);
            foreach (var k in drop) answers.Remove(k);
        }

        // The last answer however old.
        public bool Last(TKey key, out TValue value)
        {
            bool found = answers.TryGetValue(key, out var hit);
            value = hit.value;
            return found;
        }

        public void Clear() => answers.Clear();

        // Every answer due to be asked again at once, but still shown until its new answer comes (15 Nov: clearing them on each tile the
        // hero walked blanked every answer the group panel showed, every few frames).
        readonly List<TKey> keys = new List<TKey>();
        public void Stale()
        {
            float old = Time.unscaledTime - AskAgainAfter - 0.001f;
            keys.Clear(); keys.AddRange(answers.Keys);
            foreach (var k in keys) { var a = answers[k]; if (a.at > old) answers[k] = (a.value, old); }
        }

        // A new run: nothing old counts, not even a question still on its way.
        public void Reset() { answers.Clear(); asked.Clear(); }
    }
}
