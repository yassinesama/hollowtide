using UnityEngine;

namespace Hollowtide.World
{
    // FTT-315 (his "the fishing machine moves at the rhythm at which it fishes, one dip for one fish"): a machine whose look row says maker "rod"
    // (with "taps" the rod, "tapDegrees", "dipSeconds", "hangs" the line, "hookDrop") dips its rod once per fish the rules make (the produced
    // event, nothing of its own timing). The fish shows on the hook as the rod bottoms out, rises with it, then slides to the out edge and waits
    // there until the rules say it left (ItemOut), where the belt item takes over. Nothing here names a kind.
    public sealed partial class MakerPass
    {
        const float SlideSeconds = 0.6f;
        public static int FishCaught;   // checks: fish shown on a hook, one per produced event of a rod machine

        // A fish is made: it starts with the dip (its own clock, game time) and waits at the out edge to leave.
        void RodMade(Maker m, string item)
        {
            int held = 0;
            foreach (var q in m.Pieces) if (q.Made && q.Held) held++;
            if (held >= m.HeldMax) return;
            var look = Make(item, 1f);
            if (look == null) return;
            m.Pieces.Add(new Piece { A = look, Item = item, Made = true, Held = true, Along = m.Half * 2f, MadeAt = m.Half, Work = 0f, Born = -1f });
            FishCaught++;
        }

        // The rules say a fish left: its belt item is on the belt now and runs on at belt speed. It stays hidden (by the exit tile and the next two
        // metres) until the drawn fish has come down the chute and caught up with it, then the fish goes and the belt item shows in its place.
        void RodOut(Maker m, Piece p, Vector3 beltAt)
        {
            bool gather = m.How == "gather";
            if (gather)
            {
                // a gather machine has no single out side the rules name: its belt is where the item went, so the piece goes that way (snapped square)
                var d = beltAt - m.Root.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) p.Way = Snap(d);
                p.SlideAt = Mathf.Max(p.Work, m.PieceWait);
                p.Belt = beltAt; p.HasBelt = true;
            }
            var way = p.Way != Vector3.zero ? p.Way : m.OutDir;
            float remaining = Mathf.Max(0f, (gather ? p.SlideAt : m.PieceWait) + SlideSeconds - p.Work) / Mathf.Max(1, FeelHooks.GameSpeed);
            p.OutAt = Time.time;
            p.LeaveAt = Time.time + remaining + LeaveSeconds;
            if (remaining <= 0f) return;
            var exitTile = m.Root.position + way * (m.Half + 0.5f);
            // The spot rides on at belt speed (the fish below follows the belt item the same way): it holds that one item, not the belt round it.
            float speed = 1.5f * FeelHooks.BeltSpeedScale * Mathf.Max(1, FeelHooks.GameSpeed);
            BeltRenderer.HideRiding(new Vector2(exitTile.x, exitTile.z), new Vector2(way.x, way.z) * speed, 0.75f, remaining + LeaveSeconds);
        }

        // Hidden until the hook is at the water (half the dip), then on the hook, then sliding to the out edge, then held there.
        void RodPlace(Maker m, Piece p)
        {
            float dt = Time.deltaTime * FeelHooks.GameSpeed, dip = Mathf.Max(0.1f, m.PieceWait);
            p.Work += dt;
            var way = p.Way != Vector3.zero ? p.Way : m.OutDir;
            float travel = p.OutAt >= 0f ? 1.5f * FeelHooks.BeltSpeedScale * FeelHooks.GameSpeed * (Time.time - p.OutAt) : 0f;
            var edge = p.HasBelt ? new Vector3(p.Belt.x, m.Root.position.y + BeltRenderer.Top, p.Belt.z) + way * travel : m.Root.position + Vector3.up * BeltRenderer.Top + way * (m.Half + travel);   // a gather piece ends where the rules put its belt item   // once it left, the belt item runs on from the edge: the fish follows it
            Vector3 at; bool show = p.Work >= dip * 0.5f;
            var hook = (m.Hang != null ? m.Hang.position : m.Root.position) + Vector3.down * m.HookDrop;
            if (p.Work < dip) at = hook;
            else
            {
                if (p.Born < 0f) { p.Born = 1f; p.Entry = hook; }
                float k = m.How == "gather" && p.OutAt < 0f ? 0f : Mathf.Clamp01((p.Work - (p.SlideAt >= 0f ? p.SlideAt : dip)) / SlideSeconds);   // a gather machine's piece waits at its chute until the rules say where it went
                at = Vector3.Lerp(p.Entry, edge, k * k * (3f - 2f * k));
                if (k >= 1f && p.LeaveAt > 0f && Time.time >= p.LeaveAt) p.Held = false;
            }
            var look = FeelHooks.Item(p.Item);
            var turn = Quaternion.LookRotation(way, Vector3.up) * (look.HasValue ? look.Value.Turn : Quaternion.identity);
            if (look.HasValue) at += Vector3.up * (p.Work < dip ? -look.Value.Size.y * 0.5f : look.Value.Lift);
            if (show) StepNote(at, "choreo " + p.Item);
            p.A.SetPositionAndRotation(at, turn);
            if (p.A.gameObject.activeSelf != show) p.A.gameObject.SetActive(show);
            if (show) p.A.localScale = Base(p.A);
        }
    }
}
