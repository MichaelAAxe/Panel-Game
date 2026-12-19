// v1.3: the equipment a new HVAC or water heater circuit feeds, built where it really goes. The A/C condenser sits on its
// pad outside the garage with its disconnect on the wall (a fusible one you fuse from the nameplate on about 6 jobs in 10).
// An air handler with heat strips lies on a platform in the attic, on blocks in the crawl space, or stands in the
// utility room. A tankless water heater hangs on the garage or the utility room wall. Each one has a disconnect or a
// receptacle you put your meter on, with a pilot light that comes on when the power test runs.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        /// <summary>A fuse clip pair in the A/C disconnect (k = 0 for L1, 1 for L2).</summary>
        sealed class AcClip { public int K; }

        // the group being built, its frame (origin and facing; local -z is the front) and its render layer
        Transform eq;
        Vector3 eqO;
        Quaternion eqR = Quaternion.identity;
        int eqLayer;
        Level eqLevel = Level.Main;
        // walls you can't walk through, and the house's own furniture hidden for this job, put back on the next one
        readonly List<(Level lv, Rect r)> eqSolids = new List<(Level, Rect)>();
        readonly List<Renderer> eqHidden = new List<Renderer>();
        readonly List<(Vector3 pos, string text, Level lv)> eqLabels = new List<(Vector3, string, Level)>();
        // the fusible disconnect's door and fuses
        Transform acDoor;
        Collider acHousingHit;
        bool acDoorOpen;
        readonly GameObject[] acFuseGo = new GameObject[2];
        readonly TextMesh[] acFusePrint = new TextMesh[2];
        static Texture2D finTex, grilleTex;

        /// <summary>Undoes the last job's equipment: its walls, the furniture it hid and its labels.</summary>
        void ClearEquipment()
        {
            foreach (var (lv, r) in eqSolids) solids[lv].Remove(r);
            eqSolids.Clear();
            foreach (var rd in eqHidden) if (rd != null) rd.enabled = true;
            eqHidden.Clear();
            eqLabels.Clear();
            acDoor = null; acHousingHit = null; acDoorOpen = false;
            acFuseGo[0] = acFuseGo[1] = null;
        }

        /// <summary>Builds this job's equipment where it goes. Returns false if the job has none of these (the caller
        /// builds its usual stand-in beside the panel).</summary>
        bool BuildEquipment()
        {
            if (job.IsRepair || job.Box != null || job.IsRoughJob) return false;
            if (job.Kind == CircuitKind.AirConditioner) { BuildOutdoorCondenser(); return true; }
            if (job.Kind == CircuitKind.AirHandler) { BuildAirHandler(); return true; }
            if (job.Device == "gas tankless water heater" || job.Device == "tankless water heater") { BuildTankless(job.Device == "gas tankless water heater"); return true; }
            return false;
        }

        /// <summary>Where this job's equipment is, for the start-of-job hint.</summary>
        string EquipWhere() => job == null || job.IsRepair || job.Box != null || job.IsRoughJob ? ""
            : job.Kind == CircuitKind.GenInlet ? " The inlet's circuit ends at the gray box right of the panel, and the interlock kit is in its package under it: click it to mount it by the main."
            : job.Kind == CircuitKind.Surge ? " The surge protector is already on the wall above the panel with its leads in the can: this job needs only a breaker."
            : job.Kind == CircuitKind.AirConditioner ? " The condenser is outside on its pad past the garage's big door, its disconnect on the wall."
            : job.Kind == CircuitKind.AirHandler ? (job.Location == "Attic" ? " The air handler is up in the attic: the hatch is in the hallway ceiling."
                : job.Location == "Crawl space" ? " The air handler is down in the crawl space: the hatch is in the utility room floor."
                : " The air handler stands in the utility room.")
            : job.Device != null && job.Device.Contains("tankless") ? (job.Location == "Utility room" ? " The tankless heater hangs on the utility room wall." : " The tankless heater hangs on the garage wall, left of the panel.")
            : "";

        // ---------- frame helpers ----------

        Transform BeginEquip(string name, Vector3 origin, Quaternion facing, int layer, Level lv)
        {
            eq = new GameObject(name).transform;
            eq.SetParent(root, false);
            eqO = origin; eqR = facing; eqLayer = layer; eqLevel = lv;
            return eq;
        }

        void EndEquip() => SetLayer(eq, eqLayer);

        Vector3 P(Vector3 local) => eqO + eqR * local;
        Vector3 P(float x, float y, float z) => P(new Vector3(x, y, z));

        GameObject EB(string name, Vector3 local, Vector3 size, Material mat, Quaternion? tilt = null)
        {
            var go = Box(name, Vector3.zero, size, mat, eq);
            go.transform.position = P(local);
            go.transform.rotation = eqR * (tilt ?? Quaternion.identity);
            NoCollider(go);
            Rounded.Soften(go);   // v1.5: soft edges
            return go;
        }

        /// <summary>A cylinder along local axis (x, y or z).</summary>
        GameObject EC(string name, Vector3 local, float dia, float len, Material mat, char axis = 'y')
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(eq, false);
            go.transform.position = P(local);
            var r = axis == 'x' ? Quaternion.Euler(0, 0, 90) : axis == 'z' ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            go.transform.rotation = eqR * r;
            go.transform.localScale = new Vector3(dia, len / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            NoCollider(go);
            return go;
        }

        /// <summary>A round tube through local points (conduit, refrigerant lines, PVC, flex duct).</summary>
        void ET(IList<Vector3> local, float radius, Material mat, float bend = 0.03f)
        {
            var go = new GameObject("Tube");
            go.transform.SetParent(eq, false);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
            var mesh = new Mesh();
            PanelArt.Tube(mesh, PanelArt.RoundCorners(local.Select(P).ToList(), bend), radius, 12);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        void ERing(Vector3 localCenter, float r, float thick, Material mat)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 28; i++) { float a = i / 28f * Mathf.PI * 2f; pts.Add(localCenter + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); }
            ET(pts, thick, mat, 0.001f);
        }

        void ELabel(Vector3 local, string text) => eqLabels.Add((P(local), text, eqLevel));

        void ESolid(Level lv, Vector3 localCenter, float sx, float sz)
        {
            var c = P(localCenter);
            var ax = eqR * new Vector3(sx / 2f, 0, 0); var az = eqR * new Vector3(0, 0, sz / 2f);
            float hx = Mathf.Abs(ax.x) + Mathf.Abs(az.x), hz = Mathf.Abs(ax.z) + Mathf.Abs(az.z);
            var r = Rect.MinMaxRect(c.x - hx, c.z - hz, c.x + hx, c.z + hz);
            solids[lv].Add(r);
            eqSolids.Add((lv, r));
        }

        /// <summary>An unscaled anchor at a local spot of the group, facing the group's front (for printed labels).</summary>
        Transform EA(Vector3 local, Quaternion? tilt = null)
        {
            var a = new GameObject("Anchor").transform;
            a.SetParent(eq, false);
            a.position = P(local); a.rotation = eqR * (tilt ?? Quaternion.identity);
            return a;
        }

        /// <summary>Glowing text, for displays (unlit, so it shows in the dark).</summary>
        TextMesh PrintGlow(Transform parent, string text, Vector3 localPos, float height, Color c)
        {
            var tm = Print(parent, text, localPos, height, c);
            var m = new Material(LabelFont.material) { color = c };
            tm.GetComponent<MeshRenderer>().sharedMaterial = m;
            return tm;
        }

        void ScrewHead(Vector3 local) => EC("Screw", local, 0.008f, 0.003f, M.Screw, 'z');

        static Texture2D Stripes(ref Texture2D cache, int w, int h, System.Func<int, int, float> f, string name)
        {
            if (cache != null) return cache;
            cache = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = name, anisoLevel = 8 };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float v = f(x, y); px[y * w + x] = new Color(v, v, v, 1); }
            cache.SetPixels(px); cache.Apply(true);
            return cache;
        }

        Material TexMat(Color c, float metal, float smooth, Texture2D tex, Vector2 tiling)
        {
            var m = PanelArt.Mat(c, metal, smooth);
            m.mainTexture = tex; m.mainTextureScale = tiling;
            return m;
        }

        /// <summary>A box you meter (a disconnect, a receptacle) at a local spot of the group, built like BuildBoxDevice:
        /// a pilot light that glows when the power test runs and a click target for the meter.</summary>
        Transform EquipBox(string name, Vector3 local, Vector3 size, Color body, string label, string tooltip)
        {
            var g = new GameObject(name).transform;
            g.SetParent(eq, false);
            g.position = P(local); g.rotation = eqR;
            NoCollider(Box("Housing", Vector3.zero, size, PanelArt.Mat(body, 0.25f, 0.45f, true), g));
            lampMat = PanelArt.Mat(new Color(0.22f, 0.3f, 0.22f), 0f, 0.85f);
            NoCollider(Disk("Pilot light", new Vector3(size.x / 2f - 0.018f, size.y / 2f - 0.02f, -size.z / 2f - 0.002f), 0.012f, 0.004f, lampMat, g));
            DeviceLight(g, new Color(0.3f, 1f, 0.45f), 0.35f, 0.8f);
            lampLight.transform.localPosition = new Vector3(0, 0, -size.z);
            deviceOff = new Color(0.22f, 0.3f, 0.22f); deviceOn = new Color(0.45f, 1f, 0.55f); deviceGlow = new Color(0.2f, 1f, 0.35f) * 2.2f;
            // cover screws in the corners and a seam around the cover
            foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                NoCollider(Disk("Cover screw", new Vector3(sx * (size.x / 2f - 0.012f), sy * (size.y / 2f - 0.012f), -size.z / 2f - 0.002f), 0.008f, 0.003f, M.Screw, g));
            NoCollider(Box("Cover seam", new Vector3(0, 0, -size.z / 2f + 0.004f), new Vector3(size.x + 0.003f, size.y + 0.003f, 0.002f), M.SlotDark, g));
            eqLabels.Add((g.TransformPoint(new Vector3(0, -size.y / 2f - 0.04f, -0.06f)), label, eqLevel));
            var hit = g.gameObject.AddComponent<BoxCollider>();
            hit.size = size;
            MakeClickable(g.gameObject, "device", tooltip);
            return g;
        }

        // ================= the A/C condenser outside =================

        void BuildOutdoorCondenser()
        {
            var sheet = PanelArt.Mat(new Color(0.78f, 0.78f, 0.74f), 0.35f, 0.5f, true);
            var dark = PanelArt.Mat(new Color(0.16f, 0.17f, 0.18f), 0.4f, 0.35f);
            var fins = TexMat(new Color(0.55f, 0.57f, 0.58f), 0.8f, 0.55f,
                Stripes(ref finTex, 4, 64, (x, y) => y % 4 == 0 ? 0.35f : 0.95f, "Coil fins"), new Vector2(1f, 30f));
            var guard = PanelArt.Mat(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.4f);
            var concrete = PanelArt.Mat(new Color(0.62f, 0.61f, 0.58f), 0f, 0.15f, true, 3f);
            var copper = PanelArt.Mat(new Color(0.78f, 0.47f, 0.3f), 0.9f, 0.55f);
            var foam = PanelArt.Mat(new Color(0.08f, 0.08f, 0.08f), 0f, 0.15f);
            var brass = PanelArt.Mat(new Color(0.8f, 0.65f, 0.3f), 0.9f, 0.6f);
            var label = PanelArt.Mat(new Color(0.94f, 0.94f, 0.9f), 0f, 0.4f);
            var flex = PanelArt.Mat(new Color(0.35f, 0.36f, 0.38f), 0.1f, 0.55f);
            float tons = (float)System.Math.Round(job.Mocp switch { 20 => 1.5, 25 => 2.0, 30 => 2.5, 35 => 3.0, 40 => 3.5, 45 => 4.0, _ => 5.0 }, 1);
            float s = 0.58f + tons * 0.045f, h = 0.6f + tons * 0.07f;

            // on its pad a foot or so off the garage's outside wall, by the big door
            var condO = new Vector3(-3.33f - 0.32f - s / 2f, FloorY, CondenserAt.z);
            BeginEquip("A/C condenser", condO, Quaternion.identity, 0, Level.Main);
            float py = 0.08f;
            EB("Pad", new Vector3(0, py / 2f - 0.03f, 0), new Vector3(s + 0.2f, py + 0.03f, s + 0.2f), concrete);
            EB("Pad chamfer", new Vector3(0, py - 0.008f, 0), new Vector3(s + 0.16f, 0.02f, s + 0.16f), concrete);
            float y0 = py, ym = py + h / 2f;
            EB("Base pan", new Vector3(0, y0 + 0.04f, 0), new Vector3(s, 0.08f, s), sheet);
            foreach (var (fx, fzz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                EB("Foot", new Vector3(fx * (s / 2f - 0.05f), y0 + 0.005f, fzz * (s / 2f - 0.05f)), new Vector3(0.06f, 0.012f, 0.06f), guard);
            EB("Coil", new Vector3(0, ym + 0.03f, 0), new Vector3(s - 0.035f, h - 0.14f, s - 0.035f), fins);
            foreach (var (cx, cz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                EB("Corner post", new Vector3(cx * (s / 2f - 0.022f), ym, cz * (s / 2f - 0.022f)), new Vector3(0.05f, h, 0.05f), sheet);
            // wire coil guard: thin horizontal wires around all four sides, with a few vertical stays
            for (float y = y0 + 0.12f; y < y0 + h - 0.06f; y += 0.022f)
            {
                EB("Guard wire", new Vector3(0, y, -s / 2f - 0.004f), new Vector3(s - 0.05f, 0.003f, 0.003f), guard);
                EB("Guard wire", new Vector3(0, y, s / 2f + 0.004f), new Vector3(s - 0.05f, 0.003f, 0.003f), guard);
                EB("Guard wire", new Vector3(-s / 2f - 0.004f, y, 0), new Vector3(0.003f, 0.003f, s - 0.05f), guard);
            }
            foreach (float a in new[] { -0.3f, 0f, 0.3f })
            {
                EB("Guard stay", new Vector3(a * s, ym + 0.03f, -s / 2f - 0.006f), new Vector3(0.004f, h - 0.16f, 0.004f), guard);
                EB("Guard stay", new Vector3(a * s, ym + 0.03f, s / 2f + 0.006f), new Vector3(0.004f, h - 0.16f, 0.004f), guard);
                EB("Guard stay", new Vector3(-s / 2f - 0.006f, ym + 0.03f, a * s), new Vector3(0.004f, h - 0.16f, 0.004f), guard);
            }
            // the top: a sheet metal lid, the fan grille (rings and spokes) and the fan under it
            float top = y0 + h;
            EB("Top", new Vector3(0, top - 0.012f, 0), new Vector3(s + 0.01f, 0.024f, s + 0.01f), sheet);
            EC("Fan opening", new Vector3(0, top + 0.001f, 0), s * 0.82f, 0.004f, dark);
            for (int i = 1; i <= 6; i++) ERing(new Vector3(0, top + 0.008f, 0), s * 0.41f * i / 6f, 0.0025f, guard);
            for (int i = 0; i < 8; i++)
                EB("Grille spoke", new Vector3(0, top + 0.008f, 0), new Vector3(s * 0.82f, 0.004f, 0.004f), guard, Quaternion.Euler(0, i * 22.5f, 0));
            for (int i = 0; i < 3; i++)
                EB("Fan blade", new Vector3(0, top - 0.02f, 0), new Vector3(s * 0.36f, 0.004f, 0.11f), PanelArt.Mat(new Color(0.1f, 0.1f, 0.1f), 0.3f, 0.5f),
                    Quaternion.Euler(0, i * 120f, 12f));
            EC("Fan motor", new Vector3(0, top + 0.02f, 0), 0.12f, 0.035f, guard);
            // the corner facing the house: access panel, nameplate, service valves and the line set into the wall
            var ap = new Vector3(s / 2f - 0.14f, y0 + h - 0.24f, -s / 2f - 0.012f);
            EB("Access panel", ap, new Vector3(0.2f, 0.3f, 0.01f), sheet);
            foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) }) ScrewHead(ap + new Vector3(sx * 0.085f, sy * 0.13f, -0.006f));
            var rla = System.Math.Round(job.Mca / 1.25 - 1.0, 1);
            LabelPlate(EA(ap + new Vector3(-0.2f, 0.07f, -0.0005f)), Vector3.zero, new Vector2(0.13f, 0.09f), new Color(0.82f, 0.83f, 0.84f), new Color(0.06f, 0.06f, 0.06f),
                "COOLRIDGE", $"MODEL CR{(int)(tons * 12):00}-A2   SER 2604{(int)(job.Mca * 37) % 10000:0000}", "208/230 V  1 PH  60 Hz",
                $"COMPR RLA {rla:0.0}  LRA {(int)(rla * 4.8)}", $"FAN MOTOR FLA 1.{(int)tons} A", $"MIN CIRCUIT AMPACITY {job.Mca:0.0}", $"MAX FUSE/BREAKER {job.Mocp} A", $"R-454B  {3 + (int)tons} lb {(int)(tons * 3) % 16} oz");
            // the brand badge on the front corner, over the coil guard
            var badge = EA(new Vector3(-s / 4f, y0 + h - 0.09f, -s / 2f - 0.012f));
            NoCollider(Box("Badge", Vector3.zero, new Vector3(0.16f, 0.045f, 0.004f), PanelArt.Mat(new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.7f), badge));
            Print(badge, "COOLRIDGE", new Vector3(0, 0.005f, -0.0025f), 0.024f, new Color(0.88f, 0.9f, 0.92f), TextAnchor.MiddleCenter, 0.14f, FontStyle.Bold, null, 0.8f);
            Print(badge, $"{tons:0.#} TON  16 SEER2", new Vector3(0, -0.014f, -0.0025f), 0.009f, new Color(0.55f, 0.75f, 0.95f), TextAnchor.MiddleCenter, 0.14f);
            DangerLabel(EA(ap + new Vector3(0, 0.02f, -0.006f)), Vector3.zero, 0.12f, "WARNING", "HAZARDOUS VOLTAGE\nDisconnect all power\nbefore servicing.");
            ELabel(ap + new Vector3(-0.2f, 0.15f, -0.03f), $"MCA {job.Mca:0.0} A  MAX FUSE {job.Mocp} A");
            var hit = new GameObject("Click condenser");
            hit.transform.SetParent(eq, false); hit.transform.position = P(0, ym, 0); hit.transform.rotation = eqR;
            hit.AddComponent<BoxCollider>().size = new Vector3(s, h, s);
            MakeClickable(hit, "device", $"{tons:0.#} ton A/C condenser. Nameplate: MCA {job.Mca:0.0} A, MAX FUSE/BREAKER {job.Mocp} A, 208/230 V 1 phase (put your meter on its disconnect)");
            // service valves on the side toward the wall, then the insulated suction line and the bare liquid line
            float vx = s / 2f + 0.02f;
            EC("Suction valve", new Vector3(vx, y0 + 0.16f, 0.12f), 0.035f, 0.05f, brass, 'x');
            EC("Liquid valve", new Vector3(vx, y0 + 0.16f, 0.22f), 0.022f, 0.04f, brass, 'x');
            float wallX = -3.33f - condO.x;   // the garage wall, in the group's frame
            ET(new[] { new Vector3(vx + 0.02f, y0 + 0.16f, 0.12f), new Vector3(wallX - 0.12f, y0 + 0.16f, 0.12f), new Vector3(wallX - 0.12f, y0 + 0.55f, 0.12f), new Vector3(wallX + 0.05f, y0 + 0.55f, 0.12f) }, 0.022f, foam, 0.08f);
            ET(new[] { new Vector3(vx + 0.02f, y0 + 0.16f, 0.22f), new Vector3(wallX - 0.08f, y0 + 0.16f, 0.22f), new Vector3(wallX - 0.08f, y0 + 0.55f, 0.22f), new Vector3(wallX + 0.05f, y0 + 0.55f, 0.22f) }, 0.006f, copper, 0.06f);
            EB("Line set cover", new Vector3(wallX - 0.05f, y0 + 0.6f, 0.17f), new Vector3(0.1f, 0.16f, 0.2f), PanelArt.Mat(new Color(0.9f, 0.89f, 0.85f), 0f, 0.4f));
            ESolid(Level.Main, Vector3.zero, s + 0.24f, s + 0.24f);
            EndEquip();

            // the disconnect on the garage's outside wall, above and beside the unit, its front facing out (-x)
            var discAt = new Vector3(-3.33f - 0.05f, FloorY + 1.2f, CondenserAt.z - s / 2f - 0.2f);
            BeginEquip("A/C disconnect", discAt, Quaternion.LookRotation(Vector3.right), 0, Level.Main);
            bool fused = job.AcFused;
            var size = fused ? (job.AcDiscAmps <= 30 ? new Vector3(0.16f, 0.24f, 0.1f) : new Vector3(0.2f, 0.3f, 0.12f)) : new Vector3(0.15f, 0.22f, 0.09f);
            var body = new Color(0.62f, 0.63f, 0.62f);
            var box = EquipBox("Disconnect", new Vector3(0, 0, 0.05f - size.z / 2f), size, body,
                fused ? $"{job.AcDiscAmps} A fusible disconnect (NEMA 3R)" : "A/C disconnect (NEMA 3R)",
                fused ? $"{job.AcDiscAmps} A fusible disconnect at the condenser. Click its door to open it and fuse it (put your meter on it)"
                      : "Non-fused A/C disconnect at the condenser: your circuit ends here (put your meter on it)");
            acHousingHit = box.GetComponent<BoxCollider>();
            float fz = 0.05f - size.z;   // the front face, in the group's frame
            // rain hood over the top, hinge on the left, lockable handle on the right side
            EB("Rain hood", new Vector3(0, size.y / 2f + 0.008f, 0.05f - size.z / 2f - 0.01f), new Vector3(size.x + 0.02f, 0.012f, size.z + 0.03f), PanelArt.Mat(body, 0.25f, 0.45f, true), Quaternion.Euler(-8f, 0, 0));
            EB("Handle", new Vector3(size.x / 2f + 0.012f, 0.02f, fz + 0.04f), new Vector3(0.018f, 0.08f, 0.025f), M.Black);
            EB("Hasp", new Vector3(size.x / 2f + 0.012f, -0.04f, fz + 0.04f), new Vector3(0.006f, 0.025f, 0.02f), M.Screw);
            foreach (float y in new[] { -size.y / 3f, size.y / 3f }) EC("Hinge", new Vector3(-size.x / 2f - 0.004f, y, fz + 0.005f), 0.01f, 0.03f, M.Screw);
            LabelPlate(EA(new Vector3(0, size.y / 2f - 0.045f, fz - (fused ? 0.008f : 0.0012f))), Vector3.zero, new Vector2(size.x * 0.75f, 0.05f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                "SPARKZ", fused ? $"{job.AcDiscAmps} A 240 V AC FUSIBLE" : "60 A 240 V AC NON-FUSED", "NEMA 3R  RAINPROOF", fused ? $"USE CLASS {(job.AcDiscAmps <= 30 ? "H/K/R 30 A" : "H/K/R 60 A")} FUSES" : "HVAC DISCONNECT");
            var hp = EA(new Vector3(size.x / 2f + 0.022f, 0.02f, fz + 0.04f), Quaternion.Euler(0, -90f, 0));
            Print(hp, "ON", new Vector3(0, 0.055f, 0), 0.012f, new Color(0.06f, 0.06f, 0.06f), TextAnchor.MiddleCenter, 0f, FontStyle.Bold);
            Print(hp, "OFF", new Vector3(0, -0.055f, 0), 0.012f, new Color(0.06f, 0.06f, 0.06f), TextAnchor.MiddleCenter, 0f, FontStyle.Bold);
            // liquidtight whip down and over to the condenser, and the circuit coming out of the wall above the hood
            var cond = condO + new Vector3(s / 2f - 0.14f, 0.08f + h - 0.34f, -s / 2f - 0.02f);
            var condLocal = Quaternion.Inverse(eqR) * (cond - eqO);
            ET(new[] { new Vector3(0.03f, -size.y / 2f, fz + size.z / 2f), new Vector3(0.03f, -size.y / 2f - 0.15f, fz + size.z / 2f - 0.02f),
                       condLocal + new Vector3(0, 0.05f, 0.25f), condLocal + new Vector3(0, 0, 0.02f) }, 0.012f, flex, 0.12f);
            EC("Whip connector", new Vector3(0.03f, -size.y / 2f - 0.01f, fz + size.z / 2f), 0.03f, 0.02f, M.Screw);
            if (fused)
            {
                // inside: a back plate, line and load lugs, and two pairs of fuse clips; the door swings open on its hinge
                var inside = PanelArt.Mat(new Color(0.2f, 0.2f, 0.22f), 0.1f, 0.4f);
                EB("Back plate", new Vector3(0, 0, 0.05f - 0.012f), new Vector3(size.x - 0.02f, size.y - 0.02f, 0.004f), inside);
                for (int k = 0; k < 2; k++)
                {
                    float x = (k == 0 ? -1 : 1) * size.x * 0.2f;
                    foreach (float y in new[] { size.y * 0.24f, -size.y * 0.24f })
                        EB("Fuse clip", new Vector3(x, y, 0.05f - 0.03f), new Vector3(0.022f, 0.012f, 0.03f), PanelArt.Mat(new Color(0.85f, 0.75f, 0.5f), 0.9f, 0.6f));
                    EB("Lug", new Vector3(x, size.y * 0.42f, 0.05f - 0.025f), new Vector3(0.02f, 0.02f, 0.02f), M.Screw);
                    var fuse = new GameObject("Fuse " + (k + 1)).transform;
                    fuse.SetParent(eq, false); fuse.position = P(x, 0, 0.05f - 0.045f); fuse.rotation = eqR;
                    float len = job.AcDiscAmps <= 30 ? size.y * 0.5f : size.y * 0.55f, dia = job.AcDiscAmps <= 30 ? 0.02f : 0.026f;
                    var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder); tube.name = "Fuse body"; tube.transform.SetParent(fuse, false);
                    tube.transform.localScale = new Vector3(dia, len / 2f - 0.012f, dia); tube.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.72f, 0.5f, 0.32f), 0f, 0.35f); NoCollider(tube);
                    foreach (float e in new[] { -1f, 1f })
                    {
                        var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder); cap.name = "Ferrule"; cap.transform.SetParent(fuse, false);
                        cap.transform.localPosition = new Vector3(0, e * (len / 2f - 0.008f), 0); cap.transform.localScale = new Vector3(dia + 0.003f, 0.01f, dia + 0.003f);
                        cap.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.8f, 0.7f, 0.45f), 0.9f, 0.6f); NoCollider(cap);
                    }
                    acFuseGo[k] = fuse.gameObject;
                    acFusePrint[k] = Print(fuse, "", new Vector3(0, 0, -dia / 2f - 0.0012f), 0.005f, new Color(0.08f, 0.08f, 0.08f), TextAnchor.MiddleCenter, len * 0.7f, FontStyle.Bold, Quaternion.Euler(0, 0, 90f));
                    var clipHit = new GameObject("Clip " + (k + 1));
                    clipHit.transform.SetParent(eq, false); clipHit.transform.position = P(x, 0, 0.05f - 0.04f); clipHit.transform.rotation = eqR;
                    clipHit.AddComponent<BoxCollider>().size = new Vector3(0.05f, size.y * 0.6f, 0.04f);
                    MakeClickable(clipHit, new AcClip { K = k }, $"{(k == 0 ? "L1" : "L2")} fuse clips: click to put in a fuse from your van, or change it");
                }
                var door = new GameObject("Door").transform;
                door.SetParent(eq, false); door.position = P(-size.x / 2f, 0, fz - 0.002f); door.rotation = eqR;
                var panel = Box("Door panel", new Vector3(size.x / 2f, 0, 0), new Vector3(size.x, size.y, 0.006f), PanelArt.Mat(body, 0.25f, 0.45f, true), door);
                NoCollider(panel);
                // the latch edge opens it; the rest of the front is the box you put your meter on
                var dhit = door.gameObject.AddComponent<BoxCollider>();
                dhit.center = new Vector3(size.x - 0.025f, 0, -0.006f); dhit.size = new Vector3(0.05f, size.y, 0.016f);
                MakeClickable(door.gameObject, "acdoor", $"Disconnect door latch: click to open or close it (fuse at or under MAX FUSE {job.Mocp} A, not under MCA {job.Mca:0.0} A)");
                acDoor = door; acDoorBase = eqR;
                ShowAcFuses();
            }
            EndEquip();
        }

        void ShowAcFuses()
        {
            for (int k = 0; k < 2; k++) if (acFuseGo[k] != null) acFuseGo[k].SetActive(job.AcFuses[k] > 0);
            for (int k = 0; k < 2; k++) if (acFusePrint[k] != null) acFusePrint[k].text = $"AMPGUARD  {job.AcFuses[k]} A  TIME DELAY  250 V";
            if (acDoor != null) acDoor.rotation = acDoorBase * Quaternion.Euler(0, acDoorOpen ? 105f : 0f, 0);
            // with the door open, clicks go to the fuse clips instead of the box (your meter reads it with the door shut)
            if (acHousingHit != null) acHousingHit.enabled = !acDoorOpen;
        }

        Quaternion acDoorBase = Quaternion.identity;

        /// <summary>A click on the disconnect's door or a fuse clip. Returns true if it handled the click.</summary>
        bool AcFuseClick(object target)
        {
            if (target as string == "acdoor")
            {
                acDoorOpen = !acDoorOpen;
                ShowAcFuses();
                Say(acDoorOpen
                    ? $"You open the disconnect. Two pairs of fuse clips: {(job.AcDiscAmps <= 30 ? "30 A class (fuses up to 30 A)" : "60 A class (fuses from 35 to 60 A)")}. The nameplate says MCA {job.Mca:0.0} A, MAX FUSE {job.Mocp} A. Click a pair of clips to put a fuse in."
                    : "You close the disconnect's door. Your meter can read it again.");
                return true;
            }
            if (target is AcClip clip)
            {
                int k = clip.K, cur = job.AcFuses[k], other = job.AcFuses[1 - k];
                var options = new List<int> { 0 };
                foreach (int a in Devices.FuseSizes)
                {
                    if (job.WhyCantFuse(a) != null) continue;
                    int need = 1 + (other == a ? 1 : 0);
                    if (profile.Truck.Count(Devices.FuseId(a)) >= need) options.Add(a);
                }
                if (options.Count == 1)
                {
                    Say($"There are no {(job.AcDiscAmps <= 30 ? "30" : "60")} A class fuses on your van. Order a pair of Ampguard fuses at the supply house (Fuses), sized from the nameplate: MCA {job.Mca:0.0} A, MAX FUSE {job.Mocp} A.");
                    return true;
                }
                int i = options.IndexOf(cur);
                int next = options[(i + 1) % options.Count];
                job.AcFuses[k] = next;
                ShowAcFuses();
                MarkPowerDirty();
                Say(next == 0
                    ? $"You pull the {(k == 0 ? "L1" : "L2")} fuse back out."
                    : $"You push a {next} A Ampguard time-delay fuse into the {(k == 0 ? "L1" : "L2")} clips. (Click again for the next size on your van.) Nameplate: MCA {job.Mca:0.0} A, MAX FUSE {job.Mocp} A.");
                return true;
            }
            return false;
        }

        // ================= the air handler =================

        void BuildAirHandler()
        {
            string at = job.Location;
            Room util = rooms.FirstOrDefault(r => r.Use == RoomUse.Utility);
            Transform old = null;
            if (at == "Utility room" && util != null)
                old = util.T.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Air handler");
            if (at == "Utility room" && old == null) at = "Attic";   // no room for it there in this house: it's in the attic

            var cabinet = PanelArt.Mat(new Color(0.8f, 0.79f, 0.75f), 0.35f, 0.5f, true);
            var galv = PanelArt.Mat(new Color(0.7f, 0.72f, 0.72f), 0.75f, 0.45f, true, 2f);
            var foil = PanelArt.Mat(new Color(0.75f, 0.75f, 0.73f), 0.8f, 0.6f);
            var pvc = PanelArt.Mat(new Color(0.94f, 0.94f, 0.93f), 0f, 0.5f);
            var copper = PanelArt.Mat(new Color(0.78f, 0.47f, 0.3f), 0.9f, 0.55f);
            var foam = PanelArt.Mat(new Color(0.08f, 0.08f, 0.08f), 0f, 0.15f);
            var lumber = PanelArt.Mat(new Color(0.78f, 0.64f, 0.45f), 0f, 0.25f, true, 2f);
            var label = PanelArt.Mat(new Color(0.94f, 0.94f, 0.9f), 0f, 0.4f);
            var flex = M.Armor;

            if (at == "Utility room")
            {
                // stand where the furnished one stood, facing out into the room; hide the house's simple one
                var pos = old.position;
                float dN = Mathf.Abs(util.Z1 - pos.z), dS = Mathf.Abs(pos.z - util.Z0), dW = Mathf.Abs(pos.x - util.X0), dE = Mathf.Abs(util.X1 - pos.x);
                float m = Mathf.Min(dN, dS, dW, dE);
                var outward = m == dN ? Vector3.forward : m == dS ? Vector3.back : m == dW ? Vector3.left : Vector3.right;
                foreach (var t in util.T.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Air handler" || t.name == "Air handler stand" || t.name == "Supply plenum" || t.name == "Filter slot" || t.name == "Furnace disconnect")
                        foreach (var rd in t.GetComponents<Renderer>()) if (rd.enabled) { rd.enabled = false; eqHidden.Add(rd); }
                float wallZ = m - WallT;   // the wall's face, in the unit's frame (+z is toward the wall)
                BeginEquip("Air handler", new Vector3(pos.x, FloorY, pos.z), Quaternion.LookRotation(outward), util.Layer, Level.Main);
                const float w = 0.56f, d = 0.56f, hgt = 1.3f;
                EB("Stand", new Vector3(0, 0.06f, 0), new Vector3(w + 0.06f, 0.12f, d + 0.06f), PanelArt.Mat(new Color(0.3f, 0.3f, 0.3f), 0.4f, 0.3f));
                EB("Return box", new Vector3(0, 0.06f, 0), new Vector3(w, 0.1f, d), galv);
                EB("Cabinet", new Vector3(0, 0.12f + hgt / 2f, 0), new Vector3(w, hgt, d), cabinet);
                AirHandlerFront(new Vector3(0, 0.12f, -d / 2f), w, hgt, label, true);
                EB("Filter rack", new Vector3(0, 0.17f, -d / 2f - 0.02f), new Vector3(w, 0.06f, 0.04f), galv);
                EB("Filter", new Vector3(0, 0.17f, -d / 2f - 0.042f), new Vector3(w - 0.04f, 0.05f, 0.004f), PanelArt.Mat(new Color(0.92f, 0.92f, 0.88f), 0f, 0.2f, true, 4f));
                Print(EA(new Vector3(0, 0.17f, -d / 2f - 0.045f)), "20 x 25 x 1   MERV 8   AIR FLOW >>", Vector3.zero, 0.014f, new Color(0.15f, 0.3f, 0.6f), TextAnchor.MiddleCenter, w - 0.08f);
                EB("Supply plenum", new Vector3(0, 0.12f + hgt + 0.5f, 0), new Vector3(w - 0.04f, 1.0f, d - 0.04f), galv);
                foreach (float y in new[] { 0.25f, 0.5f, 0.75f }) EB("Plenum seam", new Vector3(0, 0.12f + hgt + y, -d / 2f + 0.018f), new Vector3(w - 0.03f, 0.008f, 0.004f), galv);
                // refrigerant lines in the side, condensate drain out the front with its trap
                ET(new[] { new Vector3(w / 2f + 0.02f, 0.9f, 0.1f), new Vector3(w / 2f + 0.15f, 0.9f, 0.1f), new Vector3(w / 2f + 0.15f, 2.4f, 0.1f) }, 0.022f, foam, 0.06f);
                ET(new[] { new Vector3(w / 2f + 0.02f, 0.85f, 0.18f), new Vector3(w / 2f + 0.1f, 0.85f, 0.18f), new Vector3(w / 2f + 0.1f, 2.4f, 0.18f) }, 0.006f, copper, 0.05f);
                ET(new[] { new Vector3(-0.15f, 0.62f, -d / 2f), new Vector3(-0.15f, 0.62f, -d / 2f - 0.08f), new Vector3(-0.15f, 0.45f, -d / 2f - 0.08f), new Vector3(-0.32f, 0.45f, -d / 2f - 0.08f), new Vector3(-0.32f, 0.03f, -d / 2f - 0.08f) }, 0.012f, pvc, 0.04f);
                AirHandlerDisconnect(new Vector3(w / 2f + 0.3f, 1.45f, wallZ - 0.045f), new Vector3(w / 2f, 1.0f, 0), flex);
                ELabel(new Vector3(0, 0.12f + hgt + 0.08f, -d / 2f - 0.05f), $"Air handler, {AhKw()} kW heat kit");
                EndEquip();
                return;
            }
            if (at == "Crawl space")
            {
                var c = CrawlHatch;
                float z = Mathf.Max(HZ0 + 0.8f, c.z - 2.0f);
                BeginEquip("Air handler", new Vector3(c.x, CrawlFloorY, z), Quaternion.identity, CrawlLayer, Level.Crawl);
                const float len = 1.3f, w = 0.5f, hgt = 0.44f;
                foreach (float x in new[] { -0.5f, 0.5f }) EB("Block", new Vector3(x, 0.03f, 0), new Vector3(0.4f, 0.06f, 0.2f), PanelArt.Mat(new Color(0.55f, 0.55f, 0.53f), 0f, 0.1f, true));
                HorizontalAirHandler(0.06f, len, w, hgt, cabinet, galv, foil, label, pvc, copper, foam, true);
                // a 2x4 post from the dirt to a floor joist to hang the disconnect on
                EB("Post", new Vector3(-len / 2f - 0.25f, 0.4f, -0.15f), new Vector3(0.09f, 0.8f, 0.038f), lumber);
                AirHandlerDisconnect(new Vector3(-len / 2f - 0.25f, 0.5f, -0.21f), new Vector3(-len / 2f, 0.3f, 0), flex);
                ESolid(Level.Crawl, Vector3.zero, len + 0.7f, w + 0.3f);
                EndEquip();
                return;
            }
            {
                // attic: on a plywood platform over the joists, in a galvanized drain pan, near the hatch
                var hh = AtticHatch;
                float z = hh.z + 1.1f;
                if (Mathf.Abs(z - RidgeZ) > HalfSpan * 0.45f) z = hh.z - 1.1f;   // keep it where there's headroom
                if (Mathf.Abs(z - RidgeZ) > HalfSpan * 0.45f) z = Mathf.MoveTowards(z, RidgeZ, Mathf.Abs(z - RidgeZ) - HalfSpan * 0.45f);
                BeginEquip("Air handler", new Vector3(hh.x + 0.2f, JoistTop, z), Quaternion.identity, AtticLayer, Level.Attic);
                const float len = 1.35f, w = 0.52f, hgt = 0.5f;
                EB("Platform", new Vector3(0, 0.01f, 0), new Vector3(len + 0.5f, 0.019f, w + 0.4f), lumber);
                EB("Drain pan", new Vector3(0, 0.04f, 0), new Vector3(len + 0.2f, 0.05f, w + 0.2f), galv);
                EB("Pan inside", new Vector3(0, 0.062f, 0), new Vector3(len + 0.16f, 0.01f, w + 0.16f), PanelArt.Mat(new Color(0.5f, 0.52f, 0.52f), 0.7f, 0.4f));
                HorizontalAirHandler(0.07f, len, w, hgt, cabinet, galv, foil, label, pvc, copper, foam, false);
                EB("Post", new Vector3(-len / 2f - 0.35f, 0.45f, -0.1f), new Vector3(0.09f, 0.9f, 0.038f), lumber);
                AirHandlerDisconnect(new Vector3(-len / 2f - 0.35f, 0.62f, -0.16f), new Vector3(-len / 2f, 0.35f, 0), flex);
                ESolid(Level.Attic, Vector3.zero, len + 0.9f, w + 0.4f);
                EndEquip();
            }
        }

        string AhKw() => job.Mocp <= 35 ? "5" : job.Mocp <= 50 ? "8" : "10";

        /// <summary>The front of an upright air handler: blower door below, coil door above, louvers, screws, nameplate.</summary>
        void AirHandlerFront(Vector3 baseFront, float w, float hgt, Material label, bool upright)
        {
            var seam = M.SlotDark;
            EB("Door seam", baseFront + new Vector3(0, hgt * 0.45f, -0.002f), new Vector3(w - 0.02f, 0.006f, 0.003f), seam);
            foreach (float yy in new[] { hgt * 0.22f, hgt * 0.72f })
                foreach (float xx in new[] { -w / 2f + 0.03f, w / 2f - 0.03f }) ScrewHead(baseFront + new Vector3(xx, yy, -0.004f));
            for (int i = 0; i < 5; i++) EB("Louver", baseFront + new Vector3(0, hgt * 0.08f + i * 0.025f, -0.003f), new Vector3(w * 0.5f, 0.008f, 0.004f), seam);
            LabelPlate(EA(baseFront + new Vector3(w * 0.22f, hgt * 0.8f, -0.0025f)), Vector3.zero, new Vector2(0.13f, 0.09f), new Color(0.82f, 0.83f, 0.84f), new Color(0.06f, 0.06f, 0.06f),
                "COOLRIDGE", $"MODEL AH36-H{AhKw()}   HEAT KIT {AhKw()} kW", "208/240 V  1 PH  60 Hz", "BLOWER MOTOR FLA 3.5 A", $"MIN CIRCUIT AMPACITY {job.Mca:0.0}", $"MAX FUSE/BREAKER {job.Mocp} A", "USE COPPER CONDUCTORS ONLY");
            var bdg = EA(baseFront + new Vector3(-w * 0.22f, hgt * 0.86f, -0.003f));
            NoCollider(Box("Badge", Vector3.zero, new Vector3(0.13f, 0.035f, 0.003f), PanelArt.Mat(new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.7f), bdg));
            Print(bdg, "COOLRIDGE", new Vector3(0, 0, -0.002f), 0.02f, new Color(0.88f, 0.9f, 0.92f), TextAnchor.MiddleCenter, 0.115f, FontStyle.Bold, null, 0.8f);
            DangerLabel(EA(baseFront + new Vector3(-w * 0.22f, hgt * 0.62f, -0.003f)), Vector3.zero, 0.09f, "WARNING", "Disconnect power before\nremoving this panel.\nMore than one disconnect\nmay be required.");
            ELabel(baseFront + new Vector3(w * 0.22f, hgt * 0.82f + 0.08f, -0.05f), $"MCA {job.Mca:0.0} A  MAX FUSE/BKR {job.Mocp} A");
            var hit = new GameObject("Click air handler");
            hit.transform.SetParent(eq, false); hit.transform.position = P(baseFront + new Vector3(0, hgt / 2f, 0.1f)); hit.transform.rotation = eqR;
            hit.AddComponent<BoxCollider>().size = new Vector3(w, hgt, 0.2f);
            MakeClickable(hit, "device", $"Air handler with a {AhKw()} kW heat kit. Nameplate: MCA {job.Mca:0.0} A, MAX FUSE/BREAKER {job.Mocp} A, 208/240 V 1 phase (put your meter on its disconnect)");
        }

        /// <summary>A horizontal air handler lying along x: return on -x, supply plenum and flex ducts on +x.</summary>
        void HorizontalAirHandler(float y0, float len, float w, float hgt, Material cabinet, Material galv, Material foil, Material label, Material pvc, Material copper, Material foam, bool crawl)
        {
            EB("Cabinet", new Vector3(0, y0 + hgt / 2f, 0), new Vector3(len, hgt, w), cabinet);
            // the service side faces the walkway (-z): door seams, screws, louvers and the nameplate
            AirHandlerFront(new Vector3(0, y0, -w / 2f), len * 0.9f, hgt, label, false);
            // return plenum and filter grille on the -x end, supply plenum on the +x end with round takeoffs
            EB("Return plenum", new Vector3(-len / 2f - 0.15f, y0 + hgt / 2f, 0), new Vector3(0.3f, hgt - 0.02f, w - 0.02f), galv);
            EB("Filter grille", new Vector3(-len / 2f - 0.15f, y0 + hgt / 2f, -w / 2f - 0.003f), new Vector3(0.24f, hgt - 0.1f, 0.006f), PanelArt.Mat(new Color(0.93f, 0.93f, 0.9f), 0f, 0.4f));
            for (int i = 0; i < 8; i++) EB("Grille bar", new Vector3(-len / 2f - 0.15f, y0 + 0.06f + i * (hgt - 0.12f) / 7f, -w / 2f - 0.007f), new Vector3(0.22f, 0.006f, 0.004f), M.SlotDark);
            EB("Supply plenum", new Vector3(len / 2f + 0.25f, y0 + hgt / 2f, 0), new Vector3(0.5f, hgt, w + 0.06f), galv);
            for (int i = 0; i < 3; i++)
            {
                float zz = -w / 2f + 0.1f + i * (w - 0.2f) / 2f;
                var from = new Vector3(len / 2f + 0.5f, y0 + hgt / 2f, zz);
                EC("Takeoff collar", from + new Vector3(0.03f, 0, 0), 0.18f, 0.06f, galv, 'x');
                var to = crawl ? new Vector3(len / 2f + 1.6f, y0 + 0.5f, zz * 2.5f + (i - 1) * 0.4f) : new Vector3(len / 2f + 1.8f, y0 + 0.25f, zz * 3f + (i - 1) * 0.6f);
                ET(new[] { from + new Vector3(0.05f, 0, 0), from + new Vector3(0.5f, crawl ? 0.04f : 0.1f, 0), to }, 0.085f, foil, 0.25f);
            }
            // refrigerant lines and the condensate drain (primary out the coil end, with a trap)
            ET(new[] { new Vector3(len / 2f - 0.1f, y0 + hgt * 0.6f, w / 2f + 0.01f), new Vector3(len / 2f - 0.1f, y0 + hgt * 0.6f, w / 2f + 0.3f), new Vector3(len / 2f - 0.1f, y0 + 0.05f, w / 2f + 0.9f) }, 0.022f, foam, 0.1f);
            ET(new[] { new Vector3(len / 2f - 0.2f, y0 + hgt * 0.55f, w / 2f + 0.01f), new Vector3(len / 2f - 0.2f, y0 + hgt * 0.55f, w / 2f + 0.3f), new Vector3(len / 2f - 0.2f, y0 + 0.04f, w / 2f + 0.9f) }, 0.006f, copper, 0.08f);
            ET(new[] { new Vector3(len / 2f - 0.05f, y0 + 0.05f, -w / 2f), new Vector3(len / 2f - 0.05f, y0 + 0.05f, -w / 2f - 0.1f), new Vector3(len / 2f - 0.05f, y0 - 0.03f, -w / 2f - 0.1f),
                       new Vector3(len / 2f + 0.15f, y0 - 0.03f, -w / 2f - 0.1f), new Vector3(len / 2f + 0.15f, y0 + 0.02f, -w / 2f - 0.1f), new Vector3(len / 2f + 0.9f, y0 + 0.02f, -w / 2f - 0.1f) }, 0.012f, pvc, 0.03f);
            ELabel(new Vector3(0, y0 + hgt + 0.12f, -w / 2f - 0.05f), $"Air handler, {AhKw()} kW heat kit ({job.Location.ToLower()})");
        }

        /// <summary>The air handler's 60 A non-fused disconnect, and the flex whip from it into the unit's electrical box.</summary>
        void AirHandlerDisconnect(Vector3 at, Vector3 unitEntry, Material flex)
        {
            var size = new Vector3(0.15f, 0.22f, 0.09f);
            var box = EquipBox("Air handler disconnect", at, size, new Color(0.6f, 0.61f, 0.6f), "Air handler disconnect (240 V)",
                $"Air handler disconnect: your circuit ends here. Nameplate MCA {job.Mca:0.0} A, MAX {job.Mocp} A (put your meter on it)");
            EB("Pull-out", at + new Vector3(0, -0.02f, -size.z / 2f - 0.006f), new Vector3(0.09f, 0.11f, 0.01f), M.Black);
            LabelPlate(EA(at + new Vector3(0, size.y / 2f - 0.035f, -size.z / 2f - 0.0015f)), Vector3.zero, new Vector2(0.11f, 0.04f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                "SPARKZ", "60 A 240 V AC NON-FUSED", "HVAC DISCONNECT");
            ET(new[] { at + new Vector3(0.02f, -size.y / 2f, 0), at + new Vector3(0.02f, -size.y / 2f - 0.12f, 0), unitEntry + new Vector3(-0.15f, 0, -0.05f), unitEntry }, 0.011f, flex, 0.1f);
            EC("Whip connector", at + new Vector3(0.02f, -size.y / 2f - 0.01f, 0), 0.028f, 0.02f, M.Screw);
            // the new cable coming to it from above
            var jacket = PanelArt.Mat(job.Cable != null && job.Cable.Def.Kind == CableKind.MC ? new Color(0.7f, 0.72f, 0.73f) : new Color(0.1f, 0.1f, 0.1f), job.Cable?.Def.Kind == CableKind.MC ? 0.7f : 0f, 0.35f);
            ET(new[] { at + new Vector3(-0.03f, size.y / 2f, 0), at + new Vector3(-0.03f, size.y / 2f + 0.5f, 0) }, 0.009f, jacket);
        }

        // ================= the tankless water heater =================

        void BuildTankless(bool gas)
        {
            Room util = job.Location == "Utility room" ? rooms.FirstOrDefault(r => r.Use == RoomUse.Utility) : null;
            Vector3 origin; Quaternion facing; int layer;
            if (util != null)
            {
                // on the wall shared with the garage, beside the air handler if the room has one
                var ah = util.T.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Air handler");
                float x = util.X0 + 0.9f;
                if (ah != null && Mathf.Abs(ah.position.z - util.Z1) < 1f) x = ah.position.x + (ah.position.x - util.X0 > 1.4f ? -0.95f : 0.95f);
                x = Mathf.Clamp(x, util.X0 + 0.45f, util.X1 - 0.45f);
                origin = new Vector3(x, FloorY, util.Z1 - WallT);
                facing = Quaternion.LookRotation(Vector3.forward);
                layer = util.Layer;
            }
            else
            {
                // garage: on the back wall between the old tank and the panel
                origin = new Vector3(-1.45f, FloorY, 0.035f);
                facing = Quaternion.identity;
                layer = 0;
            }
            BeginEquip(gas ? "Gas tankless water heater" : "Electric tankless water heater", origin, facing, layer, Level.Main);
            var white = PanelArt.Mat(new Color(0.92f, 0.92f, 0.9f), 0.2f, 0.6f, true);
            var copper = PanelArt.Mat(new Color(0.78f, 0.47f, 0.3f), 0.9f, 0.55f);
            var pvc = PanelArt.Mat(new Color(0.94f, 0.94f, 0.93f), 0f, 0.5f);
            var gasPipe = PanelArt.Mat(new Color(0.18f, 0.18f, 0.19f), 0.6f, 0.4f);
            var yellow = PanelArt.Mat(new Color(0.95f, 0.78f, 0.1f), 0.1f, 0.5f);
            float cw = gas ? 0.36f : 0.32f, ch = gas ? 0.58f : 0.46f, cd = gas ? 0.22f : 0.11f, cy = gas ? 1.45f : 1.4f;
            EB("Cabinet", new Vector3(0, cy, -cd / 2f), new Vector3(cw, ch, cd), white);
            EB("Front bevel", new Vector3(0, cy, -cd - 0.003f), new Vector3(cw - 0.03f, ch - 0.03f, 0.006f), white);
            EB("Display", new Vector3(0, cy + ch * 0.15f, -cd - 0.007f), new Vector3(0.08f, 0.045f, 0.003f), PanelArt.Mat(new Color(0.06f, 0.08f, 0.1f), 0.2f, 0.92f));
            var digits = PanelArt.Mat(new Color(0.2f, 0.6f, 1f), 0f, 0.6f); PanelArt.SetEmission(digits, new Color(0.2f, 0.55f, 1f) * 1.3f);
            PrintGlow(EA(new Vector3(0, cy + ch * 0.15f, -cd - 0.0095f)), "120\u00b0F", Vector3.zero, 0.018f, new Color(0.35f, 0.7f, 1f));
            foreach (float bx in new[] { -0.025f, 0f, 0.025f }) EC("Button", new Vector3(bx, cy + ch * 0.15f - 0.04f, -cd - 0.006f), 0.012f, 0.004f, PanelArt.Mat(new Color(0.75f, 0.75f, 0.75f), 0.3f, 0.6f), 'z');
            EB("Badge", new Vector3(0, cy - ch * 0.32f, -cd - 0.006f), new Vector3(0.12f, 0.026f, 0.002f), PanelArt.Mat(new Color(0.55f, 0.57f, 0.6f), 0.9f, 0.7f));
            Print(EA(new Vector3(0, cy - ch * 0.32f, -cd - 0.0075f)), "FLOWMARK", Vector3.zero, 0.02f, new Color(0.1f, 0.2f, 0.45f), TextAnchor.MiddleCenter, 0.11f, FontStyle.BoldAndItalic, null, 0.8f);
            Print(EA(new Vector3(0, cy - ch * 0.42f, -cd - 0.0035f)), gas ? "CONDENSING  199,000 BTU/h  NATURAL GAS" : $"{(job.MinBreakerAmps >= 60 ? 13 : 11)} kW  240 V  ELECTRIC TANKLESS", Vector3.zero, 0.008f, new Color(0.35f, 0.36f, 0.38f), TextAnchor.MiddleCenter, cw - 0.04f);
            LabelPlate(EA(new Vector3(cw / 2f + 0.0006f, cy - 0.05f, -cd / 2f), Quaternion.Euler(0, -90f, 0)), Vector3.zero, new Vector2(Mathf.Min(0.12f, cd - 0.02f), 0.08f), new Color(0.95f, 0.95f, 0.93f), new Color(0.06f, 0.06f, 0.06f),
                "FLOWMARK", gas ? "120 V  60 Hz  2.5 A" : $"240 V  60 Hz  {(job.MinBreakerAmps >= 60 ? 54.2 : 45.8):0.0} A", gas ? "NATURAL GAS 3.5 IN W.C." : $"BREAKER {job.MinBreakerAmps} A 2-POLE GFCI", "GFCI PROTECTION REQUIRED");
            // water connections underneath: isolation valves (blue cold, red hot) with service ports
            foreach (var (x, col) in new[] { (-0.08f, new Color(0.15f, 0.35f, 0.85f)), (0.08f, new Color(0.85f, 0.15f, 0.12f)) })
            {
                float yb = cy - ch / 2f;
                EC("Water line", new Vector3(x, yb - 0.2f, -cd / 2f), 0.022f, 0.4f, copper);
                EC("Valve body", new Vector3(x, yb - 0.12f, -cd / 2f), 0.034f, 0.06f, PanelArt.Mat(new Color(0.8f, 0.65f, 0.3f), 0.9f, 0.6f));
                EB("Valve handle", new Vector3(x, yb - 0.12f, -cd / 2f - 0.04f), new Vector3(0.012f, 0.012f, 0.05f), PanelArt.Mat(col, 0.1f, 0.5f));
                EC("Service port", new Vector3(x + 0.025f, yb - 0.1f, -cd / 2f), 0.014f, 0.03f, PanelArt.Mat(new Color(0.8f, 0.65f, 0.3f), 0.9f, 0.6f), 'x');
                EC("Water line", new Vector3(x, yb - 0.75f, -cd / 2f), 0.022f, 0.7f, copper);
            }
            if (gas)
            {
                // black iron gas line with a yellow-handled shutoff and a drip leg, two PVC vent pipes out the top
                float yb = cy - ch / 2f;
                ET(new[] { new Vector3(0, yb, -cd / 2f), new Vector3(0, yb - 0.3f, -cd / 2f), new Vector3(0, 0.05f, -cd / 2f) }, 0.014f, gasPipe, 0.02f);
                EB("Gas shutoff handle", new Vector3(0.03f, yb - 0.2f, -cd / 2f), new Vector3(0.06f, 0.012f, 0.014f), yellow);
                EC("Drip leg cap", new Vector3(0, 0.08f, -cd / 2f), 0.034f, 0.03f, gasPipe);
                foreach (float x in new[] { -0.07f, 0.07f })
                {
                    EC("Vent pipe", new Vector3(x, cy + ch / 2f + 0.3f, -cd / 2f), 0.06f, 0.6f, pvc);
                    EC("Vent coupling", new Vector3(x, cy + ch / 2f + 0.05f, -cd / 2f), 0.068f, 0.06f, pvc);
                }
                // the cord down to the dedicated 15 A receptacle you're feeding
                var rcpt = new Vector3(0.28f, 1.0f, -0.0225f);
                var box = EquipBox("Tankless receptacle", rcpt, new Vector3(0.075f, 0.12f, 0.045f), new Color(0.93f, 0.93f, 0.9f),
                    "Tankless receptacle (120 V, 15 A, GFCI)",
                    "Dedicated receptacle for the gas tankless: your circuit ends here (put your meter on it)");
                EB("Slot L", rcpt + new Vector3(-0.008f, 0.012f, -0.0235f), new Vector3(0.003f, 0.012f, 0.002f), M.SlotDark);
                EB("Slot R", rcpt + new Vector3(0.008f, 0.012f, -0.0235f), new Vector3(0.003f, 0.012f, 0.002f), M.SlotDark);
                EB("Ground hole", rcpt + new Vector3(0, -0.006f, -0.0235f), new Vector3(0.006f, 0.006f, 0.002f), M.SlotDark);
                EB("Plug", rcpt + new Vector3(0, 0.003f, -0.034f), new Vector3(0.03f, 0.03f, 0.02f), M.Black);
                ET(new[] { new Vector3(cw / 2f - 0.04f, cy - ch / 2f, -cd / 2f), new Vector3(cw / 2f - 0.04f, cy - ch / 2f - 0.1f, -cd / 2f), rcpt + new Vector3(0, 0.08f, -0.05f), rcpt + new Vector3(0, 0.005f, -0.045f) }, 0.004f, M.Black, 0.05f);
            }
            else
            {
                // electric: its disconnect beside it, and the conduit whip into the bottom of the unit
                var at = new Vector3(0.36f, 1.4f, -0.045f);
                EquipBox("Tankless disconnect", at, new Vector3(0.15f, 0.22f, 0.09f), new Color(0.6f, 0.61f, 0.6f),
                    "Tankless water heater disconnect (240 V)", "Tankless water heater disconnect: your circuit ends here (put your meter on it)");
                EB("Pull-out", at + new Vector3(0, -0.02f, -0.051f), new Vector3(0.09f, 0.11f, 0.01f), M.Black);
                ET(new[] { at + new Vector3(0, -0.11f, 0), at + new Vector3(0, -0.25f, 0), new Vector3(cw / 2f - 0.05f, cy - ch / 2f - 0.12f, -cd / 2f), new Vector3(cw / 2f - 0.05f, cy - ch / 2f, -cd / 2f) }, 0.011f, M.Armor, 0.08f);
            }
            ELabel(new Vector3(0, cy + ch / 2f + 0.06f, -cd - 0.05f), gas ? "Gas tankless water heater" : $"Electric tankless water heater ({(job.Mocp > 0 ? job.Mocp : job.MinBreakerAmps)} A)");
            EndEquip();
        }

        /// <summary>Draws the equipment labels for the level you're on.</summary>
        void DrawEquipLabels()
        {
            foreach (var (pos, text, lv) in eqLabels)
                if (lv == level) WorldLabel(pos, text);
        }
    }
}
