using System.Collections;
using UnityEngine;

namespace Hollowtide.World
{
    // The "gallery" proof scene (28 Nov, card FTT-455): the test gallery map exactly as he sees it when he opens it. GalleryLabels frames the
    // bays on its own first frame; this scene frames nothing. Two pictures: at the starting camera, then after a few seconds of play, when the
    // stores hold items and their "n / max" counters show. What to look at: every bay name reads on its plate, no counter covers a building.
    public sealed partial class Parade
    {
        IEnumerator GalleryScene()
        {
            // parade limit: 90
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var labels = Object.FindFirstObjectByType<GalleryLabels>();
            int bays = GalleryLabels.Bays("maps/test-gallery").Count;
            Check("the gallery map draws its bay names", labels != null && bays > 0, $"{bays} bays, labels {(labels != null ? "drawn" : "missing")}");
            if (labels == null) yield break;
            // The labels frame the camera and build their plates in their first drawn frames: one second of stirred, drawn frames first.
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime) { FrameCap.Stir(); yield return null; }
            string dir = ShotDir("gallery");
            Photo(System.IO.Path.Combine(dir, "1-gallery-starting-camera.png"));
            yield return new WaitForEndOfFrame();
            for (float t = 0f; t < 8f; t += Time.unscaledDeltaTime) { FrameCap.Stir(); yield return null; }
            Photo(System.IO.Path.Combine(dir, "2-gallery-after-8-seconds-stores-filling.png"));
            yield return new WaitForEndOfFrame();
            for (int f = 0; f < 5; f++) yield return null;
            Check("the gallery pictured at its starting camera and after play", true, "1-gallery-starting-camera.png, 2-gallery-after-8-seconds-stores-filling.png (names and counters judged by eye)");
        }
    }
}
