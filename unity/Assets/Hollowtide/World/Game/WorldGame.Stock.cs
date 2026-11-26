using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // 26 Nov (card FTT-095 storehouse-look, his words: "if I store wood there, I wanna see some woods on the shelf. And the more it is full,
    // the more I see wood there (proportional)"). A building whose look row has a "showsStock" block shows what it holds on its shelves:
    //   "showsStock": {"shelf": "_shelf_", "sign": "_sign", "perShelf": 12, "columns": 6, "reach": 0.3}
    // shelf: the part names that hold the stock (empties, bottom first by name; the node's scale is the free box on the shelf in metres,
    // its origin the middle of the shelf's top). sign: the empty at the middle of the blank sign face, whose scale is the picture size.
    // perShelf and columns: how many pieces a full shelf shows and how many stand in a row. reach: the widest side of a piece, in metres.
    // The pieces are the held thing's own belt model, shown in proportion to how full the store is (its step's own maximum, read from the
    // snapshot's BuildingHopperMax): none at 0, every shelf full at the maximum. A step with more shelves is a new model with more empties; the pieces
    // are laid again on every model change. No building or item name is typed here.
    public sealed partial class WorldGame
    {
        static readonly bool newRunStock = PerRun(w => { w.stocks.Clear(); w.stockLooks.Clear(); });

        sealed class StockView
        {
            public Transform Model, SignAt, SignHolder;
            public readonly List<Transform> Shelves = new List<Transform>();
            public readonly List<Transform> Pieces = new List<Transform>();
            public UnloaderSign Sign;
            public int Item = -1, Shown = -1;
        }
        // A row's "showsStock" block, read once per kind with the look table's own readers.
        struct StockLook { public string Shelf, Sign; public int PerShelf, Columns; public float Reach; }
        readonly Dictionary<int, StockLook?> stockLooks = new Dictionary<int, StockLook?>();
        StockLook? StockLookOf(int kind, string name)
        {
            if (stockLooks.TryGetValue(kind, out var known)) return known;
            var block = name == null ? null : LookTable.Block(LookTable.Building(name), "showsStock");
            StockLook? made = null;
            if (block != null)
            {
                // Every word is the row's (shift-audit, FTT-095): no number or name is typed here. A missing one is an error and no stock is shown.
                string shelf = LookTable.S(block, "shelf"), sign = LookTable.S(block, "sign");
                float perShelf = LookTable.F(block, "perShelf", -1f), columns = LookTable.F(block, "columns", -1f), reach = LookTable.F(block, "reach", -1f);
                if (shelf == null || sign == null || perShelf < 1f || columns < 1f || reach <= 0f)
                    Debug.LogError($"look table: building {name} has a showsStock block that needs shelf, sign, perShelf (1 or more), columns (1 or more) and reach (over 0); no stock is shown");
                else made = new StockLook { Shelf = shelf, Sign = sign, PerShelf = Mathf.RoundToInt(perShelf), Columns = Mathf.Min(Mathf.RoundToInt(columns), Mathf.RoundToInt(perShelf)), Reach = reach };
            }
            return stockLooks[kind] = made;
        }
        readonly Dictionary<int, StockView> stocks = new Dictionary<int, StockView>();
        readonly HashSet<int> stockSeen = new HashSet<int>();
        public int StockPiecesShown { get; private set; }   // pieces drawn this frame over every store (the storehouse look scene)
        public int StockSignsShown { get; private set; }   // signs showing a picture (a store holding something), not the empty ones
        public int StockPlacesTotal { get; private set; }  // every place on every shelf of the drawn stores (a full store shows them all)

        void ShowStocks(RenderSnapshot cur)
        {
            if (cur == null) return;
            stockSeen.Clear(); StockPiecesShown = 0; StockSignsShown = 0; StockPlacesTotal = 0;
            for (int i = 0; i < cur.BuildingCount; i++)
            {
                int k = cur.BuildingKind[i];
                if (!(StockLookOf(k, KindNameAt(cur, i)) is StockLook block)) continue;
                int id = cur.BuildingId[i];
                var model = ModelOf(id);
                if (model == null) continue;
                stockSeen.Add(id);
                if (!stocks.TryGetValue(id, out var sv)) stocks[id] = sv = new StockView();
                if (sv.Model != model) StockFind(sv, model, block);
                // What it holds: its one item (the first hopper) and how many; the most is the snapshot's BuildingHopperMax, the rules' own figure for its step.
                int item = cur.HopperN[i] > 0 ? cur.HopperItem[i * RenderSnapshot.MaxHoppers] : -1;
                int count = item >= 0 ? cur.HopperCount[i * RenderSnapshot.MaxHoppers] : 0;
                int most = cur.BuildingHopperMax[i];
                if (sv.Sign != null)
                {
                    sv.Sign.Show(count > 0 ? item : -1, count > 0 && item >= 0 && item < belts.Looks.Count ? belts.Looks[item] : default);
                    if (count > 0 && item >= 0) StockSignsShown++;
                }
                StockPlacesTotal += sv.Shelves.Count * block.PerShelf;
                StockPieces(sv, block, count > 0 ? item : -1, count, most);
            }
            DropGone(stocks, stockSeen);
        }

        // The model changed (placed, or a step up): find its shelves and its sign again, drop the old pieces.
        void StockFind(StockView sv, Transform model, StockLook block)
        {
            foreach (var p in sv.Pieces) if (p != null) Destroy(p.gameObject);
            sv.Pieces.Clear(); sv.Shelves.Clear(); sv.Shown = -1; sv.Item = -1; sv.Model = model;
            if (sv.SignHolder != null) Destroy(sv.SignHolder.gameObject);
            sv.SignHolder = null; sv.Sign = null; sv.SignAt = null;
            string shelf = block.Shelf, sign = block.Sign;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains(shelf)) sv.Shelves.Add(t);
                else if (t.name.EndsWith(sign)) sv.SignAt = t;
            }
            sv.Shelves.Sort((a, b) => string.CompareOrdinal(a.name, b.name));   // _shelf_1 before _shelf_2: bottom first
            if (sv.SignAt != null)
            {
                // The sign face stands up and looks south (-z): the board's own up is turned to look out of it, so UnloaderSign lays the picture on the face.
                var holder = new GameObject("stock sign").transform;
                holder.SetParent(model, false);
                holder.position = sv.SignAt.position;
                holder.rotation = model.rotation * Quaternion.Euler(-90f, 0f, 0f);
                sv.Sign = holder.gameObject.AddComponent<UnloaderSign>();
                sv.Sign.Reach = Mathf.Min(sv.SignAt.localScale.x, sv.SignAt.localScale.y) * 0.85f;
                sv.Sign.Top = 0.015f;
                sv.SignHolder = holder;
            }
        }

        // The pieces: shown = the share held of the most, over every shelf's places, shelves filled bottom first, each shelf in rows of "columns".
        void StockPieces(StockView sv, StockLook block, int item, int count, int most)
        {
            int perShelf = block.PerShelf, columns = block.Columns;
            int places = sv.Shelves.Count * perShelf;
            int shown = item < 0 || most <= 0 || places == 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(count / (float)most * places), count > 0 ? 1 : 0, places);
            if (sv.Item != item) { foreach (var p in sv.Pieces) if (p != null) Destroy(p.gameObject); sv.Pieces.Clear(); sv.Item = item; sv.Shown = -1; }
            if (item < 0 || item >= belts.Looks.Count || belts.Looks[item].Mesh == null) { StockPiecesFor(sv, 0); return; }
            if (sv.Shown != shown)
            {
                var look = belts.Looks[item];
                float widest = Mathf.Max(look.Size.x, Mathf.Max(look.Size.y, look.Size.z));
                int rows = Mathf.CeilToInt(perShelf / (float)columns);
                for (int n = sv.Pieces.Count; n < shown; n++)
                {
                    int shelfNo = n / perShelf, at = n % perShelf, col = at % columns, row = at / columns;
                    var shelf = sv.Shelves[shelfNo];
                    var box = shelf.localScale;   // the free box on the shelf, metres, its origin the middle of the top
                    // Each piece is as wide as its place and no wider than "reach"; stood on the shelf top, spread across the box.
                    float w = Mathf.Min(block.Reach, 0.9f * Mathf.Min(box.x / columns, box.z / rows));
                    float grow = w / Mathf.Max(0.01f, widest);
                    float u = columns == 1 ? 0f : (col / (float)(columns - 1) - 0.5f) * (box.x - w), v = rows == 1 ? 0f : (row / (float)(rows - 1) - 0.5f) * (box.z - w);
                    var go = new GameObject("stock piece");
                    var t = go.transform;
                    t.SetParent(sv.Model, false);
                    t.position = shelf.position + shelf.rotation * new Vector3(u, 0f, v);
                    t.rotation = shelf.rotation * look.Turn;
                    t.localScale = look.Scale * grow;
                    // Stood on the shelf: its middle half its own height up, however far its mesh sits from its origin.
                    var centre = look.Mesh.bounds.center;
                    t.position += Vector3.up * (look.Size.y * grow * 0.5f) - t.rotation * Vector3.Scale(centre, t.localScale);
                    go.AddComponent<MeshFilter>().sharedMesh = look.Mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = look.Material;
                    sv.Pieces.Add(t);
                }
                StockPiecesFor(sv, shown);
                sv.Shown = shown;
            }
            StockPiecesShown += sv.Shown > 0 ? sv.Shown : 0;
        }

        // Show the first n pieces, hide the rest (the pieces stay made while the item stays).
        static void StockPiecesFor(StockView sv, int n)
        {
            for (int i = 0; i < sv.Pieces.Count; i++)
            {
                bool on = i < n;
                if (sv.Pieces[i] != null && sv.Pieces[i].gameObject.activeSelf != on) sv.Pieces[i].gameObject.SetActive(on);
            }
        }
    }
}
