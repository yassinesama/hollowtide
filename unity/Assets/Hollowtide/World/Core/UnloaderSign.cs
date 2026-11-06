using UnityEngine;

namespace Hollowtide.World
{
    // The board on top of an unloader. It shows the picked item with the same mesh and material the
    // belts and piles draw, large enough to read when zoomed out; nothing picked, an empty board.
    public sealed class UnloaderSign : MonoBehaviour
    {
        public float Reach;   // the item's widest side on the board, in metres
        public float Top;     // the board's face above this object, in metres

        int shown = -1;
        GameObject picture;

        public void Show(int item, BeltRenderer.ItemLook look)
        {
            if (item == shown) return;
            shown = item;
            if (picture != null) Destroy(picture);
            picture = null;
            if (item < 0 || look.Mesh == null) return;

            float widest = Mathf.Max(look.Size.x, Mathf.Max(look.Size.y, look.Size.z));
            float grow = Reach / Mathf.Max(0.01f, widest);
            var scale = look.Scale * grow;
            picture = new GameObject("item");
            var t = picture.transform;
            t.SetParent(transform, false);
            t.localScale = scale;
            t.localRotation = look.Turn;
            // The mesh's middle over the board's middle, however far from its own origin the model sits.
            t.localPosition = Vector3.up * (Top + look.Size.y * grow / 2f) - look.Turn * Vector3.Scale(look.Mesh.bounds.center, scale);
            picture.AddComponent<MeshFilter>().sharedMesh = look.Mesh;
            picture.AddComponent<MeshRenderer>().sharedMaterial = look.Material;
        }
    }
}
