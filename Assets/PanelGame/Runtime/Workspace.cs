// The 3D workspace around the panel: floor, a folding table with the materials you brought in from the van, your tool
// belt with a cushion-grip screwdriver set (no brand), and an orbit camera with quick views.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public enum HeldKind { None, Breaker, Cable, Connector, Driver, Pen, Meter, Tape, Clamp, WireNut, Device, Plate, Lever, Drill, Hammer, Stapler, NewBox, Fuse }

    public enum DriverKind { Flat14, Flat316, Square2, Phillips2, Torque }

    /// <summary>Something on the table or in the tool bag that you can pick up.</summary>
    public sealed class Pickup
    {
        public HeldKind Kind;
        public BreakerDef Breaker;
        public CableDef Cable;
        public CableKind ConnectorKind;
        public bool ConnectorLarge;   // 3/4 in (8 and 6 AWG cable) instead of 3/8 in
        public DriverKind Driver;
        public string Brand;
        public string Name;
        public GameObject Go;
        public Vector3 LabelOffset;
        public string Label;
        public bool Consumed;   // a breaker that is now in the panel (or a device or plate now on the wall)
        public DeviceDef Device; // a receptacle, switch, GFCI or disconnect in your bucket
        public string StockId;   // truck stock id for a device, plate or lever connectors (null: the old one off the wall)
        public BoxDef RoughBox;  // a new-work box from a stack on a rough-in job
    }

    public sealed partial class GameController
    {
        // ---- workspace layout (panel center is about 1.5 m off the floor) ----
        const float FloorY = -1.45f;
        static readonly Vector3 TableCenter = new Vector3(0.78f, -0.55f, -0.38f);   // table top surface
        static readonly Vector3 BagCenter = new Vector3(-0.55f, FloorY, -0.38f);    // bottom of the tool bag

        readonly List<Pickup> pickups = new List<Pickup>();
        Transform toolBagItems, tableItems;
        Pickup heldItem;

        // what you carried in from the van for this job: one entry per breaker, one per coil or bag
        readonly List<string> tableBreakers = new List<string>(), tableCables = new List<string>(), tableBags = new List<string>();
        public const int TableBreakerRoom = 7, TableCableRoom = 3, TableBagRoom = 3;

        // ---- camera rig ----
        Vector3 camTarget, camTargetGoal;
        float yaw, pitch, dist, yawGoal, pitchGoal, distGoal;
        float rightDrag;

        public static readonly Color GripColor = new Color(0.85f, 0.22f, 0.1f);   // two-tone cushion grip
        public static readonly Color GripBlack = new Color(0.05f, 0.05f, 0.05f);

        // ================= room =================

        void BuildWorkspace()
        {
            pickups.Clear();
            heldItem = null;
            BuildGarage();
            BuildTable();
            BuildToolBag();
        }

        void BuildTable()
        {
            // v1.6: a scuffed plywood job table on a black steel frame, not a white slab
            var top = Surfaces.Dress(PanelArt.Mat(new Color(0.74f, 0.58f, 0.4f), 0f, 0.25f), Surface.Plywood, 1.2f);
            var edge = PanelArt.Mat(new Color(0.12f, 0.12f, 0.13f), 0.3f, 0.35f);
            var steel = PanelArt.Mat(new Color(0.14f, 0.14f, 0.15f), 0.6f, 0.4f, true, 3f);
            var c = TableCenter;
            NoCollider(Box("Table top", c - new Vector3(0, 0.015f, 0), new Vector3(0.9f, 0.03f, 0.5f), top));
            foreach (var dz in new[] { -0.252f, 0.252f })
                NoCollider(Box("Table edge", c + new Vector3(0, -0.02f, dz), new Vector3(0.92f, 0.04f, 0.006f), edge));
            foreach (var dx in new[] { -0.457f, 0.457f })
                NoCollider(Box("Table edge", c + new Vector3(dx, -0.02f, 0), new Vector3(0.006f, 0.04f, 0.5f), edge));
            NoCollider(Box("Table stretcher", new Vector3(c.x, FloorY + 0.18f, c.z), new Vector3(0.84f, 0.025f, 0.025f), steel));
            foreach (var dx in new[] { -0.42f, 0.42f })
            foreach (var dz in new[] { -0.22f, 0.22f })
            {
                float h = c.y - FloorY;
                NoCollider(Box("Table leg", new Vector3(c.x + dx, FloorY + h / 2f, c.z + dz), new Vector3(0.025f, h, 0.025f), steel));
            }
            tableItems = null;
            BuildTableItems();
        }

        /// <summary>Lays out what you brought in from the van: breakers face up along the front, coils at the back, bags of
        /// connectors and wire nuts on the right. Called again whenever you take something to or from the van.</summary>
        void BuildTableItems()
        {
            if (tableItems != null)
            {
                if (heldItem != null && heldItem.Go != null && heldItem.Go.transform.IsChildOf(tableItems)) heldItem = null;
                pickups.RemoveAll(p => p.Go == null || p.Go.transform.IsChildOf(tableItems));
                Destroy(tableItems.gameObject);
            }
            tableItems = new GameObject("Table items").transform;
            bucketShown = false;
            tableItems.SetParent(root, false);
            // a rough-in job: it all goes on the bonus room floor (RoughWork.cs)
            if (Site != null) { BuildRoughMaterials(); return; }
            // a job at a wall box: what you carried in sits in a bucket by the box instead (BoxWork.cs). On a service call
            // your bucket shows up once you've opened the box up (it's where the plate goes)
            if (job.Box != null && (job.IsDeviceJob || oldPlateOff)) { BuildBucketItems(); return; }
            var c = TableCenter;

            // breakers face up along the front of the table; labels alternate height so neighbors don't overlap
            float bx = c.x - 0.39f;
            int bi = 0;
            var installed = job.NewBreakerSlot?.Breaker;
            bool installedShown = false;
            foreach (var def in tableBreakers.Select(Catalog.Breaker))
            {
                var go = new GameObject($"Bench {def.Name}");
                go.transform.SetParent(tableItems, false);
                go.transform.localPosition = new Vector3(bx, c.y, c.z - 0.17f);
                // lying face up: depth is vertical, the 1 in width (2 in for a 2-pole) runs front to back
                float wz = def.TwoPole ? 0.05f : 0.025f;
                NoCollider(Box("Body", new Vector3(0, 0.026f, 0), new Vector3(0.086f, 0.052f, wz), M.BreakerBody, go.transform));
                NoCollider(Box("Face", new Vector3(0.012f, 0.054f, 0), new Vector3(0.046f, 0.004f, wz - 0.002f), M.BreakerFace, go.transform));
                NoCollider(Box("Handle", new Vector3(0.012f, 0.061f, 0), new Vector3(0.009f, 0.012f, def.TwoPole ? 0.038f : 0.015f), M.Handle, go.transform));
                if (def.TwoPole) NoCollider(Box("Seam", new Vector3(-0.02f, 0.0525f, 0), new Vector3(0.04f, 0.002f, 0.001f), M.SlotDark, go.transform));
                if (def.Protection != Protection.Standard)
                    NoCollider(Box("Test button", new Vector3(-0.024f, 0.055f, 0), new Vector3(0.008f, 0.005f, 0.011f), M.AfciButton, go.transform));
                if (def.BrandFamily != Catalog.PanelBrand) // the off-brand one is a different gray
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial == M.BreakerBody) r.sharedMaterial = PanelArt.Mat(new Color(0.22f, 0.22f, 0.24f), 0f, 0.4f);
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.033f, 0); col.size = new Vector3(0.09f, 0.068f, wz + 0.005f);
                string tag = def.Protection switch { Protection.AFCI => " AFCI", Protection.GFCI => " GFCI", Protection.DualFunction => " DF", _ => "" };
                var pk = new Pickup { Kind = HeldKind.Breaker, Breaker = def, Name = def.Name, Label = def.Amps + "A" + (def.TwoPole ? " 2-pole" : "") + tag, LabelOffset = new Vector3(0, 0.085f + (bi % 2) * 0.035f, 0) };
                AddPickup(go, pk, $"{def.Name}  (${def.Price} at the counter)");
                // the one in the panel is still yours: it isn't on the table
                if (def == installed && !installedShown) { installedShown = true; pk.Consumed = true; go.SetActive(false); }
                bx += 0.1f;
                bi++;
            }

            // coils of cable: NM-B (Romex) and MC
            float cx = c.x - 0.33f;
            foreach (var def in tableCables.Select(Catalog.Cable))
            {
                var jacket = JacketColor(def);
                var go = new GameObject($"Coil {def.Name}");
                go.transform.SetParent(tableItems, false);
                go.transform.localPosition = new Vector3(cx, c.y, c.z + 0.12f);
                var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coil.transform.SetParent(go.transform, false);
                coil.transform.localPosition = new Vector3(0, 0.03f, 0);
                coil.transform.localScale = new Vector3(0.2f, 0.03f, 0.2f);
                coil.GetComponent<Renderer>().sharedMaterial = def.Kind == CableKind.MC ? M.Armor : PanelArt.Mat(jacket, 0f, 0.35f);
                NoCollider(coil);
                if (def.Kind == CableKind.MC)
                    for (int k = 0; k < 3; k++) // the wraps of a coiled armored cable
                    {
                        var wrap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        wrap.transform.SetParent(go.transform, false);
                        wrap.transform.localPosition = new Vector3(0, 0.0605f, 0);
                        float d = 0.19f - k * 0.03f;
                        wrap.transform.localScale = new Vector3(d, 0.0008f, d);
                        wrap.GetComponent<Renderer>().sharedMaterial = k % 2 == 0 ? M.SlotDark : M.Armor;
                        NoCollider(wrap);
                    }
                var hole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                hole.transform.SetParent(go.transform, false);
                hole.transform.localPosition = new Vector3(0, 0.031f, 0);
                hole.transform.localScale = new Vector3(0.1f, 0.0305f, 0.1f);
                hole.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.6f, 0.55f, 0.45f), 0f, 0.2f); // cardboard core
                NoCollider(hole);
                // shrink wrap band
                NoCollider(Box("Wrap", new Vector3(0, 0.032f, 0), new Vector3(0.03f, 0.062f, 0.205f), PanelArt.Mat(new Color(0.9f, 0.9f, 0.9f, 1f), 0f, 0.9f), go.transform));
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.03f, 0); col.size = new Vector3(0.2f, 0.065f, 0.2f);
                AddPickup(go, new Pickup { Kind = HeldKind.Cable, Cable = def, Name = def.Name, Label = def.Short, LabelOffset = new Vector3(0, 0.08f, 0) },
                    $"{def.Name}: {profile.Truck.Count(def.Id)} ft on the truck, this run takes {job.CableFeet} ft (${def.PerFoot:0.00}/ft)");
                cx += 0.22f;
            }

            // bags of connectors and the box of wire nuts down the right side
            float bz = c.z + 0.17f;
            foreach (var id in tableBags)
            {
                var at = new Vector3(c.x + 0.36f, c.y, bz);
                if (id == "wirenut") BuildWireNutBox(at);
                else BuildConnectorBag(at, id.StartsWith("mcc") ? CableKind.MC : CableKind.NM, id.EndsWith("34"));
                bz -= 0.15f;
            }
        }

        /// <summary>A box of twist-on wire nuts: cap the end of a conductor this circuit doesn't use.</summary>
        void BuildWireNutBox(Vector3 at)
        {
            var box = new GameObject("Wire nut box");
            box.transform.SetParent(tableItems, false);
            box.transform.localPosition = at;
            NoCollider(Box("Box", new Vector3(0, 0.025f, 0), new Vector3(0.09f, 0.05f, 0.12f), PanelArt.Mat(new Color(0.85f, 0.75f, 0.2f), 0f, 0.4f), box.transform));
            NoCollider(Box("Window", new Vector3(0, 0.0505f, 0.01f), new Vector3(0.06f, 0.001f, 0.07f), PanelArt.Mat(new Color(0.9f, 0.9f, 0.92f), 0f, 0.9f), box.transform));
            for (int i = 0; i < 6; i++)   // a few nuts showing through the window
            {
                var nut = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                nut.transform.SetParent(box.transform, false);
                nut.transform.localPosition = new Vector3(-0.02f + (i % 3) * 0.02f, 0.052f, -0.01f + (i / 3) * 0.035f);
                nut.transform.localScale = new Vector3(0.014f, 0.004f, 0.014f);
                nut.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? M.NutYellow : M.NutRed;
                NoCollider(nut);
            }
            var col = box.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.03f, 0); col.size = new Vector3(0.09f, 0.06f, 0.12f);
            AddPickup(box, new Pickup { Kind = HeldKind.WireNut, Name = "Wirewell wire nuts", Label = "Wire nuts", LabelOffset = new Vector3(0, 0.07f, 0) },
                $"Wirewell twist-on wire nuts: {profile.Truck.Count("wirenut")} on the truck. Cap a conductor this circuit doesn't use.");
        }

        static Color JacketColor(CableDef def) => def.JacketColor switch
        {
            "yellow" => new Color(0.95f, 0.78f, 0.12f),
            "orange" => new Color(0.95f, 0.45f, 0.1f),
            "black" => new Color(0.06f, 0.06f, 0.06f),
            "armor" => new Color(0.7f, 0.72f, 0.74f),
            _ => new Color(0.94f, 0.94f, 0.91f),
        };

        void BuildConnectorBag(Vector3 at, CableKind kind, bool large)
        {
            bool mc = kind == CableKind.MC;
            var bag = new GameObject(mc ? "MC connector bag" : "Connector bag");
            bag.transform.SetParent(tableItems, false);
            bag.transform.localPosition = at;
            NoCollider(Box("Bag", new Vector3(0, 0.012f, 0), new Vector3(0.1f, 0.024f, 0.13f), PanelArt.Mat(new Color(0.85f, 0.88f, 0.9f), 0f, 0.95f), bag.transform));
            for (int i = 0; i < 4; i++)
            {
                var conn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                conn.transform.SetParent(bag.transform, false);
                conn.transform.localPosition = new Vector3(-0.025f + (i % 2) * 0.05f, 0.026f, -0.03f + (i / 2) * 0.06f);
                conn.transform.localScale = (mc ? new Vector3(0.03f, 0.011f, 0.03f) : new Vector3(0.026f, 0.008f, 0.026f)) * (large ? 1.3f : 1f);
                conn.GetComponent<Renderer>().sharedMaterial = M.Zinc;
                NoCollider(conn);
            }
            var bcol = bag.AddComponent<BoxCollider>();
            bcol.center = new Vector3(0, 0.02f, 0); bcol.size = new Vector3(0.1f, 0.04f, 0.13f);
            string size = large ? "3/4 in" : "3/8 in", fits = large ? "8 and 6 AWG" : "14 through 10 AWG";
            if (mc)
                AddPickup(bag, new Pickup { Kind = HeldKind.Connector, ConnectorKind = CableKind.MC, ConnectorLarge = large, Name = $"{size} MC cable connector", Label = $"{size} MC conn.", LabelOffset = new Vector3(0, 0.06f, 0) },
                    $"Bag of {size} MC cable connectors (listed for armored cable, fits {fits})");
            else
                AddPickup(bag, new Pickup { Kind = HeldKind.Connector, ConnectorKind = CableKind.NM, ConnectorLarge = large, Name = $"{size} Romex connector", Label = $"{size} Romex conn.", LabelOffset = new Vector3(0, 0.06f, 0) },
                    $"Bag of {size} Romex (NM cable) connectors (fits {fits})");
        }

        void AddPickup(GameObject go, Pickup p, string tooltip)
        {
            p.Go = go;
            pickups.Add(p);
            MakeClickable(go, p, tooltip);
        }

        // ================= tool bag and screwdrivers =================

        /// <summary>Your tools ride on the tool belt around your waist (FirstPerson.cs).</summary>
        void BuildToolBag() => RebuildToolBag();

        /// <summary>Fills the tool belt with the tools you own. Called again when you buy a tool.</summary>
        void RebuildToolBag()
        {
            if (toolBagItems != null)
            {
                if (heldItem != null && (heldItem.Kind == HeldKind.Driver || heldItem.Kind == HeldKind.Pen || heldItem.Kind == HeldKind.Meter || heldItem.Kind == HeldKind.Tape || heldItem.Kind == HeldKind.Clamp
                    || heldItem.Kind == HeldKind.Drill || heldItem.Kind == HeldKind.Hammer || heldItem.Kind == HeldKind.Stapler)) heldItem = null;
                pickups.RemoveAll(p => p.Go != null && p.Go.transform.IsChildOf(toolBagItems));
                Destroy(toolBagItems.gameObject);
            }
            toolBagItems = new GameObject("Tool belt items").transform;
            toolBagItems.SetParent(belt, false);
            // rough-in: the drill, the hammer and the staple gun ride on the belt instead of the screwdrivers (RoughWork.cs)
            if (Site != null) { BuildRoughBelt(); return; }

            bool kestrel = profile.Has("kestrel-drivers");
            string brand = kestrel ? "Kestrel" : "Ironside";
            var items = new List<(DriverKind kind, string name, float shaft, string brand)>();
            items.Add((DriverKind.Flat14, $"{brand} 1/4 in cabinet-tip screwdriver", 0.15f, brand));
            if (kestrel) items.Add((DriverKind.Flat316, "Kestrel 3/16 in cabinet-tip screwdriver", 0.1f, brand));
            if (kestrel) items.Add((DriverKind.Square2, "Kestrel #2 square-tip screwdriver", 0.1f, brand));
            items.Add((DriverKind.Phillips2, $"{brand} #2 Phillips screwdriver", 0.1f, brand));
            if (profile.Has("ironside-torque")) items.Add((DriverKind.Torque, "Ironside torque screwdriver (in-lb, interchangeable bits)", 0.08f, "Ironside"));

            bool pen = profile.Has("ironside-pen"), fine = profile.Has("ohmline-multimeter"), clamp = profile.Has("ohmline-clamp");
            int n = items.Count + (pen ? 1 : 0) + (pen || fine ? 1 : 0) + (clamp ? 1 : 0);
            n += 1; // the tape
            int i = 0;
            Vector3 Slot(int k)
            {
                var at = BeltSlot(k, n);
                AddPouch(at);
                return at + new Vector3(0, -0.06f, 0);   // tools ride in their pouches, handles up
            }

            foreach (var (kind, name, shaft, br) in items)
            {
                var go = BuildScrewdriver(kind, shaft, br == "Kestrel");
                go.transform.SetParent(toolBagItems, false);
                go.transform.localPosition = Slot(i++);
                AddPickup(go, new Pickup { Kind = HeldKind.Driver, Driver = kind, Brand = br, Name = name, Label = DriverShort(kind), LabelOffset = new Vector3(0, 0.27f, 0) }, name);
            }
            if (pen)
            {
                var go = BuildMeter("Voltage pen", new Vector3(0.016f, 0.15f, 0.016f), new Color(0.15f, 0.45f, 0.85f), new Color(0.95f, 0.95f, 0.95f));
                go.transform.SetParent(toolBagItems, false);
                go.transform.localPosition = Slot(i++);
                AddPickup(go, new Pickup { Kind = HeldKind.Pen, Brand = "Ironside", Name = "Ironside non-contact voltage pen", Label = "Pen", LabelOffset = new Vector3(0, 0.2f, 0) }, "Ironside non-contact voltage pen: beeps near anything live");
            }
            if (pen || fine)
            {
                // the Ohmline replaces the basic Ironside meter once you buy it
                var go = fine ? BuildMeter("Multimeter", new Vector3(0.075f, 0.16f, 0.04f), new Color(0.22f, 0.26f, 0.3f), new Color(0.1f, 0.65f, 0.65f))
                              : BuildMeter("Multimeter", new Vector3(0.07f, 0.15f, 0.04f), new Color(0.15f, 0.15f, 0.16f), new Color(0.95f, 0.6f, 0.1f));
                go.transform.SetParent(toolBagItems, false);
                go.transform.localPosition = Slot(i++);
                string name = fine ? "Ohmline digital multimeter" : "Ironside basic multimeter";
                AddPickup(go, new Pickup { Kind = HeldKind.Meter, Brand = fine ? "Ohmline" : "Ironside", Name = name, Label = "Meter", LabelOffset = new Vector3(0, 0.21f, 0) },
                    name + ": touch two points (or a receptacle) to read volts; M switches to ohms");
            }
            if (clamp)
            {
                var go = BuildMeter("Clamp meter", new Vector3(0.06f, 0.2f, 0.035f), new Color(0.22f, 0.26f, 0.3f), new Color(0.1f, 0.65f, 0.65f));
                go.transform.SetParent(toolBagItems, false);
                go.transform.localPosition = Slot(i++);
                AddPickup(go, new Pickup { Kind = HeldKind.Clamp, Brand = "Ohmline", Name = "Ohmline clamp meter", Label = "Clamp", LabelOffset = new Vector3(0, 0.25f, 0) },
                    "Ohmline clamp meter: close the jaws around one conductor to read its amps");
            }

            // a roll of black electrical tape on the floor beside the bag
            {
                var go = new GameObject("Electrical tape");
                go.transform.SetParent(toolBagItems, false);
                go.transform.localPosition = Slot(i++) + new Vector3(0, 0.05f, 0);
                go.transform.localRotation = Quaternion.Euler(90f, 0, 0);   // hangs on a belt clip
                var roll = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                roll.transform.SetParent(go.transform, false);
                roll.transform.localPosition = new Vector3(0, 0.0095f, 0);
                roll.transform.localScale = new Vector3(0.06f, 0.0095f, 0.06f);
                roll.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.03f, 0.03f, 0.03f), 0f, 0.75f);
                NoCollider(roll);
                var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                core.transform.SetParent(go.transform, false);
                core.transform.localPosition = new Vector3(0, 0.0097f, 0);
                core.transform.localScale = new Vector3(0.038f, 0.0098f, 0.038f);
                core.GetComponent<Renderer>().sharedMaterial = PanelArt.Mat(new Color(0.75f, 0.7f, 0.6f), 0f, 0.2f);
                NoCollider(core);
                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0, 0.01f, 0); col.size = new Vector3(0.07f, 0.03f, 0.07f);
                AddPickup(go, new Pickup { Kind = HeldKind.Tape, Name = "Black electrical tape", Label = "Tape", LabelOffset = new Vector3(0, 0.07f, 0) },
                    "Black electrical tape: re-mark a white wire used as a hot (200.7(C)(1))");
            }
        }

        /// <summary>A simple handheld meter standing in the bag: body, accent band, screen.</summary>
        GameObject BuildMeter(string name, Vector3 size, Color body, Color accent)
        {
            var go = new GameObject(name);
            NoCollider(Box("Body", new Vector3(0, size.y / 2, 0), size, PanelArt.Mat(body, 0f, 0.4f), go.transform));
            NoCollider(Box("Band", new Vector3(0, size.y * 0.85f, 0), new Vector3(size.x * 1.04f, size.y * 0.12f, size.z * 1.04f), PanelArt.Mat(accent, 0f, 0.45f), go.transform));
            if (size.x > 0.03f) NoCollider(Box("Screen", new Vector3(0, size.y * 0.62f, -size.z / 2 - 0.001f), new Vector3(size.x * 0.7f, size.y * 0.22f, 0.002f), PanelArt.Mat(new Color(0.6f, 0.68f, 0.6f), 0f, 0.8f), go.transform));
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, size.y / 2, 0); col.size = size + new Vector3(0.01f, 0.01f, 0.01f);
            return go;
        }

        static string DriverShort(DriverKind k) => k switch
        {
            DriverKind.Flat14 => "1/4\"",
            DriverKind.Flat316 => "3/16\"",
            DriverKind.Square2 => "#2 sq",
            DriverKind.Phillips2 => "#2 PH",
            _ => "Torque",
        };

        /// <summary>Screwdriver standing up: tip at the origin, handle on top. Cushion-grip style, two-tone, no brand.</summary>
        GameObject BuildScrewdriver(DriverKind kind, float shaftLen, bool cushionGrip)
        {
            var go = new GameObject(kind.ToString());
            var chrome = PanelArt.Mat(new Color(0.8f, 0.8f, 0.82f), 1f, 0.8f);
            var black = PanelArt.Mat(GripBlack, 0f, 0.35f);
            // Kestrel: two-tone cushion grip; Ironside: plain blue acetate handle
            var grip = PanelArt.Mat(cushionGrip ? GripColor : new Color(0.12f, 0.25f, 0.6f), 0f, cushionGrip ? 0.3f : 0.75f);
            bool torque = kind == DriverKind.Torque;

            void Cyl(string n, float y0, float len, float dia, Material m)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                c.name = n;
                c.transform.SetParent(go.transform, false);
                c.transform.localPosition = new Vector3(0, y0 + len / 2f, 0);
                c.transform.localScale = new Vector3(dia, len / 2f, dia);
                c.GetComponent<Renderer>().sharedMaterial = m;
                Destroy(c.GetComponent<Collider>());
            }

            // tip
            float tipLen = 0.012f;
            var tip = Box("Tip", new Vector3(0, tipLen / 2, 0), kind == DriverKind.Flat14 ? new Vector3(0.0064f, tipLen, 0.0012f)
                : kind == DriverKind.Flat316 ? new Vector3(0.0048f, tipLen, 0.001f) : new Vector3(0.004f, tipLen, 0.004f), chrome, go.transform);
            if (kind == DriverKind.Phillips2) tip.transform.localRotation = Quaternion.Euler(0, 45f, 0);
            NoCollider(tip);
            float shaftDia = kind == DriverKind.Flat14 ? 0.0064f : 0.005f;
            Cyl("Shaft", tipLen, shaftLen, shaftDia, chrome);
            float y = tipLen + shaftLen;
            if (torque)
            {
                Cyl("Bit holder", y, 0.02f, 0.012f, chrome); y += 0.02f;
                Cyl("Scale collar", y, 0.03f, 0.03f, PanelArt.Mat(new Color(0.75f, 0.76f, 0.78f), 0.8f, 0.5f)); y += 0.03f;
                Cyl("Handle", y, 0.09f, 0.036f, black);
                Cyl("Grip band", y + 0.02f, 0.05f, 0.038f, grip);
                y += 0.09f;
            }
            else
            {
                // ferrule, black core with two cushion-grip panels, black cap
                Cyl("Ferrule", y, 0.008f, 0.014f, black); y += 0.008f;
                Cyl("Handle core", y, 0.1f, 0.028f, black);
                Cyl("Cushion grip", y + 0.012f, 0.07f, 0.0305f, grip);
                for (int i = 0; i < (cushionGrip ? 3 : 0); i++) // flutes give the cushion grip its tri-lobe look
                {
                    var flute = Box("Flute", new Vector3(0, y + 0.047f, 0), new Vector3(0.006f, 0.065f, 0.032f), black, go.transform);
                    flute.transform.localRotation = Quaternion.Euler(0, i * 60f, 0);
                    NoCollider(flute);
                }
                y += 0.1f;
                Cyl("Cap", y, 0.006f, 0.026f, black);
                y += 0.006f;
            }
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, y / 2, 0);
            col.size = new Vector3(0.04f, y, 0.04f);
            return go;
        }

        // ================= holding and putting back =================

        void PickUp(Pickup p)
        {
            if (heldItem != null) PutBack();
            held = null;
            heldItem = p;
            p.Go.SetActive(false);
            if (p.Kind == HeldKind.Meter || p.Kind == HeldKind.Clamp) ResetMeters();
            bool box = job.Box != null;
            Say($"Picked up: {p.Name}. " + (RoughPickupHint(p) ?? (p.Kind == HeldKind.Meter ? "Click a point for the red probe, then another for the black, or click a receptacle. M switches volts and ohms. "
                : p.Kind == HeldKind.Clamp ? "Click a conductor to close the jaws around it. " : p.Kind == HeldKind.Pen ? "Hold it to a wire, a terminal or a receptacle. "
                : p.Kind == HeldKind.WireNut && box ? "Click the bare ends of the wires to twist together (one alone gets capped). "
                : p.Kind == HeldKind.WireNut ? "Click the bare end of a conductor you won't use to twist a nut on it (click again to take it off). "
                : p.Kind == HeldKind.Lever ? "Click the bare ends of the wires to join: each one goes in a port of a 3-port connector. "
                : p.Kind == HeldKind.Device ? (p.Device.HasLugs ? "Click the junction box to hang it in its place. " : p.Device.Kind == DeviceKind.Transformer ? "Click the junction box to mount it on its knockout. " : p.Device.Kind == DeviceKind.SmokeAlarm ? "Click the ceiling box to plug its new harness in. " : p.Device.Kind == DeviceKind.CeilingFan ? "Click the ceiling box to hang it on its bracket. " : p.Device.Kind == DeviceKind.FanBrace ? "Click the ceiling box to swap it for the brace and fan box. " : "Click the open box to set it out in front, ready for its wires. ")
                : p.Kind == HeldKind.Fuse ? "Click a pair of empty fuse clips in the open disconnect. "
                : p.Kind == HeldKind.Plate ? "Click the box to screw it on (the device has to be screwed in first). " : "")) + "Right-click puts it back.");
        }

        void PutBack()
        {
            if (heldItem == null) return;
            if (heldItem.Kind == HeldKind.Meter || heldItem.Kind == HeldKind.Clamp) ResetMeters();
            if (heldItem.Kind == HeldKind.Cable && pullFrom != null) { pullFrom = null; pullVia.Clear(); RebuildRough(); }
            heldItem.Go.SetActive(!heldItem.Consumed);
            Say($"Put back: {heldItem.Name}.");
            heldItem = null;
        }

        /// <summary>A breaker removed from the panel goes back on the table.</summary>
        void ReturnBreaker(BreakerDef def)
        {
            var p = pickups.FirstOrDefault(x => x.Kind == HeldKind.Breaker && x.Breaker == def && x.Consumed)
                 ?? pickups.FirstOrDefault(x => x.Kind == HeldKind.Breaker && x.Breaker == def);
            if (p == null) return;
            p.Consumed = false;
            if (heldItem != p) p.Go.SetActive(true);
        }

        static bool DriverFits(DriverKind d, Terminal t, out string why)
        {
            why = null;
            if (d == DriverKind.Torque) return true; // interchangeable bits
            if (t.InBox)
            {
                // a device's terminal screws take a #2 Phillips, a square or a flat blade; a disconnect's box lugs and its
                // ground bar are slotted
                bool slotted = t.Label != null && (t.Label.Contains("lug") || t.Label.Contains("ground bar"));
                if (slotted && (d == DriverKind.Square2 || d == DriverKind.Phillips2)) { why = "The disconnect's lugs and ground bar screws are slotted. Use a flat blade (or the torque screwdriver)."; return false; }
                return true;
            }
            if (t.Kind == TerminalKind.BreakerLug)
            {
                // breaker load screws are square-drive / slotted combination heads
                if (d == DriverKind.Phillips2) { why = "A Phillips tip will not seat in a square/slot combo screw."; return false; }
                return true;
            }
            // bar screws are slotted
            if (d == DriverKind.Square2 || d == DriverKind.Phillips2) { why = "The neutral and ground bar screws are slotted. Use a flat blade."; return false; }
            return true;
        }

        // ================= camera =================

        void InitCameraRig()
        {
            SetView(new Vector3(0.02f, 0f, 0f), 0f, 0f, 0.95f, true);
        }

        void SetView(Vector3 target, float y, float p, float d, bool snap = false)
        {
            camTargetGoal = target; yawGoal = y; pitchGoal = p; distGoal = d;
            if (snap) { camTarget = target; yaw = y; pitch = p; dist = d; ApplyCamera(); }
        }

        void ViewPanel() { LeaveBoxView(); if (walkMode && !InGarage) ResetPlayer(); if (walkMode) FacePoint(new Vector3(0.02f, 0f, 0f)); else SetView(new Vector3(0.02f, 0f, 0f), 0f, 0f, 0.95f); }
        void ViewTable() { LeaveBoxView(); if (walkMode && !InGarage) ResetPlayer(); if (walkMode) FacePoint(TableCenter); else SetView(TableCenter + new Vector3(0, 0.02f, 0), 0f, 50f, 1.0f); }

        /// <summary>From the close-up at a box back to walking, where you stand.</summary>
        void LeaveBoxView()
        {
            if (!boxView) return;
            boxView = false;
            walkMode = true;
            cam.fieldOfView = fpFov;
        }

        void ViewBag()
        {
            LeaveBoxView();
            if (walkMode) { fpPitch = 72f; return; }   // look down at your belt
            SetView(belt.position, 0f, 40f, 0.95f);
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (walkMode && player != null) { ApplyWalkCamera(); return; }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 8f);
            camTarget = Vector3.Lerp(camTarget, camTargetGoal, k);
            yaw = Mathf.LerpAngle(yaw, yawGoal, k);
            pitch = Mathf.Lerp(pitch, pitchGoal, k);
            dist = Mathf.Lerp(dist, distGoal, k);
            ApplyCamera();
        }

        void ApplyCamera()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0);
            var pos = camTarget + rot * new Vector3(0, 0, -dist);
            if (!boxView) pos = ClampToGarage(pos);   // up close at a box in the house, the camera is in that room
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(camTarget - pos));
        }

        void OrbitBy(Vector2 delta)
        {
            yawGoal += delta.x * 0.25f;
            pitchGoal = Mathf.Clamp(pitchGoal + delta.y * 0.25f, boxView && job?.Box != null && job.Box.CeilingSite ? -85f : -30f, 80f);   // looking up at a ceiling box
            yaw = yawGoal; pitch = pitchGoal;
        }

        void Zoom(float delta)
        {
            distGoal = Mathf.Clamp(distGoal * (1f + delta * 0.04f), boxView ? 0.12f : 0.22f, boxView ? 0.9f : 2.0f);
            if (delta < 0)
            {
                // drift toward what is under the mouse so small terminals are easy to reach
                var ray = cam.ScreenPointToRay(ScreenMouse());
                Vector3 p;
                if (Physics.Raycast(ray, out var hit, 10f)) p = hit.point;
                else if (new Plane(Vector3.back, Vector3.zero).Raycast(ray, out float dd)) p = ray.GetPoint(dd);
                else return;
                camTargetGoal = Vector3.Lerp(camTargetGoal, p, 0.18f);
            }
        }

        void DrawPickupLabels()
        {
            foreach (var p in pickups)
                if (p.Go.activeInHierarchy && p.Label != null)
                {
                    // materials (breakers, Romex, connectors) get blue labels so they stand out from the tools
                    bool material = p.Kind == HeldKind.Breaker || p.Kind == HeldKind.Cable || p.Kind == HeldKind.Connector || p.Kind == HeldKind.WireNut
                                    || p.Kind == HeldKind.Device || p.Kind == HeldKind.Plate || p.Kind == HeldKind.Lever || p.Kind == HeldKind.NewBox || p.Kind == HeldKind.Fuse;
                    if (material) WorldLabel(p.Go.transform.position + p.LabelOffset, p.Label, materialLabel, 150);
                    else WorldLabel(p.Go.transform.position + p.LabelOffset, p.Label);
                }
        }
    }
}
