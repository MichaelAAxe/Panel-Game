// The garage around the panel: concrete floor with control joints and an oil stain, drywall walls and ceiling,
// LED shop lights, a sectional garage door with its tracks and opener, a workbench with a pegboard, a steel shelf of
// storage totes, a water heater and the owner's car. Everything is built from primitives. The only things you can use are
// the two receptacles on the garage circuit (a GFCI at the bench and a duplex on the panel wall); the shop lights run on
// that circuit too, so they dim or go out with it.
using UnityEngine;
using UnityEngine.Rendering;

namespace PanelGame
{
    public sealed partial class GameController
    {
        const float CeilingY = FloorY + 2.75f;
        const float RoomHalfW = 3f, FrontZ = -4f;
        Transform garage;

        GameObject G(string name, Vector3 pos, Vector3 size, Material mat, bool shell = false, float round = -1f)
        {
            var go = Box(name, pos, size, mat, garage);
            NoCollider(go);
            // v1.5: soft edges on everything but the room's shell (walls, floor and ceiling meet square)
            if (!shell && (round > 0f || Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 2.5f)) Rounded.Soften(go, round);
            // the room shell must not block the shop light's shadows from reaching the panel
            if (shell) go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        GameObject Cyl(string name, Vector3 pos, float dia, float height, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(garage, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(dia, height / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            NoCollider(go);
            return go;
        }

        void BuildGarage()
        {
            garage = new GameObject("Garage").transform;
            garage.SetParent(root, false);
            float roomD = 0.062f - FrontZ, midZ = (0.062f + FrontZ) / 2f, wallH = CeilingY - FloorY, wallY = FloorY + wallH / 2f;

            // ---- shell ----
            var concrete = Surfaces.Dress(PanelArt.Mat(new Color(0.64f, 0.63f, 0.6f), 0f, 0.22f), Surface.Concrete, 1.6f);
            var drywall = Surfaces.Dress(PanelArt.Mat(new Color(0.86f, 0.85f, 0.82f), 0f, 0.08f), Surface.Drywall, 1.2f);
            var dark = PanelArt.Mat(new Color(0.18f, 0.18f, 0.18f), 0f, 0.3f);
            G("Floor", new Vector3(0, FloorY - 0.01f, midZ), new Vector3(RoomHalfW * 2, 0.02f, roomD), concrete, true);
            foreach (float z in new[] { -1.35f, -2.7f })   // saw-cut control joints
                G("Control joint", new Vector3(0, FloorY + 0.0005f, z), new Vector3(RoomHalfW * 2, 0.001f, 0.006f), dark, true);
            G("Control joint", new Vector3(0.3f, FloorY + 0.0005f, midZ), new Vector3(0.006f, 0.001f, roomD), dark, true);
            var stain = Cyl("Oil stain", new Vector3(-0.9f, FloorY + 0.0008f, -2.95f), 0.7f, 0.001f, PanelArt.Mat(new Color(0.2f, 0.19f, 0.18f), 0f, 0.7f));
            stain.transform.localScale = new Vector3(0.9f, 0.0005f, 0.55f);
            // left wall, around the garage door opening (open: you walk out to your van in the driveway)
            float d0 = DoorZ - DoorW / 2f, d1 = DoorZ + DoorW / 2f;
            G("Left wall", new Vector3(-RoomHalfW, wallY, (FrontZ + d0) / 2f), new Vector3(0.012f, wallH, d0 - FrontZ), drywall, true);
            G("Left wall", new Vector3(-RoomHalfW, wallY, (d1 + 0.062f) / 2f), new Vector3(0.012f, wallH, 0.062f - d1), drywall, true);
            G("Door header", new Vector3(-RoomHalfW, FloorY + (DoorH + wallH) / 2f, DoorZ), new Vector3(0.012f, wallH - DoorH, DoorW), drywall, true);
            // jambs: the opening goes through the wall's thickness to the siding outside
            var jamb = PanelArt.Mat(new Color(0.95f, 0.95f, 0.93f), 0f, 0.4f);
            foreach (float z in new[] { d0 - 0.01f, d1 + 0.01f })
                G("Door jamb", new Vector3(-RoomHalfW - 0.15f, FloorY + DoorH / 2f, z), new Vector3(0.3f, DoorH, 0.02f), jamb, true);
            G("Head jamb", new Vector3(-RoomHalfW - 0.15f, FloorY + DoorH + 0.01f, DoorZ), new Vector3(0.3f, 0.02f, DoorW + 0.04f), jamb, true);
            G("Right wall", new Vector3(RoomHalfW, wallY, midZ), new Vector3(0.012f, wallH, roomD), drywall, true);
            // front wall, with the open doorway into the house's laundry room
            G("Front wall", new Vector3((-RoomHalfW + 1.45f) / 2f, wallY, FrontZ), new Vector3(1.45f + RoomHalfW, wallH, 0.012f), drywall, true);
            G("Front wall", new Vector3((2.35f + RoomHalfW) / 2f, wallY, FrontZ), new Vector3(RoomHalfW - 2.35f, wallH, 0.012f), drywall, true);
            G("Front wall", new Vector3(1.9f, FloorY + 2.04f + (wallH - 2.04f) / 2f, FrontZ), new Vector3(0.9f, wallH - 2.04f, 0.012f), drywall, true);
            G("Ceiling", new Vector3(0, CeilingY + 0.006f, midZ), new Vector3(RoomHalfW * 2, 0.012f, roomD), drywall, true);
            // base trim along the side walls (the left one stops at the door opening)
            var baseMat = PanelArt.Mat(new Color(0.75f, 0.74f, 0.7f), 0f, 0.3f);
            G("Base", new Vector3(RoomHalfW - 0.05f, FloorY + 0.05f, midZ), new Vector3(0.02f, 0.1f, roomD), baseMat, true);
            G("Base", new Vector3(-RoomHalfW + 0.05f, FloorY + 0.05f, (FrontZ + d0) / 2f), new Vector3(0.02f, 0.1f, d0 - FrontZ), baseMat, true);
            G("Base", new Vector3(-RoomHalfW + 0.05f, FloorY + 0.05f, (d1 + 0.062f) / 2f), new Vector3(0.02f, 0.1f, 0.062f - d1), baseMat, true);

            BuildShopLights();
            BuildGarageDoor();
            BuildWorkbench();
            BuildGarageReceptacles();
            BuildShelves();
            BuildWaterHeater();
            BuildCar();

            // man door to the house on the front wall, with a light switch beside it
            var doorMat = PanelArt.Mat(new Color(0.9f, 0.89f, 0.86f), 0f, 0.45f);
            var casing = PanelArt.Mat(new Color(0.95f, 0.95f, 0.93f), 0f, 0.4f);
            foreach (float x in new[] { 1.415f, 2.385f })
                G("Door casing", new Vector3(x, FloorY + 1.06f, FrontZ + 0.012f), new Vector3(0.07f, 2.12f, 0.012f), casing);
            G("Door casing", new Vector3(1.9f, FloorY + 2.085f, FrontZ + 0.012f), new Vector3(1.04f, 0.07f, 0.012f), casing);
            G("Threshold", new Vector3(1.9f, FloorY + 0.01f, FrontZ - 0.03f), new Vector3(0.9f, 0.02f, 0.08f), PanelArt.Mat(new Color(0.55f, 0.5f, 0.42f), 0.6f, 0.5f));
            G("Switch plate", new Vector3(1.25f, FloorY + 1.2f, FrontZ + 0.01f), new Vector3(0.07f, 0.115f, 0.006f), doorMat);

            // a trash can and a broom in the corner by the shelves
            // v1.15: a scanned galvanized can, its lid leaning against it on the room side, when it's in the project
            if (ModelLib.Spawn(garage, 0, "metal_trash_can", new Vector3(2.75f, FloorY, -0.36f), 90f, new Vector3(0f, 0.8f, 0f)) == null)
                Cyl("Trash can", new Vector3(2.75f, FloorY + 0.45f, -0.3f), 0.5f, 0.9f, PanelArt.Mat(new Color(0.12f, 0.25f, 0.15f), 0f, 0.35f));
            var broom = G("Broom handle", new Vector3(-2.88f, FloorY + 0.7f, -0.25f), new Vector3(0.025f, 1.4f, 0.025f), PanelArt.Mat(new Color(0.55f, 0.4f, 0.25f), 0f, 0.4f));
            broom.transform.localRotation = Quaternion.Euler(0, 0, -8f);
            G("Broom head", new Vector3(-2.79f, FloorY + 0.06f, -0.25f), new Vector3(0.08f, 0.12f, 0.35f), PanelArt.Mat(new Color(0.52f, 0.2f, 0.12f), 0f, 0.2f, true, 4f));
        }

        void BuildShopLights()
        {
            var housing = PanelArt.Mat(new Color(0.92f, 0.92f, 0.92f), 0.2f, 0.5f);
            var lens = PanelArt.Mat(new Color(1f, 1f, 0.98f), 0f, 0.9f);
            PanelArt.SetEmission(lens, GarageLensGlow);
            garageLights.Clear();
            garageLens = lens;
            foreach (float z in new[] { -0.9f, -2.6f })
            {
                G("Shop light", new Vector3(0.3f, CeilingY - 0.03f, z), new Vector3(1.22f, 0.05f, 0.16f), housing);
                G("Shop light lens", new Vector3(0.3f, CeilingY - 0.056f, z), new Vector3(1.18f, 0.004f, 0.12f), lens);
                var l = new GameObject("Shop light glow").AddComponent<Light>();
                l.transform.SetParent(garage, false);
                l.transform.localPosition = new Vector3(0.3f, CeilingY - 0.15f, z);
                l.type = LightType.Point;
                l.range = 4.5f;
                l.intensity = GarageLightIntensity;
                l.color = new Color(1f, 0.97f, 0.9f);
                l.shadows = LightShadows.None;
                l.cullingMask = ~(HouseLayers | AdditionMask);
                garageLights.Add(l);
            }
        }

        /// <summary>The garage circuit's receptacles: a GFCI above the end of the workbench (it protects everything after it)
        /// and a plain duplex low on the panel wall, downstream of it.</summary>
        void BuildGarageReceptacles()
        {
            var white = PanelArt.Mat(new Color(0.95f, 0.95f, 0.93f), 0f, 0.55f);
            var slotMat = PanelArt.Mat(new Color(0.1f, 0.1f, 0.1f), 0f, 0.2f);
            {
                // GFCI on the right wall, facing into the garage (-x)
                float wx = RoomHalfW - 0.006f, y = FloorY + 1.1f, z = -0.9f;
                var plate = Box("Garage GFCI plate", new Vector3(wx - 0.003f, y, z), new Vector3(0.006f, 0.115f, 0.07f), white, garage);
                MakeClickable(plate, new ReceptacleRef { Room = "Garage", Index = 0, Gfci = true }, "GFCI receptacle");
                G("GFCI face", new Vector3(wx - 0.008f, y, z), new Vector3(0.004f, 0.067f, 0.034f), white);
                foreach (float dy in new[] { -0.022f, 0.022f })
                foreach (float dz in new[] { -0.006f, 0.006f })
                    G("Slot", new Vector3(wx - 0.0105f, y + dy, z + dz), new Vector3(0.001f, 0.008f, 0.0025f), slotMat);
                G("Test button", new Vector3(wx - 0.011f, y + 0.004f, z), new Vector3(0.002f, 0.006f, 0.012f), PanelArt.Mat(new Color(0.12f, 0.12f, 0.12f), 0f, 0.5f));
                G("Reset button", new Vector3(wx - 0.011f, y - 0.005f, z), new Vector3(0.002f, 0.006f, 0.012f), white);
            }
            {
                // duplex on the panel wall, left of the panel, facing the room (-z)
                float wz = 0.056f, x = -1.0f, y = FloorY + 0.45f;
                var plate = Box("Garage receptacle plate", new Vector3(x, y, wz - 0.003f), new Vector3(0.07f, 0.115f, 0.006f), white, garage);
                MakeClickable(plate, new ReceptacleRef { Room = "Garage", Index = 0 }, "Receptacle");
                foreach (float dy in new[] { -0.019f, 0.019f })
                {
                    G("Outlet face", new Vector3(x, y + dy, wz - 0.008f), new Vector3(0.035f, 0.03f, 0.004f), white);
                    foreach (float dx in new[] { -0.006f, 0.006f })
                        G("Slot", new Vector3(x + dx, y + dy + 0.003f, wz - 0.0105f), new Vector3(0.0025f, 0.008f, 0.001f), slotMat);
                }
            }
        }

        // 9 ft wide, 7 ft tall sectional door in the left wall
        const float DoorZ = -2.1f, DoorW = 2.75f, DoorH = 2.13f;

        void BuildGarageDoor()
        {
            // the door is rolled up: its four sections lie flat under the ceiling on the horizontal tracks, raised panels
            // (the outside face) facing down
            var white = PanelArt.Mat(new Color(0.93f, 0.93f, 0.91f), 0.1f, 0.45f);
            var shade = PanelArt.Mat(new Color(0.83f, 0.83f, 0.8f), 0.1f, 0.4f);
            var steel = PanelArt.Mat(new Color(0.55f, 0.56f, 0.58f), 0.8f, 0.45f);
            const float zc = DoorZ, w = DoorW, h = DoorH;
            float x = -RoomHalfW + 0.02f;
            float doorY = FloorY + h + 0.19f;
            for (int s = 0; s < 4; s++)
            {
                float sx = x + 0.1f + h / 8f + s * h / 4f;
                G("Door section", new Vector3(sx, doorY, zc), new Vector3(h / 4f - 0.006f, 0.03f, w), white);
                for (int p = 0; p < 4; p++)
                    G("Raised panel", new Vector3(sx, doorY - 0.018f, zc - w / 2f + w / 8f + p * w / 4f), new Vector3(h / 4f * 0.62f, 0.008f, w / 4f * 0.82f), shade);
            }
            G("Bottom seal", new Vector3(x + 0.1f, doorY, zc), new Vector3(0.02f, 0.05f, w), PanelArt.Mat(new Color(0.2f, 0.2f, 0.2f), 0f, 0.3f));
            G("Door handle", new Vector3(x + 0.2f, doorY + 0.03f, zc), new Vector3(0.15f, 0.03f, 0.03f), steel);
            G("Weather seal", new Vector3(x - 0.01f, FloorY + h + 0.03f, zc), new Vector3(0.02f, 0.06f, w + 0.12f), PanelArt.Mat(new Color(0.2f, 0.2f, 0.2f), 0f, 0.3f));
            // tracks up each side, curving into horizontal tracks under the ceiling
            foreach (float side in new[] { -1f, 1f })
            {
                float tz = zc + side * (w / 2f + 0.04f);
                G("Vertical track", new Vector3(x + 0.05f, FloorY + h / 2f + 0.1f, tz), new Vector3(0.04f, h + 0.2f, 0.03f), steel);
                G("Horizontal track", new Vector3(x + 1.55f, FloorY + h + 0.22f, tz), new Vector3(3.0f, 0.04f, 0.03f), steel);
            }
            // opener: rail from above the door to a motor unit hanging from the ceiling
            G("Opener rail", new Vector3(x + 1.6f, CeilingY - 0.28f, zc), new Vector3(3.1f, 0.03f, 0.04f), steel);
            G("Opener", new Vector3(x + 3.2f, CeilingY - 0.33f, zc), new Vector3(0.45f, 0.18f, 0.3f), PanelArt.Mat(new Color(0.85f, 0.85f, 0.83f), 0f, 0.5f));
            G("Opener hanger", new Vector3(x + 3.2f, CeilingY - 0.12f, zc), new Vector3(0.03f, 0.24f, 0.03f), steel);
            G("Opener arm", new Vector3(x + 0.35f, (doorY + CeilingY - 0.28f) / 2f, zc), new Vector3(0.03f, CeilingY - 0.28f - doorY, 0.03f), steel);
        }

        void BuildWorkbench()
        {
            var wood = Surfaces.Dress(PanelArt.Mat(new Color(0.7f, 0.52f, 0.34f), 0f, 0.3f), Surface.Plywood, 1.2f);
            var steel = PanelArt.Mat(new Color(0.25f, 0.27f, 0.3f), 0.6f, 0.4f);
            float bx = RoomHalfW - 0.32f, by = FloorY + 0.9f, bz = -2.1f, len = 1.8f;
            G("Bench top", new Vector3(bx, by, bz), new Vector3(0.6f, 0.05f, len), wood);
            G("Bench shelf", new Vector3(bx, FloorY + 0.2f, bz), new Vector3(0.56f, 0.03f, len - 0.06f), wood);
            foreach (float dz in new[] { -len / 2 + 0.05f, len / 2 - 0.05f })
            foreach (float dx in new[] { -0.25f, 0.25f })
                G("Bench leg", new Vector3(bx + dx, FloorY + 0.45f, bz + dz), new Vector3(0.05f, 0.9f, 0.05f), steel);
            // pegboard with tools hanging on it
            var peg = PanelArt.Mat(new Color(0.55f, 0.42f, 0.28f), 0f, 0.2f, true, 8f);
            G("Pegboard", new Vector3(RoomHalfW - 0.015f, FloorY + 1.45f, bz), new Vector3(0.01f, 0.9f, len), peg);
            var red = PanelArt.Mat(new Color(0.7f, 0.12f, 0.08f), 0f, 0.5f);
            var black = PanelArt.Mat(new Color(0.08f, 0.08f, 0.08f), 0f, 0.4f);
            var chrome = PanelArt.Mat(new Color(0.75f, 0.76f, 0.78f), 0.9f, 0.6f);
            float px = RoomHalfW - 0.03f;
            G("Hammer handle", new Vector3(px, FloorY + 1.5f, bz - 0.7f), new Vector3(0.02f, 0.3f, 0.03f), black);
            G("Hammer head", new Vector3(px, FloorY + 1.66f, bz - 0.7f), new Vector3(0.025f, 0.03f, 0.12f), chrome);
            for (int i = 0; i < 5; i++)   // wrenches, small to large
                G("Wrench", new Vector3(px, FloorY + 1.55f, bz - 0.45f + i * 0.05f), new Vector3(0.008f, 0.14f + i * 0.025f, 0.018f), chrome);
            G("Saw blade", new Vector3(px, FloorY + 1.45f, bz + 0.05f), new Vector3(0.006f, 0.1f, 0.45f), chrome);
            G("Saw handle", new Vector3(px, FloorY + 1.45f, bz + 0.31f), new Vector3(0.02f, 0.12f, 0.1f), red);
            Cyl("Extension cord", new Vector3(px - 0.01f, FloorY + 1.5f, bz + 0.65f), 0.3f, 0.05f, PanelArt.Mat(new Color(0.9f, 0.5f, 0.05f), 0f, 0.4f), new Vector3(0, 0, 90));
            // on the bench: a vise and a cordless drill case
            // v1.15: a scanned bench vise bolted at the front edge, its handle hanging clear of the top (else the blue block);
            // and a scanned steel toolbox, lid open, on the shelf underneath
            if (ModelLib.Spawn(garage, 0, "bench_vice_01", new Vector3(bx - 0.3f + 0.16f, by + 0.025f - 0.0856f, bz - 0.6f), -90f) == null)
                G("Vise", new Vector3(bx - 0.2f, by + 0.07f, bz - 0.6f), new Vector3(0.15f, 0.1f, 0.2f), PanelArt.Mat(new Color(0.15f, 0.3f, 0.55f), 0.3f, 0.4f));
            ModelLib.Spawn(garage, 0, "metal_toolbox", new Vector3(bx, FloorY + 0.215f, bz - 0.45f), -90f);
            // v1.14: a scanned mechanic's tool chest, lid open, when it's in the project (else the drill case)
            if (ModelLib.Spawn(garage, 0, "metal_tool_chest", new Vector3(bx + 0.04f, by + 0.025f, bz + 0.3f), -90f, new Vector3(0.58f, 0f, 0f)) == null)
                G("Drill case", new Vector3(bx, by + 0.07f, bz + 0.3f), new Vector3(0.35f, 0.1f, 0.45f), red);
            G("Shop radio", new Vector3(bx + 0.05f, by + 0.1f, bz + 0.75f), new Vector3(0.25f, 0.16f, 0.2f), PanelArt.Mat(new Color(0.85f, 0.7f, 0.1f), 0f, 0.4f));
        }

        void BuildShelves()
        {
            // steel shelving unit against the panel wall, full of storage totes and boxes
            var steel = PanelArt.Mat(new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.35f);
            var cardboard = Surfaces.Dress(PanelArt.Mat(new Color(0.66f, 0.52f, 0.34f), 0f, 0.15f), Surface.Cardboard, 0.6f);
            var tote = PanelArt.Mat(new Color(0.15f, 0.15f, 0.16f), 0f, 0.45f);
            Material[] lids = { PanelArt.Mat(new Color(0.72f, 0.6f, 0.16f), 0f, 0.4f, true, 2f), PanelArt.Mat(new Color(0.2f, 0.32f, 0.52f), 0f, 0.4f, true, 2f), PanelArt.Mat(new Color(0.55f, 0.16f, 0.12f), 0f, 0.4f, true, 2f) };   // faded plastic
            float cx = 1.95f, cz = -0.2f, w = 1.2f, d = 0.45f;
            // v1.14: a scanned steel shelving unit (its front toward the room) and scanned cardboard boxes when they're in
            // the project; the totes stand on its real shelves
            var tops = ShelvingModel(garage, 0, new Vector3(cx, FloorY, cz), 180f, w, d, 1.8f);
            if (tops == null)
                foreach (float dx in new[] { -w / 2, w / 2 })
                foreach (float dz in new[] { -d / 2, d / 2 })
                    G("Upright", new Vector3(cx + dx, FloorY + 0.9f, cz + dz), new Vector3(0.03f, 1.8f, 0.03f), steel);
            int k = 0;
            for (int s = 0; s < 4; s++)
            {
                float y = tops != null ? FloorY + tops[s] - 0.01f : FloorY + 0.12f + s * 0.52f;   // y + 0.01 is the shelf's top
                if (tops == null) G("Shelf", new Vector3(cx, y, cz), new Vector3(w, 0.02f, d), steel);
                if (s == 3) continue;
                for (int i = 0; i < 2; i++)
                {
                    float ix = cx - w / 4 + i * w / 2;
                    if ((s + i) % 3 == 2)
                    {
                        if (ModelLib.Spawn(garage, 0, "cardboard_box_01", new Vector3(ix, y + 0.01f, cz), 90f + (s * 2 + i) * 7f, new Vector3(0.36f, 0.31f, 0.46f)) == null)
                            G("Box", new Vector3(ix, y + 0.17f, cz), new Vector3(0.45f, 0.32f, 0.38f), cardboard);
                    }
                    else
                    {
                        G("Tote", new Vector3(ix, y + 0.16f, cz), new Vector3(0.5f, 0.3f, 0.38f), tote);
                        G("Tote lid", new Vector3(ix, y + 0.32f, cz), new Vector3(0.52f, 0.03f, 0.4f), lids[k++ % lids.Length]);
                    }
                }
            }
        }

        void BuildWaterHeater()
        {
            // an electric tankless job in the garage: the new unit hangs on the wall where the tank was
            if (job != null && job.Device == "tankless water heater" && job.Location == "Garage") return;
            var white = PanelArt.Mat(new Color(0.9f, 0.9f, 0.88f), 0.1f, 0.5f);
            var copper = PanelArt.Mat(new Color(0.75f, 0.45f, 0.3f), 0.9f, 0.5f);
            var p = new Vector3(-2.5f, 0, -0.38f);
            Cyl("Water heater", new Vector3(p.x, FloorY + 0.1f + 0.75f, p.z), 0.56f, 1.5f, white);
            Cyl("Stand", new Vector3(p.x, FloorY + 0.05f, p.z), 0.6f, 0.1f, PanelArt.Mat(new Color(0.3f, 0.3f, 0.3f), 0.5f, 0.3f));
            foreach (float dx in new[] { -0.1f, 0.1f })
                Cyl("Water line", new Vector3(p.x + dx, FloorY + 1.6f + 0.55f, p.z), 0.025f, 1.1f, copper);
            G("Elements cover", new Vector3(p.x + 0.15f, FloorY + 0.6f, p.z - 0.24f), new Vector3(0.1f, 0.12f, 0.02f), white);
            // the tank's brand, its rating label and the yellow energy label
            Print(root, "HEARTHLINE", new Vector3(p.x, FloorY + 1.35f, p.z - 0.2815f), 0.04f, new Color(0.1f, 0.2f, 0.45f), TextAnchor.MiddleCenter, 0.15f, FontStyle.BoldAndItalic);
            Print(root, "50 GAL  ELECTRIC", new Vector3(p.x, FloorY + 1.3f, p.z - 0.2815f), 0.018f, new Color(0.3f, 0.3f, 0.32f), TextAnchor.MiddleCenter, 0.15f);
            LabelPlate(root, new Vector3(p.x - 0.03f, FloorY + 1.05f, p.z - 0.281f), new Vector2(0.1f, 0.13f), new Color(0.98f, 0.85f, 0.15f), new Color(0.08f, 0.08f, 0.08f),
                "ENERGY GUIDE", "Estimated yearly", "energy cost", "$582", "4,500 W  240 V", "UNIFORM ENERGY", "FACTOR 0.93");
            LabelPlate(root, new Vector3(p.x + 0.15f, FloorY + 0.68f, p.z - 0.2515f), new Vector2(0.08f, 0.035f), new Color(0.95f, 0.95f, 0.92f), new Color(0.08f, 0.08f, 0.08f),
                "4500 W  240 V  1 PH", "ELEMENTS: UPPER + LOWER", "NON-SIMULTANEOUS");
            // its own 240 V disconnect on the wall (on the disconnect job it's a junction box for now: BoxWork.cs draws it)
            if (job?.Box?.Place != PanelGame.Core.BoxPlace.Disconnect)
                G("Disconnect", new Vector3(p.x + 0.45f, FloorY + 1.4f, 0.03f), new Vector3(0.12f, 0.18f, 0.06f), PanelArt.Mat(new Color(0.55f, 0.56f, 0.55f), 0.2f, 0.4f));
        }

        void BuildCar()
        {
            // the owner's sedan, parked nose toward the right wall, simple shapes in dark blue metallic (v1.12: back to the v1.5 car,
            // per the person; the lofted CarModel.cs from v1.6 is no longer used)
            var paint = PanelArt.Mat(new Color(0.08f, 0.14f, 0.28f), 0.7f, 0.75f);
            var glass = PanelArt.Mat(new Color(0.05f, 0.06f, 0.07f), 0.3f, 0.9f);
            var tire = PanelArt.Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0.25f);
            var rim = PanelArt.Mat(new Color(0.7f, 0.7f, 0.72f), 0.9f, 0.6f);
            var light = PanelArt.Mat(new Color(0.95f, 0.95f, 0.9f), 0f, 0.9f);
            var tail = PanelArt.Mat(new Color(0.6f, 0.05f, 0.05f), 0f, 0.8f);
            const float cx = -0.6f, cz = -3.05f, len = 4.5f, wid = 1.8f;
            float y0 = FloorY + 0.2f;
            G("Body", new Vector3(cx, y0 + 0.33f, cz), new Vector3(len, 0.5f, wid), paint, false, 0.12f);
            G("Hood", new Vector3(cx + 1.45f, y0 + 0.6f, cz), new Vector3(1.4f, 0.08f, wid - 0.06f), paint, false, 0.035f).transform.localRotation = Quaternion.Euler(0, 0, -4f);
            G("Trunk", new Vector3(cx - 1.75f, y0 + 0.6f, cz), new Vector3(0.95f, 0.08f, wid - 0.06f), paint, false, 0.035f);
            G("Cabin", new Vector3(cx - 0.25f, y0 + 0.86f, cz), new Vector3(2.1f, 0.46f, wid - 0.16f), paint, false, 0.14f);
            G("Roof", new Vector3(cx - 0.3f, y0 + 1.1f, cz), new Vector3(1.6f, 0.04f, wid - 0.22f), paint, false, 0.015f);
            G("Windshield", new Vector3(cx + 0.82f, y0 + 0.86f, cz), new Vector3(0.05f, 0.42f, wid - 0.24f), glass).transform.localRotation = Quaternion.Euler(0, 0, 32f);
            G("Rear glass", new Vector3(cx - 1.32f, y0 + 0.86f, cz), new Vector3(0.05f, 0.42f, wid - 0.24f), glass).transform.localRotation = Quaternion.Euler(0, 0, -30f);
            foreach (float s in new[] { -1f, 1f })
            {
                G("Side windows", new Vector3(cx - 0.25f, y0 + 0.88f, cz + s * (wid / 2f - 0.075f)), new Vector3(1.9f, 0.32f, 0.02f), glass, false, 0.008f);
                G("Headlight", new Vector3(cx + len / 2f + 0.005f, y0 + 0.45f, cz + s * 0.6f), new Vector3(0.02f, 0.1f, 0.35f), light, false, 0.008f);
                G("Tail light", new Vector3(cx - len / 2f - 0.005f, y0 + 0.45f, cz + s * 0.6f), new Vector3(0.02f, 0.1f, 0.4f), tail, false, 0.008f);
                foreach (float wx in new[] { -1.45f, 1.4f })
                {
                    Cyl("Tire", new Vector3(cx + wx, FloorY + 0.33f, cz + s * (wid / 2f - 0.12f)), 0.66f, 0.23f, tire, new Vector3(90, 0, 0));
                    Cyl("Rim", new Vector3(cx + wx, FloorY + 0.33f, cz + s * (wid / 2f - 0.005f)), 0.42f, 0.02f, rim, new Vector3(90, 0, 0));
                }
            }
            G("Grille", new Vector3(cx + len / 2f + 0.004f, y0 + 0.28f, cz), new Vector3(0.02f, 0.15f, 0.8f), glass, false, 0.008f);
            G("Bumper", new Vector3(cx + len / 2f - 0.02f, y0 + 0.12f, cz), new Vector3(0.1f, 0.12f, wid), PanelArt.Mat(new Color(0.07f, 0.07f, 0.08f), 0f, 0.4f), false, 0.05f);
            G("Rear bumper", new Vector3(cx - len / 2f + 0.02f, y0 + 0.12f, cz), new Vector3(0.1f, 0.12f, wid), PanelArt.Mat(new Color(0.07f, 0.07f, 0.08f), 0f, 0.4f), false, 0.05f);
            // license plates front and back (made-up state)
            foreach (float e in new[] { -1f, 1f })
            {
                var plate = new GameObject("License plate").transform;
                plate.SetParent(root, false);
                plate.position = new Vector3(cx + e * (len / 2f + 0.035f), y0 + (e < 0 ? 0.3f : 0.14f), cz);
                plate.rotation = Quaternion.Euler(0, e < 0 ? 90f : -90f, 0);
                LabelPlate(plate, Vector3.zero, new Vector2(0.3f, 0.15f), new Color(0.95f, 0.95f, 0.92f), new Color(0.1f, 0.15f, 0.45f), "OLD COLONY", "MSE 2026", "");
            }
        }

        /// <summary>Keeps the camera inside the garage and out of the car.</summary>
        static Vector3 ClampToGarage(Vector3 p) => new Vector3(
            Mathf.Clamp(p.x, -RoomHalfW + 0.15f, RoomHalfW - 0.15f),
            Mathf.Clamp(p.y, FloorY + 0.15f, CeilingY - 0.12f),
            Mathf.Clamp(p.z, -2.0f, 0.0f));
    }
}
