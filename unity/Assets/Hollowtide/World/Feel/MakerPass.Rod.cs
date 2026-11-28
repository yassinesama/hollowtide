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

        // The rules say the fish left: its belt item is on the belt tile now, where the drawn fish has just arrived (it rode there while the rules held it, RodPlace), so the drawn fish goes at once. Nothing is hidden.
        void RodOut(Maker m, Piece p, Vector3 beltAt)
        {
            if (p == watched) watched = null;
            Drop(p); m.Pieces.Remove(p);
        }

        // Hidden until the hook is at the water (half the dip), then on the hook for the dip, then riding to the belt tile for the rest of the row's handoverSeconds (the rules' own share),
        // so it arrives as the belt item appears. A gather machine names no out side: the tile the rules name is where it goes.
        void RodPlace(Maker m, Piece p)
        {
            float dt = Time.deltaTime * FeelHooks.GameSpeed, dip = Mathf.Max(0.1f, m.PieceWait);
            p.Work += dt;
            var way = p.Way != Vector3.zero ? p.Way : m.OutDir;
            Vector3 at; bool show = p.Work >= dip * 0.5f;
            var hook = (m.Hang != null ? m.Hang.position : m.Root.position) + Vector3.down * m.HookDrop;
            at = hook;
            if (HandAt(m, p, hook, out var handed, out float share))
            {
                // the first part of the wait is the dip on the hook, the rest is the ride
                float elapsed = share * m.HandSeconds, rideFrom = Mathf.Min(dip, m.HandSeconds * 0.5f);   // a row whose handover is no longer than its dip (the fishery: 1.2 and 1.2) still gets half of it for the ride
                float k = Mathf.Clamp01((elapsed - rideFrom) / Mathf.Max(0.05f, m.HandSeconds - rideFrom));
                var tile = HandTileWorld(m, hook);
                at = Vector3.Lerp(hook, tile, k * k * (3f - 2f * k));
                var d = tile - hook; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) way = Snap(d);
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
