// Device work orders (v0.4): the box in a wall of the house (or the junction box beside the garage water heater) that a
// device job, or the back-stab service call, is about. The job's receptacle or switch disappears from the wall and this rig
// takes its place: a box cut into the drywall with the old device in it, its plate, the cables coming in, splices and
// pigtails. You take the plate off, pull the device out on its wires, move the wires to the new device (screws, LINE and
// LOAD, splices with lever connectors or wire nuts), screw it back in and put a plate on. It is all solved live
// (Core/Electric.cs), so your meter and pen read the real thing at every screw and wire end.
//
// The materials for a device job ride in your bucket, which you set down by the box (it stands in for the garage table).
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using Grid = PanelGame.Core.Grid;   // not UnityEngine.Grid

namespace PanelGame
{
    /// <summary>A part of the work box you can click: plate, box, face, mount, body, slider, handle, cover, jcover, jbox.</summary>
    public sealed class BoxPart
    {
        public string What;
        public BoxDevice Device;
    }

    public sealed partial class GameController
    {
        // ---- the house's receptacles and switches, so a job can open one up ----
        sealed class WallDevice
        {
            public Room Room;
            public Side Side;
            public float Along, Y;
            public OutletStyle Style;
            public bool Switch;
            public Room Controls;
            public ReceptacleRef Ref;
            public readonly List<GameObject> Parts = new List<GameObject>();
        }
        readonly List<WallDevice> wallDevices = new List<WallDevice>();

        // ---- this job's box ----
        WallDevice boxWall;               // the receptacle or switch the job opened up (hidden while the job runs)
        Room boxRoom;                     // the room it's in (null: the garage)
        Transform boxRig;                 // at the wall surface: +z goes into the wall, +x is to your right as you face it
        Vector3 boxPos, bucketPos;
        Quaternion boxRot = Quaternion.identity;
        int boxLayer;
        readonly List<(Renderer r, Collider c)> boxHidden = new List<(Renderer, Collider)>();
        bool boxView;                     // the inspect camera is up close at the box
        readonly HashSet<Terminal> mySplices = new HashSet<Terminal>();   // connectors you put on (they come off the truck)
        Terminal workingSplice;           // the connector you're filling while you hold lever connectors or wire nuts
        bool oldPlateOff;                 // the plate you took off is lying by your bucket
        bool gfciTestArmed, gfciTested, bellTested, genTested;   // TEST pressed on the new GFCI (or AFCI) with power on, then RESET
        bool bucketDirty;
        Conductor boxHeldShown;           // the box wire you were holding last frame
        Vector3 heldPoint;                // where the held box wire's end is, box-local
        readonly Dictionary<Conductor, Mesh> boxWireMesh = new Dictionary<Conductor, Mesh>();
        readonly Dictionary<Conductor, Vector3> boxEnd = new Dictionary<Conductor, Vector3>();
        readonly Dictionary<Conductor, Vector3> boxAnchor = new Dictionary<Conductor, Vector3>();
        readonly Dictionary<Terminal, Vector3> boxTerm = new Dictionary<Terminal, Vector3>();
        readonly Dictionary<Terminal, Vector3> boxTermFrom = new Dictionary<Terminal, Vector3>();   // the way a wire comes in
        readonly List<Mesh> boxMeshes = new List<Mesh>();
        readonly List<(Vector3 local, string text)> boxLabels = new List<(Vector3, string)>();
        readonly List<string> tableDevices = new List<string>();
        public const int TableDeviceRoom = 6;
        BoxMats bm;

        sealed class BoxMats
        {
            public Material White, Ivory, NewBack, OldBack, Yoke, Brass, Nickel, GreenScrew, Slot, Copper, Burnt,
                InsBlack, InsWhite, InsRed, InsGreen, Tape, BoxBlue, Steel, SteelDark, Lever, LeverTab, NutYellow, NutRed,
                JacketWhite, JacketYellow, JacketOrange, Flex, Label, Handle, Bucket, BucketIn, Insulator, Tin, LedGreen, LedRed, Sticker,
                WpGray, FuseBody, Condenser, CondenserDark, Pad, Bubble, Copper2, Armaflex, BellJacket, Xfmr, XfmrDark, InsBlue;
        }

        static Material Glow(Color c) { var m = PanelArt.Mat(c, 0f, 0.6f); PanelArt.SetEmission(m, c * 1.4f); return m; }

        void MakeBoxMats()
        {
            if (bm != null) return;
            bm = new BoxMats
            {
                White = PanelArt.Mat(new Color(0.95f, 0.95f, 0.93f), 0f, 0.6f),
                Ivory = PanelArt.Mat(new Color(0.88f, 0.84f, 0.72f), 0f, 0.5f),
                NewBack = PanelArt.Mat(new Color(0.16f, 0.16f, 0.17f), 0f, 0.35f),
                OldBack = PanelArt.Mat(new Color(0.28f, 0.17f, 0.1f), 0f, 0.4f),   // old brown thermoset
                Yoke = PanelArt.Mat(new Color(0.68f, 0.69f, 0.7f), 0.85f, 0.5f),
                Brass = PanelArt.Mat(new Color(0.8f, 0.64f, 0.3f), 0.9f, 0.6f),
                Nickel = PanelArt.Mat(new Color(0.82f, 0.83f, 0.85f), 0.9f, 0.6f),
                GreenScrew = PanelArt.Mat(new Color(0.12f, 0.5f, 0.2f), 0.6f, 0.5f),
                Slot = PanelArt.Mat(new Color(0.06f, 0.06f, 0.06f), 0f, 0.2f),
                Copper = PanelArt.Mat(new Color(0.8f, 0.45f, 0.24f), 1f, 0.6f),
                Burnt = PanelArt.Mat(new Color(0.18f, 0.12f, 0.08f), 0.3f, 0.2f),
                InsBlack = PanelArt.Mat(new Color(0.04f, 0.04f, 0.04f), 0f, 0.65f),
                InsWhite = PanelArt.Mat(new Color(0.92f, 0.92f, 0.9f), 0f, 0.6f),
                InsRed = PanelArt.Mat(new Color(0.72f, 0.07f, 0.05f), 0f, 0.65f),
                InsGreen = PanelArt.Mat(new Color(0.1f, 0.5f, 0.18f), 0f, 0.6f),
                InsBlue = PanelArt.Mat(new Color(0.08f, 0.22f, 0.65f), 0f, 0.6f),
                Tape = PanelArt.Mat(new Color(0.02f, 0.02f, 0.02f), 0f, 0.8f),
                BoxBlue = PanelArt.Mat(new Color(0.15f, 0.32f, 0.72f), 0f, 0.45f),       // a plain blue nonmetallic box
                Steel = PanelArt.Mat(new Color(0.62f, 0.64f, 0.64f), 0.6f, 0.45f, true, 2f),
                SteelDark = PanelArt.Mat(new Color(0.45f, 0.47f, 0.47f), 0.6f, 0.4f, true, 2f),
                Lever = PanelArt.Mat(new Color(0.78f, 0.8f, 0.82f), 0f, 0.85f),           // made-up "Latchway" connector: clear gray body
                LeverTab = PanelArt.Mat(new Color(0.12f, 0.13f, 0.15f), 0f, 0.5f),        // black levers
                NutYellow = PanelArt.Mat(new Color(0.95f, 0.8f, 0.15f), 0f, 0.55f),
                NutRed = PanelArt.Mat(new Color(0.8f, 0.12f, 0.08f), 0f, 0.55f),
                JacketWhite = PanelArt.Mat(new Color(0.94f, 0.94f, 0.91f), 0f, 0.35f),
                JacketYellow = PanelArt.Mat(new Color(0.95f, 0.78f, 0.12f), 0f, 0.35f),
                JacketOrange = PanelArt.Mat(new Color(0.95f, 0.45f, 0.1f), 0f, 0.35f),
                Flex = PanelArt.Mat(new Color(0.66f, 0.68f, 0.7f), 0.8f, 0.45f, true, 6f),
                Label = PanelArt.Mat(new Color(0.96f, 0.96f, 0.92f), 0f, 0.4f),
                Handle = PanelArt.Mat(new Color(0.06f, 0.06f, 0.07f), 0f, 0.55f),
                Bucket = PanelArt.Mat(new Color(0.9f, 0.9f, 0.88f), 0f, 0.4f),
                BucketIn = PanelArt.Mat(new Color(0.55f, 0.55f, 0.53f), 0f, 0.3f),
                Insulator = PanelArt.Mat(new Color(0.1f, 0.1f, 0.1f), 0f, 0.4f),
                Tin = PanelArt.Mat(new Color(0.8f, 0.8f, 0.78f), 0.8f, 0.55f),
                LedGreen = Glow(new Color(0.2f, 0.9f, 0.3f)),
                LedRed = Glow(new Color(0.95f, 0.15f, 0.1f)),
                Sticker = PanelArt.Mat(new Color(0.98f, 0.85f, 0.1f), 0f, 0.4f),
                WpGray = PanelArt.Mat(new Color(0.5f, 0.52f, 0.53f), 0.3f, 0.4f),        // die-cast weatherproof box and covers
                FuseBody = PanelArt.Mat(new Color(0.62f, 0.5f, 0.33f), 0f, 0.3f),         // fiber cartridge fuse tube
                Condenser = PanelArt.Mat(new Color(0.78f, 0.77f, 0.72f), 0.2f, 0.45f, true, 3f),
                CondenserDark = PanelArt.Mat(new Color(0.16f, 0.17f, 0.17f), 0.4f, 0.35f),
                Pad = PanelArt.Mat(new Color(0.6f, 0.6f, 0.58f), 0f, 0.15f, true, 2f),
                Bubble = PanelArt.Mat(new Color(0.72f, 0.74f, 0.76f), 0f, 0.85f),         // the in-use cover's hood
                Copper2 = PanelArt.Mat(new Color(0.78f, 0.47f, 0.28f), 0.9f, 0.55f),
                Armaflex = PanelArt.Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f),
                BellJacket = PanelArt.Mat(new Color(0.86f, 0.8f, 0.66f), 0f, 0.3f),      // 18/2 bell wire
                Xfmr = PanelArt.Mat(new Color(0.62f, 0.6f, 0.56f), 0.2f, 0.4f),
                XfmrDark = PanelArt.Mat(new Color(0.2f, 0.21f, 0.22f), 0.2f, 0.4f),
            };
        }

        // ================= setting up the job's box =================

        bool IsBoxWire(Conductor c) => c != null && job?.Box != null && job.Box.IsWire(c);

        bool IsBoxTarget(object t) => job?.Box != null && boxRig != null &&
            (t is BoxPart || (t is Terminal bt && job.Box.Has(bt)) || (t is Conductor bc && job.Box.IsWire(bc)));

        /// <summary>Finds the job's receptacle or switch in the house, hides it and cuts its box into the drywall. Runs
        /// before the workspace is built so the bucket can go beside it.</summary>
        void SetUpBoxSite()
        {
            RestoreBoxWall();
            boxWall = null; boxRoom = null; boxRig = null;
            mySplices.Clear(); workingSplice = null; oldPlateOff = false; gfciTestArmed = gfciTested = false; bellTested = false; genTested = false; smokeTested = false; fanTested = false; fanSwitchOn = false; fanHub = null;
            boxHeldShown = null; bucketDirty = false;
            foreach (var m in boxMeshes) if (m != null) Destroy(m);   // the last job's wires
            boxMeshes.Clear();
            worldLabelsBucket = (Vector3.zero, null);
            boxWireMesh.Clear(); boxEnd.Clear(); boxAnchor.Clear(); boxTerm.Clear(); boxTermFrom.Clear(); boxLabels.Clear();
            var b = job.Box;
            if (b == null) return;
            MakeBoxMats();
            if (acSolid.HasValue) { solids[Level.Main].Remove(acSolid.Value); acSolid = null; }
            if (b.Place == BoxPlace.Service) { SetUpServiceSite(); return; }
            if (b.Place == BoxPlace.Subpanel) { SetUpSubpanelSite(); return; }
            if (b.Site == "ac" || b.Site == "gen")
            {
                // outside, on the garage's driveway wall past the big door, the condenser on its pad below it
                boxPos = new Vector3(-3.335f, FloorY + 1.25f, -0.42f);
                boxRot = Quaternion.LookRotation(Vector3.right);
                boxLayer = 0;
                bucketPos = new Vector3(-4.0f, FloorY, -0.8f);
                acSolid = b.Site == "gen" ? Rect.MinMaxRect(-4.12f, -0.36f, -3.33f, 0.98f)
                                          : Rect.MinMaxRect(CondenserAt.x - 0.4f, CondenserAt.z - 0.36f, -3.33f, CondenserAt.z + 0.36f);
                solids[Level.Main].Add(acSolid.Value);
                return;
            }
            if (b.Site == "outdoor")
            {
                // a weatherproof box on a siding block on the garage's driveway wall, beside the big door
                boxPos = new Vector3(-3.33f - WpBoxDepth - 0.012f, FloorY + 0.55f, -0.15f);
                boxRot = Quaternion.LookRotation(Vector3.right);
                boxLayer = 0;
                bucketPos = new Vector3(-3.8f, FloorY, 0.15f);
                return;
            }
            if (b.Place == BoxPlace.SmokeAlarm) { SetUpSmokeSite(b); return; }   // v1.10 (SmokeWork.cs)
            if (b.Place == BoxPlace.CeilingFan) { SetUpFanSite(b); return; }    // v1.11 (FanWork.cs)
            if (b.Place == BoxPlace.Doorbell)
            {
                // the garage's back wall, high up to the right of the panel
                boxPos = new Vector3(0.75f, FloorY + 1.95f, 0.056f);
                boxRot = Quaternion.identity;
                boxLayer = 0;
                bucketPos = new Vector3(-0.55f, FloorY, -0.4f);
                return;
            }
            if (b.Place == BoxPlace.Disconnect)
            {
                // the garage's back wall, above and to the right of the water heater
                boxPos = new Vector3(-2.05f, FloorY + 1.8f, 0.056f);
                boxRot = Quaternion.identity;
                boxLayer = 0;
                bucketPos = new Vector3(-1.6f, FloorY, -0.45f);
                return;
            }
            bool Plain(OutletStyle s) => s == OutletStyle.Duplex || s == OutletStyle.Decora;
            var cands = b.Place == BoxPlace.Switch
                ? wallDevices.Where(w => w.Switch && w.Controls != null && w.Controls.Name == b.Room).ToList()
                : wallDevices.Where(w => !w.Switch && w.Room.Name == b.Room && (b.Place == BoxPlace.GfciHead ? w.Style == OutletStyle.Gfci : Plain(w.Style))).ToList();
            if (cands.Count == 0 && b.Place == BoxPlace.Switch) cands = wallDevices.Where(w => w.Switch).ToList();
            if (cands.Count == 0) cands = wallDevices.Where(w => !w.Switch && w.Room.Name == b.Room && w.Style != OutletStyle.Dryer).ToList();
            if (cands.Count == 0) cands = wallDevices.Where(w => !w.Switch && Plain(w.Style)).ToList();
            boxWall = cands[b.Index % cands.Count];
            boxRoom = boxWall.Room;
            boxLayer = boxRoom.Layer;
            var inward = Inward(boxWall.Side);
            boxPos = WP(boxRoom, boxWall.Side, boxWall.Along, FloorY + boxWall.Y, WallT);
            boxRot = Quaternion.LookRotation(-inward, Vector3.up);
            var right = boxRot * Vector3.right;
            var bp = boxPos + inward * 0.42f + right * 0.36f;
            bp.x = Mathf.Clamp(bp.x, boxRoom.X0 + 0.3f, boxRoom.X1 - 0.3f);
            bp.z = Mathf.Clamp(bp.z, boxRoom.Z0 + 0.3f, boxRoom.Z1 - 0.3f);
            bucketPos = new Vector3(bp.x, FloorY, bp.z);
            foreach (var go in boxWall.Parts) Hide(go);
            CutWall(boxRoom, boxWall.Side, boxWall.Along, boxWall.Y);
            // the switch in the box runs the room's light now; the house's own switch state no longer matters
            if (b.Place == BoxPlace.Switch && boxWall.Controls != null) SetRoomLights(boxWall.Controls, true);
        }

        Rect? acSolid;                                              // the condenser on its pad (an A/C job's obstacle)
        static readonly Vector3 CondenserAt = new Vector3(-3.76f, 0f, 0.04f);  // its pad's center (x, z)
        const float WpBoxDepth = 0.058f;                            // a die-cast weatherproof box stands this far off the siding

        /// <summary>Where the job's box is, in words: "above the water heater", "in the kitchen".</summary>
        string BoxWhere(DeviceBox b) =>
            b.Site == "ac" ? "outside on the garage wall, by the A/C condenser"
            : b.Site == "outdoor" ? "outside on the garage wall, beside the big door"
            : b.Site == "gen" ? "outside on the garage wall, by the generator"
            : b.Site == "bell" ? "on the garage's back wall, right of the panel"
            : b.Site == "smoke" || b.Site == "fan" ? "on the " + RoomName(b.Room) + " ceiling"
            : b.Place == BoxPlace.Service ? "outside on the garage's driveway wall, under the service drop"
            : b.Place == BoxPlace.Subpanel ? "on the garage's right wall, past the workbench"
            : b.Place == BoxPlace.Disconnect ? "above the water heater"
            : "in the " + RoomName(b.Room);

        void Hide(GameObject go)
        {
            var r = go.GetComponent<Renderer>();
            var c = go.GetComponent<Collider>();
            if (r != null) r.enabled = false;
            if (c != null) c.enabled = false;
            boxHidden.Add((r, c));
        }

        /// <summary>Puts the last job's receptacle or switch and its wall back the way they were.</summary>
        void RestoreBoxWall()
        {
            foreach (var (r, c) in boxHidden)
            {
                if (r != null) r.enabled = true;
                if (c != null) c.enabled = true;
            }
            boxHidden.Clear();
        }

