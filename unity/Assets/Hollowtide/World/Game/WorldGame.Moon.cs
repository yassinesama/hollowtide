using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov (sim rules 56, design: "a big full moon in the sky"): from dusk before a full moon night (RenderSnapshot.Moon 2, a blood
    // moon 3) a big glowing moon with a soft halo stands over the top right of the view, following the camera (the game camera looks
    // down, so a moon fixed in the real sky would never be seen). It rises in over 3 s and sets at dawn.
    public sealed partial class WorldGame
    {
        float fullMoon; bool bloodMoon;
        Transform moon; Material moonMat, haloMat;
        public float MoonShown => fullMoon;
        const bool MoonDisc = false;

        void ShowMoon()
        {
            // 19 Nov (Yassine: "what's that stupid moon top right following my camera?"): no disc on the screen; a full or blood moon is
            // told by the light, the howl at dusk and ui's small icon by the night label.
            if (moon != null && moon.gameObject.activeSelf) moon.gameObject.SetActive(false);
            if (!MoonDisc) return;
            var cam = rig != null ? rig.Cam : null;
            if (cam == null) return;
            if (fullMoon <= 0.01f) { if (moon != null) moon.gameObject.SetActive(false); return; }
            if (moon == null)
            {
                moon = new GameObject("full moon").transform; moon.SetParent(transform, false);
                var disc = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(moon, false);
                moonMat = WorldKit.Toon(new Color(0.95f, 0.97f, 1f), null, 0f, new Color(1.3f, 1.35f, 1.5f));
                disc.GetComponent<Renderer>().sharedMaterial = moonMat;
                disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(halo.GetComponent<Collider>());
                halo.transform.SetParent(moon, false); halo.transform.localScale = Vector3.one * 1.9f;
                haloMat = new Material(Resources.Load<Shader>("World/WorldDome"));
                haloMat.SetColor("_BaseColor", new Color(0.7f, 0.85f, 1f, 0.05f)); haloMat.SetColor("_EdgeColor", new Color(0.7f, 0.85f, 1f, 0f));
                halo.GetComponent<Renderer>().sharedMaterial = haloMat;
                halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            moon.gameObject.SetActive(true);
            // Close enough to the camera to stay above the ground in that corner of the view whatever the zoom (the camera looks down).
            float camUp = cam.transform.position.y - Ground.At(cam.transform.position.x, cam.transform.position.z);
            float Far = Mathf.Clamp(camUp * 0.5f, 3f, 40f);
            moon.position = cam.ViewportToWorldPoint(new Vector3(0.84f, 0.83f + 0.08f * (1f - fullMoon), Far));
            moon.localScale = Vector3.one * Far * 0.09f;
            var c = bloodMoon ? new Color(1f, 0.55f, 0.5f) : new Color(0.95f, 0.97f, 1f);
            moonMat.SetColor("_BaseColor", c);
            moonMat.SetColor("_EmissionColor", (bloodMoon ? new Color(1.5f, 0.5f, 0.4f) : new Color(1.3f, 1.35f, 1.5f)) * fullMoon);
            haloMat.SetColor("_BaseColor", (bloodMoon ? new Color(1f, 0.5f, 0.45f) : new Color(0.7f, 0.85f, 1f)) * new Color(1f, 1f, 1f, 0.08f * fullMoon));
        }
    }
}
