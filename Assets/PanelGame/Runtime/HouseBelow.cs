// Above and below the rancher. The attic: ceiling joists under pink batts, rafters and roof sheathing on a 6/12 gable,
// a plywood walkway, the pull-down ladder from the hallway, bath fans ducted to roof caps, and the lighting cables
// running from the garage wall to each ceiling box. The crawl space: block foundation and piers, a beam under the
// joists, the HVAC trunk with flex runs to the floor registers, drains and water lines, and cables on a running board
// (334.15(C)). Both are dark: a flashlight comes on when you go up or down.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        const float AtticFloorY = HouseCeilY + 0.17f;   // standing on the walkway boards over the joists
        const float CrawlFloorY = FloorY - 1.1f;        // vapor barrier on the dirt
        float RidgeZ => (HZ0 + HZ1) / 2f;                // the ridge runs east-west over the middle of the house
        float HalfSpan => (HZ1 - HZ0) / 2f;
        float RoofRise => HalfSpan * 0.5f;              // 6/12 pitch
        const float JoistTop = HouseCeilY + 0.012f + 0.14f;
        Vector3 AtticHatch = new Vector3(-5.5f, 0f, -7.75f);   // each house sets these (BuildHouse)
        Vector3 CrawlHatch = new Vector3(-0.4f, 0f, -5.2f);

        Transform attic, crawl;
        readonly List<Vector2> registers = new List<Vector2>();
        readonly List<(Vector3 at, string name)> exhaustFans = new List<(Vector3, string)>();

        /// <summary>Height from the attic walkway to the underside of the rafters at z.</summary>
        float AtticHeadroom(float z) => RoofRise * (1f - Mathf.Abs(z - RidgeZ) / HalfSpan) - 0.02f;

        float RoofUnderside(float z) => HouseCeilY + 0.15f + RoofRise * (1f - Mathf.Abs(z - RidgeZ) / HalfSpan);

        void MakeBelowRoots()
        {
            attic = new GameObject("Attic").transform; attic.SetParent(house, false);
            crawl = new GameObject("Crawl space").transform; crawl.SetParent(house, false);
            registers.Clear(); exhaustFans.Clear();
        }

        GameObject A(string name, Vector3 pos, Vector3 size, Material mat, bool keepCollider = false) => HBox(attic, AtticLayer, name, pos, size, mat, keepCollider);
        GameObject Cr(string name, Vector3 pos, Vector3 size, Material mat, bool keepCollider = false) => HBox(crawl, CrawlLayer, name, pos, size, mat, keepCollider);

        // ================= hatches =================

        void AtticHatchBelow(Room hall)
        {
            var h = AtticHatch;
            var panel = HB(hall, "Attic hatch", new Vector3(h.x, HouseCeilY - 0.012f, h.z), new Vector3(1.37f, 0.012f, 0.56f), HMat("hatch", new Color(0.93f, 0.93f, 0.9f), 0f, 0.3f), true);
            foreach (float s in new[] { -1f, 1f })
            {
                HB(hall, "Hatch trim", new Vector3(h.x + s * 0.72f, HouseCeilY - 0.01f, h.z), new Vector3(0.07f, 0.014f, 0.7f), HMat("trim", Color.white));
                HB(hall, "Hatch trim", new Vector3(h.x, HouseCeilY - 0.01f, h.z + s * 0.315f), new Vector3(1.51f, 0.014f, 0.07f), HMat("trim", Color.white));
            }
            Tube(hall.T, hall.Layer, "Pull cord", new Vector3(h.x + 0.5f, HouseCeilY - 0.02f, h.z), new Vector3(h.x + 0.5f, HouseCeilY - 0.6f, h.z), 0.006f, HMat("cord", new Color(0.9f, 0.88f, 0.8f), 0f, 0.2f));
            HC(hall, "Cord handle", new Vector3(h.x + 0.5f, HouseCeilY - 0.63f, h.z), 0.03f, 0.06f, HMat("brass", new Color(0.75f, 0.62f, 0.35f), 0.9f, 0.6f));
            var up = new HouseUse { Name = "Attic ladder" };
            up.Do = () => GoTo(Level.Attic, new Vector3(h.x, 0, h.z - 1.15f), 0f,
                "You pull down the ladder and climb into the attic. Stay on the walkway and the joists: the drywall below won't hold you. Your flashlight is on.");
            MakeClickable(panel, up, "Attic hatch: pull down the ladder and climb up (click or E)");
        }

        void CrawlHatchTop(Room utility)
        {
            var c = CrawlHatch;
            var panel = HB(utility, "Crawl space hatch", new Vector3(c.x, FloorY + 0.004f, c.z), new Vector3(0.6f, 0.012f, 0.8f), HMat("hatch plywood", new Color(0.72f, 0.6f, 0.42f), 0f, 0.25f, PanelArt.Noise, 2f), true);
            HC(utility, "Ring pull", new Vector3(c.x, FloorY + 0.012f, c.z + 0.3f), 0.05f, 0.006f, HMat("brushed nickel", new Color(0.72f, 0.72f, 0.7f), 0.85f, 0.6f));
            var down = new HouseUse { Name = "Crawl space hatch" };
            down.Do = () => GoTo(Level.Crawl, new Vector3(c.x, 0, c.z - 0.8f), 180f,
                "You drop through the hatch into the crawl space. It's tight and dark down here: your flashlight is on. Look up at the light from the hatch to climb out.");
            MakeClickable(panel, down, "Crawl space hatch: go down (click or E)");
        }

        // ================= attic =================

        void BuildAttic()
        {
            var lumber = HMat("lumber", new Color(0.8f, 0.66f, 0.45f), 0f, 0.15f, PanelArt.Noise, 2f);
            var osb = HMat("osb", new Color(0.72f, 0.58f, 0.36f), 0f, 0.1f, PanelArt.Noise, 6f);
            var batts = HMat("batts", new Color(0.93f, 0.68f, 0.68f), 0f, 0.02f, Carpet, 6f);
            var ply = HMat("plywood", new Color(0.78f, 0.66f, 0.47f), 0f, 0.2f, PanelArt.Noise, 3f);
            float w = HX1 - HX0, cx = (HX0 + HX1) / 2f, d = HZ1 - HZ0, cz = (HZ0 + HZ1) / 2f;

            // ceiling joists (2x6 at 16 in on center) with batts between them
            for (float x = HX0 + 0.2f; x < HX1; x += 0.406f)
                A("Ceiling joist", new Vector3(x, JoistTop - 0.07f, cz), new Vector3(0.038f, 0.14f, d), lumber);
            A("Insulation", new Vector3(cx, HouseCeilY + 0.012f + 0.06f, cz), new Vector3(w, 0.12f, d), batts);
            // walkway from the hatch to the ridge and along it
            A("Walkway", new Vector3(cx, JoistTop + 0.009f, RidgeZ), new Vector3(w - 0.8f, 0.018f, 0.6f), ply);
            A("Walkway", new Vector3(AtticHatch.x + 0.95f, JoistTop + 0.009f, (RidgeZ + AtticHatch.z) / 2f), new Vector3(0.5f, 0.018f, 1.3f), ply);

            // rafters (2x8 at 24 in on center) and roof sheathing on both slopes
            float L = Mathf.Sqrt(25f + RoofRise * RoofRise);
            foreach (float eave in new[] { HZ1, HZ0 })
            {
                var lo = new Vector3(0, HouseCeilY + 0.15f, eave);
                var hi = new Vector3(0, HouseCeilY + 0.15f + RoofRise, RidgeZ);
                var rot = Quaternion.LookRotation((hi - lo).normalized, Vector3.up);
                var up = rot * Vector3.up;
                var mid = (lo + hi) / 2f;
                for (float x = HX0 + 0.1f; x < HX1; x += 0.61f)
                {
                    var r = A("Rafter", new Vector3(x, mid.y, mid.z) + up * 0.09f, new Vector3(0.038f, 0.18f, L), lumber);
                    r.transform.localRotation = rot;
                }
                var sheath = A("Roof sheathing", new Vector3(cx, mid.y, mid.z) + up * 0.186f, new Vector3(w + 0.4f, 0.012f, L + 0.2f), osb);
                sheath.transform.localRotation = rot;
            }
            A("Ridge board", new Vector3(cx, HouseCeilY + 0.15f + RoofRise + 0.1f, RidgeZ), new Vector3(w, 0.24f, 0.038f), lumber);

            // gable end walls with a louvered vent letting in daylight
            foreach (float gx in new[] { HX0, HX1 })
            {
                GableTriangle(gx, osb);
                var vent = A("Gable vent", new Vector3(gx + (gx < 0 ? 0.02f : -0.02f), HouseCeilY + 0.15f + 1.6f, RidgeZ), new Vector3(0.02f, 0.45f, 0.6f), DaylightMat);
                for (int i = 0; i < 6; i++)
                    A("Louver", new Vector3(vent.transform.localPosition.x + (gx < 0 ? 0.012f : -0.012f), HouseCeilY + 0.15f + 1.42f + i * 0.07f, RidgeZ), new Vector3(0.012f, 0.025f, 0.6f), lumber);
            }

            // the hatch from above: a framed opening with the folded ladder on the panel
            var h = AtticHatch;
            foreach (float s in new[] { -1f, 1f })
            {
                A("Hatch dam", new Vector3(h.x + s * 0.7f, JoistTop + 0.06f, h.z), new Vector3(0.038f, 0.2f, 0.62f), lumber);
                A("Hatch dam", new Vector3(h.x, JoistTop + 0.06f, h.z + s * 0.3f), new Vector3(1.44f, 0.2f, 0.038f), lumber);
            }
            var top = A("Hatch panel", new Vector3(h.x, JoistTop + 0.006f, h.z), new Vector3(1.36f, 0.012f, 0.55f), ply, true);
            foreach (float s in new[] { -1f, 1f })
                A("Ladder rail", new Vector3(h.x, JoistTop + 0.027f, h.z + s * 0.2f), new Vector3(1.3f, 0.03f, 0.06f), lumber);
            var downUse = new HouseUse { Name = "Attic ladder" };
            downUse.Do = () => GoTo(Level.Main, new Vector3(h.x + 0.6f, 0, h.z), 0f, "You climb down the attic ladder into the hallway and fold it back up.");
            MakeClickable(top, downUse, "Attic ladder: climb down (click or E)");
            var hs = solids[Level.Attic];
            hs.Add(Rect.MinMaxRect(h.x - 0.72f, h.z - 0.32f, h.x + 0.72f, h.z + 0.32f));
            hs.Add(Rect.MinMaxRect(HX0 - 1f, HZ0, HX0 + 0.3f, HZ1));
            hs.Add(Rect.MinMaxRect(HX1 - 0.3f, HZ0, HX1 + 1f, HZ1));
            hs.Add(Rect.MinMaxRect(HX0, HZ0 - 1f, HX1, RidgeZ - 3.8f));
            hs.Add(Rect.MinMaxRect(HX0, RidgeZ + 3.8f, HX1, HZ1 + 1f));

            // a bare bulb on a rafter by the hatch, on a pull chain
            var bulbAt = new Vector3(h.x + 0.4f, RoofUnderside(RidgeZ + 0.6f) - 0.12f, RidgeZ + 0.6f);
            A("Lampholder", bulbAt + new Vector3(0, 0.05f, 0), new Vector3(0.1f, 0.06f, 0.1f), HMat("porcelain", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f));
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Attic bulb"; bulb.layer = AtticLayer; bulb.transform.SetParent(attic, false);
            bulb.transform.position = bulbAt - new Vector3(0, 0.03f, 0);
            bulb.transform.localScale = Vector3.one * 0.07f;
            var glow = PanelArt.Mat(new Color(1f, 0.95f, 0.8f)); PanelArt.SetEmission(glow, new Color(1f, 0.92f, 0.75f) * 2f);
            bulb.GetComponent<Renderer>().sharedMaterial = glow;
            NoCollider(bulb);
            var l = new GameObject("Attic bulb light").AddComponent<Light>();
            l.transform.SetParent(attic, false);
            l.transform.position = bulbAt - new Vector3(0, 0.1f, 0);
            l.type = LightType.Point; l.range = 7f; l.intensity = 0.9f; l.color = new Color(1f, 0.9f, 0.75f);
            l.cullingMask = 1 << AtticLayer; l.shadows = LightShadows.None;

            // lighting cables: from the garage wall to a ceiling box over each room's light
            var white = HMat("nm 14/2", new Color(0.93f, 0.93f, 0.9f), 0f, 0.3f);
            var yellow = HMat("nm 12/2", new Color(0.92f, 0.78f, 0.2f), 0f, 0.3f);
            var boxBlue = HMat("blue box", new Color(0.15f, 0.3f, 0.7f), 0f, 0.4f);
            float y = JoistTop + 0.008f;
            int i2 = 0;
            foreach (var r in rooms)
            foreach (var lt in r.Lights)
            {
                var p = lt.transform.position;
                float run = 0.3f + i2 * 0.035f;
                var mat = i2 % 3 == 2 ? yellow : white;
                Tube(attic, AtticLayer, "Cable", new Vector3(run, y, HZ1 - 0.1f), new Vector3(run, y, p.z), 0.012f, mat);
                Tube(attic, AtticLayer, "Cable", new Vector3(run, y, p.z), new Vector3(p.x, y, p.z), 0.012f, mat);
                HCyl(attic, AtticLayer, "Ceiling box", new Vector3(p.x, HouseCeilY + 0.11f, p.z), 0.1f, 0.08f, boxBlue);
                i2++;
            }
            foreach (var (at, name) in exhaustFans)
            {
                float run = 0.3f + i2 * 0.035f;
                Tube(attic, AtticLayer, "Cable", new Vector3(run, y, HZ1 - 0.1f), new Vector3(run, y, at.z), 0.012f, white);
                Tube(attic, AtticLayer, "Cable", new Vector3(run, y, at.z), new Vector3(at.x, y, at.z), 0.012f, white);
                i2++;
            }
        }

        void ExhaustFanAbove(Room r, float x, float z)
        {
            exhaustFans.Add((new Vector3(x, 0, z), r.Name));
            var galv = HMat("galvanized", new Color(0.68f, 0.7f, 0.7f), 0.75f, 0.45f, PanelArt.Noise, 2f);
            A("Fan housing", new Vector3(x, HouseCeilY + 0.012f + 0.1f, z), new Vector3(0.26f, 0.2f, 0.26f), galv);
            // foil flex duct up to a roof cap: bath fans vent outdoors, never into the attic
            var from = new Vector3(x + 0.13f, HouseCeilY + 0.14f, z);
            float zc = z < RidgeZ ? z + 0.8f : z - 0.8f;
            var to = new Vector3(x + 0.6f, RoofUnderside(zc) + 0.05f, zc);
            Tube(attic, AtticLayer, "Flex duct", from, to, 0.1f, galvFoil);
            A("Roof cap", to + new Vector3(0, 0.12f, 0), new Vector3(0.2f, 0.06f, 0.2f), HMat("black", new Color(0.05f, 0.05f, 0.05f), 0f, 0.5f));
        }

        void GableTriangle(float x, Material mat)
        {
            var go = new GameObject("Gable end");
            go.layer = AtticLayer;
            go.transform.SetParent(attic, false);
            float y0 = HouseCeilY, y1 = HouseCeilY + 0.15f + RoofRise + 0.2f;
            var v = new[] { new Vector3(x, y0, HZ1), new Vector3(x, y0, HZ0), new Vector3(x, y1, RidgeZ) };
            var mesh = new Mesh { name = "Gable" };
            mesh.vertices = new[] { v[0], v[1], v[2], v[0], v[1], v[2] };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(4, 0), new Vector2(2, 1), new Vector2(0, 0), new Vector2(4, 0), new Vector2(2, 1) };
            mesh.triangles = new[] { 0, 1, 2, 5, 4, 3 };
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        Material DaylightMat
        {
            get
            {
                if (houseMats.TryGetValue("daylight", out var m)) return m;
                m = HMat("daylight", new Color(0.8f, 0.85f, 0.9f), 0f, 0.3f);
                PanelArt.SetEmission(m, new Color(0.75f, 0.82f, 0.95f) * 1.4f);
                return m;
            }
        }

        // ================= crawl space =================

        void BuildCrawlSpace()
        {
            var lumber = HMat("lumber", new Color(0.8f, 0.66f, 0.45f), 0f, 0.15f, PanelArt.Noise, 2f);
            var osb = HMat("osb", new Color(0.72f, 0.58f, 0.36f), 0f, 0.1f, PanelArt.Noise, 6f);
            var plastic = HMat("vapor barrier", new Color(0.06f, 0.06f, 0.07f), 0f, 0.7f, PanelArt.Noise, 4f);
            var block = HMat("cmu", new Color(0.6f, 0.6f, 0.58f), 0f, 0.1f);
            var galv = HMat("galvanized", new Color(0.68f, 0.7f, 0.7f), 0.75f, 0.45f, PanelArt.Noise, 2f);
            float w = HX1 - HX0, cx = (HX0 + HX1) / 2f, d = HZ1 - HZ0, cz = (HZ0 + HZ1) / 2f;
            float wallH = FloorY - 0.04f - CrawlFloorY, wallY = CrawlFloorY + wallH / 2f;
            float joistBottom = FloorY - 0.038f - 0.235f, beamBottom = joistBottom - 0.235f;

            Cr("Vapor barrier", new Vector3(cx, CrawlFloorY - 0.01f, cz), new Vector3(w, 0.02f, d), plastic);
            Cr("Subfloor", new Vector3(cx, FloorY - 0.029f, cz), new Vector3(w, 0.018f, d), osb);
            // block foundation, its texture scaled so the 8x16 in blocks come out the right size on every wall
            foreach (var (pos, size, uv) in new[]
            {
                (new Vector3(cx, wallY, HZ1 + 0.1f), new Vector3(w + 0.4f, wallH, 0.2f), new Vector2(w / 1.6f, wallH / 0.8f)),
                (new Vector3(cx, wallY, HZ0 - 0.1f), new Vector3(w + 0.4f, wallH, 0.2f), new Vector2(w / 1.6f, wallH / 0.8f)),
                (new Vector3(HX0 - 0.1f, wallY, cz), new Vector3(0.2f, wallH, d), new Vector2(d / 1.6f, wallH / 0.8f)),
                (new Vector3(HX1 + 0.1f, wallY, cz), new Vector3(0.2f, wallH, d), new Vector2(d / 1.6f, wallH / 0.8f)),
            })
            {
                var m = new Material(block) { mainTexture = Tile, mainTextureScale = uv };
                houseMats["foundation " + houseMats.Count] = m;   // freed with the house
                Cr("Foundation wall", pos, size, m);
            }
            // floor joists (2x10 at 16 in) on a beam of three 2x10s, on block piers
            for (float x = HX0 + 0.2f; x < HX1; x += 0.406f)
                Cr("Floor joist", new Vector3(x, FloorY - 0.038f - 0.1175f, cz), new Vector3(0.038f, 0.235f, d), lumber);
            Cr("Beam", new Vector3(cx, joistBottom - 0.1175f, RidgeZ), new Vector3(w, 0.235f, 0.114f), lumber);
            var pier = new Material(block) { mainTexture = Tile, mainTextureScale = new Vector2(0.25f, (beamBottom - CrawlFloorY) / 0.8f) };
            houseMats["pier " + houseMats.Count] = pier;
            for (float x = HX0 + 0.6f; x < HX1 - 0.3f; x += 2.4f)
            {
                Cr("Pier", new Vector3(x, (CrawlFloorY + beamBottom) / 2f, RidgeZ), new Vector3(0.4f, beamBottom - CrawlFloorY, 0.4f), pier);
                solids[Level.Crawl].Add(Rect.MinMaxRect(x - 0.2f, RidgeZ - 0.2f, x + 0.2f, RidgeZ + 0.2f));
            }
            var cs = solids[Level.Crawl];
            cs.Add(Rect.MinMaxRect(HX0 - 1f, HZ0, HX0 + 0.05f, HZ1));
            cs.Add(Rect.MinMaxRect(HX1 - 0.05f, HZ0, HX1 + 1f, HZ1));
            cs.Add(Rect.MinMaxRect(HX0, HZ0 - 1f, HX1, HZ0 + 0.05f));
            cs.Add(Rect.MinMaxRect(HX0, HZ1 - 0.05f, HX1, HZ1 + 1f));

            // HVAC: supply trunk under the hallway side with flex runs to every floor register
            float trunkZ = -6.6f, trunkY = joistBottom - 0.125f;
            Cr("Supply trunk", new Vector3(2.5f, trunkY, trunkZ), new Vector3(17f, 0.25f, 0.5f), galv);
            Cr("Trunk drop", new Vector3(-2.62f, trunkY + 0.1f, (trunkZ - 4.48f) / 2f), new Vector3(0.45f, 0.3f, Mathf.Abs(trunkZ + 4.48f) + 0.5f), galv);
            foreach (var reg in registers)
            {
                var boot = new Vector3(reg.x, FloorY - 0.12f, reg.y);
                Cr("Register boot", boot, new Vector3(0.3f, 0.2f, 0.14f), galv);
                var tap = new Vector3(Mathf.Clamp(reg.x, -5.9f, 10.9f), trunkY, trunkZ + (reg.y < trunkZ ? -0.25f : 0.25f));
                Tube(crawl, CrawlLayer, "Flex duct", tap, boot - new Vector3(0, 0.08f, 0), 0.16f, galvFoil);
            }

            // drains (white PVC) and water lines (red and blue PEX)
            var pvc = HMat("pvc", new Color(0.93f, 0.93f, 0.92f), 0f, 0.5f);
            float drainY = beamBottom - 0.12f;
            Tube(crawl, CrawlLayer, "Main drain", new Vector3(0.05f, drainY + 0.08f, -4.6f), new Vector3(0.05f, drainY - 0.05f, HZ0 + 0.05f), 0.1f, pvc);
            Tube(crawl, CrawlLayer, "Kitchen drain", new Vector3(6.2f, drainY + 0.12f, -4.6f), new Vector3(0.05f, drainY + 0.08f, -4.6f), 0.05f, pvc);
            foreach (var (x, z) in new[] { (6.2f, -4.6f), (0.75f, -5.35f), (0.25f, -9.5f), (0.25f, -12.6f), (-1.66f, -9.35f), (-0.4f, -11.4f) })
                Tube(crawl, CrawlLayer, "Drain riser", new Vector3(x, FloorY - 0.04f, z), new Vector3(x, drainY + 0.1f, z), x == 0.25f ? 0.1f : 0.05f, pvc);
            var red = HMat("pex red", new Color(0.75f, 0.12f, 0.1f), 0f, 0.5f);
            var blue = HMat("pex blue", new Color(0.12f, 0.3f, 0.75f), 0f, 0.5f);
            foreach (var (mat, off) in new[] { (red, 0f), (blue, 0.05f) })
            {
                float py = joistBottom - 0.02f;
                Tube(crawl, CrawlLayer, "PEX", new Vector3(-2.5f, py, -4.3f - off), new Vector3(6.2f, py, -4.3f - off), 0.02f, mat);
                Tube(crawl, CrawlLayer, "PEX", new Vector3(0.4f + off, py, -4.3f), new Vector3(0.4f + off, py, -12.6f), 0.02f, mat);
            }

            // branch circuit cables: on a running board across the joists, and stapled along joist sides
            var white = HMat("nm 14/2", new Color(0.93f, 0.93f, 0.9f), 0f, 0.3f);
            var yellow = HMat("nm 12/2", new Color(0.92f, 0.78f, 0.2f), 0f, 0.3f);
            Cr("Running board", new Vector3(cx, joistBottom - 0.01f, -8.0f), new Vector3(w - 0.5f, 0.019f, 0.089f), lumber);
            for (int i = 0; i < 3; i++)
                Tube(crawl, CrawlLayer, "Cable", new Vector3(HX0 + 0.3f, joistBottom - 0.026f, -8.03f + i * 0.03f), new Vector3(HX1 - 0.3f, joistBottom - 0.026f, -8.03f + i * 0.03f), 0.012f, i == 1 ? yellow : white);
            foreach (float x in new[] { -4.2f + 0.02f, 2.23f + 0.02f, 9.54f + 0.02f })
                Tube(crawl, CrawlLayer, "Cable", new Vector3(x + 0.019f, FloorY - 0.09f, HZ1 - 0.2f), new Vector3(x + 0.019f, FloorY - 0.09f, HZ0 + 0.3f), 0.012f, white);

            // daylight through the foundation vents, and the hatch opening above you
            foreach (float x in new[] { -5f, -1f, 3f, 7f, 11f })
                Cr("Foundation vent", new Vector3(x, FloorY - 0.2f, HZ0 + 0.005f), new Vector3(0.4f, 0.2f, 0.01f), DaylightMat);
            foreach (float x in new[] { -5.5f, 5f, 9f })
                Cr("Foundation vent", new Vector3(x, FloorY - 0.2f, HZ1 - 0.005f), new Vector3(0.4f, 0.2f, 0.01f), DaylightMat);
            var c = CrawlHatch;
            var opening = Cr("Hatch opening", new Vector3(c.x, FloorY - 0.04f, c.z), new Vector3(0.6f, 0.006f, 0.8f), DaylightMat, true);
            opening.GetComponent<BoxCollider>().size = new Vector3(1f, 60f, 1f);   // easy to aim at from below
            var outUse = new HouseUse { Name = "Crawl space hatch" };
            outUse.Do = () => GoTo(Level.Main, new Vector3(c.x, 0, c.z - 0.9f), 180f, "You climb out of the crawl space into the utility room.");
            MakeClickable(opening, outUse, "Hatch: climb out (click or E)");
            var hl = new GameObject("Hatch light").AddComponent<Light>();
            hl.transform.SetParent(crawl, false);
            hl.transform.position = new Vector3(c.x, FloorY - 0.25f, c.z);
            hl.type = LightType.Point; hl.range = 3f; hl.intensity = 0.8f; hl.color = new Color(1f, 0.95f, 0.85f);
            hl.cullingMask = 1 << CrawlLayer; hl.shadows = LightShadows.None;
        }
    }
}