        /// <summary>Replaces the wall piece behind the box with four pieces around a hole the size of a single-gang box.</summary>
        void CutWall(Room r, Side s, float along, float y)
        {
            var p = WP(r, s, along, FloorY + y, WallT / 2f);
            foreach (Transform ch in r.T)
            {
                if (ch.name != "Wall") continue;
                var col = ch.GetComponent<Collider>();
                if (col == null || !col.enabled) continue;
                var bnd = col.bounds;
                bnd.Expand(0.004f);
                if (!bnd.Contains(p)) continue;
                bnd.Expand(-0.004f);
                Hide(ch.gameObject);
                bool zWall = s == Side.N || s == Side.S;
                float a0 = zWall ? bnd.min.x : bnd.min.z, a1 = zWall ? bnd.max.x : bnd.max.z, y0 = bnd.min.y, y1 = bnd.max.y;
                float ha0 = along - 0.029f, ha1 = along + 0.029f, hy0 = FloorY + y - 0.048f, hy1 = FloorY + y + 0.048f;
                void Piece(float A0, float A1, float Y0, float Y1)
                {
                    if (A1 - A0 < 0.001f || Y1 - Y0 < 0.001f) return;
                    var center = zWall ? new Vector3((A0 + A1) / 2f, (Y0 + Y1) / 2f, bnd.center.z) : new Vector3(bnd.center.x, (Y0 + Y1) / 2f, (A0 + A1) / 2f);
                    var size = zWall ? new Vector3(A1 - A0, Y1 - Y0, bnd.size.z) : new Vector3(bnd.size.x, Y1 - Y0, A1 - A0);
                    var go = Box("Wall", center, size, r.Paint, root);   // keeps its collider: clicks don't go through walls
                    go.layer = r.Layer;
                    go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                Piece(a0, ha0, y0, y1);
                Piece(ha1, a1, y0, y1);
                Piece(ha0, ha1, y0, hy0);
                Piece(ha0, ha1, hy1, y1);
                return;
            }
        }

        /// <summary>Builds the box rig for the job (after the rest of the workspace).</summary>
        void BuildBoxRig()
        {
            if (job.Box == null) return;
            boxRig = new GameObject("Work box").transform;
            boxRig.SetParent(root, false);
            boxRig.SetPositionAndRotation(boxPos, boxRot);
            RebuildBoxRig();
        }

        // ================= drawing the box =================

        void RebuildBoxRig()
        {
            if (boxRig == null || job.Box == null) return;
            var b = job.Box;
            foreach (Transform ch in boxRig) Destroy(ch.gameObject);
            foreach (var m in boxMeshes) if (m != null) Destroy(m);
            boxMeshes.Clear(); boxWireMesh.Clear(); boxEnd.Clear(); boxAnchor.Clear(); boxTerm.Clear(); boxTermFrom.Clear(); boxLabels.Clear();
            // what you've used so far comes off the truck at payday
            b.SplicesMadeLever = mySplices.Count(s => s.Lever && b.Splices.Contains(s));
            b.SplicesMadeNut = mySplices.Count(s => !s.Lever && b.Splices.Contains(s));

            if (b.Place == BoxPlace.Service) BuildServiceSite(b);
            else if (b.Place == BoxPlace.Subpanel) BuildSubpanelSite(b);
            else if (b.Place == BoxPlace.Disconnect) BuildDisconnectSite(b);
            else if (b.Place == BoxPlace.Doorbell) BuildDoorbellSite(b);
            else if (b.Place == BoxPlace.SmokeAlarm) BuildSmokeSite(b);
            else if (b.Place == BoxPlace.CeilingFan) BuildFanSite(b);
            else BuildWallBox(b);
            foreach (var d in b.Devices)
                if (!d.Def.WallMounted) BuildDeviceModel(d, DevicePos(b, d));
            BuildSplices(b);
            BuildBoxWires(b);
            SetLayer(boxRig, boxLayer);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        /// <summary>The box is open: the device is out on its wires (or there's no device in it yet).</summary>
        static bool BoxOpen(DeviceBox b) => b.JBoxSite ? !b.PlateOn : b.Current == null || !b.Current.InBox;

        static Vector3 DevicePos(DeviceBox b, BoxDevice d)
        {
            if (d.InBox) return Vector3.zero;
            bool both = b.Old != null && b.New != null && !b.Old.InBox && !b.New.InBox;
            float x = !both ? 0f : d.Old ? -0.052f : 0.052f;
            return new Vector3(x, -0.006f, -0.072f);
        }

        GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, Quaternion? rot = null)
        {
            var go = Prim(PrimitiveType.Cube, name, parent, pos, size, mat, rot);
            if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) >= 0.006f) Rounded.Soften(go);   // v1.5: soft edges
            return go;
        }

        /// <summary>A cylinder centered at pos whose axis points along axis.</summary>
        GameObject Rod(string name, Transform parent, Vector3 pos, Vector3 axis, float dia, float len, Material mat) =>
            Prim(PrimitiveType.Cylinder, name, parent, pos, new Vector3(dia, len / 2f, dia), mat, Quaternion.FromToRotation(Vector3.up, axis));

        /// <summary>An invisible click target (a box collider) for something small, like a screw or a wire end.</summary>
        void Hit(Transform parent, Vector3 pos, Vector3 size, object target, string tip, Quaternion? rot = null)
        {
            var go = new GameObject("Click " + tip);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
            MakeClickable(go, target, tip);
        }

        Mesh TubeMesh(string name, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            boxMeshes.Add(mesh);
            return mesh;
        }

        void StaticBoxTube(string name, IList<Vector3> pts, float radius, Material mat)
        {
            var mesh = TubeMesh(name, mat, boxRig);
            PanelArt.Tube(mesh, PanelArt.RoundCorners(pts, 0.02f), radius);
        }

        Material JacketFor(int awg) => awg <= 8 ? bm.InsBlack : awg <= 10 ? bm.JacketOrange : awg == 12 ? bm.JacketYellow : bm.JacketWhite;

        // ---------- a flush single-gang box in the drywall ----------

        void BuildWallBox(DeviceBox b)
        {
            var t = boxRig;
            const float hw = 0.0285f, hh = 0.0485f, depth = 0.057f;
            bool wp = b.Outdoor;
            var bx = wp ? bm.WpGray : bm.BoxBlue;
            float wall = wp ? 0.006f : 0.003f;   // die-cast walls are thicker
            Cube("Box side", t, new Vector3(-hw, 0, depth / 2f), new Vector3(wall, hh * 2f, depth), bx);
            Cube("Box side", t, new Vector3(hw, 0, depth / 2f), new Vector3(wall, hh * 2f, depth), bx);
            Cube("Box top", t, new Vector3(0, hh, depth / 2f), new Vector3(hw * 2f, wall, depth), bx);
            Cube("Box bottom", t, new Vector3(0, -hh, depth / 2f), new Vector3(hw * 2f, wall, depth), bx);
            Cube("Box back", t, new Vector3(0, 0, depth), new Vector3(hw * 2f, hh * 2f, 0.003f), bx);
            foreach (float y in new[] { 0.052f, -0.052f })   // the ears the device screws into
                Cube("Box ear", t, new Vector3(0, y, 0.001f), new Vector3(0.014f, 0.009f, 0.002f), bx);
            if (wp)
            {
                // a surface box: it sits out on a siding mounting block, its hub plugs on the top showing
                Cube("Mounting block", t, new Vector3(0, 0, depth + 0.007f), new Vector3(0.13f, 0.19f, 0.012f), bm.Label);
                Cube("Mounting block face", t, new Vector3(0, 0, depth + 0.0005f), new Vector3(0.1f, 0.15f, 0.002f), bm.Label);
                foreach (float x in new[] { -0.014f, 0.014f })
                    Rod("Hub plug", t, new Vector3(x, hh + 0.004f, depth / 2f), Vector3.up, 0.014f, 0.006f, bm.WpGray);
            }
            Hit(t, new Vector3(0, 0, 0.004f), new Vector3(hw * 2f, hh * 2f, 0.002f), new BoxPart { What = "box" },
                "The box (a device or a plate in your hand goes here; a screwdriver mounts the device)");

            // the cables come down inside the wall and in through the top of the box (outside: through the wall, into its back)
            int n = b.Cables.Count;
            for (int i = 0; i < n; i++)
            {
                var c = b.Cables[i];
                float x = (i - (n - 1) / 2f) * 0.019f;
                if (wp) StaticBoxTube("Cable " + c.Id, new[] { new Vector3(x, 0.02f, 0.12f), new Vector3(x, 0.02f, 0.05f), new Vector3(x, 0.039f, 0.036f) }, 0.0045f, JacketFor(c.Awg));
                else StaticBoxTube("Cable " + c.Id, new[] { new Vector3(x, 0.2f, 0.04f), new Vector3(x, 0.039f, 0.036f) }, 0.0045f, JacketFor(c.Awg));
                if (BoxOpen(b)) boxLabels.Add((new Vector3(x, 0.03f, -0.01f), c.Id.ToUpperInvariant()));
                for (int k = 0; k < c.Wires.Count; k++)
                    boxAnchor[c.Wires[k]] = new Vector3(x + (k - (c.Wires.Count - 1) / 2f) * 0.0032f, 0.038f, 0.036f);
            }

            if (!b.PlateOn) return;
            if (wp) { BuildOutdoorCover(b); return; }
            // the plate: the one you put on, or the one you found
            string style = b.NewPlateId != null ? Devices.PlateStyleOf(b.NewPlateId) : b.OldPlate;
            var plateMat = DevColor(b.PlateColor);
            var plate = Cube("Plate", t, new Vector3(0, 0, -0.0025f), new Vector3(0.07f, 0.115f, 0.005f), plateMat);
            MakeClickable(plate, new BoxPart { What = "plate", Device = b.Current },
                (b.Current?.Def.IsReceptacle == true ? "Wall plate: screwdriver takes it off; meter or pen tests the receptacle; " : "Wall plate: screwdriver takes it off; ") + "empty hand uses the device");
            plate.AddComponent<BoxCollider>();
            foreach (float y in style == "decora" ? new[] { 0.0485f, -0.0485f } : new[] { 0f })
            {
                Rod("Plate screw", t, new Vector3(0, y, -0.0055f), Vector3.back, 0.0055f, 0.0012f, plateMat);
                Cube("Plate screw slot", t, new Vector3(0, y, -0.0062f), new Vector3(0.0045f, 0.0007f, 0.0003f), bm.Slot);
            }
        }

        /// <summary>The weatherproof cover on an outdoor box: a flat cover with spring lids (the old, cracked one, or a
        /// new one), or an in-use cover whose hood stays shut with a cord plugged in.</summary>
        void BuildOutdoorCover(DeviceBox b)
        {
            var t = boxRig;
            bool inUse = b.NewPlateId != null && Devices.BaseOf(b.NewPlateId) == "cover-inuse";
            bool old = b.NewPlateId == null;
            var part = new BoxPart { What = "plate", Device = b.Current };
            string tip = (inUse ? "In-use (bubble) cover" : old ? "The old flat weatherproof cover (cracked lids)" : "Flat weatherproof cover")
                         + ": screwdriver takes it off; meter or pen tests the receptacle; empty hand uses the device";
            var plate = Cube("Cover plate", t, new Vector3(0, 0, -0.004f), new Vector3(0.08f, 0.125f, 0.008f), bm.WpGray);
            MakeClickable(plate, part, tip);
            plate.AddComponent<BoxCollider>();
            foreach (var (sx, sy) in new[] { (-0.03f, 0.052f), (0.03f, 0.052f), (-0.03f, -0.052f), (0.03f, -0.052f) })
                Rod("Cover screw", t, new Vector3(sx, sy, -0.0085f), Vector3.back, 0.005f, 0.0012f, bm.Nickel);
            if (inUse)
            {
                // the hood, hinged at the top, deep enough to close over a plug
                var hood = Cube("Bubble hood", t, new Vector3(0, -0.004f, -0.045f), new Vector3(0.088f, 0.13f, 0.074f), bm.Bubble);
                MakeClickable(hood, part, tip);
                hood.AddComponent<BoxCollider>();
                Cube("Hood hinge", t, new Vector3(0, 0.062f, -0.012f), new Vector3(0.09f, 0.008f, 0.01f), bm.WpGray);
                Cube("Cord knockout", t, new Vector3(0, -0.068f, -0.07f), new Vector3(0.03f, 0.004f, 0.012f), bm.WpGray);
                boxLabels.Add((new Vector3(0, 0.09f, -0.04f), "IN-USE COVER"));
                return;
            }
            // two spring-loaded lids over the receptacle's faces (or one over a GFCI)
            bool one = b.Current != null && b.Current.Def.Kind == DeviceKind.Gfci;
            foreach (float y in one ? new[] { 0f } : new[] { 0.021f, -0.021f })
            {
                var lid = Cube("Lid", t, new Vector3(0, y, -0.0095f), new Vector3(0.05f, one ? 0.074f : 0.034f, 0.003f), bm.WpGray);
                MakeClickable(lid, part, tip);
                lid.AddComponent<BoxCollider>();
                if (old) Cube("Crack", t, new Vector3(0.006f, y + 0.004f, -0.0112f), new Vector3(0.03f, 0.0012f, 0.0004f), bm.Slot, Quaternion.Euler(0, 0, 28f));
            }
        }

        // ---------- the doorbell transformer on its junction box ----------

        void BuildDoorbellSite(DeviceBox b)
        {
            var t = boxRig;
            const float h = 0.052f, d = 0.054f;
            // a 4 in square box on the wall, the 14/2 into its back
            Cube("Junction box back", t, new Vector3(0, 0, -0.001f), new Vector3(h * 2f, h * 2f, 0.002f), bm.Steel);
            Cube("Junction box side", t, new Vector3(-h, 0, -d / 2f), new Vector3(0.002f, h * 2f, d), bm.Steel);
            Cube("Junction box side", t, new Vector3(h, 0, -d / 2f), new Vector3(0.002f, h * 2f, d), bm.Steel);
            Cube("Junction box top", t, new Vector3(0, h, -d / 2f), new Vector3(h * 2f, 0.002f, d), bm.Steel);
            Cube("Junction box bottom", t, new Vector3(0, -h, -d / 2f), new Vector3(h * 2f, 0.002f, d), bm.Steel);
            Hit(t, new Vector3(0, 0, -0.004f), new Vector3(h * 2f, h * 2f, 0.004f), new BoxPart { What = "jbox" }, "Junction box (a new transformer in your hand mounts on its knockout)");
            if (b.PlateOn)
            {
                var cover = Cube("Blank cover", t, new Vector3(0, 0, -d - 0.001f), new Vector3(h * 2f + 0.002f, h * 2f + 0.002f, 0.0015f), bm.Steel);
                MakeClickable(cover, new BoxPart { What = "jcover" }, "Junction box cover (a screwdriver takes it off)");
                cover.AddComponent<BoxCollider>();
                foreach (var (sx, sy) in new[] { (-0.038f, 0.038f), (0.038f, -0.038f) })
                    Rod("Cover screw", t, new Vector3(sx, sy, -d - 0.0025f), Vector3.back, 0.006f, 0.0015f, bm.Nickel);
            }
            LineFromBack(b, new Vector3(-0.025f, 0.02f, 0f));

            // the transformer hangs off the box's right side; the bell wire comes down the wall from the attic to its screws
            var xp = new Vector3(h + 0.034f, -0.008f, -0.03f);
            var bell = b.Cables.FirstOrDefault(c => c.Role == CableRole.Bell);
            if (bell != null)
            {
                var drop = new Vector3(xp.x + 0.004f, 0.034f, -0.052f);
                StaticBoxTube("Bell wire", new[] { new Vector3(xp.x + 0.004f, 0.9f, -0.004f), new Vector3(xp.x + 0.004f, 0.07f, -0.004f), drop + new Vector3(0, 0.01f, 0.004f), drop }, 0.0026f, bm.BellJacket);
                for (int k = 0; k < bell.Wires.Count; k++)
                    boxAnchor[bell.Wires[k]] = drop + new Vector3((k - 0.5f) * 0.0034f, -0.002f, 0);
            }
            var dev = b.Current;
            if (dev == null || dev.Def.Kind != DeviceKind.Transformer) return;
            var body = Cube("Transformer", t, xp, new Vector3(0.05f, 0.056f, 0.05f), dev.Def.SecVolts > 16 ? bm.XfmrDark : bm.Xfmr);
            MakeClickable(body, new BoxPart { What = "body", Device = dev },
                $"{Cap(dev.Name)} ({dev.Def.SecVolts:0} V, {dev.Def.VA:0} VA). Empty hand takes it off the box once its wires are off.");
            body.AddComponent<BoxCollider>();
            LabelPlate(t, xp + new Vector3(0, 0.012f, -0.0256f), new Vector2(0.036f, 0.02f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                "CLASS 2 TRANSFORMER", $"PRI 120 V  SEC {dev.Def.SecVolts:0} V", $"{dev.Def.VA:0} VA");
            boxLabels.Add((xp + new Vector3(0, 0.04f, -0.03f), $"{dev.Def.SecVolts:0} V {dev.Def.VA:0} VA"));
            Rod("Nipple", t, new Vector3(h + 0.004f, xp.y, xp.z), Vector3.right, 0.014f, 0.01f, bm.Steel);
            // the two low-voltage screws on its face, wires coming in from above
            for (int k = 0; k < 2; k++)
            {
                var term = dev.T(k == 0 ? "S1" : "S2");
                var at = xp + new Vector3(k == 0 ? -0.012f : 0.012f, -0.014f, -0.026f);
                Rod("Screw", t, at, Vector3.back, 0.0065f, 0.002f, bm.Brass);
                boxTerm[term] = at;
                boxTermFrom[term] = Vector3.up;
                Hit(t, at, new Vector3(0.01f, 0.01f, 0.008f), term, TermTip(term));
            }
            // its leads come through the nipple into the box
            for (int k = 0; k < dev.Leads.Wires.Count; k++)
                boxAnchor[dev.Leads.Wires[k]] = new Vector3(h - 0.006f, xp.y + (k - 1) * 0.0035f, xp.z);
        }

        // ---------- the appliance's junction box, or the disconnect that replaces it ----------

        /// <summary>A disconnect's enclosure and where its parts sit (rig-local: x across, y up, z out of the wall is -z).</summary>
        struct DiscBox { public float W, Top, Bot, Deep, LineY, BladeY, LoadY, FuseTop, FuseBot, LugX, FuseDia; }

        static DiscBox DiscGeom(DeviceDef d)
        {
            if (d.Kind == DeviceKind.MeterSocket) return SocketGeom(d);
            if (d.Kind == DeviceKind.LoadCenter) return SubGeom(d);
            if (d.Kind == DeviceKind.TransferSwitch)
                return new DiscBox { W = 0.13f, Top = 0.17f, Bot = -0.25f, Deep = 0.11f, LineY = 0.12f, BladeY = 0.03f, LoadY = -0.17f, LugX = 0.032f };
            bool big = d.Amps > 30;
            float s = big ? 1.2f : 1f;
            if (!d.Fusible)
                return new DiscBox { W = 0.085f * s, Top = 0.105f * s, Bot = -0.145f * s, Deep = 0.09f * s, LineY = 0.05f * s, BladeY = -0.02f * s, LoadY = -0.09f * s, LugX = 0.026f * s };
            // fusible: the fuses hang in their clips under the switch, on its load side (dead with the handle OFF)
            float flen = big ? 0.076f : 0.051f, ft = -0.02f * s;
            return new DiscBox
            {
                W = 0.09f * s, Top = 0.13f * s, Bot = ft - flen - 0.075f, Deep = 0.095f * s, LineY = 0.085f * s, BladeY = 0.03f * s,
                FuseTop = ft, FuseBot = ft - flen, LoadY = ft - flen - 0.03f, LugX = 0.028f * s, FuseDia = big ? 0.027f : 0.021f,
            };
        }

        void BuildDisconnectSite(DeviceBox b)
        {
            var t = boxRig;
            bool ac = b.Site == "ac", gen = b.Site == "gen";
            bool disc = b.New != null;
            var g = disc ? DiscGeom(b.New.Def) : default;
            float bottom = disc ? g.Bot : -0.052f;
            Cube("Whip connector", t, new Vector3(0.02f, bottom - 0.004f, -0.03f), new Vector3(0.016f, 0.012f, 0.016f), bm.Tin);
            var bottomCable = gen ? b.GenCable : b.Load;   // what comes in the bottom: the whip, or the generator's feeder
            if (bottomCable != null)
                for (int k = 0; k < bottomCable.Wires.Count; k++)
                    boxAnchor[bottomCable.Wires[k]] = new Vector3(0.02f + (k - 1.5f) * 0.0034f, bottom + 0.014f, -0.03f);
            if (gen)
            {
                // the generator's feeder in PVC down the wall and across to the generator; the essential-loads feed goes back
                // into the wall beside the main panel's feed
                var end = BuildGenerator(b);
                StaticBoxTube("Generator conduit", new[] { new Vector3(0.02f, bottom + 0.012f, -0.03f), new Vector3(0.02f, bottom - 0.12f, -0.045f), end + new Vector3(0, 0.14f, 0), end }, 0.014f, bm.WpGray);
                CableFromBack(b.Load, new Vector3(-0.04f, disc ? g.LoadY + 0.03f : -0.02f, 0f));
            }
            else if (ac)
            {
                // liquidtight whip down to the condenser's electrical panel, then the condenser itself
                var end = BuildCondenser(b);
                StaticBoxTube("Whip", new[] { new Vector3(0.02f, bottom + 0.012f, -0.03f), new Vector3(0.02f, bottom - 0.1f, -0.045f), end + new Vector3(0, 0.16f, 0), end }, 0.009f, bm.CondenserDark);
            }
            else
            {
                // the flexible whip from the bottom of the box down to the junction box on top of the water heater
                var tank = boxRig.InverseTransformPoint(new Vector3(-2.36f, FloorY + 1.63f, -0.27f));
                StaticBoxTube("Whip", new[] { new Vector3(0.02f, bottom + 0.012f, -0.03f), new Vector3(0.02f, bottom - 0.08f, -0.04f), tank + new Vector3(0, 0.12f, 0), tank }, 0.008f, bm.Flex);
                Cube("Water heater junction box", t, tank + new Vector3(0, -0.01f, 0), new Vector3(0.07f, 0.03f, 0.05f), bm.Steel);
            }

            if (!disc)
            {
                // a 4 in square box on the wall (a gray weatherproof one outside), a blank cover screwed on
                const float h = 0.052f, d = 0.054f;
                var m = b.Outdoor ? bm.WpGray : bm.Steel;
                Cube("Junction box back", t, new Vector3(0, 0, -0.001f), new Vector3(h * 2f, h * 2f, 0.002f), m);
                Cube("Junction box side", t, new Vector3(-h, 0, -d / 2f), new Vector3(0.002f, h * 2f, d), m);
                Cube("Junction box side", t, new Vector3(h, 0, -d / 2f), new Vector3(0.002f, h * 2f, d), m);
                Cube("Junction box top", t, new Vector3(0, h, -d / 2f), new Vector3(h * 2f, 0.002f, d), m);
                Cube("Junction box bottom", t, new Vector3(0, -h, -d / 2f), new Vector3(h * 2f, 0.002f, d), m);
                Hit(t, new Vector3(0, 0, -0.004f), new Vector3(h * 2f, h * 2f, 0.004f), new BoxPart { What = "jbox" }, "Junction box (the disconnect goes here once its wire nuts are off)");
                if (b.PlateOn)
                {
                    var cover = Cube("Blank cover", t, new Vector3(0, 0, -d - 0.001f), new Vector3(h * 2f + 0.002f, h * 2f + 0.002f, 0.0015f), m);
                    MakeClickable(cover, new BoxPart { What = "jcover" }, "Junction box cover (a screwdriver takes it off)");
                    cover.AddComponent<BoxCollider>();
                    foreach (var (sx, sy) in new[] { (-0.038f, 0.038f), (0.038f, -0.038f) })
                        Rod("Cover screw", t, new Vector3(sx, sy, -d - 0.0025f), Vector3.back, 0.006f, 0.0015f, bm.Nickel);
                }
                LineFromBack(b, new Vector3(0, 0.02f, 0f));
                return;
            }

            if (b.New.Def.Kind == DeviceKind.TransferSwitch) { BuildAts(b, g); return; }
            // the disconnect, screwed to the wall in the junction box's place
            var dv = b.New;
            float w = g.W, top = g.Top, bot = g.Bot, deep = g.Deep;
            float cy = (top + bot) / 2f, hgt = top - bot;
            var shell = b.Outdoor ? bm.WpGray : bm.SteelDark;
            Cube("Disconnect back", t, new Vector3(0, cy, -0.001f), new Vector3(w * 2f, hgt, 0.002f), shell);
            Cube("Disconnect side", t, new Vector3(-w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), shell);
            Cube("Disconnect side", t, new Vector3(w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), shell);
            Cube("Disconnect top", t, new Vector3(0, top, -deep / 2f), new Vector3(w * 2f + 0.01f, 0.003f, deep + 0.008f), shell);   // a rain hood on a 3R
            Cube("Disconnect bottom", t, new Vector3(0, bot, -deep / 2f), new Vector3(w * 2f, 0.002f, deep), shell);
            Cube("Insulating base", t, new Vector3(0, cy, -0.008f), new Vector3(w * 2f - 0.07f, hgt - 0.05f, 0.012f), bm.Insulator);
            Cube("Switch block", t, new Vector3(0, g.BladeY, -0.03f), new Vector3(g.LugX * 2f + 0.033f, 0.07f, 0.034f), bm.Insulator);
            Cube("Blades", t, new Vector3(0, g.BladeY, -0.049f), new Vector3(g.LugX * 2f + 0.018f, 0.012f, 0.004f), dv.On ? bm.Tin : bm.SteelDark);
            boxLabels.Add((new Vector3(0, g.BladeY, -0.06f), dv.On ? "ON" : "OFF"));
            // line lugs on top, load lugs on the bottom, the ground bar on the left wall
            foreach (var code in new[] { "L1", "L2", "T1", "T2" })
            {
                var term = dv.T(code);
                bool line = code[0] == 'L';
                var at = new Vector3(code[1] == '1' ? -g.LugX : g.LugX, line ? g.LineY : g.LoadY, -0.036f);
                Cube("Lug", t, at, new Vector3(0.014f, 0.012f, 0.012f), bm.Tin);
                Rod("Lug screw", t, at + new Vector3(0, 0, -0.0068f), Vector3.back, 0.0062f, 0.0016f, bm.Nickel);
                Cube("Lug screw slot", t, at + new Vector3(0, 0, -0.0078f), new Vector3(0.005f, 0.0008f, 0.0003f), bm.Slot);
                boxTerm[term] = at;
                boxTermFrom[term] = line ? Vector3.up : Vector3.down;
                Hit(t, at + new Vector3(0, 0, -0.004f), new Vector3(0.016f, 0.016f, 0.012f), term, TermTip(term));
            }
            boxLabels.Add((new Vector3(0, g.LineY + 0.018f, -0.05f), "LINE  L1 L2"));
            boxLabels.Add((new Vector3(0, g.LoadY - 0.02f, -0.05f), "LOAD  T1 T2"));
            if (dv.Def.Fusible)
            {
                // two pairs of spring clips; a cartridge fuse snaps into each pair
                float flen = g.FuseTop - g.FuseBot, fy = (g.FuseTop + g.FuseBot) / 2f;
                for (int k = 0; k < 2; k++)
                {
                    float x = k == 0 ? -g.LugX : g.LugX;
                    foreach (float y in new[] { g.FuseTop - 0.006f, g.FuseBot + 0.006f })
                        Cube("Fuse clip", t, new Vector3(x, y, -0.03f), new Vector3(g.FuseDia + 0.004f, 0.008f, 0.02f), bm.Tin);
                    int a = dv.Fuses[k];
                    if (a > 0)
                    {
                        Rod("Fuse", t, new Vector3(x, fy, -0.036f), Vector3.up, g.FuseDia, flen - 0.016f, bm.FuseBody);
                        foreach (float y in new[] { g.FuseTop - 0.005f, g.FuseBot + 0.005f })
                            Rod("Fuse ferrule", t, new Vector3(x, y, -0.036f), Vector3.up, g.FuseDia + 0.001f, 0.01f, bm.Tin);
                        boxLabels.Add((new Vector3(x, fy, -0.06f), a + "A"));
                        Print(t, $"AMPGUARD {a} A  TIME DELAY", new Vector3(x, fy, -0.036f - g.FuseDia / 2f - 0.0012f), 0.0045f, new Color(0.06f, 0.06f, 0.06f), TextAnchor.MiddleCenter, (flen - 0.03f), FontStyle.Bold, Quaternion.Euler(0, 0, 90f));
                    }
                    Hit(t, new Vector3(x, fy, -0.036f), new Vector3(g.FuseDia + 0.008f, flen, 0.03f), new BoxPart { What = "fuse" + k, Device = dv },
                        a > 0 ? $"{a} A fuse, {(k == 0 ? "L1" : "L2")} side (empty hand pulls it)" : $"Empty fuse clips, {(k == 0 ? "L1" : "L2")} side (a fuse from your bucket snaps in)");
                }
            }
            var gb = dv.T("GB");
            var gat = new Vector3(-w + 0.013f, g.LoadY + 0.03f, -0.016f);
            Cube("Ground bar", t, gat, new Vector3(0.008f, 0.05f, 0.008f), bm.Tin);
            for (int i = 0; i < 3; i++) Rod("Ground screw", t, gat + new Vector3(0.0045f, (i - 1) * 0.015f, 0), Vector3.right, 0.005f, 0.0015f, bm.GreenScrew);
            boxTerm[gb] = gat;
            boxTermFrom[gb] = Vector3.right;
            Hit(t, gat, new Vector3(0.014f, 0.056f, 0.014f), gb, TermTip(gb));
            boxLabels.Add((gat + new Vector3(0.012f, 0.034f, -0.01f), "GND"));
            // the handle on the right side: up is ON
            var pivot = new GameObject("Handle pivot").transform;
            pivot.SetParent(t, false);
            pivot.localPosition = new Vector3(w + 0.006f, g.BladeY + 0.02f, -0.05f);
            pivot.localRotation = Quaternion.Euler(0, 0, dv.On ? 35f : -35f);
            Cube("Handle", pivot, new Vector3(0.0f, 0.03f, 0), new Vector3(0.01f, 0.06f, 0.012f), bm.Handle);
            Hit(pivot, new Vector3(0, 0.03f, 0), new Vector3(0.022f, 0.07f, 0.024f), new BoxPart { What = "handle", Device = dv },
                $"Disconnect handle: {(dv.On ? "ON" : "OFF")} (click to flip it)");
            boxLabels.Add((new Vector3(w + 0.03f, g.BladeY + 0.07f, -0.05f), dv.On ? "ON" : "OFF"));
            // the cover: closed, or swung open on its left hinge
            var hinge = new GameObject("Cover hinge").transform;
            hinge.SetParent(t, false);
            hinge.localPosition = new Vector3(-w, cy, -deep - 0.001f);
            hinge.localRotation = Quaternion.Euler(0, b.PlateOn ? 0f : -105f, 0);
            var cov = Cube("Cover", hinge, new Vector3(w, 0, 0), new Vector3(w * 2f + 0.004f, hgt + 0.004f, 0.002f), b.Outdoor ? bm.WpGray : bm.Steel);
            LabelPlate(hinge, new Vector3(w, hgt / 2f - 0.045f, -0.0016f), new Vector2(0.09f, 0.05f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                dv.Def.Kind == DeviceKind.Disconnect ? "SPARKZ" : "DISCONNECT", $"{dv.Def.Amps} A  240 V AC", dv.Def.Fusible ? $"FUSIBLE  {(dv.Def.Amps <= 30 ? "30" : "60")} A CLASS FUSES" : "NON-FUSED", b.Outdoor ? "NEMA 3R  RAINPROOF" : "GENERAL DUTY  NEMA 1");
            DangerLabel(hinge, new Vector3(w, -hgt / 2f + 0.045f, -0.0016f), Mathf.Min(0.085f, w * 1.6f));
            MakeClickable(cov, new BoxPart { What = "cover", Device = dv }, b.PlateOn ? "Disconnect cover (empty hand opens it, with the handle OFF)" : "Disconnect cover (click to close it)");
            cov.AddComponent<BoxCollider>();
            LineFromBack(b, new Vector3(0, g.LineY + 0.03f, 0f));
        }

        /// <summary>The transfer switch: UTILITY lugs on top, the transfer mechanism, GENERATOR lugs, LOAD lugs at the
        /// bottom, a neutral bar on the left, a ground bar on the right, and a hinged cover.</summary>
        void BuildAts(DeviceBox b, DiscBox g)
        {
            var t = boxRig;
            var dv = b.New;
            float w = g.W, top = g.Top, bot = g.Bot, deep = g.Deep, cy = (top + bot) / 2f, hgt = top - bot;
            Cube("ATS back", t, new Vector3(0, cy, -0.001f), new Vector3(w * 2f, hgt, 0.002f), bm.WpGray);
            Cube("ATS side", t, new Vector3(-w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), bm.WpGray);
            Cube("ATS side", t, new Vector3(w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), bm.WpGray);
            Cube("ATS top", t, new Vector3(0, top, -deep / 2f), new Vector3(w * 2f + 0.01f, 0.003f, deep + 0.008f), bm.WpGray);
            Cube("ATS bottom", t, new Vector3(0, bot, -deep / 2f), new Vector3(w * 2f, 0.002f, deep), bm.WpGray);
            Cube("Insulating base", t, new Vector3(0, cy, -0.008f), new Vector3(w * 2f - 0.07f, hgt - 0.05f, 0.012f), bm.Insulator);
            // the transfer mechanism: a solenoid-driven contact block between the UTILITY and GENERATOR lugs
            float genY = g.BladeY - 0.06f;
            Cube("Transfer mechanism", t, new Vector3(0, g.BladeY, -0.03f), new Vector3(0.1f, 0.05f, 0.04f), bm.Insulator);
            Cube("Solenoid", t, new Vector3(0.065f, g.BladeY, -0.03f), new Vector3(0.025f, 0.035f, 0.035f), bm.Copper2);
            boxLabels.Add((new Vector3(0, g.BladeY, -0.06f), dv.OnGen ? "ON GENERATOR" : "ON UTILITY"));
            foreach (var (code, y) in new[] { ("N1", g.LineY), ("N2", g.LineY), ("E1", genY), ("E2", genY), ("T1", g.LoadY), ("T2", g.LoadY) })
            {
                var term = dv.T(code);
                var at = new Vector3(code[1] == '1' ? -g.LugX : g.LugX, y, -0.036f);
                Cube("Lug", t, at, new Vector3(0.016f, 0.014f, 0.014f), bm.Tin);
                Rod("Lug screw", t, at + new Vector3(0, 0, -0.0078f), Vector3.back, 0.0068f, 0.0016f, bm.Nickel);
                boxTerm[term] = at;
                boxTermFrom[term] = code[0] == 'N' ? Vector3.up : Vector3.down;
                Hit(t, at + new Vector3(0, 0, -0.004f), new Vector3(0.018f, 0.018f, 0.014f), term, TermTip(term));
            }
            boxLabels.Add((new Vector3(0, g.LineY + 0.02f, -0.05f), "UTILITY  N1 N2"));
            boxLabels.Add((new Vector3(0, genY - 0.02f, -0.05f), "GENERATOR  E1 E2"));
            boxLabels.Add((new Vector3(0, g.LoadY - 0.022f, -0.05f), "LOAD  T1 T2"));
            foreach (var (code, x, mat, label) in new[] { ("NB", -w + 0.016f, bm.Nickel, "NEUTRAL"), ("GB", w - 0.016f, bm.GreenScrew, "GND") })
            {
                var term = dv.T(code);
                var at = new Vector3(x, g.LoadY + 0.05f, -0.016f);
                Cube(label + " bar", t, at, new Vector3(0.008f, 0.06f, 0.008f), bm.Tin);
                for (int i = 0; i < 3; i++) Rod("Bar screw", t, at + new Vector3(x < 0 ? 0.0045f : -0.0045f, (i - 1) * 0.018f, 0), x < 0 ? Vector3.right : Vector3.left, 0.005f, 0.0015f, mat);
                boxTerm[term] = at;
                boxTermFrom[term] = x < 0 ? Vector3.right : Vector3.left;
                Hit(t, at, new Vector3(0.014f, 0.066f, 0.014f), term, TermTip(term));
                boxLabels.Add((at + new Vector3(0, 0.042f, -0.01f), label));
            }
            var hinge = new GameObject("Cover hinge").transform;
            hinge.SetParent(t, false);
            hinge.localPosition = new Vector3(-w, cy, -deep - 0.001f);
            hinge.localRotation = Quaternion.Euler(0, b.PlateOn ? 0f : -105f, 0);
            var cov = Cube("Cover", hinge, new Vector3(w, 0, 0), new Vector3(w * 2f + 0.004f, hgt + 0.004f, 0.002f), bm.WpGray);
            LabelPlate(hinge, new Vector3(w, hgt / 2f - 0.06f, -0.0016f), new Vector2(0.12f, 0.07f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                "IRONSIDE", "AUTOMATIC TRANSFER SWITCH", $"{dv.Def.Amps} A  120/240 V  1 PH", "NEMA 3R  LOAD SIDE", "Generator and utility both feed this switch");
            DangerLabel(hinge, new Vector3(w, -hgt / 2f + 0.05f, -0.0016f), 0.09f, "DANGER", "TWO SOURCES OF POWER\nUtility and generator.\nOpen both before servicing.");
            MakeClickable(cov, new BoxPart { What = "cover", Device = dv }, b.PlateOn ? "Transfer switch cover (empty hand opens it)" : "Transfer switch cover (click to close it)");
            cov.AddComponent<BoxCollider>();
            LineFromBack(b, new Vector3(0.04f, g.LineY + 0.03f, 0f));
        }

        /// <summary>The standby generator on its pad beside the garage: a long enclosure with louvers, a lid, and its control
        /// panel. Returns where its feeder's conduit goes in (rig-local).</summary>
        Vector3 BuildGenerator(DeviceBox b)
        {
            var u = new GameObject("Generator").transform;
            u.SetParent(boxRig, false);
            u.position = new Vector3(-3.76f, FloorY, 0.31f);
            u.rotation = Quaternion.identity;
            const float sx = 0.62f, sz = 1.2f, h = 0.74f, py = 0.08f;
            Cube("Pad", u, new Vector3(0, py / 2f - 0.04f, 0), new Vector3(sx + 0.16f, py + 0.04f, sz + 0.16f), bm.Pad);
            Cube("Enclosure", u, new Vector3(0, py + h / 2f, 0), new Vector3(sx, h, sz), bm.Condenser);
            Cube("Lid", u, new Vector3(0, py + h + 0.015f, 0), new Vector3(sx + 0.02f, 0.03f, sz + 0.02f), bm.Condenser);
            for (int i = 0; i < 7; i++)
                foreach (float x in new[] { -sx / 2f - 0.003f, sx / 2f + 0.003f })
                    Cube("Louver", u, new Vector3(x, py + 0.2f + i * 0.06f, -sz / 2f + 0.2f), new Vector3(0.006f, 0.014f, 0.26f), bm.CondenserDark);
            Cube("Exhaust grille", u, new Vector3(0, py + h * 0.55f, sz / 2f + 0.003f), new Vector3(0.4f, 0.3f, 0.006f), bm.CondenserDark);
            Cube("Badge", u, new Vector3(-sx / 2f - 0.004f, py + h - 0.12f, 0.1f), new Vector3(0.004f, 0.06f, 0.24f), bm.CondenserDark);
            var gb0 = new GameObject("Badge print").transform; gb0.SetParent(u, false);
            gb0.localPosition = new Vector3(-sx / 2f - 0.0065f, py + h - 0.12f, 0.1f); gb0.localRotation = Quaternion.Euler(0, 90f, 0);
            Print(gb0, "IRONSIDE", new Vector3(0, 0.01f, 0), 0.026f, new Color(0.9f, 0.9f, 0.88f), TextAnchor.MiddleCenter, 0.22f, FontStyle.Bold);
            Print(gb0, $"{b.GenKw:0} kW  STANDBY GENERATOR", new Vector3(0, -0.016f, 0), 0.01f, new Color(0.95f, 0.6f, 0.15f), TextAnchor.MiddleCenter, 0.22f);
            boxLabels.Add((boxRig.InverseTransformPoint(u.TransformPoint(new Vector3(-sx / 2f - 0.02f, py + h + 0.08f, 0))),
                $"{b.GenKw:0} kW standby generator: {(b.GenAuto ? "AUTO" : "OFF")}{(b.New?.OnGen == true ? ", RUNNING" : "")}"));
            var hitGo = new GameObject("Click generator");
            hitGo.transform.SetParent(u, false);
            hitGo.transform.localPosition = new Vector3(0, py + h / 2f, 0);
            hitGo.AddComponent<BoxCollider>().size = new Vector3(sx, h, sz);
            MakeClickable(hitGo, new BoxPart { What = "unit" }, $"{b.GenKw:0} kW standby generator ({b.GenBreaker} A output breaker), switch in {(b.GenAuto ? "AUTO" : "OFF")}");
            // its connection compartment on the end toward the transfer switch, where the feeder's conduit goes in
            var inlet = new Vector3(sx / 2f - 0.1f, py + 0.22f, -sz / 2f - 0.004f);
            Cube("Connection panel", u, inlet + new Vector3(0, 0.06f, 0), new Vector3(0.16f, 0.2f, 0.008f), bm.Condenser);
            return boxRig.InverseTransformPoint(u.TransformPoint(inlet));
        }

        /// <summary>The A/C condenser on its pad below the disconnect, with its nameplate. Returns where its whip goes in
        /// (rig-local).</summary>
        Vector3 BuildCondenser(DeviceBox b)
        {
            var u = new GameObject("Condenser").transform;
            u.SetParent(boxRig, false);
            u.position = new Vector3(CondenserAt.x, FloorY, CondenserAt.z);
            u.rotation = Quaternion.identity;
            const float s = 0.68f, h = 0.76f, py = 0.07f;
            Cube("Pad", u, new Vector3(0, py / 2f - 0.04f, 0), new Vector3(0.84f, py + 0.04f, 0.84f), bm.Pad);
            float y0 = py, ym = py + h / 2f;
            Cube("Base pan", u, new Vector3(0, y0 + 0.03f, 0), new Vector3(s, 0.06f, s), bm.Condenser);
            Cube("Coil", u, new Vector3(0, ym + 0.02f, 0), new Vector3(s - 0.03f, h - 0.1f, s - 0.03f), bm.CondenserDark);
            // corner posts and louvered guard slats on the four sides
            foreach (var (cx, cz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                Cube("Corner post", u, new Vector3(cx * (s / 2f - 0.02f), ym, cz * (s / 2f - 0.02f)), new Vector3(0.045f, h, 0.045f), bm.Condenser);
            for (int i = 0; i < 9; i++)
            {
                float y = y0 + 0.1f + i * 0.065f;
                Cube("Guard slat", u, new Vector3(0, y, -s / 2f), new Vector3(s - 0.04f, 0.012f, 0.006f), bm.Condenser);
                Cube("Guard slat", u, new Vector3(0, y, s / 2f), new Vector3(s - 0.04f, 0.012f, 0.006f), bm.Condenser);
                Cube("Guard slat", u, new Vector3(-s / 2f, y, 0), new Vector3(0.006f, 0.012f, s - 0.04f), bm.Condenser);
            }
            // the top: a fan guard over the fan
            Cube("Top", u, new Vector3(0, y0 + h - 0.01f, 0), new Vector3(s, 0.02f, s), bm.Condenser);
            Rod("Fan guard", u, new Vector3(0, y0 + h + 0.005f, 0), Vector3.up, 0.56f, 0.012f, bm.CondenserDark);
            for (int i = 0; i < 3; i++)
                Cube("Fan blade", u, new Vector3(0, y0 + h - 0.005f, 0), new Vector3(0.5f, 0.004f, 0.09f), bm.Slot, Quaternion.Euler(0, i * 60f, 8f));
            Rod("Fan motor cap", u, new Vector3(0, y0 + h + 0.014f, 0), Vector3.up, 0.09f, 0.012f, bm.Condenser);
            // the electrical access panel on the corner facing the disconnect, its nameplate beside it
            var panelAt = new Vector3(s / 2f - 0.1f, y0 + h - 0.22f, -s / 2f - 0.006f);
            Cube("Access panel", u, panelAt, new Vector3(0.16f, 0.26f, 0.008f), bm.Condenser);
            var npa = new GameObject("Nameplate").transform; npa.SetParent(u, false); npa.localPosition = panelAt + new Vector3(-0.16f, 0.06f, -0.0045f);
            LabelPlate(npa, Vector3.zero, new Vector2(0.11f, 0.08f), new Color(0.82f, 0.83f, 0.84f), new Color(0.06f, 0.06f, 0.06f),
                "COOLRIDGE", "208/230 V  1 PH  60 Hz", $"MIN CIRCUIT AMPACITY {b.UnitMca:0.0}", $"MAX FUSE/BREAKER {b.UnitMocp} A", "R-454B  FACTORY CHARGED");
            var cbd = new GameObject("Badge").transform; cbd.SetParent(u, false); cbd.localPosition = new Vector3(-s / 4f, y0 + h - 0.08f, -s / 2f - 0.01f);
            Print(cbd, "COOLRIDGE", Vector3.zero, 0.024f, new Color(0.85f, 0.87f, 0.9f), TextAnchor.MiddleCenter, 0.16f, FontStyle.Bold, null, 0.8f);
            var np = boxRig.InverseTransformPoint(u.TransformPoint(panelAt + new Vector3(-0.16f, 0.06f, -0.02f)));
            boxLabels.Add((np, $"MCA {b.UnitMca:0.#} A  MAX FUSE {b.UnitMocp} A"));
            var hitGo = new GameObject("Click condenser");
            hitGo.transform.SetParent(u, false);
            hitGo.transform.localPosition = new Vector3(0, ym, 0);
            var bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(s, h, s);
            MakeClickable(hitGo, new BoxPart { What = "unit" }, $"A/C condenser. Nameplate: MCA {b.UnitMca:0.#} A, MAX FUSE (MOCP) {b.UnitMocp} A, 208/230 V 1 phase");
            // the refrigerant lines into the wall: the big insulated suction line and the small liquid line
            Rod("Suction line", u, new Vector3(s / 2f + 0.03f, y0 + 0.2f, 0.18f), Vector3.right, 0.032f, 0.06f, bm.Armaflex);
            Rod("Liquid line", u, new Vector3(s / 2f + 0.03f, y0 + 0.2f, 0.24f), Vector3.right, 0.01f, 0.06f, bm.Copper2);
            return boxRig.InverseTransformPoint(u.TransformPoint(panelAt + new Vector3(0, -0.11f, -0.004f)));
        }

        /// <summary>The NM cable from the panel comes through the drywall into the back of the box.</summary>
        void LineFromBack(DeviceBox b, Vector3 at) => CableFromBack(b.Line, at);

        void CableFromBack(BoxCable line, Vector3 at)
        {
            if (line == null) return;
            StaticBoxTube("Cable from the panel", new[] { at + new Vector3(0, 0, 0.05f), at + new Vector3(0, 0, -0.016f) }, 0.006f, JacketFor(line.Awg));
            for (int k = 0; k < line.Wires.Count; k++)
                boxAnchor[line.Wires[k]] = at + new Vector3((k - (line.Wires.Count - 1) / 2f) * 0.0036f, 0, -0.017f);
        }

        // ---------- a receptacle, GFCI, switch or dimmer ----------

        /// <summary>Where a device's screw is (device-local, the face toward -z) and the way its wire comes in.</summary>
        static (Vector3 pos, Vector3 from) TermLocal(BoxDevice d, string code)
        {
            var g = (new Vector3(-0.011f, -0.047f, -0.0015f), Vector3.down);   // green ground screw on the yoke
            switch (d.Def.Kind)
            {
                case DeviceKind.Receptacle:
                    return code switch
                    {
                        "B1" => (new Vector3(0.0185f, 0.016f, 0.009f), Vector3.right),
                        "B2" => (new Vector3(0.0185f, -0.016f, 0.009f), Vector3.right),
                        "S1" => (new Vector3(-0.0185f, 0.016f, 0.009f), Vector3.left),
                        "S2" => (new Vector3(-0.0185f, -0.016f, 0.009f), Vector3.left),
                        _ => g,
                    };
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle:
                    return code switch
                    {
                        "OH" => (new Vector3(0.0215f, 0.017f, 0.012f), Vector3.right),
                        "LH" => (new Vector3(0.0215f, -0.017f, 0.012f), Vector3.right),
                        "ON" => (new Vector3(-0.0215f, 0.017f, 0.012f), Vector3.left),
                        "LN" => (new Vector3(-0.0215f, -0.017f, 0.012f), Vector3.left),
                        _ => g,
                    };
                case DeviceKind.Dimmer:
                    return code switch
                    {
                        "T1" => (new Vector3(0.0235f, 0.014f, 0.012f), Vector3.right),
                        "T2" => (new Vector3(0.0235f, -0.014f, 0.012f), Vector3.right),
                        _ => g,
                    };
                default:
                    return code switch
                    {
                        "T1" => (new Vector3(0.0145f, 0.014f, 0.01f), Vector3.right),
                        "T2" => (new Vector3(0.0145f, -0.014f, 0.01f), Vector3.right),
                        _ => g,
                    };
            }
        }

        string TermTip(Terminal t)
        {
            string s = char.ToUpperInvariant(t.Label[0]) + t.Label.Substring(1);
            if (t.Landed.Count == 0) return s;
            return s + (t.PushIn ? ": wire pushed into the back-stab hole" : t.Torqued ? ": torqued" : t.Snug ? ": tight" : ": LOOSE");
        }

        void BuildDeviceModel(BoxDevice d, Vector3 at)
        {
            var t = new GameObject(d.Name).transform;
            t.SetParent(boxRig, false);
            t.localPosition = at;
            var def = d.Def;
            var face = d.Old ? bm.Ivory : DevColor(def.Color);
            float bw, bd, bh = 0.074f;
            switch (def.Kind)
            {
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle: bw = 0.039f; bd = 0.036f; break;
                case DeviceKind.Switch: bw = 0.025f; bd = 0.026f; break;
                case DeviceKind.Dimmer: bw = 0.043f; bd = 0.03f; break;
                default: bw = 0.033f; bd = 0.028f; break;
            }
            var body = Cube("Body", t, new Vector3(0, 0, bd / 2f + 0.0012f), new Vector3(bw, bh, bd), d.Old ? bm.OldBack : bm.NewBack);
            MakeClickable(body, new BoxPart { What = "body", Device = d },
                d.InBox ? d.Name : $"{char.ToUpperInvariant(d.Name[0]) + d.Name.Substring(1)} (empty hand sets it aside once its wires are off; screwdriver mounts it)");
            body.AddComponent<BoxCollider>();
            Cube("Yoke", t, new Vector3(0, 0, 0.0006f), new Vector3(0.0345f, 0.12f, 0.0012f), bm.Yoke);
            // v1.13: the break-off plaster ears at each end of the strap, and its stamped rating
            foreach (float y in new[] { 0.0575f, -0.0575f })
                Cube("Plaster ear", t, new Vector3(0, y, 0.0006f), new Vector3(0.046f, 0.007f, 0.0011f), bm.Yoke);
            Print(t, def.IsSwitch ? "15A 120-277V~" : def.Amps + "A 125V~", new Vector3(0, 0.0455f, -0.0001f), 0.0022f, new Color(0.25f, 0.25f, 0.26f), TextAnchor.MiddleCenter, 0.026f);
            foreach (float y in new[] { 0.052f, -0.052f })
            {
                Rod("Mounting screw", t, new Vector3(0, y, -0.001f), Vector3.back, 0.0055f, 0.0016f, bm.Yoke);
                Cube("Screw slot", t, new Vector3(0, y, -0.0019f), new Vector3(0.0045f, 0.0007f, 0.0004f), bm.Slot);   // v1.13
                Cube("Captive washer", t, new Vector3(0, y, 0.0009f), new Vector3(0.0075f, 0.0075f, 0.0009f), bm.NewBack);
                Hit(t, new Vector3(0, y, -0.001f), new Vector3(0.012f, 0.011f, 0.006f), new BoxPart { What = "mount", Device = d },
                    d.InBox ? $"Mounting screw: a screwdriver backs it out so you can pull the {d.Def.Short} out" : "Mounting screw: a screwdriver screws the device into the box");
            }
            var facePart = new BoxPart { What = "face", Device = d };
            string faceTip = def.Protective ? $"{Cap(d.Name)}: empty hand presses {(d.Tripped ? "RESET" : "TEST")}; meter or pen in its slots"
                : def.IsSwitch ? $"{Cap(d.Name)}: empty hand clicks it {(d.On ? "off" : "on")}"
                : $"{Cap(d.Name)}: meter or pen in its slots";
            void Outlet(float y)
            {
                Cube("Hot slot", t, new Vector3(0.0063f, y + 0.003f, -0.0062f), new Vector3(0.0022f, 0.0072f, 0.0006f), bm.Slot);
                Cube("Neutral slot", t, new Vector3(-0.0063f, y + 0.003f, -0.0062f), new Vector3(0.0022f, 0.0092f, 0.0006f), bm.Slot);
                Cube("Ground hole", t, new Vector3(0, y - 0.0075f, -0.0062f), new Vector3(0.0042f, 0.0042f, 0.0006f), bm.Slot);
            }
            GameObject F(Vector3 pos, Vector3 size)
            {
                var go = Cube("Face", t, pos, size, face);
                MakeClickable(go, facePart, faceTip);
                go.AddComponent<BoxCollider>();
                return go;
            }
            switch (def.Kind)
            {
                case DeviceKind.Receptacle:
                    if (def.Decora) { F(new Vector3(0, 0, -0.003f), new Vector3(0.033f, 0.066f, 0.006f)); Outlet(0.016f); Outlet(-0.016f); }
                    else foreach (float y in new[] { 0.019f, -0.019f }) { F(new Vector3(0, y, -0.003f), new Vector3(0.034f, 0.029f, 0.006f)); Outlet(y); }
                    // v1.13: the molded markings real ones carry on the face (tamper-resistant, weather-resistant)
                    if (!d.Old && (def.TamperResistant || def.WeatherResistant))
                        Print(t, def.WeatherResistant ? "TR  WR" : "TR", new Vector3(0, def.Decora ? 0f : 0.0005f, -0.0062f), 0.0028f, Color.Lerp(DevInk(def.Color), Color.gray, 0.4f), TextAnchor.MiddleCenter, 0.012f, FontStyle.Bold);
                    break;
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle:
                {
                    F(new Vector3(0, 0, -0.003f), new Vector3(0.033f, 0.066f, 0.006f));
                    Outlet(0.022f); Outlet(-0.024f);
                    Cube("TEST", t, new Vector3(0, 0.0045f, -0.0066f), new Vector3(0.013f, 0.0055f, 0.0012f), bm.InsBlack);
                    Cube("RESET", t, new Vector3(0, -0.0045f, -0.0066f), new Vector3(0.013f, 0.0065f, d.Tripped ? 0.0028f : 0.0012f), face);
                    Print(t, "TEST", new Vector3(0, 0.0045f, -0.0074f), 0.0034f, new Color(0.92f, 0.92f, 0.9f), TextAnchor.MiddleCenter, 0.011f, FontStyle.Bold);
                    Print(t, "RESET", new Vector3(0, -0.0045f, d.Tripped ? -0.0082f : -0.0074f), 0.0034f, new Color(0.06f, 0.06f, 0.06f), TextAnchor.MiddleCenter, 0.011f, FontStyle.Bold);
                    bool lit = job.Box != null && System.Math.Abs(Power.V(Grid.NodeOf(d.T("LH")))) > 90;
                    if (lit) Cube("Light", t, new Vector3(0.012f, 0, -0.0063f), new Vector3(0.0025f, 0.0025f, 0.0008f), d.Tripped ? bm.LedRed : bm.LedGreen);
                    if (!d.Old && d.T("OH").Landed.Count == 0 && d.T("ON").Landed.Count == 0)
                        Cube("LOAD sticker", t, new Vector3(0, 0.017f, 0.012f), new Vector3(bw + 0.003f, 0.012f, 0.02f), bm.Sticker);
                    if (!d.InBox)
                    {
                        boxLabels.Add((at + new Vector3(0, 0.035f, -0.008f), "LOAD"));
                        boxLabels.Add((at + new Vector3(0, -0.062f, -0.008f), "LINE"));
                    }
                    break;
                }
                default:
                {
                    // a decorator rocker; a dimmer adds a slider beside it
                    float rw = def.Kind == DeviceKind.Dimmer ? 0.022f : 0.029f, rx = def.Kind == DeviceKind.Dimmer ? -0.004f : 0f;
                    Cube("Frame", t, new Vector3(0, 0, -0.002f), new Vector3(0.033f, 0.066f, 0.004f), face);
                    var paddle = F(new Vector3(rx, 0, -0.0055f), new Vector3(rw, 0.06f, 0.004f));
                    paddle.transform.localRotation = Quaternion.Euler(d.On ? 4f : -4f, 0, 0);
                    if (def.Kind == DeviceKind.Dimmer)
                    {
                        Cube("Slider track", t, new Vector3(0.0115f, 0, -0.0045f), new Vector3(0.004f, 0.052f, 0.002f), bm.Slot);
                        var knob = Cube("Slider", t, new Vector3(0.0115f, -0.022f + 0.044f * (float)d.Level, -0.0062f), new Vector3(0.006f, 0.007f, 0.004f), face);
                        MakeClickable(knob, new BoxPart { What = "slider", Device = d }, $"Dimmer slider at {d.Level * 100:0}% (click to slide it)");
                        knob.AddComponent<BoxCollider>();
                    }
                    break;
                }
            }
            // v1.13: the brass break-off tab that ties the two hot screws together (and the silver one on the other side)
            if (def.Kind == DeviceKind.Receptacle)
            {
                var (b1, f1) = TermLocal(d, "B1"); var (b2, _) = TermLocal(d, "B2");
                var (s1, g1) = TermLocal(d, "S1"); var (s2, _) = TermLocal(d, "S2");
                Cube("Hot tab", t, (b1 + b2) / 2f - f1 * 0.0004f, new Vector3(0.0007f, Mathf.Abs(b1.y - b2.y) - 0.006f, 0.003f), bm.Brass);
                Cube("Neutral tab", t, (s1 + s2) / 2f - g1 * 0.0004f, new Vector3(0.0007f, Mathf.Abs(s1.y - s2.y) - 0.006f, 0.003f), bm.Nickel);
            }
            // the terminal screws on its sides (and the green one on the yoke), with the back-stab holes behind
            foreach (var term in d.Terminals)
            {
                var (pos, from) = TermLocal(d, BoxDevice.Code(term));
                var mat = term.Kind == TerminalKind.DeviceHot ? bm.Brass : term.Kind == TerminalKind.DeviceNeutral ? bm.Nickel : bm.GreenScrew;
                bool side = from != Vector3.down;
                Rod("Screw", t, pos + (side ? from * 0.0008f : new Vector3(0, 0, -0.0006f)), side ? from : Vector3.back, 0.0072f, 0.0018f, mat);
                // v1.13: the combination slot in the screw head, and the square clamp plate under a side screw
                if (side)
                {
                    Cube("Screw slot", t, pos + from * 0.0018f, new Vector3(Mathf.Abs(from.x) > 0.5f ? 0.0005f : 0.0058f, 0.0009f, Mathf.Abs(from.x) > 0.5f ? 0.0058f : 0.0005f), bm.Slot);
                    Cube("Clamp plate", t, pos - from * 0.0004f, new Vector3(Mathf.Abs(from.x) > 0.5f ? 0.0007f : 0.0085f, 0.0085f, Mathf.Abs(from.x) > 0.5f ? 0.0085f : 0.0007f), mat);
                }
                else Cube("Screw slot", t, pos + new Vector3(0, 0, -0.0016f), new Vector3(0.0058f, 0.0009f, 0.0005f), bm.Slot);
                boxTerm[term] = at + pos;
                boxTermFrom[term] = from;
                Hit(t, pos, new Vector3(side ? 0.008f : 0.009f, 0.009f, side ? 0.011f : 0.006f), term, TermTip(term));
                if (term.Kind != TerminalKind.DeviceGround && def.Kind == DeviceKind.Receptacle)
                    Cube("Back-stab hole", t, new Vector3(pos.x * 0.45f, pos.y - 0.003f, bd + 0.0014f), new Vector3(0.003f, 0.003f, 0.0006f), bm.Slot);
            }
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---------- splices ----------

        Vector3 SplicePos(DeviceBox b, Terminal s)
        {
            int i = b.Splices.IndexOf(s), n = b.Splices.Count;
            float x = (i - (n - 1) / 2f);
            if (b.JBoxSite)
                return b.New == null || b.Place == BoxPlace.Doorbell || b.CeilingSite ? new Vector3(x * 0.03f, -0.012f, -0.032f) : new Vector3(x * 0.026f + 0.02f, DiscGeom(b.New.Def).Bot + 0.027f, -0.05f);
            return BoxOpen(b) ? new Vector3(x * 0.024f, -0.082f, -0.036f) : new Vector3(x * 0.013f, -0.026f, 0.046f);
        }

        Vector3 PortPos(DeviceBox b, Terminal s, int k)
        {
            var p = SplicePos(b, s);
            int n = System.Math.Max(1, s.Landed.Count);
            return s.Lever ? p + new Vector3((k - 1) * 0.0045f, 0.0072f, 0) : p + new Vector3((k - (n - 1) / 2f) * 0.0022f, 0.0085f, 0);
        }

        void BuildSplices(DeviceBox b)
        {
            foreach (var s in b.Splices)
            {
                var p = SplicePos(b, s);
                string tip;
                var names = string.Join(", ", s.Landed.Select(w => w.Color));
                if (s.Lever)
                {
                    Cube("Lever connector", boxRig, p, new Vector3(0.0145f, 0.0125f, 0.0085f), bm.Lever);
                    for (int k = 0; k < 3; k++)
                    {
                        bool used = k < s.Landed.Count;
                        Cube("Lever", boxRig, p + new Vector3((k - 1) * 0.0045f, used ? 0.0035f : 0.0075f, -0.0048f), new Vector3(0.0036f, 0.007f, 0.0016f), bm.LeverTab,
                            Quaternion.Euler(used ? 0f : -35f, 0, 0));
                    }
                    tip = $"Lever connector ({s.Landed.Count} of 3): {names}";
                }
                else
                {
                    var nut = s.Landed.Count > 2 || b.Cables.Any(c => c.Awg <= 10) ? bm.NutRed : bm.NutYellow;
                    Rod("Wire nut", boxRig, p + new Vector3(0, 0.0015f, 0), Vector3.up, 0.012f, 0.009f, nut);
                    Rod("Wire nut tip", boxRig, p + new Vector3(0, -0.0055f, 0), Vector3.up, 0.0075f, 0.0065f, nut);
                    tip = $"Wire nut: {names}" + (s.Landed.Count == 1 ? " (capped)" : "");
                }
                if (workingSplice == s) boxLabels.Add((p + new Vector3(0, -0.016f, -0.004f), "filling"));
                Hit(boxRig, p, new Vector3(0.017f, 0.017f, 0.012f), s, tip);
            }
        }

        // ---------- wires ----------

        Material InsulationFor(Conductor w) => w.Color switch
        {
            "black" => bm.InsBlack,
            "white" => bm.InsWhite,
            "red" => bm.InsRed,
            "green" => bm.InsGreen,
            "blue" => bm.InsBlue,
            _ => ServiceJob && job.Box.CableOf(w)?.Role != CableRole.Gec ? bm.Tin : bm.Copper,   // SEU's bare neutral is aluminum
        };

        float WireRadiusBox(Conductor w)
        {
            int awg = job.Box.AwgOf(w);
            bool bare = w.Color == "bare";
            float r = awg <= 4 ? 0.0042f : awg <= 8 ? 0.0028f : awg <= 10 ? 0.0019f : awg == 12 ? 0.0016f : awg >= 18 ? 0.0009f : 0.00135f;
            return bare ? r * 0.62f : r;
        }

        /// <summary>Where a box conductor's end is right now, box-local.</summary>
        Vector3 BoxEndOf(DeviceBox b, Conductor w, int looseIndex)
        {
            if (w == held) return heldPoint;
            var t = w.LandedOn;
            if (t != null && t.IsSplice) return PortPos(b, t, t.Landed.IndexOf(w));
            if (t != null && boxTerm.TryGetValue(t, out var p))
            {
                var from = boxTermFrom[t];
                int k = t.Landed.IndexOf(w);
                var d = b.DeviceOf(t);
                if (d != null && d.Def.Kind == DeviceKind.LoadCenter && t.Ports > 3)
                    return p + new Vector3(from.x * 0.006f, ((t.Landed.Count - 1) / 2f - k) * 0.011f, -0.004f);
                if (d != null && d.Def.HasLugs)
                    return t.Ports > 1 ? p + new Vector3(from.x * 0.006f, (k - 1f) * 0.018f, -0.003f) : p + from * 0.004f;
                if (t.PushIn) return new Vector3(p.x - from.x * 0.0102f, p.y - 0.003f, p.z + 0.019f);   // in the back-stab hole
                return p + (from == Vector3.down ? new Vector3(0, -0.001f, 0) : from * 0.0014f) + new Vector3(0, k * 0.0025f, 0);
            }
            bool open = BoxOpen(b);
            if (b.Place == BoxPlace.Subpanel)
                return new Vector3(-0.15f + (looseIndex % 10) * 0.033f, -0.02f - (looseIndex / 10) * 0.03f, -0.11f);
            if (b.JBoxSite)
                return b.New == null || b.Place == BoxPlace.Doorbell || b.CeilingSite ? new Vector3(-0.045f + (looseIndex % 6) * 0.018f, -0.075f - (looseIndex / 6) * 0.015f, -0.07f)
                                     : new Vector3(-0.05f + (looseIndex % 6) * 0.02f, -0.06f, -0.06f);
            return open ? new Vector3(-0.045f + (looseIndex % 6) * 0.018f, -0.05f - (looseIndex / 6) * 0.016f, -0.05f)
                        : new Vector3(-0.015f + (looseIndex % 4) * 0.01f, -0.03f, 0.03f);
        }

        /// <summary>The point just before the end, so a wire bends in toward its screw, lug or connector.</summary>
        Vector3 Approach(DeviceBox b, Conductor w, Vector3 end)
        {
            var t = w.LandedOn;
            if (w == held || t == null) return end + new Vector3(0, 0.012f, 0.006f);
            if (t.IsSplice) return end + new Vector3(0, 0.012f, 0.002f);
            var from = boxTermFrom.TryGetValue(t, out var f) ? f : Vector3.up;
            if (t.PushIn) return end + new Vector3(0, 0, 0.012f);
            if (from == Vector3.down) return end + new Vector3(-0.004f, -0.01f, 0.004f);
            return end + from * 0.009f + new Vector3(0, 0, 0.005f);
        }

        void BuildBoxWires(DeviceBox b)
        {
            int loose = 0;
            foreach (var w in b.Wires)
            {
                if (w.LandedOn == null && w != held) boxEnd[w] = BoxEndOf(b, w, loose++);
                else boxEnd[w] = BoxEndOf(b, w, 0);
            }
            foreach (var w in b.Wires)
            {
                if (w.Mate != null && !w.Id.EndsWith(".A")) continue;   // a pigtail is drawn once, from its A end to its B end
                var mesh = TubeMesh("Wire " + w.Id, InsulationFor(w), boxRig);
                boxWireMesh[w] = mesh;
                DrawBoxWire(b, w);
            }
            foreach (var w in b.Wires)
            {
                if (w == held) continue;
                var e = boxEnd[w];
                bool free = w.LandedOn == null;
                if (free)
                {
                    // a bare copper end you can see
                    var dir = (Approach(b, w, e) - e).normalized;
                    var tip = Rod("Copper end", boxRig, e + dir * 0.003f, dir, WireRadiusBox(w) * 1.1f, 0.006f, bm.Copper);
                    tip.GetComponent<Renderer>().sharedMaterial = bm.Copper;
                }
                if (w.LandedOn != null && w.LandedOn.PushIn && w.LandedOn.LooseOhms > 1e4)
                    Rod("Burned end", boxRig, e + new Vector3(0, 0, -0.004f), Vector3.forward, WireRadiusBox(w) * 2.2f, 0.006f, bm.Burnt);
                Hit(boxRig, e, new Vector3(0.008f, 0.008f, 0.008f), w, BoxWireTip(w));
            }
        }

        /// <summary>Redraws one conductor (or a whole pigtail) from where its ends are now.</summary>
        void DrawBoxWire(DeviceBox b, Conductor w)
        {
            if (!boxWireMesh.TryGetValue(w, out var mesh)) return;
            var pts = new List<Vector3>();
            var end = boxEnd[w];
            if (w.Mate != null)
            {
                var other = boxEnd[w.Mate];
                pts.Add(end);
                pts.Add(Approach(b, w, end));
                var mid = (end + other) / 2f + new Vector3(0, -0.012f, -0.004f);
                pts.Add(mid);
                pts.Add(Approach(b, w.Mate, other));
                pts.Add(other);
            }
            else
            {
                if (!boxAnchor.TryGetValue(w, out var a)) a = new Vector3(0, 0.03f, 0.03f);
                pts.Add(a);
                bool folded = !BoxOpen(b) && !b.JBoxSite && w.LandedOn != null && w != held;
                if (b.JBoxSite)
                {
                    bool fromTop = a.y > 0;
                    pts.Add(a + new Vector3(0, 0, -0.012f));
                    pts.Add(new Vector3(a.x, fromTop ? a.y - 0.01f : a.y + 0.01f, -0.04f));
                }
                else if (folded) pts.Add(new Vector3(a.x * 0.6f, a.y - 0.014f, 0.044f));
                else
                {
                    pts.Add(a + new Vector3(0, -0.009f, 0));
                    pts.Add(new Vector3(a.x, a.y - 0.016f, -0.004f));
                }
                pts.Add(Approach(b, w, end));
                pts.Add(end);
            }
            // drop points that sit on top of each other
            var clean = new List<Vector3>();
            foreach (var p in pts) if (clean.Count == 0 || (p - clean[clean.Count - 1]).sqrMagnitude > 1e-8f) clean.Add(p);
            PanelArt.Tube(mesh, PanelArt.RoundCorners(clean, 0.008f), WireRadiusBox(w));
            if (w.IsWhite && w.Reidentified && clean.Count >= 2)
            {
                var tm = TubeMesh("Tape", bm.Tape, boxRig);
                var p0 = clean[clean.Count - 2]; var p1 = clean[clean.Count - 1];
                PanelArt.Tube(tm, new[] { Vector3.Lerp(p0, p1, 0.1f), Vector3.Lerp(p0, p1, 0.6f) }, WireRadiusBox(w) * 1.25f);
            }
        }

        string BoxWireName(Conductor w)
        {
            var b = job.Box;
            if (w.Mate != null) return $"{w.Color} pigtail";
            var c = b.CableOf(w);
            string whose = c == null ? "" : c.Whip ? " of the whip" : b.Cables.Count(x => !x.Whip) > 1 ? $" of cable {c.Id.ToUpperInvariant()}"
                : b.Place == BoxPlace.Disconnect ? " from the panel" : "";
            return $"{w.Color} wire{whose}" + (w.IsWhite && w.Reidentified ? " (taped black)" : "");
        }

        string BoxWireTip(Conductor w)
        {
            string s = Cap(BoxWireName(w));
            var t = w.LandedOn;
            if (t == null) return s + ": loose end";
            if (t.IsSplice) return s + (t.Lever ? ", in a lever connector" : ", in a wire nut");
            return s + ", on the " + t.Label + (t.PushIn ? " (back-stabbed)" : "");
        }

        /// <summary>The clamp tag of the wire branch a box conductor belongs to (see Grid.WireBox).</summary>
        string BoxWireTag(Conductor w)
        {
            var b = job.Box;
            if (w.Mate != null) return "wire:" + Grid.BoxNode(w.Id.EndsWith(".A") ? w : w.Mate);
            var c = b.CableOf(w);
            if (c != null && c.Role == CableRole.Line && b.Through) return "wire:" + Grid.WireEnd(b.Circuit, DeviceBox.Which(w));
            return "wire:" + Grid.BoxNode(w);
        }

        /// <summary>Every frame: the box wire in your hand follows the mouse (or the crosshair).</summary>
        void UpdateBoxHeld()
        {
            if (boxRig == null || job?.Box == null) return;
            var b = job.Box;
            if (held == null || !b.IsWire(held))
            {
                if (boxHeldShown != null) { boxHeldShown = null; RebuildBoxRig(); }
                return;
            }
            if (boxHeldShown != held)
            {
                // just picked it up: start its end where it was, then follow the mouse
                boxHeldShown = held;
                heldPoint = boxEnd.TryGetValue(held, out var was) ? was : new Vector3(0, -0.04f, -0.05f);
                RebuildBoxRig();
            }
            var ray = cam.ScreenPointToRay(ScreenMouse());
            var plane = new Plane(boxRig.forward, boxRig.TransformPoint(new Vector3(0, 0, -0.055f)));
            if (plane.Raycast(ray, out float dist))
            {
                var p = boxRig.InverseTransformPoint(ray.GetPoint(dist));
                heldPoint = SubJob ? new Vector3(Mathf.Clamp(p.x, -0.2f, 0.2f), Mathf.Clamp(p.y, -0.3f, 0.3f), -0.055f)
                                   : new Vector3(Mathf.Clamp(p.x, -0.14f, 0.14f), Mathf.Clamp(p.y, -0.16f, 0.12f), -0.055f);
            }
            boxEnd[held] = heldPoint;
            DrawBoxWire(b, held.Mate != null && !held.Id.EndsWith(".A") ? held.Mate : held);
        }

        void DrawBoxLabels()
        {
            if (boxRig == null || cam == null) return;
            float far = ServiceJob ? 2.2f : 1.4f;
            if ((cam.transform.position - boxPos).sqrMagnitude > far * far) return;
            foreach (var (local, text) in boxLabels) WorldLabel(boxRig.TransformPoint(local), text, worldLabel, 90);
        }

        // ================= your bucket =================

        /// <summary>For a job at a box, your materials sit by your bucket next to it instead of on the garage table.</summary>
        void BuildBucketItems()
        {
            var b = job.Box;
            var right = boxRot * Vector3.right;
            var toward = boxRot * Vector3.back;
            var face = Quaternion.LookRotation(toward, Vector3.up);
            Transform At(string name, Vector3 pos)
            {
                var go = new GameObject(name).transform;
                go.SetParent(tableItems, false);
                go.position = pos;
                go.rotation = face;
                return go;
            }
            // a plain white bucket
            var bk = At("Bucket", bucketPos);
            Rod("Bucket", bk, new Vector3(0, 0.18f, 0), Vector3.up, 0.29f, 0.36f, bm.Bucket);
            Rod("Bucket inside", bk, new Vector3(0, 0.358f, 0), Vector3.up, 0.27f, 0.004f, bm.BucketIn);
            Rod("Bucket rim", bk, new Vector3(0, 0.355f, 0), Vector3.up, 0.305f, 0.012f, bm.Bucket);

            int slot = 0;
            Vector3 Next() { var p = bucketPos - right * 0.27f + right * (0.14f * (slot % 4)) * -1f + toward * (0.2f + 0.16f * (slot / 4)); slot++; return p; }
            string installed = b.New?.Def.Id;
            bool installedShown = false, plateShown = false, braceShown = false;
            var fusesIn = new Dictionary<string, int>();   // fuses in the disconnect's clips don't lie by the bucket
            if (b.New != null) foreach (int a in b.New.Fuses) if (a > 0) { string fid = Devices.FuseId(a); fusesIn[fid] = fusesIn.TryGetValue(fid, out int c0) ? c0 + 1 : 1; }
            foreach (var id in tableDevices)
            {
                var at = Next();
                if (Devices.IsFuse(id))
                {
                    int a = Devices.FuseAmps(id);
                    bool big = a > 30;
                    var g = At("Fuse", at);
                    Rod("Fuse", g, new Vector3(0, 0.014f, 0), Vector3.forward, big ? 0.027f : 0.021f, big ? 0.076f : 0.051f, bm.FuseBody);
                    foreach (float z in new[] { -1f, 1f })
                        Rod("Ferrule", g, new Vector3(0, 0.014f, z * (big ? 0.033f : 0.021f)), Vector3.forward, (big ? 0.027f : 0.021f) + 0.001f, 0.01f, bm.Tin);
                    var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.015f, 0); col.size = new Vector3(0.04f, 0.035f, big ? 0.09f : 0.065f);
                    var fp = new Pickup { Kind = HeldKind.Fuse, StockId = id, Name = $"{a} A cartridge fuse", Label = $"{a} A fuse", LabelOffset = new Vector3(0, 0.05f, 0) };
                    AddPickup(g.gameObject, fp, $"Ampguard {a} A dual-element time-delay fuse ({(big ? "60" : "30")} A class)");
                    if (fusesIn.TryGetValue(id, out int n) && n > 0) { fusesIn[id] = n - 1; fp.Consumed = true; g.gameObject.SetActive(false); }
                    continue;
                }
                if (Devices.IsOutdoorCover(id))
                {
                    bool inUse = Devices.BaseOf(id) == "cover-inuse";
                    var g = At("Cover", at);
                    Cube("Cover", g, new Vector3(0, 0.005f, 0), new Vector3(0.08f, 0.008f, 0.125f), bm.WpGray);
                    if (inUse) Cube("Hood", g, new Vector3(0, 0.045f, 0), new Vector3(0.088f, 0.074f, 0.13f), bm.Bubble);
                    var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.04f, 0); col.size = new Vector3(0.09f, 0.08f, 0.14f);
                    var pk = new Pickup { Kind = HeldKind.Plate, StockId = id, Name = inUse ? "In-use (bubble) weatherproof cover" : "Flat weatherproof cover",
                                          Label = inUse ? "In-use cover" : "Flat cover", LabelOffset = new Vector3(0, 0.1f, 0) };
                    AddPickup(g.gameObject, pk, pk.Name + " (from your truck)");
                    if (id == b.NewPlateId && b.PlateOn && !plateShown) { plateShown = true; pk.Consumed = true; g.gameObject.SetActive(false); }
                    continue;
                }
                if (Devices.IsPlate(id))
                {
                    var g = At("Plate", at);
                    Cube("Plate", g, new Vector3(0, 0.003f, 0), new Vector3(0.07f, 0.005f, 0.115f), DevColor(Devices.ColorOf(id)));
                    var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.01f, 0); col.size = new Vector3(0.08f, 0.03f, 0.12f);
                    string style = Devices.PlateStyleOf(id);
                    string cn = Devices.ColorOf(id) == "" ? "" : " (" + Devices.ColorName(Devices.ColorOf(id)) + ")";
                    var pk = new Pickup { Kind = HeldKind.Plate, StockId = id, Name = (style == "decora" ? "Decorator" : "Duplex") + " wall plate" + cn, Label = (style == "decora" ? "Decora plate" : "Duplex plate") + cn, LabelOffset = new Vector3(0, 0.06f, 0) };
                    AddPickup(g.gameObject, pk, pk.Name + " (from your truck)");
                    if (id == b.NewPlateId && b.PlateOn && !plateShown) { plateShown = true; pk.Consumed = true; g.gameObject.SetActive(false); }
                    continue;
                }
                var def = Devices.Get(id);
                if (def == null) continue;
                var go = At(def.Short, at);
                if (def.Kind == DeviceKind.CeilingFan)
                {
                    Cube("Fan carton", go, new Vector3(0, 0.12f, 0), new Vector3(0.34f, 0.24f, 0.62f), PanelArt.Mat(new Color(0.72f, 0.62f, 0.46f), 0f, 0.3f));
                    Cube("Carton label", go, new Vector3(0, 0.2405f, 0.05f), new Vector3(0.22f, 0.002f, 0.3f), bm.Label);
                }
                else if (def.Kind == DeviceKind.FanBrace)
                {
                    Cube("Brace bar", go, new Vector3(0, 0.012f, 0), new Vector3(0.03f, 0.024f, 0.5f), bm.Steel);
                    Rod("Fan box", go, new Vector3(0, 0.028f, 0.04f), Vector3.up, 0.1f, 0.04f, bm.SteelDark);
                }
                else if (def.Kind == DeviceKind.SmokeAlarm)
                {
                    Rod("Smoke alarm", go, new Vector3(0, 0.022f, 0), Vector3.up, 0.14f, 0.044f, bm.White);
                    Rod("TEST button", go, new Vector3(0, 0.046f, 0), Vector3.up, 0.03f, 0.004f, bm.White);
                    if (def.Co) Cube("CO label", go, new Vector3(0, 0.0445f, 0.045f), new Vector3(0.04f, 0.002f, 0.012f), bm.Label);
                }
                else if (def.Kind == DeviceKind.Transformer)
                {
                    Cube("Transformer", go, new Vector3(0, 0.028f, 0), new Vector3(0.055f, 0.056f, 0.06f), def.SecVolts > 16 ? bm.XfmrDark : bm.Xfmr);
                    Cube("Label", go, new Vector3(0, 0.0565f, 0), new Vector3(0.04f, 0.002f, 0.03f), bm.Label);
                }
                else if (def.HasLugs)
                {
                    Cube("Disconnect", go, new Vector3(0, 0.045f, 0), new Vector3(0.17f, 0.09f, 0.25f), bm.SteelDark);
                    Cube("Label", go, new Vector3(0, 0.091f, 0.04f), new Vector3(0.09f, 0.002f, 0.05f), bm.Label);
                }
                else
                {
                    Cube("Box", go, new Vector3(0, 0.017f, 0), new Vector3(0.05f, 0.034f, 0.095f), PanelArt.Mat(new Color(0.75f, 0.68f, 0.55f), 0f, 0.3f));   // its carton
                    Cube("Face", go, new Vector3(0, 0.0355f, 0), new Vector3(0.033f, 0.003f, 0.066f), DevColor(def.Color));
                }
                var c2 = go.gameObject.AddComponent<BoxCollider>();
                c2.center = new Vector3(0, 0.04f, 0); c2.size = def.HasLugs ? new Vector3(0.18f, 0.1f, 0.26f) : new Vector3(0.06f, 0.06f, 0.1f);
                if (def.Kind == DeviceKind.CeilingFan) { c2.center = new Vector3(0, 0.12f, 0); c2.size = new Vector3(0.35f, 0.25f, 0.63f); }
                else if (def.Kind == DeviceKind.FanBrace) { c2.center = new Vector3(0, 0.025f, 0); c2.size = new Vector3(0.1f, 0.05f, 0.5f); }
                var dp = new Pickup { Kind = HeldKind.Device, Device = def, StockId = id, Name = def.Name, Label = def.Short, LabelOffset = new Vector3(0, def.HasLugs ? 0.14f : 0.08f, 0) };
                AddPickup(go.gameObject, dp, $"{def.Name}  (${def.Price:0.00} at the counter)");
                if (id == installed && !installedShown) { installedShown = true; dp.Consumed = true; go.gameObject.SetActive(false); }
                else if (id == "fanbrace" && b.BraceUsed && !braceShown) { braceShown = true; dp.Consumed = true; go.gameObject.SetActive(false); }
            }
            if (SubJob)
            {
                // breakers for the new panel, lying in a row in front of the bucket
                int bi = 0;
                var inPanel = b.New?.Brk.Where(x => x != null && x != "=").ToList() ?? new System.Collections.Generic.List<string>();
                foreach (var bid in tableBreakers)
                {
                    var def = Catalog.Breaker(bid);
                    var g = At("Breaker", bucketPos + toward * 0.45f + right * (-0.3f + 0.09f * bi));
                    Cube("Breaker", g, new Vector3(0, 0.026f, 0), new Vector3(def.TwoPole ? 0.05f : 0.025f, 0.052f, 0.086f), bm.Handle);
                    var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.03f, 0); col.size = new Vector3(0.055f, 0.065f, 0.09f);
                    var pk = new Pickup { Kind = HeldKind.Breaker, Breaker = def, Name = def.Name, Label = def.Amps + "A" + (def.TwoPole ? " 2P" : ""), LabelOffset = new Vector3(0, 0.08f + (bi % 2) * 0.03f, 0) };
                    AddPickup(g.gameObject, pk, $"{def.Name}  (${def.Price} at the counter)");
                    if (inPanel.Remove(bid)) { pk.Consumed = true; g.gameObject.SetActive(false); }
                    bi++;
                }
            }
            foreach (var id in tableBags)
            {
                var at = Next();
                if (id == "wirenut") { BuildWireNutBox(at); continue; }
                if (id == "tapline")
                {
                    var tp = At("Multi-tap connectors", at);
                    for (int i = 0; i < 3; i++) Cube("Tapline connector", tp, new Vector3(-0.035f + i * 0.035f, 0.025f, 0), new Vector3(0.03f, 0.05f, 0.03f), bm.InsBlack);
                    continue;
                }
                if (id != "lever") continue;
                var go = At("Lever connectors", at);
                Cube("Box", go, new Vector3(0, 0.02f, 0), new Vector3(0.07f, 0.04f, 0.09f), PanelArt.Mat(new Color(0.85f, 0.88f, 0.9f), 0f, 0.9f));
                for (int i = 0; i < 6; i++)
                    Cube("Connector", go, new Vector3(-0.02f + (i % 3) * 0.02f, 0.041f, -0.02f + (i / 3) * 0.04f), new Vector3(0.014f, 0.006f, 0.012f), bm.LeverTab);
                var col = go.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.025f, 0); col.size = new Vector3(0.08f, 0.05f, 0.1f);
                AddPickup(go.gameObject, new Pickup { Kind = HeldKind.Lever, StockId = "lever", Name = "Latchway lever connectors", Label = "Lever connectors", LabelOffset = new Vector3(0, 0.07f, 0) },
                    $"Latchway 3-port lever connectors: {profile.Truck.Count("lever")} on the truck. Click wire ends to push them into one.");
            }
            if (oldPlateOff && b.Place != BoxPlace.Disconnect)
            {
                var g = At("Old plate", bucketPos + toward * 0.05f - right * 0.24f);
                if (b.Place == BoxPlace.Doorbell) Cube("Cover", g, new Vector3(0, 0.002f, 0), new Vector3(0.106f, 0.003f, 0.106f), bm.Steel);
                else if (b.Outdoor) Cube("Cover", g, new Vector3(0, 0.005f, 0), new Vector3(0.08f, 0.008f, 0.125f), bm.WpGray);
                else Cube("Plate", g, new Vector3(0, 0.003f, 0), new Vector3(0.07f, 0.005f, 0.115f), DevColor(b.OldPlateColor));
                var col = g.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.01f, 0); col.size = new Vector3(0.08f, 0.03f, 0.12f);
                AddPickup(g.gameObject, new Pickup { Kind = HeldKind.Plate, StockId = null, Name = b.Place == BoxPlace.Doorbell ? "The junction box's blank cover" : b.Outdoor ? "The old flat weatherproof cover" : $"The old {b.OldPlate} plate", Label = b.Outdoor ? "Old cover" : "Old plate", LabelOffset = new Vector3(0, 0.05f, 0) },
                    b.Outdoor ? "The old flat cover you took off (its lids are cracked)" : $"The {b.OldPlate} plate you took off (it fits a device with a {b.OldPlate} face)");
            }
            if (removedOld != null)
            {
                var g = At("Old device", bucketPos + toward * 0.05f + right * 0.2f);
                Cube("Old device", g, new Vector3(0, 0.012f, 0), new Vector3(0.034f, 0.024f, 0.075f), bm.OldBack);
                Cube("Old face", g, new Vector3(0, 0.0255f, 0), new Vector3(0.033f, 0.003f, 0.066f), bm.Ivory);
                worldLabelsBucket = (g.position + new Vector3(0, 0.05f, 0), "Old " + removedOld + " (trash)");
            }
            else worldLabelsBucket = (Vector3.zero, null);
            SetLayer(tableItems, boxLayer);
            bucketShown = true;
        }

        string removedOld;                                      // the old device you took out, lying by the bucket
        (Vector3 at, string text) worldLabelsBucket;
        bool bucketShown;                                       // your bucket is out by the box: it gets a label

        void ReturnDevicePickup(DeviceDef def)
        {
            var p = pickups.FirstOrDefault(x => x.Kind == HeldKind.Device && x.Device == def && x.Consumed);
            if (p == null) return;
            p.Consumed = false;
            if (heldItem != p) p.Go.SetActive(true);
        }

        // ================= the camera at the box =================

        bool NearBox
        {
            get
            {
                if (boxRig == null || player == null || !walkMode || level != Level.Main) return false;
                var d = player.position - boxPos;
                d.y = 0;
                return d.magnitude < 1.6f;
            }
        }

        void EnterBoxView()
        {
            if (boxRig == null) return;
            walkMode = false;
            boxView = true;
            cam.fieldOfView = 52f;
            if (job.Box.CeilingSite)
            {
                // a ceiling box: stand under it and look up
                SetView(boxPos + Vector3.down * 0.04f, yaw, -62f, 0.5f, true);
                Say("Up close at the ceiling box: right-drag to look around, scroll to zoom. Press V to walk again.");
                return;
            }
            var fwd = boxRot * Vector3.forward;
            float yawB = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            SetView(boxRig.TransformPoint(new Vector3(0, -0.025f, -0.05f)), yawB, 12f, 0.4f, true);
            Say("Up close at the box: right-drag to look around, scroll to zoom in on the screws. Press V to walk again.");
        }

        /// <summary>Walks you to the box and puts the camera up close.</summary>
        void ViewBox()
        {
            if (boxRig == null) return;
            var inward = boxRot * Vector3.back;
            var stand = boxPos + inward * 0.75f;
            if (job.Box.Site == "ac" || job.Box.Site == "gen") stand += new Vector3(0, 0, -0.22f);
            if (job.Box.Place == BoxPlace.Service) stand += new Vector3(0, 0, -0.3f);   // beside the ladder   // beside the condenser, not in it
            if (!walkMode) { walkMode = true; boxView = false; cam.fieldOfView = fpFov; }
            GoTo(Level.Main, new Vector3(stand.x, EyeY, stand.z), 0f, null);
            FacePoint(boxPos);
            EnterBoxView();
        }

        // ================= clicks at the box =================

        const string BoxSlip = "You slipped and your fingers brushed a live screw in the box.";

        /// <summary>Is any hot coming into the box live right now?</summary>
        bool BoxLive
        {
            get
            {
                var b = job.Box;
                if (b == null) return false;
                var g = Power;
                return b.CableWires.Any(w => w.Role == ConductorRole.Hot && System.Math.Abs(g.V(Grid.BoxNode(w))) > 40);
            }
        }

        bool LiveAt(Terminal t) => System.Math.Abs(Power.V(Grid.NodeOf(t))) > 40;

        void BoxClick(object target, HeldKind kind)
        {
            // a click on a landed wire's end works its screw when you hold a screwdriver or another wire
            if (target is Conductor lw && lw.LandedOn != null && !lw.LandedOn.IsSplice && (held != null || kind == HeldKind.Driver)) target = lw.LandedOn;
            if (target is Conductor sw && sw != held && sw.LandedOn != null && sw.LandedOn.IsSplice && held != null) target = sw.LandedOn;
            if (target is BoxPart sp && held == null && (kind == HeldKind.None || kind == HeldKind.Driver) && (ServiceJob && ServiceClick(sp, kind) || SubJob && SubClick(sp, kind))) kind = (HeldKind)(-1);
            switch (kind)
            {
                case (HeldKind)(-1): break;
                case HeldKind.None: if (held != null) BoxLandHeld(target); else BoxHand(target); break;
                case HeldKind.Driver: BoxDriver(target); break;
                case HeldKind.Device: BoxPlaceDevice(); break;
                case HeldKind.Plate: BoxPutPlate(); break;
                case HeldKind.Fuse: BoxInsertFuse(target); break;
                case HeldKind.Breaker when SubJob: SubSnapBreaker(target); break;
                case HeldKind.Lever: BoxSplice(target, true); break;
                case HeldKind.WireNut: BoxSplice(target, false); break;
                case HeldKind.Tape: BoxTape(target); break;
                default: Say("Put that back (right-click). At the box you work with an empty hand, a screwdriver, a device, a plate or connectors."); break;
            }
            if (bucketDirty) { bucketDirty = false; BuildTableItems(); }
            MarkPowerDirty();
            RebuildBoxRig();
        }

        void BoxHand(object target)
        {
            var b = job.Box;
            switch (target)
            {
                case BoxPart p:
                    switch (p.What)
                    {
                        case "face": case "plate": BoxUseDevice(p.Device ?? b.Current); return;
                        case "slider": SetDimmer(p.Device); return;
                        case "handle": FlipDisconnect(p.Device); return;
                        case "cover": ToggleDisconnectCover(); return;
                        case "body": BoxRemoveDevice(p.Device); return;
                        case "alarm": SmokeAlarmHand(p.Device); return;
                        case "fan": FanHand(p.Device); return;
                        case "mount": Say("The mounting screws need a screwdriver."); return;
                        case "jcover": Say("The junction box's cover is held on with two screws: take it off with a screwdriver."); return;
                        case "fuse0": case "fuse1": BoxPullFuse(p.Device, p.What[4] - '0'); return;
                        case "unit" when b.Site == "gen":
                            Say($"The {b.GenKw:0} kW standby generator, switch in {(b.GenAuto ? "AUTO" : "OFF")}. Its output breaker is {b.GenBreaker} A. It starts on its own when the transfer switch loses the utility. (Its AUTO/OFF switch is on the left panel.)"); return;
                        case "unit": Say($"The condenser's nameplate: MCA {b.UnitMca:0.#} A (minimum circuit ampacity), MAX FUSE {b.UnitMocp} A. Fuse it at or under MAX FUSE, never under MCA, and the disconnect has to be rated at least 115% of the compressor's rated load current (440.12(A))."); return;
                        default: Say(DeviceBlocker() ?? "Your work here is done."); return;
                    }
                case Terminal t:
                    if (t.Landed.Count == 0) { Say($"Nothing is on the {t.Label}."); return; }
                    BoxTakeWire(t.Landed[t.Landed.Count - 1]);
                    return;
                case Conductor c:
                    BoxTakeWire(c);
                    return;
            }
        }

        static string WireList(IEnumerable<Conductor> ws) => string.Join(", ", ws.Select(w => w.Color));

        void BoxTakeWire(Conductor c)
        {
            var b = job.Box;
            var reach = b.WhyCantReach();
            if (reach != null && !b.OutsideBox(c)) { Say(reach); return; }
            var t = c.LandedOn;
            var d = t != null ? b.DeviceOf(t) : null;
            if (d != null && d.InBox && !d.Def.WallMounted)
            { Say($"The {d.Name} is screwed into the box. Back its mounting screws out with a screwdriver and pull it out first."); return; }
            if (t != null && !Work(WorkAction.LandWire, BoxLive && !b.OutsideBox(c), BoxSlip)) return;
            if (t != null && t.IsSplice && !t.Lever)
            {
                // a wire nut comes off the whole bundle, and the ends hang loose
                var wires = t.Landed.ToList();
                foreach (var w in wires) job.Unland(w);
                mySplices.Remove(t);
                if (workingSplice == t) workingSplice = null;
                Say($"You untwisted the wire nut: the {WireList(wires)} wires came apart. Click a wire's end to pick it up.");
                return;
            }
            bool pushIn = t != null && t.PushIn, burned = pushIn && t.LooseOhms > 1e4;
            job.Unland(c);
            if (t != null && t.IsSplice && !b.Splices.Contains(t)) { mySplices.Remove(t); if (workingSplice == t) workingSplice = null; }
            held = c;
            Say(t == null ? $"Holding the {BoxWireName(c)}. Click a screw or a connector to land it; right-click lets go."
                : burned ? $"You pulled the {BoxWireName(c)} out of the back-stab hole at the {t.Label}. The end is burned dark and the hole is scorched: that push-in had let go. Wrap it under the screw this time."
                : pushIn ? $"You pulled the {BoxWireName(c)} out of the back-stab hole at the {t.Label}. Wrap it under the screw this time."
                : t.IsSplice ? $"You lifted the lever and pulled the {BoxWireName(c)} out of the lever connector."
                : $"You loosened the {t.Label} and took the {BoxWireName(c)} off.");
        }

        void BoxLandHeld(object target)
        {
            var b = job.Box;
            var t = target as Terminal;
            if (target is Conductor oc && oc != held)
            {
                Say("To join wires, pick up lever connectors or wire nuts from your bucket and click the wire ends. Or land this one on a screw.");
                return;
            }
            if (t == null) { Say("Land the wire on a screw, or push it into a connector."); return; }
            var why = b.WhyCantLand(held, t);
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.LandWire, BoxLive && !(b.OutsideBox(t) && b.OutsideBox(held)), BoxSlip)) return;
            var w = held;
            job.Land(w, t);
            held = null;
            if (t.IsSplice) Say(t.Lever ? $"Pushed the {BoxWireName(w)} into the lever connector and snapped its lever down ({t.Landed.Count} of 3)." : $"Twisted the {BoxWireName(w)} into the wire nut with the others.");
            else Say($"Wrapped the {BoxWireName(w)} clockwise under the {t.Label}. Tighten it with a screwdriver." +
                     (t.Landed.Count > 1 ? " That screw has two wires under it now: it's listed for one." : ""));
        }

        void BoxDriver(object target)
        {
            var b = job.Box;
            var dk = heldItem.Driver;
            switch (target)
            {
                case BoxPart p:
                    switch (p.What)
                    {
                        case "plate": case "jcover": BoxRemovePlate(); return;
                        case "cover": ToggleDisconnectCover(); return;
                        case "handle": FlipDisconnect(p.Device); return;
                        case "slider": SetDimmer(p.Device); return;
                        case "mount": case "body": case "face": BoxMountOrPull(p.Device ?? b.Current); return;
                        case "box": BoxMountOrPull(b.Current); return;
                        case "fuse0": case "fuse1": Say("Cartridge fuses come out by hand (empty hand), with the handle OFF."); return;
                        case "unit": Say("The condenser's own panel is the HVAC tech's: your work ends at its whip."); return;
                        default: Say(DeviceBlocker() ?? "Your work here is done."); return;
                    }
                case Terminal t:
                {
                    if (t.IsSplice) { Say(t.Lever ? "A lever connector doesn't need a screwdriver: its levers clamp the wires." : "A wire nut is twisted on by hand, and that one's on tight."); return; }
                    var reach = b.WhyCantReach();
                    if (reach != null && !b.OutsideBox(t)) { Say(reach); return; }
                    if (t.Landed.Count == 0) { Say($"Nothing is under the {t.Label}."); return; }
                    if (!DriverFits(dk, t, out var why)) { Say(why); return; }
                    if (LiveAt(t) && !Insulated) { Zap($"Your screwdriver's bare shank touched the live {t.Label}."); return; }
                    bool torque = dk == DriverKind.Torque;
                    if (!Work(torque ? WorkAction.Torque : WorkAction.Snug, BoxLive && !b.OutsideBox(t), BoxSlip)) return;
                    if (t.PushIn)
                    {
                        Say($"That wire is pushed into the back-stab hole beside the {t.Label}, not under it: the screw never touches it. Pull it out (empty hand) and wrap it under the screw.");
                        return;
                    }
                    if (torque) t.Torqued = true; else t.Snug = true;
                    bool lug = b.DeviceOf(t)?.Def.HasLugs == true;
                    Say(torque ? $"Torqued the {t.Label} to the value on the label."
                        : lug ? $"Snugged the {t.Label} by feel. The disconnect's label lists a torque value for its lugs (110.14(D)): use the torque screwdriver."
                        : $"Tightened the {t.Label}: the wire is snug under the screw.");
                    return;
                }
                case Conductor c:
                    Say(c.LandedOn == null ? "That wire's end is loose. Land it with an empty hand first, then tighten its screw." : "Click the screw itself to tighten it.");
                    return;
            }
        }

        void BoxRemovePlate()
        {
            var b = job.Box;
            if (b.Place == BoxPlace.Disconnect && b.New != null) { ToggleDisconnectCover(); return; }
            var why = b.WhyCantRemovePlate();
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.Snug, BoxLive, BoxSlip)) return;
            b.PlateOn = false;
            bucketDirty = true;
            if (b.Place == BoxPlace.Disconnect)
            {
                Say($"You took the junction box's cover off: {b.Splices.Count} wire nuts inside, joining the cable from the panel to the {b.Appliance}'s whip.");
                return;
            }
            if (b.Place == BoxPlace.Doorbell)
            {
                oldPlateOff = true;
                Say($"You took the junction box's blank cover off and set it by your bucket: {b.Splices.Count} wire nuts inside join the circuit to the transformer's leads.");
                return;
            }
            if (b.NewPlateId != null)
            {
                string id = b.NewPlateId;
                b.NewPlateId = null;
                var pk = pickups.FirstOrDefault(x => x.Kind == HeldKind.Plate && x.StockId == id && x.Consumed);
                if (pk != null) pk.Consumed = false;
                Say("You took your new plate back off. It's by your bucket.");
                return;
            }
            oldPlateOff = true;
            var d = b.Current;
            Say((b.Outdoor ? "You backed out the cover's screws and set the old flat cover by your bucket. Its lids are cracked: rain's been getting in." : $"You backed out the plate screw and set the old {b.OldPlate} plate by your bucket.") + (d != null && d.InBox ? $" Next: a screwdriver on the mounting screws pulls the {d.Def.Short} out." : ""));
        }

        void BoxMountOrPull(BoxDevice d)
        {
            var b = job.Box;
            if (d == null) { Say(DeviceBlocker() ?? "There's no device here."); return; }
            if (d.Def.HasLugs) { Say($"The {BoxDevice.Noun(d.Def)} is screwed to the wall. Land the wires on its lugs, torque them, then close its cover."); return; }
            if (d.Def.Kind == DeviceKind.Transformer) { Say("The transformer is held in the box's knockout by its own locknut: you take it off or put it on by hand (empty hand on it). Its low-voltage screws do take a screwdriver."); return; }
            if (d.InBox)
            {
                var why = b.WhyCantPullOut(d);
                if (why != null) { Say(why); return; }
                if (!Work(WorkAction.Snug, BoxLive, BoxSlip)) return;
                d.InBox = false;
                Say($"You backed out the two mounting screws and pulled the {d.Name} out of the box on its wires.");
            }
            else
            {
                var why = b.WhyCantMount(d);
                if (why != null) { Say(why); return; }
                if (!Work(WorkAction.Snug, BoxLive, BoxSlip)) return;
                d.InBox = true;
                workingSplice = null;
                Say($"You folded the wires in behind it and screwed the {d.Name} to the box." + (b.PlateOn ? "" : " Now put a plate on."));
            }
        }

        void BoxRemoveDevice(BoxDevice d)
        {
            var b = job.Box;
            if (d == null) return;
            if (d.Def.HasLugs && !((d.Def.Kind == DeviceKind.MeterSocket || d.Def.Kind == DeviceKind.LoadCenter) && d == b.Old)) { Say($"The {BoxDevice.Noun(d.Def)} stays on the wall."); return; }
            if (d.InBox && !d.Def.WallMounted) { Say($"The {d.Name} is screwed into the box. A screwdriver on its mounting screws pulls it out."); return; }
            if (d == b.Old)
            {
                var why = b.WhyCantRemoveOld();
                if (why != null) { Say(why); return; }
                b.Old = null;
                removedOld = Devices.Get(d.Def.Id).Short;
                bucketDirty = true;
                Say(d.Def.Kind == DeviceKind.LoadCenter ? "You backed out the screws and lifted the old Arcwell panel off the wall, its old breakers still in it. It goes in the scrap bin on your way out."
                    : d.Def.Kind == DeviceKind.MeterSocket ? "You backed out the old socket's screws and took it off the wall. It goes in the scrap bin on your way out (the burned jaw goes to show the customer)."
                    : d.Def.Kind == DeviceKind.Transformer ? "You spun the locknut off and pulled the old transformer out of the knockout. It goes in the trash on your way out."
                    : d.Def.Kind == DeviceKind.SmokeAlarm ? "You unplugged the old harness and took the old alarm down. It goes in the trash on your way out (pull its 9 V battery first)."
                    : d.Def.Kind == DeviceKind.LightFixture ? "You took the old light down and set it by your bucket. The customer might want to keep it for the garage."

                    : $"You set the old {d.Def.Short} aside. It goes in the trash on your way out.");
            }
            else
            {
                var why = b.WhyCantRemoveNew();
                if (why != null) { Say(why); return; }
                b.New = null;
                ReturnDevicePickup(d.Def);
                bucketDirty = true;
                Say($"You put the new {d.Def.Short} back by your bucket.");
            }
        }

        void BoxPlaceDevice()
        {
            var b = job.Box;
            var def = heldItem.Device;
            var why = b.WhyCantPlaceNew(def);
            if (why != null) { Say(why); return; }
            if (def.Kind == DeviceKind.FanBrace)
            {
                if (!Work(WorkAction.MountBox)) return;
                b.InstallBrace();
                heldItem.Consumed = true;
                heldItem = null;
                Say($"You pulled the cable out of the old pancake box and pried the box off the joist, slid the brace up through the hole and spun it out tight between the joists, bolted the fan-rated box to it and brought the {b.Line.Awg} AWG cable in through its clamp." + (b.TwoSwitches ? " The red's cap rode along." : "") + " Now the box can hold a fan.");
                return;
            }
            if (!Work(WorkAction.Test)) return;
            var d = b.New = BoxDevice.Create(def, "n");
            heldItem.Consumed = true;
            heldItem = null;
            if (def.Kind == DeviceKind.CeilingFan)
            {
                d.InBox = true;   // on the bracket's hanging hook; the canopy goes up once it's spliced
                Say($"You screwed the {def.Short}'s mounting bracket to the box, fed its leads up through the canopy and downrod, and hung the fan on the bracket's hook. Splice it: black (the motor) to the black, " + (b.TwoSwitches ? "blue (the light kit) to the red, " : "blue (the light kit) in with the blacks, ") + "white to white, green to the bare ground.");
            }
            else if (def.Kind == DeviceKind.SmokeAlarm)
            {
                d.InBox = true;   // its new harness is plugged into its back; the alarm hangs on it until you twist it on
                Say($"You plugged the {def.Short}'s new harness into its back. Its black, white and red leads hang down to the box: wire-nut black with both blacks, white with both whites, and red (the interconnect) with both reds. Then twist it onto the plate.");
            }
            else if (def.Kind == DeviceKind.Transformer)
            {
                d.InBox = true;
                Say($"You pushed the {def.Short}'s nipple through the box's knockout and spun its locknut on. Its black, white and green leads hang in the box: wire-nut them to the circuit's black, white and bare. The red and white bell wire goes on its two low-voltage screws (either way: it's AC)." + (b.PlateOn ? "" : ""));
            }
            else if (def.Kind == DeviceKind.LoadCenter)
            {
                d.InBox = true;
                Say($"You screwed the {def.Short} to the wall, level, where the old one was, and knocked out the top and bottom for the cables. It ships with its green bonding screw in. Snap new breakers in from your bucket, then land the feeder and every circuit.");
            }
            else if (def.Kind == DeviceKind.MeterSocket)
            {
                d.InBox = true;
                Say($"You knocked out the hubs and screwed the {def.Short} to the wall, level, where the old one was. The SEU from the weatherhead comes in the top hub: its two blacks on LINE (L1, L2). The SEU going down leaves through the bottom: its blacks on LOAD (T1, T2). Both bare neutrals and the bare copper ground wire go on the neutral block. Torque every lug to the label.");
            }
            else if (def.Kind == DeviceKind.TransferSwitch)
            {
                d.InBox = true;
                d.On = false;     // no handle: it keeps its cover unlocked
                Say($"You took the junction box down and screwed the {def.Short} up in its place, cover open. Three cables come into it: the main panel's feed (UTILITY, N1 and N2), the generator's feeder (GENERATOR, E1 and E2) and the essential-loads panel (LOAD, T1 and T2). The three whites go on the neutral bar, the three bare grounds on the ground bar. Torque every lug.");
            }
            else if (def.Kind == DeviceKind.Disconnect)
            {
                d.InBox = true;   // screwed to the wall where the junction box was
                d.On = false;     // it comes out of the carton OFF
                Say($"You took the empty junction box off the wall and screwed the {def.Short} up in its place, handle OFF, cover open. The cable from the panel comes in the back, the whip to the {b.Appliance} out the bottom. Land the panel's wires on LINE (L1, L2), the whip on LOAD (T1, T2), both grounds on the ground bar, and torque the lugs."
                    + (def.Fusible ? " Then fuse it: a fuse from your bucket in each pair of clips, sized from the unit's nameplate." : ""));
            }
            else Say($"Your new {def.Short} is out in front of the box, ready for its wires." +
                     (def.Protective ? " A yellow sticker covers its LOAD screws: those feed the outlets past it. The supply from the panel goes on LINE." : ""));
        }

        void BoxInsertFuse(object target)
        {
            var b = job.Box;
            var d = b.New;
            int amps = Devices.FuseAmps(heldItem.StockId);
            int k = target is BoxPart p && p.What.StartsWith("fuse") ? p.What[4] - '0' : d != null ? System.Array.IndexOf(d.Fuses, 0) : 0;
            if (k < 0) { Say("Both fuse clips are full. Pull a fuse first (empty hand on it)."); return; }
            var why = b.WhyCantFuse(k, amps);
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.Test)) return;
            d.Fuses[k] = amps;
            heldItem.Consumed = true;
            heldItem = null;
            bucketDirty = true;
            Say($"Snapped a {amps} A fuse into the {(k == 0 ? "L1" : "L2")} clips." + (d.Fuses[1 - k] == 0 ? " The other leg needs one too." : " Both legs are fused."));
        }

        void BoxPullFuse(BoxDevice d, int k)
        {
            var b = job.Box;
            if (d == null || !d.Def.Fusible) return;
            if (b.PlateOn) { Say("Open the disconnect's cover first (handle OFF)."); return; }
            if (d.Fuses[k] == 0) { Say("Those clips are empty. Pick up a fuse from your bucket and click them."); return; }
            if (heldItem != null) PutBack();
            int a = d.Fuses[k];
            d.Fuses[k] = 0;
            bucketDirty = true;
            Say($"You pulled the {a} A fuse out of its clips and set it by your bucket.");
        }

        void BoxPutPlate()
        {
            var b = job.Box;
            if (b.Place == BoxPlace.Disconnect) { Say("The disconnect closes with its own cover: empty hand on it."); return; }
            string id = heldItem.StockId;   // null: the old plate
            var why = b.WhyCantPlate(id);
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.Snug, BoxLive, BoxSlip)) return;
            b.PlateOn = true;
            if (id == null) oldPlateOff = false; else b.NewPlateId = id;
            heldItem.Consumed = true;
            heldItem = null;
            bucketDirty = true;
            Say((b.Place == BoxPlace.Doorbell ? "Blank cover on and screwed down. " : "Plate on and screwed down. ") + (BoxCircuitOn ? "Check that it works." : "Turn the power back on and check that it works."));
        }

        void BoxSplice(object target, bool lever)
        {
            var b = job.Box;
            var reach = b.WhyCantReach();
            if (reach != null) { Say(reach); return; }
            string what = lever ? "lever connector" : "wire nut";
            if (target is Terminal st && st.IsSplice)
            {
                if (st.Lever != lever) { Say(lever ? "That's a wire nut: hold wire nuts to add to it, or untwist it with an empty hand." : "That's a lever connector: hold lever connectors to add to it."); return; }
                workingSplice = st;
                Say($"Adding to that {what}: click the wire ends that go in it.");
                return;
            }
            if (target is Terminal dt) target = dt.Landed.LastOrDefault();
            if (!(target is Conductor w)) { Say($"Click the bare end of each wire to join: every click pushes one into the {what}."); return; }
            if (w.LandedOn != null)
            {
                if (w.LandedOn.IsSplice && w.LandedOn.Lever == lever) { workingSplice = w.LandedOn; Say($"Adding to that {what}: click the wire ends that go in it."); return; }
                Say($"The {BoxWireName(w)} is {(w.LandedOn.IsSplice ? "in another connector" : "on the " + w.LandedOn.Label)}. Take it out with an empty hand first.");
                return;
            }
            if (workingSplice != null && (!b.Splices.Contains(workingSplice) || workingSplice.Lever != lever || workingSplice.Landed.Count >= workingSplice.Ports))
                workingSplice = null;
            if (workingSplice == null)
            {
                string stock = lever ? "lever" : "wirenut";
                int inUse = mySplices.Count(s => s.Lever == lever && b.Splices.Contains(s));
                if (profile.Truck.Count(stock) <= inUse) { Say($"You're out of {(lever ? "lever connectors" : "wire nuts")}. Get more at the supply house."); return; }
                if (!Work(WorkAction.LandWire, BoxLive, BoxSlip)) return;
                workingSplice = b.Splice(job, lever, w);
                mySplices.Add(workingSplice);
                Say(lever ? $"Lifted a lever on a new connector, pushed the {BoxWireName(w)} in and snapped it down. Click the wires that join it (3 ports)."
                          : $"Started a wire nut on the {BoxWireName(w)}. Click the wires that join it (up to 4). A wire nut on one wire alone caps it.");
                return;
            }
            var why = b.WhyCantLand(w, workingSplice);
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.LandWire, BoxLive, BoxSlip)) return;
            job.Land(w, workingSplice);
            Say(lever ? $"Pushed the {BoxWireName(w)} into the lever connector ({workingSplice.Landed.Count} of 3)."
                      : $"Twisted the {BoxWireName(w)} into the wire nut ({workingSplice.Landed.Count} wires).");
        }

        void BoxTape(object target)
        {
            var w = target as Conductor;
            if (target is Terminal t) w = t.Landed.FirstOrDefault(x => x.IsWhite);
            if (w == null) { Say("Click the white wire (or the screw it's on) to wrap it with black tape."); return; }
            if (!w.IsWhite) { Say("Tape is for re-marking a white wire used as a hot. This one doesn't need it."); return; }
            if (w.Reidentified) { w.Reidentified = false; Say("Peeled the black tape off the white wire."); return; }
            if (!Work(WorkAction.Test)) return;
            w.Reidentified = true;
            Say("Wrapped black tape around the white wire: it's marked as a hot now (200.7(C)(1)).");
        }

        void BoxUseDevice(BoxDevice d)
        {
            if (d == null) { Say(DeviceBlocker() ?? "There's nothing in the box."); return; }
            switch (d.Def.Kind)
            {
                case DeviceKind.Gfci:
                case DeviceKind.AfciReceptacle:
                    PressBoxGfci(d);
                    break;
                case DeviceKind.Switch:
                case DeviceKind.Dimmer:
                    d.On = !d.On;
                    MarkPowerDirty();
                    Say(d.On ? $"Click: the {d.Name} is on." : $"Click: the {d.Name} is off.");
                    break;
                case DeviceKind.Disconnect:
                    FlipDisconnect(d);
                    break;
                default:
                    Say($"The {d.Name}. Test it with your meter (the probes go in its slots) or your pen.");
                    break;
            }
        }

        void PressBoxGfci(BoxDevice d)
        {
            var g = Power;
            string noun = BoxDevice.Noun(d.Def);
            if (d.Tripped)
            {
                if (!BoxCheck.CanReset(g, d))
                {
                    double onLoad = g.Volts(Grid.NodeOf(d.T("OH")), Grid.NodeOf(d.T("ON")));
                    Say($"You press RESET, but it won't latch: there's no power on its LINE terminals." + (onLoad > 90 && MeterHints ? " (Your meter would find 120 V on its LOAD screws.)" : ""));
                    return;
                }
                d.Tripped = false;
                MarkPowerDirty();
                if (d == job.Box.New && gfciTestArmed) gfciTested = true;
                Say($"Click. RESET latched: the {noun}'s face is live" + (job.Box.ProtectDownstream && job.Box.Load != null ? ", and so is everything on its LOAD side." : ".") + (d == job.Box.New && !gfciTested ? " Now press TEST to make sure it trips." : ""));
                return;
            }
            if (d.WornOut) { Say($"You press TEST and... nothing. The old {noun} doesn't trip anymore: that's why it's coming out."); return; }
            if (!Work(WorkAction.Test)) return;
            d.Tripped = true;
            MarkPowerDirty();
            if (d == job.Box.New && BoxCheck.CanReset(g, d)) gfciTestArmed = true;
            Say($"TEST: the {noun} clicks off" + (job.Box.ProtectDownstream && job.Box.Load != null ? " and the outlets past it go dead too" : "") + ". Press RESET to bring it back.");
        }

        void PressDoorbell()
        {
            var b = job.Box;
            if (lastPayout != null) { Say("Ding-dong. The customer's got their doorbell back."); PlayChime(false); return; }
            double v = BoxCheck.ChimeVolts(BoxCheck.Pressed(job));
            var d = b.Current;
            if (!Work(WorkAction.Test)) return;
            if (v < BoxCheck.ChimeMin)
            {
                Say(b.VideoDoorbell ? $"You pressed the video doorbell: its light ring stays dark, and inside the chime is silent ({v:0.0} V at the chime)."
                                    : $"You pressed the button by the front door: nothing. The chime in the hallway is silent ({v:0.0} V across it).");
                return;
            }
            if (v > BoxCheck.ChimeMax)
            {
                PlayChime(true);
                Say($"DING-DONG, hard, with a buzz behind it: the chime's plungers slam. It's getting {v:0} V, and it's made for 16 V. The coil will cook.");
                return;
            }
            PlayChime(false);
            bool weak = b.VideoDoorbell && d != null && d.Def.VA < 30;
            Say($"Ding-dong! The chime in the hallway rings ({v:0.0} V across it)." + (weak ? " Then the video doorbell's light blinks and it reboots: it isn't getting enough power." : ""));
            if (b.New != null && b.Old == null && !weak && b.PlateOn) bellTested = true;
        }

        AudioSource chimeSource;
        AudioClip chimeClip;

        /// <summary>A two-note "ding-dong", made in code (E5 then C5, each ringing out like a struck bar).</summary>
        void PlayChime(bool harsh)
        {
            if (cam == null) return;
            if (chimeSource == null) { chimeSource = cam.gameObject.AddComponent<AudioSource>(); chimeSource.playOnAwake = false; chimeSource.spatialBlend = 0f; }
            if (chimeClip == null)
            {
                const int rate = 22050;
                int n = (int)(rate * 2.2f);
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate, s = 0f;
                    s += Mathf.Sin(2f * Mathf.PI * 659.25f * t) * Mathf.Exp(-t * 2.2f) * (t < 0.6f ? 1f : Mathf.Exp(-(t - 0.6f) * 12f));
                    if (t > 0.6f) { float u = t - 0.6f; s += Mathf.Sin(2f * Mathf.PI * 523.25f * u) * Mathf.Exp(-u * 2.2f); }
                    data[i] = 0.3f * s;
                }
                chimeClip = AudioClip.Create("Ding dong", n, 1, rate, false);
                chimeClip.SetData(data, 0);
            }
            chimeSource.pitch = harsh ? 1.15f : 1f;
            chimeSource.volume = harsh ? 1f : 0.8f;
            chimeSource.PlayOneShot(chimeClip);
        }

        void SetDimmer(BoxDevice d)
        {
            if (d == null || d.Def.Kind != DeviceKind.Dimmer) return;
            d.Level = d.Level > 0.9 ? 0.66 : d.Level > 0.5 ? 0.33 : d.Level > 0.2 ? 0.1 : 1.0;
            MarkPowerDirty();
            Say($"Slid the dimmer to {d.Level * 100:0}%.");
        }

        void FlipDisconnect(BoxDevice d)
        {
            if (d == null || d.Def.Kind != DeviceKind.Disconnect) return;
            d.On = !d.On;
            MarkPowerDirty();
            string unit = job.Box.Appliance;
            Say(d.On ? "Disconnect handle ON." + (BoxCheck.Downstream(Power, job) > 200 ? $" The {unit} has 240 V." : d.Def.Fusible && d.Fuses.Any(f => f == 0) ? " (A fuse clip is empty: that leg is open.)" : "")
                     : $"Disconnect handle OFF: the {unit} side is dead. " + (unit == "condenser" ? "The HVAC tech can hang a lock on it." : "The plumber can hang a lock on it."));
        }

        void ToggleDisconnectCover()
        {
            var b = job.Box;
            var d = b.New;
            if (d == null || d.Def.HasLugs == false) { Say("The junction box's cover needs a screwdriver."); return; }
            if (b.PlateOn)
            {
                if (d.On) { Say("The cover won't open with the handle ON: its interlock holds it shut. Turn the handle OFF first."); return; }
                b.PlateOn = false;
                Say("You opened the disconnect's cover.");
                return;
            }
            var why = b.WhyCantPlate(null);
            if (why != null) { Say(why); return; }
            if (b.LooseEnds.Any()) { Say("A wire's end is still loose in there. Land it before you close the cover."); return; }
            b.PlateOn = true;
            Say("You closed the disconnect's cover." + (d.On ? "" : " Turn the handle ON when you're ready."));
        }

        // ---- pigtails (buttons in the left panel) ----

        void CutPigtail(string color)
        {
            var b = job.Box;
            var reach = b.WhyCantReach();
            if (reach != null) { Say(reach); return; }
            if (heldItem != null) PutBack();
            var (a, _) = b.AddPigtail(color);
            held = a;
            Say($"Cut a 6 in {color} pigtail from the scrap {b.AwgOf(a)} AWG on your truck and stripped both ends. You're holding one end: land it on a screw or push it into a connector.");
            RebuildBoxRig();
        }

        void TossPigtails()
        {
            var b = job.Box;
            int n = 0;
            foreach (var p in b.Pigtails.Where(p => p.Id.EndsWith(".A")).ToList())
                if (held != p && held != p.Mate && b.TossPigtail(p)) n++;
            Say(n > 0 ? $"Tossed {n} loose pigtail{(n > 1 ? "s" : "")} in your scrap bucket." : "No pigtail is loose at both ends.");
            RebuildBoxRig();
        }

        // ================= the job's flow =================

        BreakerSlot BoxSlot => job.Box != null ? job.Panel.Circuits[job.Box.Circuit].Slot : null;
        bool BoxCircuitOn => powered && (ServiceJob || BoxSlot != null && StateOf(BoxSlot) == LeverState.On);

        int boxNwVersion = -1;
        List<string> boxNwCache;

        List<string> BoxNotWorking()
        {
            var g = Power;
            if (boxNwCache == null || boxNwVersion != powerVersion)
            {
                boxNwCache = BoxCheck.NotWorking(job, g, BoxCircuitOn);
                boxNwVersion = powerVersion;
            }
            return boxNwCache;
        }

        string RoomName(string room) => room.Contains("'") ? room : room.ToLowerInvariant();

        /// <summary>The next thing to do on a device job, or null when you can finish.</summary>
        string DeviceBlocker()
        {
            if (lastPayout != null) return "You've been paid for this job. Pick the next work order.";
            var b = job.Box;
            string want = BoxCheck.Noun(b.Want);
            string room = RoomName(b.Room);
            bool Fits(DeviceDef d) => b.Want switch
            {
                DeviceKind.Receptacle => d.IsReceptacle,
                DeviceKind.Gfci => d.Kind == DeviceKind.Gfci,
                DeviceKind.Dimmer => d.Kind == DeviceKind.Dimmer,
                _ => d.Kind == b.Want,
            };
            bool onHand = tableDevices.Select(Devices.Get).Any(d => d != null && Fits(d));
            if (b.Place == BoxPlace.Service)
            {
                var sb = ServiceBlocker(onHand);
                if (sb != null) return sb;
            }
            if (b.Place == BoxPlace.Subpanel)
            {
                var sb = SubBlocker(onHand);
                if (sb != null) return sb;
            }
            if (b.New == null && b.Place == BoxPlace.CeilingFan)
            {
                var o = b.Old;
                if (o != null && b.PlateOn) return BoxCircuitOn ? $"Kill the light's circuit: the \"{BoxSlot.ExistingLabel}\" breaker (space {BoxSlot.Index}). Then drop the old light (empty hand on it)." : "Drop the old light from the box (empty hand on it).";
                if (o != null && o.Leads.Wires.Any(w => w.LandedOn != null)) return "Untwist the wire nuts on the old light's black, white and green (empty hand on each).";
                if (o != null) return "Take the old light down: empty hand on it.";
                bool braceOnHand = tableDevices.Any(x => x == "fanbrace");
                if (!b.FanRated) return braceOnHand ? "That pancake box isn't rated for a fan. Pick up the fan brace from your bucket and click the box." : "That pancake box isn't rated to hold a fan (314.27(C)). Bring a fan brace in from your van (T). Not on the truck? Supply house: Ceiling fans.";
                if (!onHand) return "Bring the ceiling fan in from your van (T). Not on the truck? Supply house: Ceiling fans.";
                return "Pick up the fan's carton from beside your bucket and click the ceiling box to hang it.";
            }
            if (b.New == null && b.Place == BoxPlace.SmokeAlarm)
            {
                var o = b.Old;
                if (o != null && b.PlateOn) return BoxCircuitOn ? $"Kill the alarms' circuit: the \"{BoxSlot.ExistingLabel}\" breaker (space {BoxSlot.Index}). Then twist the old alarm off its plate (empty hand on it)." : "Twist the old alarm off its plate (empty hand on it).";
                if (o != null && o.Leads.Wires.Any(w => w.LandedOn != null)) return "Untwist the wire nuts on black, white and red (empty hand on each) to free the old alarm's harness.";
                if (o != null) return "Take the old alarm down: empty hand on it.";
                if (!onHand) return "Bring a hardwired smoke alarm in from your van" + (b.WantCo ? ": a combination smoke and CO alarm, per the work order." : ".") + " Not on the truck? Supply house: Smoke and CO alarms.";
                return "Pick up the new alarm from your bucket and click the ceiling box.";
            }
            if (b.New == null && b.Place == BoxPlace.Doorbell)
            {
                var o = b.Old;
                if (o != null && o.Leads.Wires.Any(w => w.LandedOn != null))
                    return b.PlateOn ? "Find out why it's dead: your meter on the transformer's low-voltage screws, and on its leads once the box is open. To replace it, kill the circuit and take the junction box's cover off (screwdriver)."
                                     : "Untwist the three wire nuts (empty hand on each) to free the old transformer's leads.";
                if (o != null && o.Wires.Any()) return "Take the bell wires off the old transformer's screws (empty hand on each).";
                if (o != null) return "Take the old transformer off the box: empty hand on it.";
                if (!onHand) return "Bring a doorbell transformer in from your van: 16 V for the chime (30 VA if there's a video doorbell). Not on the truck? Order one at the supply house.";
                return "Pick up the new transformer from your bucket and click the junction box.";
            }
            if (b.New == null)
            {
                if (b.Place == BoxPlace.Disconnect)
                {
                    if (!onHand && b.Site == "gen") return $"Bring a transfer switch from your van, rated for the generator's {b.GenBreaker} A output breaker. (Not on the truck? Order one at the supply house: Generators and transfer switches.)";
                    if (!onHand) return b.Site == "ac"
                        ? $"Bring a rainproof (NEMA 3R) fusible disconnect and two fuses sized from the condenser's nameplate (MCA {b.UnitMca:0.#} A, MAX FUSE {b.UnitMocp} A) out of your van. (Not on the truck? Order them at the supply house.)"
                        : "Bring the 30 A disconnect in from your van: it goes by your bucket beside the water heater. (No disconnect on the truck? Order one at the supply house.)";
                    if (b.PlateOn) return $"Take the cover off the junction box {BoxWhere(b)}: a screwdriver on its screws.";
                    if (b.Splices.Count > 0) return "Untwist the wire nuts (empty hand on each) so the wires are free.";
                    return "Pick up the disconnect by your bucket and click the junction box to hang it there.";
                }
                if (!onHand) return $"Bring a new {want} in from your van (walk out to it, or Look at: Van) and put it in your bucket by the box.";
                if (b.PlateOn) return $"Take the {(b.Outdoor ? "cover" : "plate")} off the {(b.Place == BoxPlace.Switch ? "light switch" : want)} {BoxWhere(b)}: a screwdriver on its screw (Look at: Box takes you there).";
                if (b.Old != null && b.Old.InBox) return $"Pull the old {BoxDevice.Noun(b.Old.Def)} out of the box: a screwdriver on its mounting screws.";
                return $"Pick up the new {want} from your bucket and click the box.";
            }
            var d = b.New;
            if (b.Old != null)
                return b.Old.Wires.Any() ? $"Move the wires from the old {BoxDevice.Noun(b.Old.Def)} to the new one: empty hand on a wire, then a screw, and tighten each screw with a screwdriver."
                                         : $"Set the old {BoxDevice.Noun(b.Old.Def)} aside: empty hand on it.";
            if (b.Site == "gen" && !BoxCircuitOn && powered && b.Old == null && BoxCheck.Downstream(Power, job) > 216) genTested = true;
            if (d.Def.Kind == DeviceKind.TransferSwitch)
            {
                if (b.LooseEnds.Any() || b.Wires.Any(w => w.Capped)) return "Land every wire in the transfer switch: the main panel's black and red on N1 and N2, the generator's on E1 and E2, the essential-loads panel's on T1 and T2, the three whites on the neutral bar and the three bare grounds on the ground bar. Torque the lugs.";
                if (!b.PlateOn) return "Close the transfer switch's cover (empty hand on it).";
                if (!b.GenAuto) return "Put the generator's switch in AUTO (left panel).";
                if (!genTested && BoxCircuitOn) return $"Test it: turn the \"{BoxSlot.ExistingLabel}\" breaker (space {BoxSlot.Index}) OFF at the main panel. The generator should start and pick up the essential loads.";
                if (!genTested && !BoxCircuitOn && powered) return $"The generator didn't pick up the loads ({BoxCheck.Downstream(Power, job):0} V at the essential-loads panel). Check your wiring, then try again.";
            }
            else if (d.Def.Kind == DeviceKind.CeilingFan)
            {
                if (b.LooseEnds.Any()) return "Splice the fan's leads: black to the black, " + (b.TwoSwitches ? "blue to the red" : "blue in with the blacks") + ", white to white, green to the bare. Wire nuts from your bucket.";
                if (!b.PlateOn) return "Hang the fan on its bracket and push the canopy up: empty hand on the fan.";
            }
            else if (d.Def.Kind == DeviceKind.SmokeAlarm)
            {
                if (b.LooseEnds.Any()) return "Wire-nut the new harness into the box: black with both blacks, white with both whites, red with both reds. The two bare grounds stay spliced together.";
                if (!b.PlateOn) return "Twist the alarm onto its mounting plate: empty hand on it.";
            }
            else if (d.Def.Kind == DeviceKind.Transformer)
            {
                if (b.LooseEnds.Any()) return "Wire-nut the new transformer's leads to the circuit (black to black, white to white, green to the bare ground; wire nuts from your bucket), and land the red and white bell wires on its low-voltage screws. Tighten the screws.";
                if (!b.PlateOn) return "Put the junction box's blank cover back on: pick it up by your bucket and click the box.";
            }
            else if (d.Def.Kind == DeviceKind.Disconnect)
            {
                if (b.LooseEnds.Any()) return "Land every wire in the disconnect: the panel's black and taped white on L1 and L2, the whip's black and red on T1 and T2, both grounds on the ground bar.";
                if (d.Def.Fusible && d.Fuses.Any(f => f == 0)) return $"Fuse it: pick up a fuse from your bucket and click each pair of empty clips (at or under MAX FUSE {b.UnitMocp} A, at or over MCA {b.UnitMca:0.#} A).";
                if (!b.PlateOn) return "Close the disconnect's cover (empty hand on it).";
            }
            else
            {
                if (!d.InBox) return b.LooseEnds.Any() ? "Every wire end has to be landed, spliced or capped. Then a screwdriver on the mounting screws folds the wires in and screws the device to the box."
                                                       : "Fold the wires in and screw the device to the box: a screwdriver on its mounting screws.";
                if (!b.PlateOn && b.Outdoor) return "Put a weatherproof cover on. Out in the rain it has to be an in-use (bubble) cover: bring one from the van.";
                if (!b.PlateOn) return b.WhyCantPlate(null) == null ? "Put the plate back on: the old one by your bucket fits." : $"Put a plate on: the {d.Def.PlateStyle} kind, from your bucket (bring one in from the van).";
            }
            if (!BoxCircuitOn) return powered && !ServiceJob ? $"Turn the \"{BoxSlot.ExistingLabel}\" breaker (space {BoxSlot.Index}) back ON." : "Turn the main breaker back ON.";
            var nw = BoxNotWorking();
            if (nw.Count > 0) return nw[0];
            if (d.Def.Kind == DeviceKind.CeilingFan && !fanTested) return fanSwitchOn ? "Flip the wall switch off and on again (left panel) to try the fan and its light." : "Flip the wall switch on (left panel): the fan should spin and its light come on.";
            if (d.Def.Kind == DeviceKind.SmokeAlarm && !smokeTested) return "Press TEST on the alarm (the button on the left panel) and listen: every alarm in the house should sound.";
            if (d.Def.Kind == DeviceKind.Transformer && !bellTested) return "Press the doorbell (the button on the left panel) and listen for the chime.";
            if (d.Def.Protective && !gfciTested) return $"Press TEST on the new {BoxDevice.Noun(d.Def)} (empty hand), then RESET, to make sure it trips and resets.";
            if (!approved)
                return lastReport != null && !lastReport.Passed && !lastReportIsSelfCheck
                    ? "Fix the inspector's red tags (read them on the right) and call the inspector again (I)."
                    : "It works. Call the inspector (press I) to check your work.";
            return null;
        }

        /// <summary>The "To get paid" lines for a device job (right panel and walking HUD).</summary>
        void DrawDeviceChecklist()
        {
            var b = job.Box;
            var d = b.New;
            bool inPlace = d != null && b.Old == null && (d.InBox || d.Def.WallMounted) && b.PlateOn && !b.LooseEnds.Any();
            bool works = inPlace && BoxCircuitOn && BoxNotWorking().Count == 0;
            GUILayout.Label((inPlace ? "[x] " : "[  ] ") + $"New {BoxCheck.Noun(b.Want)} in and closed up", inPlace ? good : small);
            GUILayout.Label((works ? "[x] " : "[  ] ") + "Power back on and it works", works ? good : small);
            if (d != null && d.Def.Kind == DeviceKind.TransferSwitch) GUILayout.Label((genTested ? "[x] " : "[  ] ") + "Outage test: the generator picks up the loads", genTested ? good : small);
            if (d != null && d.Def.Kind == DeviceKind.CeilingFan) GUILayout.Label((fanTested ? "[x] " : "[  ] ") + (b.TwoSwitches ? "Tried it: one switch runs the fan, the other its light" : "Tried it: the fan spins and its light comes on"), fanTested ? good : small);
            if (d != null && d.Def.Kind == DeviceKind.SmokeAlarm) GUILayout.Label((smokeTested ? "[x] " : "[  ] ") + "Pressed TEST: every alarm in the house sounds", smokeTested ? good : small);
            if (d != null && d.Def.Kind == DeviceKind.Transformer) GUILayout.Label((bellTested ? "[x] " : "[  ] ") + "Pressed the doorbell: the chime rings", bellTested ? good : small);
            if (d != null && d.Def.Protective) GUILayout.Label((gfciTested ? "[x] " : "[  ] ") + "Tested: TEST trips it, RESET brings it back", gfciTested ? good : small);
            GUILayout.Label((approved ? "[x] " : "[  ] ") + "Inspector signed off", approved ? good : small);
        }

        /// <summary>Everything about the box the inspector cares about, for spotting changes after a sign-off.</summary>
        string BoxFingerprint()
        {
            var b = job.Box;
            if (b == null) return "";
            var sb = new System.Text.StringBuilder();
            sb.Append(b.New?.Def.Id).Append(b.New?.InBox).Append(b.Old != null).Append(b.PlateOn).Append(b.NewPlateId).Append('|');
            foreach (var w in b.Wires)
            {
                var t = w.LandedOn;
                sb.Append(w.Id).Append(':').Append(t?.Id).Append(t != null && t.Torqued ? "T" : t != null && t.Snug ? "S" : "").Append(t != null && t.PushIn ? "P" : "")
                  .Append(w.Reidentified ? "R" : "").Append(';');
            }
            return sb.ToString();
        }

        /// <summary>What's in your bucket, for the left panel.</summary>
        readonly Dictionary<string, Material> devColors = new Dictionary<string, Material>();

        /// <summary>v1.13: the color molded-in markings read in on a device's face: dark on light plastic, light on black.</summary>
        static Color DevInk(string code) => code == "bk" ? new Color(0.75f, 0.75f, 0.75f) : code == "gy" ? new Color(0.3f, 0.3f, 0.31f) : new Color(0.55f, 0.55f, 0.53f);

        /// <summary>Device and plate plastic in the customer's colors.</summary>
        Material DevColor(string code)
        {
            code = code ?? "";
            if (code == "") return bm.White;
            if (code == "iv") return bm.Ivory;
            if (devColors.TryGetValue(code, out var m) && m != null) return m;
            var c = code == "la" ? new Color(0.86f, 0.8f, 0.68f) : code == "bk" ? new Color(0.06f, 0.06f, 0.065f) : code == "gy" ? new Color(0.52f, 0.53f, 0.54f) : Color.white;
            return devColors[code] = PanelArt.Mat(c, 0f, 0.55f);
        }

        string BucketSummary()
        {
            var parts = new List<string>();
            foreach (var g in tableDevices.GroupBy(x => x))
            {
                string name = Devices.IsFuse(g.Key) ? $"{Devices.FuseAmps(g.Key)} A fuse"
                    : Devices.IsOutdoorCover(g.Key) ? (Devices.BaseOf(g.Key) == "cover-inuse" ? "in-use cover" : "flat weatherproof cover")
                    : Devices.IsPlate(g.Key) ? (Devices.ColorOf(g.Key) == "" ? "" : Devices.ColorName(Devices.ColorOf(g.Key)) + " ") + (Devices.PlateStyleOf(g.Key) == "decora" ? "Decora plate" : "duplex plate") : Devices.Get(g.Key)?.Short ?? g.Key;
                parts.Add(g.Count() > 1 ? $"{g.Count()} x {name}" : name);
            }
            foreach (var id in tableBags) parts.Add(id == "wirenut" ? "wire nuts" : id == "lever" ? "lever connectors" : SupplyHouse.Get(id)?.Name ?? id);
            return string.Join(", ", parts);
        }

        const string BoxHowTo =
            "The box is out in the house (Look at: Box walks you there). Press V beside it to get up close; V again to walk. Its circuit is live until you turn the breaker off at the panel: insulated screwdrivers keep a slip from zapping you.\n" +
            "Screwdriver: on the plate's screw takes the plate off; on the mounting screws pulls the device out of the box, or screws it back in; on a terminal screw tightens it. Use the torque screwdriver on a disconnect's lugs.\n" +
            "Empty hand: click a wire's end to take it off its screw (or out of a back-stab hole or a lever connector), then click a screw to wrap it under. Click the old device to set it aside once its wires are off.\n" +
            "From your bucket: a device or a plate goes on the box. Lever connectors or wire nuts: click the wire ends to join (a nut on one wire caps it). The buttons on the left cut pigtails.\n" +
            "Fusible disconnect: with the handle OFF and the cover open, a fuse from your bucket snaps into each pair of clips. Size them from the unit's nameplate: at or under MAX FUSE, never under MCA.\n" +
            "Doorbell: the transformer's black, white and green leads wire-nut to the circuit inside its junction box; the red and white bell wire goes on its two low-voltage screws outside the box. Then press the doorbell (left panel).\n" +
            "Receptacle: hot (black) on brass, neutral (white) on silver, ground on green. GFCI: the supply from the panel goes on LINE, and LOAD feeds the outlets past it. Press TEST, then RESET, before you finish.\n" +
            "Your meter or pen reads the box live: a receptacle's slots, any screw or wire end. Then breaker on, check it works, call the inspector (I) and finish (F).";

        /// <summary>The left panel's box section: what's in the box, and pigtails.</summary>
        void DrawBoxPanel()
        {
            var b = job.Box;
            GUILayout.Space(6);
            GUILayout.Label($"<b>The box</b> ({BoxWhere(b)})", wrap);
            var d = b.Current;
            string inside = b.Place == BoxPlace.CeilingFan ? (b.FanRated ? "Fan-rated box on a brace, " : "Light-duty pancake box, ") + $"{b.Line.Awg}/{(b.TwoSwitches ? 3 : 2)} switch leg, {b.Splices.Count} wire nuts. " + (d == null ? "Nothing hanging from it." : d.Old ? (b.PlateOn ? "The old flush light is up." : "The old light hangs on its wires.") : $"{Cap(d.Name)} " + (b.PlateOn ? "up, canopy screwed tight." : "on the bracket's hook, canopy down."))
                : b.Place == BoxPlace.SmokeAlarm ? $"Ceiling box, {b.Splices.Count} wire nut splices. " + (d != null ? $"{Cap(d.Name)} {(b.PlateOn ? "twisted onto its plate" : "hanging on its harness")}." : "No alarm up.") + $" {b.Alarms} alarms on the interconnect."
                : b.Place == BoxPlace.Doorbell ? $"Junction box, {b.Splices.Count} wire nut splices, cover {(b.PlateOn ? "on" : "off")}. " + (d != null ? $"{Cap(d.Name)} on its knockout." : "No transformer on it.")
                : b.Place == BoxPlace.Disconnect && b.New == null ? $"Junction box, {b.Splices.Count} wire nut splices" + (b.PlateOn ? ", cover on." : ", cover off.")
                : d == null ? "Empty: nothing mounted." : $"{Cap(d.Name)}{(d.InBox || d.Def.HasLugs ? ", mounted" : ", pulled out")}{(b.PlateOn ? (d.Def.HasLugs ? ", cover closed." : ", plate on.") : (d.Def.HasLugs ? ", cover open." : ", plate off."))}";
            if (b.Old != null && b.New != null && b.Place != BoxPlace.Doorbell && !b.CeilingSite) inside += $" The old {b.Old.Def.Short} is out here too.";
            if (b.New != null && b.New.Def.Fusible) inside += " Fuses: " + string.Join(" and ", b.New.Fuses.Select(f => f > 0 ? f + " A" : "empty")) + ".";
            GUILayout.Label(inside, small);
            if (b.Site == "gen" && GUILayout.Button($"Generator switch: {(b.GenAuto ? "AUTO" : "OFF")} (click to flip)"))
            {
                b.GenAuto = !b.GenAuto;
                MarkPowerDirty();
                Say(b.GenAuto ? "Generator in AUTO: it starts on its own when the transfer switch loses the utility." : "Generator OFF: it won't start.");
            }
            if (b.Place == BoxPlace.Subpanel) { DrawSubPanelButtons(); return; }
            if (b.Place == BoxPlace.Service)
            {
                GUILayout.Label($"Service drop: {(b.DropTapped.Count == 3 ? "tapped on" : b.DropTapped.Count == 0 ? "cut loose" : string.Join(", ", b.DropTapped.Select(x => x == "N" ? "neutral" : x == "H" ? "leg A" : "leg B")) + " tapped")}. Meter {(b.MeterIn ? "in" : "out")}.", small);
                if (GUILayout.Button(onLadder ? "Climb down the ladder" : "Climb the ladder to the weatherhead")) ClimbLadder(!onLadder);
                return;
            }
            if (b.Place == BoxPlace.SmokeAlarm && GUILayout.Button("Press TEST on the smoke alarm")) PressSmokeTest();
            if (b.Place == BoxPlace.CeilingFan && GUILayout.Button(fanSwitchOn ? (b.TwoSwitches ? "Flip both wall switches off" : "Flip the wall switch off") : (b.TwoSwitches ? "Flip both wall switches on" : "Flip the wall switch on"))) { FlipFanSwitches(); RebuildBoxRig(); }
            if (b.Place == BoxPlace.Doorbell && GUILayout.Button(b.VideoDoorbell ? "Press the video doorbell at the front door" : "Press the doorbell button at the front door")) PressDoorbell();
            if (b.WhyCantReach() == null)
            {
                GUILayout.Label("Cut a pigtail from scrap wire:", small);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Black")) CutPigtail("black");
                if (GUILayout.Button("White")) CutPigtail("white");
                if (GUILayout.Button(b.Place == BoxPlace.Disconnect ? "Green" : "Bare")) CutPigtail(b.Place == BoxPlace.Disconnect ? "green" : "bare");
                GUILayout.EndHorizontal();
                if (b.Pigtails.Any(p => p.LandedOn == null && p.Mate.LandedOn == null && held != p && held != p.Mate) && GUILayout.Button("Toss loose pigtails")) TossPigtails();
            }
        }
    }
}
