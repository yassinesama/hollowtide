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
                if (answers.Count > most) answers.Clear();
                answers[key] = (read(typed), Time.unscaledTime);
            });
        }

        // The last answer however old.
        public bool Last(TKey key, out TValue value)
        {
            bool found = answers.TryGetValue(key, out var hit);
            value = hit.value;
            return found;
        }

        public void Clear() => answers.Clear();

        // A new run: nothing old counts, not even a question still on its way.
        public void Reset() { answers.Clear(); asked.Clear(); }
    }
}
