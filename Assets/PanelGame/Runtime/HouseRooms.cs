// What's in each room of the rancher: furniture, appliances, ceiling lights on their switches, and the extra
// receptacles code asks for (GFCI at the kitchen counter and bath vanities, the dryer's 30 A receptacle).
// Positions are in meters, in the same world frame as the garage (the panel is at the origin, the house is at z < -4).
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        Material wDark, wLight, wWhite, fabricGray, fabricBlue, bedding, black, steel, porcelain, granite, brass, glassDark, rugMat;

        void BuildRoomContents()
        {
            FurnitureMats();

            KidsBedroom(rooms[0]);
            UtilityRoom(rooms[1]);
            LaundryRoom(rooms[2]);
            KitchenRoom(rooms[3]);
            DiningRoom(rooms[4]);
            HallwayRoom(rooms[5]);
            MainBedroom(rooms[6]);
            MainBath(rooms[7]);
            HallBath(rooms[8]);
            Office(rooms[9]);
            LivingRoom(rooms[10]);
        }

        // ================= reusable furniture =================

        /// <summary>The house's ceiling lights and fans, so the ceiling fan job (v1.11) can take one down.</summary>
        readonly List<(Room room, Vector3 pos, GameObject[] parts, Transform hub)> ceilingFixtures = new List<(Room, Vector3, GameObject[], Transform)>();

        void FlushLight(Room r, float x, float z)
        {
            var lbase = HC(r, "Light base", new Vector3(x, HouseCeilY - 0.01f, z), 0.34f, 0.02f, wWhite);
            var dome = HC(r, "Light dome", new Vector3(x, HouseCeilY - 0.05f, z), 0.3f, 0.07f, GlowMat(r, new Color(1f, 0.97f, 0.9f)));
            dome.transform.localScale = new Vector3(0.3f, 0.035f, 0.3f);
            ceilingFixtures.Add((r, new Vector3(x, HouseCeilY, z), new[] { lbase, dome }, null));
        }

        void CanLight(Room r, float x, float z)
        {
            HC(r, "Can trim", new Vector3(x, HouseCeilY - 0.004f, z), 0.15f, 0.008f, wWhite);
            HC(r, "Can lens", new Vector3(x, HouseCeilY - 0.008f, z), 0.11f, 0.004f, GlowMat(r, new Color(1f, 0.97f, 0.9f)));
        }

        void CeilingFan(Room r, float x, float z)
        {
            var bronze = HMat("oil rubbed bronze", new Color(0.18f, 0.13f, 0.1f), 0.6f, 0.5f);
            var canopy = HC(r, "Fan canopy", new Vector3(x, HouseCeilY - 0.04f, z), 0.14f, 0.08f, bronze);
            var rod = HC(r, "Downrod", new Vector3(x, HouseCeilY - 0.2f, z), 0.022f, 0.3f, bronze);
            var hub = new GameObject("Fan blades").transform;
            hub.SetParent(r.T, false);
            hub.position = new Vector3(x, HouseCeilY - 0.38f, z);
            HCyl(hub, r.Layer, "Motor", Vector3.zero, 0.24f, 0.13f, bronze);
            for (int i = 0; i < 5; i++)
            {
                var arm = new GameObject("Blade arm").transform;
                arm.SetParent(hub, false);
                arm.localRotation = Quaternion.Euler(0, i * 72f, 0);
                HBox(arm, r.Layer, "Blade iron", new Vector3(0, -0.02f, 0.17f), new Vector3(0.03f, 0.01f, 0.14f), bronze);
                var blade = HBox(arm, r.Layer, "Blade", new Vector3(0, -0.015f, 0.47f), new Vector3(0.13f, 0.008f, 0.56f), wDark);
                blade.transform.localRotation = Quaternion.Euler(0, 0, 10f);
            }
            fans.Add((hub, r));
            var kit = HC(r, "Light kit", new Vector3(x, HouseCeilY - 0.5f, z), 0.18f, 0.1f, GlowMat(r, new Color(1f, 0.95f, 0.85f)));
            ceilingFixtures.Add((r, new Vector3(x, HouseCeilY, z), new[] { canopy, rod, kit }, hub));
        }

        /// <summary>The house's smoke alarms, so the smoke alarm job (v1.10) can swap the one outside the bedrooms.</summary>
        readonly List<(Room room, Vector3 pos, GameObject body, GameObject led)> smokeProps = new List<(Room, Vector3, GameObject, GameObject)>();

        void SmokeAlarm(Room r, float x, float z)
        {
            var body = HC(r, "Smoke alarm", new Vector3(x, HouseCeilY - 0.02f, z), 0.13f, 0.04f, porcelain);
            var led = HC(r, "Alarm LED", new Vector3(x + 0.03f, HouseCeilY - 0.041f, z), 0.008f, 0.002f, HMat("green led", new Color(0.1f, 0.9f, 0.2f), 0f, 0.8f));
            smokeProps.Add((r, new Vector3(x, HouseCeilY, z), body, led));
        }

        void Register(Room r, float x, float z, bool alongX = true)
        {
            registers.Add(new Vector2(x, z));
            F(r, "Floor register", x, z, alongX ? 0.3f : 0.12f, alongX ? 0.12f : 0.3f, 0f, 0.006f, HMat("register", new Color(0.55f, 0.55f, 0.52f), 0.5f, 0.4f));
        }

        void Rug(Room r, float x, float z, float w, float d, Material m = null) => F(r, "Rug", x, z, w, d, 0f, 0.012f, m ?? rugMat);

        /// <summary>A bed with its headboard toward -x (headSign -1) or +x, or along z when alongZ.</summary>
        void Bed(Room r, float x, float z, float width, float length, bool alongZ, int headSign, Material cover)
        {
            float w = alongZ ? width : length, d = alongZ ? length : width;
            F(r, "Bed frame", x, z, w, d, 0.1f, 0.2f, wDark, true);
            F(r, "Mattress", x, z, w - 0.04f, d - 0.04f, 0.3f, 0.25f, bedding);
            // the comforter covers the foot two thirds of the bed
            float cl = length * 0.7f;
            Vector3 foot = alongZ ? new Vector3(0, 0, -headSign * (length - cl) / 2f) : new Vector3(-headSign * (length - cl) / 2f, 0, 0);
            F(r, "Comforter", x + foot.x, z + foot.z, alongZ ? width + 0.04f : cl, alongZ ? cl : width + 0.04f, 0.33f, 0.24f, cover);
            Vector3 head = alongZ ? new Vector3(0, 0, headSign * (length / 2f + 0.03f)) : new Vector3(headSign * (length / 2f + 0.03f), 0, 0);
            F(r, "Headboard", x + head.x, z + head.z, alongZ ? width + 0.08f : 0.06f, alongZ ? 0.06f : width + 0.08f, 0f, 1.15f, wDark);
            int pillows = width > 1.2f ? 2 : 1;
            for (int i = 0; i < pillows; i++)
            {
                float off = pillows == 1 ? 0f : (i - 0.5f) * width * 0.5f;
                Vector3 p = alongZ ? new Vector3(off, 0, headSign * (length / 2f - 0.25f)) : new Vector3(headSign * (length / 2f - 0.25f), 0, off);
                F(r, "Pillow", x + p.x, z + p.z, alongZ ? width * 0.42f : 0.32f, alongZ ? 0.32f : width * 0.42f, 0.55f, 0.12f, bedding);
            }
        }

        // ---- v1.14: scanned 3D furniture (ModelLib.cs). Each piece keeps the spot, the footprint and the walk-collision
        // of the box it replaces; when a model isn't in the project, the box furniture is built as before. ----

        /// <summary>A scanned model standing on the floor at x, z, fitted to a box w wide (across its front), h tall and d
        /// deep; yaw turns its front (0 faces +z, 90 faces +x). Null when the model is missing.</summary>
        GameObject FModel(Room r, string id, float x, float z, float yaw, float w, float h, float d, float stretch = 1.25f, bool backFlush = false, float y0 = 0f) =>
            ModelLib.Spawn(r.T, r.Layer, id, new Vector3(x, FloorY + y0, z), yaw, new Vector3(w, h, d), stretch, backFlush);

        /// <summary>You can't walk through this floor rectangle (w along x, d along z).</summary>
        void Solid(float x, float z, float w, float d) => solids[Level.Main].Add(Rect.MinMaxRect(x - w / 2f, z - d / 2f, x + w / 2f, z + d / 2f));

        /// <summary>The yaw that turns a model's front away from the nearest wall of its room (furniture against a wall).
        /// alongX: the piece runs along x, so it faces +z or -z; null: whichever wall is nearest.</summary>
        static float FaceRoom(Room r, float x, float z, bool? alongX = null)
        {
            float dW = x - r.X0, dE = r.X1 - x, dS = z - r.Z0, dN = r.Z1 - z;
            bool faceZ = alongX ?? (Mathf.Min(dS, dN) < Mathf.Min(dW, dE));
            return faceZ ? (dS <= dN ? 0f : 180f) : (dW <= dE ? 90f : -90f);
        }

        /// <summary>An armchair on a 0.85 m square at x, z, facing yaw. False when the model is missing (build the box one).</summary>
        bool ArmchairModel(Room r, float x, float z, float yaw, bool lounge, float foot = 0.85f)
        {
            GameObject go;
            if (lounge)
            {
                // the lounge chair is a big one: it stands a little proud of its square, back against the same line
                var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.08f;
                go = FModel(r, "mid_century_lounge_chair", x + fwd.x, z + fwd.z, yaw, foot + 0.08f, 0f, foot + 0.16f);
            }
            else go = FModel(r, "modern_arm_chair_01", x, z, yaw, foot, 0f, foot);
            if (go == null) return false;
            Solid(x, z, foot, foot);
            return true;
        }

        /// <summary>A low media console or sideboard, w long and d deep, exactly h tall. False when the model is missing.</summary>
        bool ConsoleModel(Room r, float x, float z, float w, float d, float h, bool alongX)
        {
            if (FModel(r, "modern_wooden_cabinet", x, z, FaceRoom(r, x, z, alongX), w, h, d, 1.3f, true) == null) return false;
            Solid(x, z, alongX ? w : d, alongX ? d : w);
            return true;
        }

        /// <summary>A bar stool at an island; yaw: the way you face sitting on it. False when the model is missing.</summary>
        bool StoolModel(Room r, float x, float z, float yaw) => FModel(r, "bar_chair_round_01", x, z, yaw, 0f, 0f, 0f) != null;

        /// <summary>The wall clock on side s, its center y above the floor. False when the model is missing.</summary>
        bool ClockModel(Room r, Side s, float along, float y)
        {
            var (alongX, sign) = Toward(s);
            return ModelLib.Spawn(r.T, r.Layer, "wall_clock", WP(r, s, along, FloorY + y, WallT + 0.003f), ModelLib.Yaw(alongX, -sign)) != null;
        }

        /// <summary>Steel shelving, w long, d deep and h tall, front facing yaw. Returns the height of each shelf's top above
        /// the floor (null when the model is missing: build the box shelving).</summary>
        float[] ShelvingModel(Transform parent, int layer, Vector3 floorCenter, float yaw, float w, float d, float h)
        {
            var go = ModelLib.Spawn(parent, layer, "steel_frame_shelves_01", floorCenter, yaw, new Vector3(w, h, d), 1.3f);
            if (go == null) return null;
            float sy = go.transform.localScale.y;
            return new[] { 0.13f * sy, 0.64f * sy, 1.15f * sy, 1.65f * sy };   // the scan's four lower shelves (the fifth is its top)
        }

        void Nightstand(Room r, float x, float z, bool lamp = true)
        {
            if (FModel(r, "side_table_01", x, z, FaceRoom(r, x, z), 0.45f, 0.6f, 0.4f, 1.4f) != null) Solid(x, z, 0.45f, 0.4f);
            else
            {
                F(r, "Nightstand", x, z, 0.45f, 0.4f, 0f, 0.6f, wDark, true);
                F(r, "Drawer", x, z, 0.47f, 0.36f, 0.42f, 0.005f, black);
            }
            if (!lamp) return;
            HC(r, "Lamp base", new Vector3(x, FloorY + 0.75f, z), 0.1f, 0.3f, porcelain);
            HC(r, "Lamp shade", new Vector3(x, FloorY + 0.98f, z), 0.28f, 0.22f, HMat("lamp shade", new Color(0.95f, 0.92f, 0.85f), 0f, 0.1f));
        }

        /// <summary>A dresser or buffet against a wall. Returns the height of its top above the floor: the scanned
        /// sideboard that stands in for the long ones is lower than the box it replaces.</summary>
        float Dresser(Room r, float x, float z, float w, float d, float h, bool alongX = true)
        {
            float yaw = FaceRoom(r, x, z, alongX);
            // up to about 1.1 m: a painted two-door cabinet; longer: a low slatted sideboard
            var go = w <= 1.1f ? FModel(r, "painted_wooden_cabinet", x, z, yaw, w, h, d, 1.3f, true)
                               : FModel(r, "modern_wooden_cabinet", x, z, yaw, w, h, d, 1.35f, true);
            if (go != null)
            {
                Solid(x, z, alongX ? w : d, alongX ? d : w);
                return ModelLib.Size(go.name).y * go.transform.localScale.y;
            }
            F(r, "Dresser", x, z, alongX ? w : d, alongX ? d : w, 0.05f, h - 0.05f, wDark, true);
            int rows = Mathf.Max(2, Mathf.RoundToInt(h / 0.25f));
            for (int i = 1; i < rows; i++)
                F(r, "Drawer line", x, z, (alongX ? w : d) + 0.004f, (alongX ? d : w) + 0.004f, 0.05f + i * (h - 0.05f) / rows, 0.006f, black);
            return h;
        }

        void Chair(Room r, float x, float z, int facing, bool alongX, Material seat)
        {
            // facing: which way you look when you sit, +1 or -1 along x (alongX) or z
            // v1.14: an upholstered dining chair for the dark wood ones, a painted wooden chair at desks
            if (seat == wDark ? FModel(r, "dining_chair_02", x, z, ModelLib.Yaw(alongX, facing), 0.44f, 0f, 0.56f) != null
                              : FModel(r, "painted_wooden_chair_02", x, z, ModelLib.Yaw(alongX, facing), 0.46f, 0.9f, 0.48f) != null) return;
            F(r, "Seat", x, z, 0.44f, 0.44f, 0.44f, 0.04f, seat);
            foreach (float dx in new[] { -0.19f, 0.19f })
            foreach (float dz in new[] { -0.19f, 0.19f })
                F(r, "Chair leg", x + dx, z + dz, 0.035f, 0.035f, 0f, 0.44f, seat);
            float bx = alongX ? -facing * 0.2f : 0f, bz = alongX ? 0f : -facing * 0.2f;
            F(r, "Chair back", x + bx, z + bz, alongX ? 0.04f : 0.44f, alongX ? 0.44f : 0.04f, 0.48f, 0.45f, seat);
        }

        /// <summary>model: which scan to use (by default a coffee table when it's low, the dining table when it's 1.5 m or
        /// longer, else a plain wooden table); yaw: which way its front faces (by default its length follows the box).</summary>
        void Table(Room r, float x, float z, float w, float d, float h, Material top, bool solid = true, string model = null, float yaw = float.NaN)
        {
            bool longX = w >= d;
            float len = Mathf.Max(w, d), wid = Mathf.Min(w, d);
            model ??= h < 0.55f ? "modern_coffee_table_01" : len >= 1.5f ? "dining_table" : "wooden_table_02";
            if (float.IsNaN(yaw)) yaw = longX ? 0f : 90f;
            if (FModel(r, model, x, z, yaw, len, h, wid, 1.5f) != null)
            {
                if (solid) Solid(x, z, w, d);
                return;
            }
            F(r, "Table top", x, z, w, d, h - 0.04f, 0.04f, top, solid);
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                F(r, "Table leg", x + sx * (w / 2f - 0.06f), z + sz * (d / 2f - 0.06f), 0.05f, 0.05f, 0f, h - 0.04f, top);
        }

        void Sofa(Room r, float x, float z, float len, bool alongZ, int facing, Material m)
        {
            // facing: the direction you look when you sit, along x when alongZ (the sofa runs along z), else along z
            float w = alongZ ? 0.95f : len, d = alongZ ? len : 0.95f;
            if (FModel(r, "sofa_03", x, z, ModelLib.Yaw(alongZ, facing), len, 0f, 0.95f, 1.3f) != null) { Solid(x, z, w, d); return; }
            F(r, "Sofa base", x, z, w, d, 0.08f, 0.35f, m, true);
            float bx = alongZ ? -facing * 0.38f : 0f, bz = alongZ ? 0f : -facing * 0.38f;
            F(r, "Sofa back", x + bx, z + bz, alongZ ? 0.2f : len, alongZ ? len : 0.2f, 0.4f, 0.45f, m);
            foreach (float s in new[] { -1f, 1f })
            {
                float ax = alongZ ? 0f : s * (len / 2f - 0.1f), az = alongZ ? s * (len / 2f - 0.1f) : 0f;
                F(r, "Sofa arm", x + ax, z + az, alongZ ? 0.95f : 0.2f, alongZ ? 0.2f : 0.95f, 0.08f, 0.55f, m);
            }
            int cushions = Mathf.Max(2, Mathf.RoundToInt((len - 0.4f) / 0.7f));
            for (int i = 0; i < cushions; i++)
            {
                float t = (i + 0.5f) / cushions - 0.5f, span = len - 0.4f;
                float cx = alongZ ? x + facing * 0.08f : x + t * span, cz = alongZ ? z + t * span : z + facing * 0.08f;
                F(r, "Cushion", cx, cz, alongZ ? 0.7f : span / cushions - 0.02f, alongZ ? span / cushions - 0.02f : 0.7f, 0.43f, 0.12f, m);
            }
        }

        void Bookshelf(Room r, float x, float z, float w, float d, float h, bool alongX)
        {
            Color[] spines = { new Color(0.55f, 0.12f, 0.1f), new Color(0.12f, 0.25f, 0.45f), new Color(0.15f, 0.35f, 0.2f), new Color(0.8f, 0.7f, 0.45f), new Color(0.2f, 0.2f, 0.22f) };
            var rnd = new System.Random((int)(x * 100 + z * 10));
            // a row of books standing on a shelf at height y, from a0 to a1 along the shelf, bookD deep
            void Books(float y, float a0, float a1, float bookD, float tallest)
            {
                float a = a0;
                while (a < a1)
                {
                    float bw = 0.025f + (float)rnd.NextDouble() * 0.03f, bh = Mathf.Min(tallest, 0.2f + (float)rnd.NextDouble() * 0.08f);
                    int k = rnd.Next(spines.Length);
                    var m = HMat("book " + k, spines[k], 0f, 0.3f);
                    F(r, "Book", alongX ? x + a : x, alongX ? z : z + a, alongX ? bw : bookD, alongX ? bookD : bw, y, bh, m);
                    a += bw + 0.004f;
                }
            }
            // v1.14: a scanned shelving unit (steel frame, open shelves over a block of drawers) with books and a plant on it
            var unit = FModel(r, "drawer_cabinet", x, z, FaceRoom(r, x, z, alongX), w, h, d, 1.3f, true);
            if (unit != null)
            {
                Solid(x, z, alongX ? w : d, alongX ? d : w);
                var sc = unit.transform.localScale;
                float span = ModelLib.Size("drawer_cabinet").x * sc.x - 0.16f;   // between the frame's uprights
                Books(1.45f * sc.y + 0.002f, -span / 2f, span * 0.15f, 0.2f, 0.24f * sc.y);   // the lower open shelf
                Books(1.13f * sc.y + 0.002f, span * 0.05f, span / 2f - 0.03f, 0.2f, 0.26f * sc.y);   // on top of the drawers
                float pa = -span * 0.25f;
                ModelLib.Spawn(r.T, r.Layer, "potted_plant_04", new Vector3(alongX ? x + pa : x, FloorY + 1.13f * sc.y, alongX ? z : z + pa), rnd.Next(360), new Vector3(0f, 0.3f, 0f));
                return;
            }
            F(r, "Bookshelf", x, z, alongX ? w : d, alongX ? d : w, 0f, h, wWhite, true);
            for (float y = 0.08f; y < h - 0.3f; y += 0.36f) Books(y, -w / 2f + 0.05f, w / 2f - 0.1f, d + 0.01f, 1f);
        }

        void Plant(Room r, float x, float z, float h = 1.1f)
        {
            // v1.14: a scanned potted plant, as tall as asked up to about a meter (the scan is a 0.84 m plant)
            float real = ModelLib.Size("potted_plant_02").y;
            if (real > 0f && ModelLib.Spawn(r.T, r.Layer, "potted_plant_02", new Vector3(x, FloorY, z), (int)(x * 37 + z * 91) % 360,
                    new Vector3(0f, real * Mathf.Min(h / real, 1.2f), 0f)) != null) return;
            HC(r, "Pot", new Vector3(x, FloorY + 0.17f, z), 0.32f, 0.34f, HMat("terracotta", new Color(0.66f, 0.36f, 0.24f), 0f, 0.3f));
            // v1.6: a leafy house plant (Foliage.cs) on a few stems, instead of a green ball
            var stem = HMat("plant stem", new Color(0.3f, 0.26f, 0.16f), 0f, 0.2f);
            HC(r, "Soil", new Vector3(x, FloorY + 0.335f, z), 0.29f, 0.01f, HMat("potting soil", new Color(0.16f, 0.11f, 0.08f), 0f, 0.05f, PanelArt.Noise, 2f));
            var plant = Foliage.Plant(r.T, "Leaves", Vector3.zero, new Vector3(0.62f, h * 0.8f, 0.62f), LeafKind.Houseplant, (int)(x * 37 + z * 91), layer: r.Layer);
            plant.transform.position = new Vector3(x, FloorY + 0.34f + h * 0.55f, z);
            HC(r, "Stem", new Vector3(x, FloorY + 0.34f + h * 0.2f, z), 0.025f, h * 0.4f, stem);
        }

        void Picture(Room r, Side s, float along, float y, float w, float h, Color art)
        {
            OnWall(r, s, "Frame", along, y, w, h, 0.025f, black);
            HB(r, "Art", WP(r, s, along, FloorY + y, WallT + 0.026f), WS(s, w - 0.06f, h - 0.06f, 0.002f), HMat("art " + art, art, 0f, 0.4f, PanelArt.Noise, 1f));
        }

        void Tv(Room r, Side s, float along, float y, float w)
        {
            OnWall(r, s, "TV", along, y, w, w * 0.5625f, 0.05f, black);
            HB(r, "TV screen", WP(r, s, along, FloorY + y, WallT + 0.051f), WS(s, w - 0.02f, w * 0.5625f - 0.02f, 0.002f), glassDark);
        }

        // ================= rooms =================

        void KidsBedroom(Room r)
        {
            Bed(r, -5.9f, -5.6f, 1.0f, 1.95f, false, -1, fabricBlue);
            Nightstand(r, -6.7f, -4.75f);
            Dresser(r, -3.3f, -4.75f, 0.9f, 0.45f, 0.85f, false);
            Table(r, -4.75f, -4.4f, 1.1f, 0.55f, 0.75f, wLight);
            Chair(r, -4.6f, -4.95f, 1, false, wLight);
            F(r, "Toy box", -3.3f, -5.9f, 0.42f, 0.75f, 0f, 0.45f, HMat("toy box", new Color(0.85f, 0.3f, 0.15f), 0f, 0.4f), true);
            Rug(r, -4.8f, -5.6f, 1.8f, 1.2f, HMat("kids rug", new Color(0.35f, 0.6f, 0.45f), 0f, 0.05f, Carpet, 3f));
            // closet bifold doors on the hallway wall
            for (int i = 0; i < 4; i++) OnWall(r, Side.S, "Bifold panel", -6.55f + i * 0.36f, 1.0f, 0.35f, 2.0f, 0.03f, wWhite);
            Picture(r, Side.E, -5.9f, 1.5f, 0.6f, 0.45f, new Color(0.9f, 0.6f, 0.2f));
            Picture(r, Side.W, -4.6f, 1.5f, 0.4f, 0.55f, new Color(0.3f, 0.5f, 0.85f));
            FlushLight(r, -5f, -5.5f); RoomLight(r, new Vector3(-5f, HouseCeilY - 0.35f, -5.5f), 4.2f);
            SmokeAlarm(r, -5.6f, -5.5f);
            LightSwitch(r, Side.S, -3.38f);
            Register(r, -5f, -4.2f);
        }

        void UtilityRoom(Room r)
        {
            var cabinet = HMat("furnace", new Color(0.78f, 0.76f, 0.7f), 0.3f, 0.4f);
            var galv = HMat("galvanized", new Color(0.68f, 0.7f, 0.7f), 0.75f, 0.45f, PanelArt.Noise, 2f);
            // air handler with the supply plenum up into the ceiling and its own disconnect on the wall
            F(r, "Air handler", -2.62f, -4.48f, 0.55f, 0.72f, 0.1f, 1.3f, cabinet, true);
            F(r, "Air handler stand", -2.62f, -4.48f, 0.6f, 0.76f, 0f, 0.1f, HMat("stand", new Color(0.3f, 0.3f, 0.3f), 0.4f, 0.3f), true);
            F(r, "Supply plenum", -2.62f, -4.48f, 0.5f, 0.6f, 1.4f, 1.04f, galv);
            F(r, "Filter slot", -2.62f, -4.86f, 0.5f, 0.03f, 0.2f, 0.04f, black);
            OnWall(r, Side.W, "Furnace disconnect", -5.1f, 1.4f, 0.12f, 0.18f, 0.07f, HMat("disconnect", new Color(0.55f, 0.56f, 0.55f), 0.2f, 0.4f));
            Tube(r.T, r.Layer, "Condensate line", new Vector3(-2.3f, FloorY + 0.5f, -4.2f), new Vector3(-2.3f, FloorY + 0.02f, -4.2f), 0.022f, porcelain);
            // chest freezer, steel shelving with paint cans
            F(r, "Chest freezer", -2.55f, -6.0f, 0.75f, 1.1f, 0f, 0.85f, porcelain, true);
            F(r, "Freezer lid seam", -2.55f, -6.0f, 0.77f, 1.12f, 0.75f, 0.01f, HMat("seam", new Color(0.6f, 0.6f, 0.6f), 0f, 0.4f));
            var shelfSteel = HMat("shelf steel", new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.35f);
            // v1.14: a scanned steel shelving unit when it's in the project (the paint cans stand on its real shelves)
            var tops = ShelvingModel(r.T, r.Layer, new Vector3(0.22f, FloorY, -5.0f), FaceRoom(r, 0.22f, -5.0f, false), 1.2f, 0.45f, 1.85f);
            if (tops != null) Solid(0.22f, -5.0f, 0.45f, 1.2f);
            else F(r, "Shelving", 0.22f, -5.0f, 0.45f, 1.2f, 0f, 0.02f, shelfSteel, true);
            for (int s = 0; s < 4; s++)
            {
                float y = tops != null ? tops[s] - 0.015f : 0.15f + s * 0.5f;
                if (tops == null) F(r, "Shelf", 0.22f, -5.0f, 0.45f, 1.2f, y, 0.02f, shelfSteel);
                for (int i = 0; i < 3; i++)
                    HC(r, "Paint can", new Vector3(0.22f, FloorY + y + 0.11f, -5.4f + i * 0.4f), 0.17f, 0.19f, HMat("paint can " + ((s + i) % 3), new[] { new Color(0.85f, 0.85f, 0.85f), new Color(0.6f, 0.65f, 0.75f), new Color(0.8f, 0.75f, 0.6f) }[(s + i) % 3], 0.7f, 0.5f));
            }
            if (tops == null)
                foreach (float dz in new[] { -0.58f, 0.58f })
                    F(r, "Upright", 0.22f, -5.0f + dz, 0.45f, 0.03f, 0f, 1.85f, shelfSteel);
            F(r, "Dehumidifier", -0.4f, -4.3f, 0.38f, 0.26f, 0f, 0.6f, porcelain);
            F(r, "Mop bucket", 0.15f, -6.4f, 0.35f, 0.3f, 0f, 0.3f, HMat("mop bucket", new Color(0.9f, 0.75f, 0.1f), 0f, 0.5f));
            // bare-bulb keyless lampholder: utility rooms rarely get a nicer fixture
            HC(r, "Lampholder", new Vector3(-1.2f, HouseCeilY - 0.04f, -5.5f), 0.11f, 0.07f, porcelain);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Bulb"; bulb.layer = r.Layer; bulb.transform.SetParent(r.T, false);
            bulb.transform.position = new Vector3(-1.2f, HouseCeilY - 0.12f, -5.5f);
            bulb.transform.localScale = Vector3.one * 0.07f;
            bulb.GetComponent<Renderer>().sharedMaterial = GlowMat(r, new Color(1f, 0.95f, 0.8f));
            NoCollider(bulb);
            RoomLight(r, new Vector3(-1.2f, HouseCeilY - 0.4f, -5.5f), 4.2f);
            LightSwitch(r, Side.S, -2.42f);
            CrawlHatchTop(r);
        }

        void LaundryRoom(Room r)
        {
            var white = HMat("appliance white", new Color(0.95f, 0.95f, 0.94f), 0.1f, 0.7f);
            var door = HMat("washer door", new Color(0.25f, 0.28f, 0.32f), 0.4f, 0.9f);
            // front-load washer and dryer on the west wall, facing the room
            foreach (var (z, name) in new[] { (-5.35f, "Washer"), (-6.1f, "Dryer") })
            {
                F(r, name, 0.93f, z, 0.7f, 0.69f, 0f, 0.98f, white, true);
                var porthole = HC(r, name + " door", new Vector3(1.29f, FloorY + 0.48f, z), 0.44f, 0.03f, door, new Vector3(0, 0, 90));
                porthole.transform.localScale = new Vector3(0.44f, 0.015f, 0.44f);
                F(r, name + " controls", 1.27f, z, 0.03f, 0.6f, 0.82f, 0.12f, HMat("control panel", new Color(0.8f, 0.8f, 0.8f), 0.4f, 0.6f));
            }
            OnWall(r, Side.W, "Washer box", -5.35f, 1.15f, 0.3f, 0.22f, 0.03f, porcelain);
            HC(r, "Hot valve", new Vector3(0.6f, FloorY + 1.15f, -5.43f), 0.03f, 0.03f, HMat("red valve", new Color(0.75f, 0.1f, 0.08f), 0f, 0.5f), new Vector3(0, 0, 90));
            HC(r, "Cold valve", new Vector3(0.6f, FloorY + 1.15f, -5.27f), 0.03f, 0.03f, HMat("blue valve", new Color(0.12f, 0.3f, 0.7f), 0f, 0.5f), new Vector3(0, 0, 90));
            Outlet(r, Side.W, -4.95f, 1.15f, OutletStyle.Gfci);   // laundry receptacles need GFCI, 210.8(A)(10)
            Outlet(r, Side.W, -6.1f, 1.15f, OutletStyle.Dryer); // 30 A, 4-wire dryer receptacle
            OnWall(r, Side.W, "Upper cabinets", -5.7f, 1.95f, 1.5f, 0.7f, 0.33f, wWhite);
            // utility sink, coat hooks and a bench by the garage door
            UtilitySinkRealAt(r, 3.45f, -5.0f, Side.E, 0.6f, 0.5f);
            F(r, "Bench", 2.95f, -4.3f, 0.9f, 0.4f, 0.3f, 0.05f, wLight, true);
            F(r, "Bench base", 2.95f, -4.3f, 0.86f, 0.36f, 0f, 0.3f, wWhite);
            for (int i = 0; i < 4; i++) OnWall(r, Side.N, "Coat hook", 2.6f + i * 0.22f, 1.7f, 0.025f, 0.06f, 0.06f, black);
            OnWall(r, Side.N, "Jacket", 2.82f, 1.4f, 0.3f, 0.55f, 0.08f, HMat("jacket", new Color(0.5f, 0.15f, 0.1f), 0f, 0.15f));
            F(r, "Laundry basket", 1.5f, -6.5f, 0.45f, 0.35f, 0f, 0.3f, HMat("basket", new Color(0.85f, 0.85f, 0.8f), 0f, 0.3f));
            Rug(r, 1.9f, -4.6f, 0.8f, 0.5f, HMat("door mat", new Color(0.3f, 0.25f, 0.2f), 0f, 0.05f, Carpet, 3f));
            FlushLight(r, 2f, -5.5f); RoomLight(r, new Vector3(2f, HouseCeilY - 0.35f, -5.5f), 3.8f);
            LightSwitch(r, Side.N, 2.52f);
            LightSwitch(r, Side.S, 1.98f);
        }

        Material galvFoil => HMat("foil duct", new Color(0.8f, 0.8f, 0.82f), 0.8f, 0.5f, PanelArt.Noise, 4f);

        void KitchenRoom(Room r)
        {
            var shaker = HMat("shaker blue", new Color(0.24f, 0.32f, 0.42f), 0f, 0.45f);
            float zBack = -4f - WallT;
            // base cabinets with a quartz top along the north wall, a range, sink and dishwasher in the run
            foreach (float cx in new[] { 5.14f, 7.26f })
            {
                F(r, "Base cabinets", cx, zBack - 0.3f, 1.28f, 0.6f, 0.1f, 0.77f, shaker, true);
                F(r, "Toe kick", cx, zBack - 0.27f, 1.28f, 0.54f, 0f, 0.1f, black);
                F(r, "Countertop", cx + (cx < 6.2f ? -0.005f : 0.005f), zBack - 0.315f, 1.29f, 0.65f, 0.87f, 0.04f, granite);
            }
            for (float x = 4.8f; x < 7.9f; x += 0.5f) if (Mathf.Abs(x - 6.2f) > 0.45f) F(r, "Cabinet seam", x, zBack - 0.6f, 0.006f, 0.01f, 0.12f, 0.7f, black);
            KitchenSinkRealAt(r, 6.2f, zBack, Side.N, shaker, granite, 0.84f, 0.64f, 0.6f);
            F(r, "Range", 4.92f, zBack - 0.33f, 0.76f, 0.66f, 0f, 0.92f, steel);
            F(r, "Cooktop", 4.92f, zBack - 0.33f, 0.74f, 0.6f, 0.92f, 0.01f, glassDark);
            F(r, "Oven window", 4.92f, zBack - 0.665f, 0.5f, 0.005f, 0.3f, 0.3f, glassDark);
            F(r, "Dishwasher", 6.93f, zBack - 0.605f, 0.6f, 0.01f, 0.1f, 0.75f, steel);
            // fridge in the corner, upper cabinets, microwave hood over the range
            F(r, "Fridge", 4.02f, zBack - 0.38f, 0.88f, 0.76f, 0f, 1.78f, steel, true);
            F(r, "Fridge seam", 4.02f, zBack - 0.765f, 0.006f, 0.01f, 0.75f, 1.0f, black);
            F(r, "Freezer seam", 4.02f, zBack - 0.765f, 0.88f, 0.01f, 0.72f, 0.01f, black);
            foreach (float dx in new[] { -0.04f, 0.04f })
                F(r, "Fridge handle", 4.02f + dx, zBack - 0.79f, 0.02f, 0.03f, 0.85f, 0.7f, steel);
            OnWall(r, Side.N, "Microwave", 4.92f, 1.62f, 0.76f, 0.42f, 0.38f, steel);
            OnWall(r, Side.N, "Microwave door", 4.84f, 1.62f, 0.5f, 0.3f, 0.385f, glassDark);
            OnWall(r, Side.N, "Upper cabinet", 5.45f, 1.85f, 0.3f, 0.75f, 0.33f, wWhite);
            OnWall(r, Side.N, "Upper cabinet", 7.35f, 1.85f, 1.1f, 0.75f, 0.33f, wWhite);
            OnWall(r, Side.N, "Cabinet over fridge", 4.02f, 2.08f, 0.88f, 0.36f, 0.6f, wWhite);
            var subway = HMat("subway tile", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f, Tile, 6f);
            OnWall(r, Side.N, "Backsplash", 5.05f, 1.17f, 1.1f, 0.6f, 0.008f, subway);
            OnWall(r, Side.N, "Backsplash", 7.35f, 1.17f, 1.1f, 0.6f, 0.008f, subway);
            OnWall(r, Side.N, "Backsplash", 6.2f, 0.98f, 1.2f, 0.18f, 0.008f, subway);
            // island with three stools and pendants over it
            F(r, "Island", 5.9f, -6.35f, 2.0f, 0.9f, 0.1f, 0.78f, shaker, true);
            F(r, "Island toe kick", 5.9f, -6.35f, 1.94f, 0.84f, 0f, 0.1f, black);
            F(r, "Island top", 5.9f, -6.45f, 2.1f, 1.1f, 0.88f, 0.04f, granite);
            for (int i = 0; i < 3; i++)
            {
                float x = 5.25f + i * 0.65f;
                if (!StoolModel(r, x, -7.2f, 0f))
                {
                    HC(r, "Stool seat", new Vector3(x, FloorY + 0.66f, -7.2f), 0.38f, 0.05f, wDark);
                    HC(r, "Stool post", new Vector3(x, FloorY + 0.33f, -7.2f), 0.05f, 0.62f, black);
                    HC(r, "Stool foot", new Vector3(x, FloorY + 0.01f, -7.2f), 0.36f, 0.02f, black);
                }
                Tube(r.T, r.Layer, "Pendant cord", new Vector3(x, HouseCeilY, -6.4f), new Vector3(x, HouseCeilY - 0.7f, -6.4f), 0.008f, black);
                HC(r, "Pendant", new Vector3(x, HouseCeilY - 0.8f, -6.4f), 0.22f, 0.2f, black);
                HC(r, "Pendant glow", new Vector3(x, HouseCeilY - 0.905f, -6.4f), 0.18f, 0.01f, GlowMat(r, new Color(1f, 0.92f, 0.78f)));
            }
            foreach (var (x, z) in new[] { (4.6f, -5.2f), (6.9f, -5.2f), (4.6f, -7.7f), (6.9f, -7.7f) }) CanLight(r, x, z);
            RoomLight(r, new Vector3(5.75f, HouseCeilY - 0.4f, -6.2f), 5.4f, 1.25f);
            // countertop receptacles: GFCI, 210.8(A)(6), on the 20 A small appliance circuits, 210.11(C)(1)
            Outlet(r, Side.N, 5.45f, 1.1f, OutletStyle.Gfci, 0.008f);
            Outlet(r, Side.N, 7.5f, 1.1f, OutletStyle.Gfci, 0.008f);
            LightSwitch(r, Side.W, -6.85f);
            Register(r, 7.5f, -8.3f);
            FClock(r, false, Side.N);   // v1.14: a wall clock, clear of the cabinets on the north wall
        }

        void DiningRoom(Room r)
        {
            Rug(r, 10f, -6.25f, 2.8f, 2.0f);
            Table(r, 10f, -6.25f, 1.8f, 0.95f, 0.76f, wDark);
            for (int i = 0; i < 2; i++)
            {
                float x = 9.45f + i * 1.1f;
                Chair(r, x, -5.55f, -1, false, wDark);
                Chair(r, x, -6.95f, 1, false, wDark);
            }
            Chair(r, 8.85f, -6.25f, 1, true, wDark);
            Chair(r, 11.15f, -6.25f, -1, true, wDark);
            float buffetTop = Dresser(r, 11.72f, -7.25f, 1.4f, 0.45f, 0.85f, false);   // buffet
            HC(r, "Vase", new Vector3(11.72f, FloorY + buffetTop + 0.12f, -7.25f), 0.12f, 0.24f, HMat("vase", new Color(0.2f, 0.45f, 0.5f), 0f, 0.8f));
            // chandelier: a ring of five arms with glowing candles
            Tube(r.T, r.Layer, "Chandelier chain", new Vector3(10f, HouseCeilY, -6.25f), new Vector3(10f, HouseCeilY - 0.6f, -6.25f), 0.01f, brass);
            HC(r, "Chandelier body", new Vector3(10f, HouseCeilY - 0.68f, -6.25f), 0.12f, 0.16f, brass);
            var glow = GlowMat(r, new Color(1f, 0.9f, 0.7f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                var tip = new Vector3(10f + Mathf.Cos(a) * 0.32f, HouseCeilY - 0.7f, -6.25f + Mathf.Sin(a) * 0.32f);
                Tube(r.T, r.Layer, "Arm", new Vector3(10f, HouseCeilY - 0.74f, -6.25f), tip, 0.015f, brass);
                HC(r, "Candle", tip + new Vector3(0, 0.06f, 0), 0.05f, 0.12f, glow);
            }
            HC(r, "Ceiling medallion", new Vector3(10f, HouseCeilY - 0.006f, -6.25f), 0.4f, 0.012f, wWhite);
            RoomLight(r, new Vector3(10f, HouseCeilY - 0.6f, -6.25f), 4.8f);
            Picture(r, Side.N, 8.7f, 1.55f, 0.5f, 0.7f, new Color(0.55f, 0.6f, 0.4f));
            Plant(r, 8.45f, -4.5f, 1.2f);
            F(r, "Front door mat", 11.55f, -5f, 0.5f, 0.8f, 0f, 0.012f, HMat("door mat", new Color(0.3f, 0.25f, 0.2f), 0f, 0.05f, Carpet, 3f));
            LightSwitch(r, Side.E, -5.65f);
            Register(r, 10f, -4.2f);
        }

        void HallwayRoom(Room r)
        {
            Rug(r, -1.5f, -7.75f, 7f, 0.8f, HMat("runner", new Color(0.45f, 0.18f, 0.15f), 0f, 0.05f, Carpet, 4f));
            foreach (float x in new[] { -4.5f, 0.5f })
            {
                FlushLight(r, x, -7.75f);
                RoomLight(r, new Vector3(x, HouseCeilY - 0.35f, -7.75f), 3.6f);
            }
            SmokeAlarm(r, -2.2f, -7.75f);
            // thermostat and pictures
            OnWall(r, Side.N, "Thermostat", -0.4f, 1.5f, 0.1f, 0.1f, 0.025f, porcelain);
            HB(r, "Thermostat screen", WP(r, Side.N, -0.4f, FloorY + 1.51f, WallT + 0.026f), WS(Side.N, 0.06f, 0.04f, 0.002f), HMat("thermostat screen", new Color(0.2f, 0.5f, 0.75f), 0f, 0.9f));
            Picture(r, Side.S, -5.2f, 1.5f, 0.6f, 0.45f, new Color(0.4f, 0.55f, 0.7f));
            Picture(r, Side.S, -1.9f, 1.5f, 0.5f, 0.5f, new Color(0.75f, 0.55f, 0.35f));
            Picture(r, Side.N, 0.8f, 1.5f, 0.45f, 0.6f, new Color(0.6f, 0.35f, 0.4f));
            // linen closet door at the far end
            OnWall(r, Side.W, "Linen closet door", -7.75f, 1.02f, 0.8f, 2.03f, 0.035f, HMat("door", new Color(0.96f, 0.96f, 0.94f), 0f, 0.45f));
            HC(r, "Closet knob", WP(r, Side.W, -7.45f, FloorY + 0.95f, WallT + 0.06f), 0.055f, 0.05f, HMat("brushed nickel", new Color(0.72f, 0.72f, 0.7f), 0.85f, 0.6f), new Vector3(0, 0, 90));
            LightSwitch(r, Side.S, -2.35f);
            LightSwitch(r, Side.N, 3.3f);
            AtticHatchBelow(r);
        }

        void MainBedroom(Room r)
        {
            Rug(r, -5.6f, -11.5f, 2.6f, 2.4f, HMat("main rug", new Color(0.82f, 0.8f, 0.75f), 0f, 0.05f, Carpet, 3f));
            Bed(r, -5.86f, -11.5f, 1.55f, 2.05f, false, -1, HMat("quilt", new Color(0.36f, 0.42f, 0.5f), 0f, 0.1f, Carpet, 2f));
            Nightstand(r, -6.7f, -10.35f);
            Nightstand(r, -6.7f, -12.65f);
            F(r, "Bench", -4.6f, -11.5f, 0.4f, 1.2f, 0f, 0.45f, fabricGray, true);
            Dresser(r, -2.3f, -10.15f, 1.4f, 0.48f, 0.8f, false);
            Tv(r, Side.E, -10.15f, 1.45f, 1.0f);
            if (!ArmchairModel(r, -6.4f, -13.35f, 90f, true, 0.8f))
            {
                F(r, "Armchair", -6.4f, -13.35f, 0.8f, 0.8f, 0f, 0.45f, fabricBlue, true);
                F(r, "Armchair back", -6.75f, -13.35f, 0.12f, 0.8f, 0.45f, 0.45f, fabricBlue);
            }
            for (int i = 0; i < 6; i++) OnWall(r, Side.N, "Bifold panel", -6.6f + i * 0.4f, 1.0f, 0.39f, 2.0f, 0.03f, wWhite);
            Picture(r, Side.W, -11.5f, 1.75f, 1.1f, 0.5f, new Color(0.7f, 0.65f, 0.55f));
            CeilingFan(r, -4.5f, -11.25f);
            RoomLight(r, new Vector3(-4.5f, HouseCeilY - 0.65f, -11.25f), 5.2f);
            SmokeAlarm(r, -4.5f, -9.6f);
            LightSwitch(r, Side.N, -3.62f);
            Register(r, -4.5f, -13.8f);
        }

        void MainBath(Room r)
        {
            VanityRealAt(r, -0.4f, -11.05f, Side.N, 1.6f, 0.55f, 0.6f, 2, wDark, granite);
            OnWall(r, Side.N, "Mirror", -0.4f, 1.45f, 1.5f, 0.8f, 0.01f, HMat("mirror", new Color(0.8f, 0.85f, 0.88f), 0.95f, 0.95f));
            OnWall(r, Side.N, "Vanity light", -0.4f, 2.0f, 0.9f, 0.08f, 0.1f, GlowMat(r, new Color(1f, 0.95f, 0.85f)));
            Outlet(r, Side.N, -1.4f, 1.05f, OutletStyle.Gfci);   // within 3 ft of the basin, 210.52(D)
            ToiletReal(r, 0.18f, -12.6f, -1);
            // glass shower in the corner
            ShowerPanRealAt(r, 0f, -13.95f, Side.S);
            var glass = HMat("shower glass", new Color(0.8f, 0.9f, 0.92f, 1f), 0.1f, 0.95f);
            F(r, "Shower glass", 0.0f, -13.04f, 0.9f, 0.012f, 0.08f, 1.9f, glass);
            F(r, "Shower glass", -0.45f, -13.5f, 0.012f, 0.9f, 0.08f, 1.9f, glass);
            OnWall(r, Side.S, "Shower tile", 0.0f, 1.0f, 0.9f, 2.0f, 0.006f, HMat("subway tile", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f, Tile, 6f));
            ExhaustFan(r, -0.9f, -12.3f);
            FlushLight(r, -0.9f, -13.2f); RoomLight(r, new Vector3(-0.75f, HouseCeilY - 0.4f, -12.5f), 3.4f);
            Rug(r, -0.6f, -12.1f, 1.0f, 0.6f, HMat("bath mat", new Color(0.85f, 0.85f, 0.82f), 0f, 0.05f, Carpet, 3f));
            LightSwitch(r, Side.W, -11.88f);
        }

        void HallBath(Room r)
        {
            // tub and shower along the back wall, toilet, vanity
            BathtubRealAt(r, -1.2f, -10.95f, Side.S, 1.52f, -1);
            F(r, "Tub tile", -1.2f, -10.9f, 1.52f, 0.02f, 0.5f, 1.5f, HMat("subway tile", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f, Tile, 6f));
            Tube(r.T, r.Layer, "Curtain rod", new Vector3(-1.94f, FloorY + 1.95f, -10.17f), new Vector3(-0.44f, FloorY + 1.95f, -10.17f), 0.02f, steel);
            F(r, "Shower curtain", -1.5f, -10.17f, 0.9f, 0.02f, 0.45f, 1.48f, HMat("curtain", new Color(0.85f, 0.9f, 0.92f), 0f, 0.1f, Carpet, 3f));
            ToiletReal(r, 0.18f, -9.5f, -1);
            VanityRealAt(r, -1.94f, -9.35f, Side.W, 0.9f, 0.52f, 0.56f, 1, wWhite, granite);
            OnWall(r, Side.W, "Mirror", -9.35f, 1.45f, 0.8f, 0.8f, 0.01f, HMat("mirror", new Color(0.8f, 0.85f, 0.88f), 0.95f, 0.95f));
            OnWall(r, Side.W, "Vanity light", -9.35f, 2.0f, 0.6f, 0.08f, 0.1f, GlowMat(r, new Color(1f, 0.95f, 0.85f)));
            Outlet(r, Side.W, -8.75f, 1.05f, OutletStyle.Gfci);
            OnWall(r, Side.E, "Towel bar", -10.2f, 1.2f, 0.6f, 0.025f, 0.06f, steel);
            OnWall(r, Side.E, "Towel", -10.2f, 1.0f, 0.4f, 0.4f, 0.05f, HMat("towel", new Color(0.2f, 0.45f, 0.55f), 0f, 0.1f, Carpet, 3f));
            ExhaustFan(r, -0.75f, -9.8f);
            RoomLight(r, new Vector3(-0.75f, HouseCeilY - 0.45f, -9.75f), 3.2f);
            LightSwitch(r, Side.N, -0.13f);
        }


        void ExhaustFan(Room r, float x, float z)
        {
            F(r, "Exhaust grille", x, z, 0.3f, 0.3f, HouseCeilY - FloorY - 0.015f, 0.012f, porcelain);
            for (int i = 0; i < 5; i++)
                F(r, "Grille slot", x - 0.1f + i * 0.05f, z, 0.012f, 0.24f, HouseCeilY - FloorY - 0.017f, 0.002f, HMat("slot", new Color(0.1f, 0.1f, 0.1f), 0f, 0.2f));
            ExhaustFanAbove(r, x, z);
        }

        void Office(Room r)
        {
            Bed(r, 2.4f, -12.0f, 1.37f, 1.95f, false, 1, HMat("guest quilt", new Color(0.6f, 0.5f, 0.42f), 0f, 0.1f, Carpet, 2f));
            Nightstand(r, 3.2f, -10.95f);
            Table(r, 0.86f, -9.95f, 0.6f, 1.3f, 0.75f, wLight, true, "metal_office_desk", 90f);   // you sit on its +x side
            Chair(r, 1.35f, -9.95f, -1, true, fabricGray);
            F(r, "Monitor stand", 0.75f, -9.95f, 0.15f, 0.2f, 0.75f, 0.08f, black);
            F(r, "Monitor", 0.72f, -9.95f, 0.03f, 0.62f, 0.86f, 0.38f, black);
            F(r, "Monitor screen", 0.737f, -9.95f, 0.002f, 0.58f, 0.88f, 0.34f, HMat("monitor screen", new Color(0.12f, 0.2f, 0.35f), 0f, 0.9f));
            F(r, "Keyboard", 1.0f, -9.95f, 0.15f, 0.42f, 0.75f, 0.02f, black);
            Bookshelf(r, 0.75f, -13.35f, 1.0f, 0.32f, 1.8f, false);
            Picture(r, Side.E, -12.0f, 1.6f, 0.9f, 0.5f, new Color(0.35f, 0.5f, 0.6f));
            FlushLight(r, 2f, -11.25f); RoomLight(r, new Vector3(2f, HouseCeilY - 0.35f, -11.25f), 4.4f);
            SmokeAlarm(r, 2f, -9.6f);
            LightSwitch(r, Side.N, 2.62f);
            Register(r, 2.8f, -13.8f);
        }

        void LivingRoom(Room r)
        {
            Rug(r, 6.1f, -11.25f, 3.4f, 2.6f, HMat("living rug", new Color(0.7f, 0.62f, 0.5f), 0f, 0.05f, Carpet, 3f));
            // media wall on the west side
            if (!ConsoleModel(r, 3.8f, -11.25f, 1.7f, 0.45f, 0.55f, false))
                F(r, "TV console", 3.8f, -11.25f, 0.45f, 1.7f, 0f, 0.55f, wDark, true);
            Tv(r, Side.W, -11.25f, 1.35f, 1.4f);
            HC(r, "Speaker", new Vector3(3.8f, FloorY + 0.63f, -10.6f), 0.1f, 0.16f, black);
            // sectional facing the TV, coffee table, armchair, floor lamp
            Sofa(r, 7.3f, -11.25f, 2.6f, true, -1, fabricGray);
            Sofa(r, 6.3f, -12.85f, 1.6f, false, 1, fabricGray);
            Table(r, 5.5f, -11.25f, 0.6f, 1.2f, 0.42f, wDark);
            if (!ArmchairModel(r, 4.5f, -13.25f, 0f, false))
            {
                F(r, "Armchair", 4.5f, -13.25f, 0.85f, 0.85f, 0f, 0.45f, fabricBlue, true);
                F(r, "Armchair back", 4.5f, -13.6f, 0.85f, 0.15f, 0.45f, 0.45f, fabricBlue);
            }
            HC(r, "Floor lamp pole", new Vector3(7.85f, FloorY + 0.75f, -13.3f), 0.025f, 1.5f, brass);
            HC(r, "Floor lamp base", new Vector3(7.85f, FloorY + 0.01f, -13.3f), 0.3f, 0.02f, brass);
            HC(r, "Floor lamp shade", new Vector3(7.85f, FloorY + 1.55f, -13.3f), 0.4f, 0.3f, HMat("lamp shade", new Color(0.95f, 0.92f, 0.85f), 0f, 0.1f));
            // fireplace on the east wall between the two small windows
            var stone = HMat("stone", new Color(0.55f, 0.52f, 0.48f), 0f, 0.2f, PanelArt.Noise, 3f);
            F(r, "Hearth", 11.6f, -11.25f, 0.7f, 1.9f, 0f, 0.12f, stone, true);
            OnWall(r, Side.E, "Fireplace surround", -11.25f, 0.65f, 1.6f, 1.3f, 0.12f, stone);
            OnWall(r, Side.E, "Firebox", -11.25f, 0.55f, 0.9f, 0.6f, 0.13f, black);
            HB(r, "Embers", WP(r, Side.E, -11.25f, FloorY + 0.3f, WallT + 0.1f), WS(Side.E, 0.6f, 0.05f, 0.1f), GlowMat(r, new Color(1f, 0.35f, 0.08f)));
            OnWall(r, Side.E, "Mantel", -11.25f, 1.35f, 1.9f, 0.08f, 0.22f, wDark);
            Picture(r, Side.E, -11.25f, 1.85f, 1.0f, 0.6f, new Color(0.45f, 0.55f, 0.45f));
            Bookshelf(r, 7.0f, -13.78f, 1.2f, 0.32f, 1.8f, true);
            Plant(r, 11.45f, -13.45f, 1.3f);
            Plant(r, 3.9f, -9.0f, 0.9f);
            CeilingFan(r, 7.75f, -11.25f);
            foreach (var (x, z) in new[] { (5.0f, -9.6f), (10.5f, -9.6f), (5.0f, -12.9f), (10.5f, -12.9f) }) CanLight(r, x, z);
            RoomLight(r, new Vector3(6.2f, HouseCeilY - 0.5f, -11.25f), 5.6f);
            RoomLight(r, new Vector3(10.0f, HouseCeilY - 0.5f, -11.25f), 5.0f, 0.9f);
            SmokeAlarm(r, 9.0f, -9.3f);
            LightSwitch(r, Side.N, 4.1f);
            LightSwitch(r, Side.S, 10.65f);
            Register(r, 5.5f, -13.8f);
            Register(r, 11.8f, -10.5f, false);
        }
    }
}
