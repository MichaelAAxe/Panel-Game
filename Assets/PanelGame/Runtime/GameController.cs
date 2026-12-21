// Level 1 prototype: builds the panel from simple shapes at runtime, handles clicking and wiring, and draws the UI.
// It starts itself in any scene when you press Play (see Bootstrap below), so no scene setup is needed.
// UI uses IMGUI and mouse input comes from IMGUI events, so it works with either input system.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;
using Grid = PanelGame.Core.Grid;   // not UnityEngine.Grid

namespace PanelGame
{
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;
            new GameObject("PanelGame").AddComponent<GameController>();
        }
    }

    public sealed partial class GameController : MonoBehaviour
    {
        // ---- state ----
        Job job;
        CodeEdition edition = CodeEdition.NEC2026;
        Conductor held;
        InspectionReport lastReport;
        EnergizeResult lastPower;
        bool powered;
        string hoverText;
        Vector2 rawMouse;         // GUI pixels, y down
        Vector2 logScroll, leftScroll;

        // ---- scene ----
        Camera cam;
        Transform root;
        Light lampLight;
        Material lampMat;
        GameObject connector;      // Romex (NM) connector
        GameObject mcConnector;    // MC cable connector
        GameObject jacketRings;    // armor ridges when the cable is MC
        CableDef jacketFor;
        readonly Dictionary<Conductor, Mesh> tapeMeshes = new Dictionary<Conductor, Mesh>();
        readonly Dictionary<BreakerSlot, Transform> twoPoleHandles = new Dictionary<BreakerSlot, Transform>();
        readonly Dictionary<BreakerSlot, Clickable> twoPoleClicks = new Dictionary<BreakerSlot, Clickable>();
        Color deviceOn, deviceOff, deviceGlow;
        int jobSeed;
        string jobAvoid;
        GameObject bondScrew;
        Material serviceGroundMat;
        Material jacketMat;
        GameObject jacketGo;
        readonly Dictionary<Terminal, Renderer> terminalRenderers = new Dictionary<Terminal, Renderer>();
        readonly Dictionary<Terminal, GameObject> torqueMarks = new Dictionary<Terminal, GameObject>();
        readonly Dictionary<Terminal, Vector3> terminalPos = new Dictionary<Terminal, Vector3>();
        readonly Dictionary<Terminal, Vector3> wireEntry = new Dictionary<Terminal, Vector3>();   // where a landed conductor goes in
        readonly Dictionary<Terminal, Color> screwColor = new Dictionary<Terminal, Color>();
        readonly Dictionary<BreakerSlot, GameObject> breakerGroups = new Dictionary<BreakerSlot, GameObject>();
        readonly Dictionary<BreakerSlot, Clickable> breakerClicks = new Dictionary<BreakerSlot, Clickable>();
        readonly Dictionary<BreakerSlot, Transform> breakerHandles = new Dictionary<BreakerSlot, Transform>();
        readonly Dictionary<BreakerSlot, GameObject> breakerButtons = new Dictionary<BreakerSlot, GameObject>();
        readonly Dictionary<Conductor, Transform> ends = new Dictionary<Conductor, Transform>();
        readonly Dictionary<Conductor, Mesh> wireMeshes = new Dictionary<Conductor, Mesh>();
        readonly Dictionary<Conductor, Material> wireMats = new Dictionary<Conductor, Material>();
        readonly List<(Vector3 pos, string text)> worldLabels = new List<(Vector3, string)>();
        readonly Dictionary<BreakerSlot, (TextMesh amps, TextMesh kind)> breakerPrint = new Dictionary<BreakerSlot, (TextMesh, TextMesh)>();

        // ---- layout (meters; the panel faces the camera along -z) ----
        static readonly Vector3 CableExit = new Vector3(0.155f, 0.372f, -0.03f); // where the conductors leave the stripped jacket
        // one-inch breaker spaces, like a real plug-in load center
        const float SlotTop = 0.215f, SlotStep = 0.0254f, SlotX = 0.055f, LugX = 0.088f;
        const float NeutralBarX = 0.125f, NeutralStep = 0.0254f;   // split neutral bars beside the breakers
        const float GroundBarX = -0.182f, GroundStep = 0.022f;     // separate ground bar on the left wall
        const float NewLaneX = 0.148f;   // gutter where the new conductors run down, outside the neutral bars
        const float WireZ = -0.028f;     // wires run in the gutter about 22 mm behind the cover line (front flange is at -0.05)
        const float LeftPanelW = 330f, RightPanelW = 400f; // UI widths at 900 px screen height

        // Colors. Enclosure uses ANSI 61 gray, a common load center finish.
        static readonly Color PanelGray = new Color(0.64f, 0.67f, 0.66f);
        static readonly Color BusSilver = new Color(0.50f, 0.52f, 0.55f);   // darker silver so the bus and bars read clearly
        static readonly Color ScrewZinc = new Color(0.78f, 0.78f, 0.74f);
        static readonly Color Copper = new Color(0.80f, 0.45f, 0.24f);
        static readonly Color Brass = new Color(0.75f, 0.62f, 0.35f);
        static readonly Color BreakerBlack = new Color(0.06f, 0.06f, 0.065f);
        static readonly Color Loose = new Color(1f, 0.5f, 0.1f);
        static readonly Color TorqueSeal = new Color(0.2f, 0.8f, 0.3f);
        static readonly Color Drywall = new Color(0.86f, 0.84f, 0.8f);

        void Start()
        {
            SetupCameraAndLights();
            InitCameraRig();
            InitPlayer();
            LoadProfile();
            RebuildVan();
            NewJob();
        }

        // ================= scene building =================

        void SetupCameraAndLights()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(new Vector3(0, 0, -0.95f), Quaternion.identity);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 20f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyColor;   // you see sky out the open garage door
            cam.allowHDR = true;

            // quality for a decent PC: sharp soft shadows across the garage and the rooms, 4x anti-aliasing, crisp
            // textures at a glancing angle, and lights that light per pixel
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 14f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 8);
            cam.allowMSAA = true;

            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) l.enabled = false;
            var key = new GameObject("Shop light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.15f;
            key.color = new Color(1f, 0.97f, 0.92f);
            key.transform.rotation = Quaternion.Euler(38f, -22f, 0f);
            key.shadows = LightShadows.Soft;
            key.shadowBias = 0.002f;
            key.shadowNormalBias = 0.02f;
            key.shadowStrength = 0.75f;
            key.cullingMask = ~(HouseLayers | AdditionMask);   // the house rooms and the bonus room have their own lights

            var fill = new GameObject("Fill light").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 2.5f;
            fill.intensity = 0.6f;
            fill.color = new Color(0.85f, 0.9f, 1f);
            fill.transform.position = new Vector3(-0.4f, -0.2f, -0.8f);
            fill.cullingMask = ~(HouseLayers | AdditionMask);
            SetupSky(key);   // v1.6 (Sky.cs)
            if (cam.GetComponent<PostFX>() == null) cam.gameObject.AddComponent<PostFX>();   // v1.6 camera effects (PostFX.cs)

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.55f, 0.58f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.39f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.23f);
            TuneLighting();   // v1.3 (Lighting.cs)
        }

        /// <param name="newOrder">false = start the same work order over on the same panel.</param>
        void NewJob(bool newOrder = true)
        {
            if (newOrder || job == null)
            {
                jobAvoid = job?.Scenario;
                jobSeed = System.Environment.TickCount ^ (profile.JobsDone * 7919);
                // whatever was left on the table goes back on the truck
                tableBreakers.Clear(); tableCables.Clear(); tableBags.Clear(); tableDevices.Clear(); tableBoxes.Clear();
            }
            if (boxView) { boxView = false; walkMode = true; cam.fieldOfView = fpFov; }   // the last job's box is gone
            removedOld = null;
            truckOpen = false; restockFree = false; cart.Clear();
            if (root != null) Destroy(root.gameObject);
            terminalRenderers.Clear(); torqueMarks.Clear(); terminalPos.Clear(); wireEntry.Clear(); screwColor.Clear();
            breakerGroups.Clear(); breakerPrint.Clear(); breakerClicks.Clear(); breakerHandles.Clear(); breakerButtons.Clear(); leverClicks.Clear();
            twoPoleHandles.Clear(); twoPoleClicks.Clear(); tapeMeshes.Clear(); jacketFor = null;
            ends.Clear(); wireMeshes.Clear(); wireMats.Clear(); worldLabels.Clear();
            if (newOrder || job == null) { job = PickJob(); RememberScenario(job.Scenario); }   // a different work order and panel each time (JobBoard.cs)
            else job = Levels.Scrambled(edition, jobSeed, null, jobAvoid);   // the same one over
            if (job.HouseId != builtHouseId) RebuildHouse(Houses.Get(job.HouseId));   // and a different customer's house
            held = null; lastReport = null; lastPower = null;
            powered = true;   // you walk up to a live panel: turn the main off before you work
            power = null; MarkPowerDirty();
            ResetMeters(); diagnosed = false; repairDone = false;
            ResetJobState();
            ResetLevers();
            Say($"At {job.Customer}' house. " + (job.IsRepair
                ? $"Service call. The owner says: {job.Complaint} The house is live. Your meter, pen and screwdrivers are on your belt."
                : job.IsRoughJob
                ? "Rough-in: the new bonus room behind the garage is framed, and its doorway is cut in the panel wall, left of the panel. Bring Romex, boxes, staples and nail plates in from your van (T beside it). Your drill and hammer are on your belt."
                : job.IsDeviceJob
                ? (job.Box.Place == BoxPlace.Subpanel
                    ? $"Panel swap: the old subpanel is on the garage's right wall, past the workbench, fed from the \"Garage subpanel\" 60 A breaker in the main panel. Bring a load center, new {Catalog.PanelBrand} breakers for every circuit, and 4-wire SER if the feeder needs replacing, from your van (T beside it): they go in a bucket by the panel. Turn its breaker OFF before you open it."
                    : job.Box.Place == BoxPlace.Service
                    ? $"Service work: the meter socket is outside on the garage's driveway wall, its SEU running up to the weatherhead where the drop from the pole is tapped on. Your extension ladder is already footed under the weatherhead. Bring a 200 A meter socket and three Tapline multi-tap connectors from your van (T beside it): they go in a bucket by the socket. Main OFF before you cut anything."
                    : job.Box.Site == "ac"
                    ? "Outdoor work: the A/C condenser sits on its pad by the garage's big door, outside on the driveway wall, with the old disconnect gone and the circuit spliced in a weatherproof junction box. Bring a rainproof fusible disconnect and fuses from your van (T beside it); they go in a bucket by the condenser. Read the condenser's nameplate first. Kill the circuit at the panel before you open anything."
                    : job.Box.Site == "gen"
                    ? $"Generator hookup: the {job.Box.GenKw:0} kW standby generator sits on its pad by the garage's big door, and the junction box for its transfer switch is on the garage wall beside it. Bring a transfer switch from your van (T beside it): it goes in a bucket by the generator. Kill the transfer switch's breaker at the panel before you open anything."
                    : job.Box.Site == "smoke"
                    ? $"Smoke alarm work: the old hardwired alarm is on the {job.Box.Room.ToLowerInvariant()} ceiling outside the bedrooms, {job.Box.Alarms} alarms on its interconnect. Bring a new hardwired alarm from your van (T beside it): it goes in a bucket under it. Kill the alarms' circuit at the panel first. The left panel has its TEST button."
                    : job.Box.Site == "fan"
                    ? $"Ceiling fan work: the light to swap is in the middle of the {(job.Box.Room.Contains("'") ? job.Box.Room : job.Box.Room.ToLowerInvariant())} ceiling. Bring the fan and a fan brace from your van (T beside it): they go in a bucket under it. Kill the light's circuit at the panel first. The left panel has the wall switch{(job.Box.TwoSwitches ? "es" : "")} by the door."
                    : job.Box.Site == "bell"
                    ? "Doorbell work: the doorbell transformer is on a junction box on the garage's back wall, right of the panel, and its bell wire runs up the wall to the chime and the button. Your meter can read its low-voltage screws with the cover on. Bring a transformer from your van (T beside it) if it needs one: it goes in a bucket by the panel. The left panel has a button to press the doorbell."
                    : job.Box.Site == "outdoor"
                    ? "Outdoor work: the receptacle is outside on the garage wall, beside the big door. Bring a weather-resistant GFCI and a weatherproof cover from your van (T beside it): they go in a bucket by the box. Kill the circuit at the panel before you open anything, or work it live with insulated tools."
                    : job.Box.Place == BoxPlace.Disconnect
                    ? "Device work: the water heater's junction box is on the garage wall, left of the panel. Bring the disconnect in from your van (T beside it): it goes in a bucket by the water heater. Kill the circuit at the panel before you open anything."
                    : $"Device work {BoxWhere(job.Box)}. Bring what you need in from your van (T beside it): it goes in a bucket by the box. Kill the circuit at the panel before you open anything, or work it live with insulated tools. Look at: Box walks you there.")
                : tableBreakers.Count + tableCables.Count > 0
                ? "Starting over. What you brought in is still on the table, and the house is live: turning the main breaker OFF is safest."
                : "Your van is in the driveway, out the open garage door on the left. Click it (or press T beside it) and put this job's breaker, cable and connectors on the table. The house is live: turning the main OFF before you work is safest." + EquipWhere()));
            profile.Fatigue.NewDay();
            root = new GameObject("Panel").transform;
            job.CableRun = false;   // the Romex is still on the table
            if (job.Cable.Def.Leads) job.CableRun = true;   // v1.8: the surge protector's own leads are already in the can
            BuildRoom();
            BuildAddition();        // a rough-in job: the framed bonus room behind the garage (RoughWork.cs)
            ResetPlayer();
            SetUpBoxSite();         // a device job: open up its box in the house (before the bucket goes beside it)
            BuildWorkspace();
            BuildPanel();
            BuildCable();
            BuildLoadDevice();
            BuildBoxRig();
            RefreshVisuals();
            BuildReflections();
        }

        /// <summary>Reflection probes in the garage and the bonus room, so metal (the panel, the bus, conduit, boxes,
        /// tools) reflects the room it's in instead of a flat gray. Rendered once when the job is built.</summary>
        void BuildReflections()
        {
            void Probe(string name, Vector3 center, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.position = center;
                var p = go.AddComponent<ReflectionProbe>();
                p.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                p.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                p.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                p.size = size;
                p.boxProjection = true;
                p.resolution = 256;
                p.hdr = true;
                p.nearClipPlane = 0.05f;
                p.farClipPlane = 15f;
                p.clearFlags = skyMat != null ? UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox : UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
                p.backgroundColor = SkyColor;
                p.RenderProbe();
            }
            Probe("Garage reflections", new Vector3(0f, FloorY + 1.4f, -2f), new Vector3(6f, 2.8f, 4f));
            if (job.IsRoughJob) Probe("Bonus room reflections", new Vector3(0f, FloorY + 1.4f, 2.3f), new Vector3(5.9f, 2.9f, 4.3f));
        }

        // ---------- primitives ----------

        GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent ? parent : root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (mat != null && Surfaces.WorldMeters.TryGetValue(mat, out float meters)) Surfaces.WorldUV(go, size, meters);   // real-size texture
            return go;
        }

        /// <summary>A disk facing the camera (axis along z). Thickness in meters.</summary>
        GameObject Disk(string name, Vector3 pos, float diameter, float thickness, Material mat, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent ? parent : root, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, thickness / 2f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>A slotted screw head: zinc disk with a dark slot. Returns the head (it carries the collider).</summary>
        GameObject ScrewHead(string name, Vector3 pos, float diameter, Material headMat, Transform parent = null)
        {
            var head = Disk(name, pos, diameter, 0.004f, headMat, parent);
            var slot = Box(name + " slot", pos + new Vector3(0, 0, -0.0021f), new Vector3(diameter * 0.85f, diameter * 0.14f, 0.0006f), M.SlotDark, parent);
            slot.transform.localRotation = Quaternion.Euler(0, 0, 25f);
            Destroy(slot.GetComponent<Collider>());
            return head;
        }

        /// <summary>Brass combination screw for breaker load terminals: #2 square drive plus a flat-blade slot.</summary>
        GameObject ComboScrew(string name, Vector3 pos, float diameter, Transform parent)
        {
            var head = Disk(name, pos, diameter, 0.004f, PanelArt.Mat(Brass, 0.9f, 0.6f), parent);
            var slot = Box(name + " slot", pos + new Vector3(0, 0, -0.0021f), new Vector3(diameter * 0.9f, diameter * 0.13f, 0.0006f), M.SlotDark, parent);
            Destroy(slot.GetComponent<Collider>());
            var square = Box(name + " square", pos + new Vector3(0, 0, -0.0022f), new Vector3(diameter * 0.3f, diameter * 0.3f, 0.0007f), M.SlotDark, parent);
            square.transform.localRotation = Quaternion.Euler(0, 0, 45f);
            Destroy(square.GetComponent<Collider>());
            return head;
        }

        static void MakeClickable(GameObject go, object target, string tooltip)
        {
            var c = go.AddComponent<Clickable>();
            c.Target = target;
            c.Tooltip = tooltip;
        }

        static void NoCollider(GameObject go) => Destroy(go.GetComponent<Collider>());

        /// <summary>Shared materials, created once per job.</summary>
        static class M
        {
            public static Material Enclosure, Interior, Bus, BusAluminum, Screw, SlotDark, Plastic, BreakerBody, BreakerFace, Handle,
                Copper, Drywall, Stud, Zinc, Black, White, AfciButton, Brass, Red, Armor, Green, NutYellow, NutRed;

            public static void Make()
            {
                Enclosure = PanelArt.Mat(PanelGray, 0.15f, 0.45f, true, 3f);
                Interior = PanelArt.Mat(PanelGray * 0.92f, 0.15f, 0.4f, true, 3f);
                Bus = PanelArt.Mat(BusSilver, 0.9f, 0.62f);
                // the breaker bus sits deep in the panel in the breakers' shadow, so it gets a brighter, less mirror-like
                // brushed aluminum finish to read the same as the neutral bars
                BusAluminum = PanelArt.Mat(new Color(0.66f, 0.68f, 0.71f), 0.65f, 0.5f, true, 1f);
                Screw = PanelArt.Mat(ScrewZinc, 0.85f, 0.55f);
                SlotDark = PanelArt.Mat(new Color(0.08f, 0.08f, 0.08f), 0.5f, 0.2f);
                Plastic = PanelArt.Mat(new Color(0.12f, 0.12f, 0.13f), 0f, 0.35f);
                BreakerBody = PanelArt.Mat(BreakerBlack, 0f, 0.42f);
                BreakerFace = PanelArt.Mat(new Color(0.09f, 0.09f, 0.095f), 0f, 0.55f);
                Handle = PanelArt.Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.7f);
                GameController.M.Copper = PanelArt.Mat(GameController.Copper, 1f, 0.65f);
                Drywall = Surfaces.Dress(PanelArt.Mat(GameController.Drywall, 0f, 0.08f), Surface.Drywall, 1.2f);
                Stud = Surfaces.Dress(PanelArt.Mat(new Color(0.86f, 0.7f, 0.5f), 0f, 0.15f), Surface.Wood, 0.9f);
                Zinc = PanelArt.Mat(new Color(0.72f, 0.73f, 0.72f), 0.8f, 0.4f, true, 1f);
                Black = PanelArt.Mat(new Color(0.03f, 0.03f, 0.03f), 0f, 0.65f);
                White = PanelArt.Mat(new Color(0.92f, 0.92f, 0.9f), 0f, 0.6f);
                AfciButton = PanelArt.Mat(new Color(0.95f, 0.8f, 0.15f), 0f, 0.6f);
                Brass = PanelArt.Mat(new Color(0.75f, 0.62f, 0.35f), 0.9f, 0.55f);
                Red = PanelArt.Mat(new Color(0.7f, 0.06f, 0.05f), 0f, 0.65f);
                Armor = PanelArt.Mat(new Color(0.7f, 0.72f, 0.74f), 0.75f, 0.45f, true, 4f);   // interlocked aluminum armor
                Green = PanelArt.Mat(new Color(0.1f, 0.5f, 0.18f), 0f, 0.6f);
                NutYellow = PanelArt.Mat(new Color(0.95f, 0.8f, 0.15f), 0f, 0.55f);   // wire nut colors go by size
                NutRed = PanelArt.Mat(new Color(0.8f, 0.12f, 0.08f), 0f, 0.55f);
            }
        }

        // ---------- room ----------

        void BuildRoom()
        {
            M.Make();
            // garage wall: drywall with the panel recessed between two studs. On a rough-in job a doorway is cut in it for
            // the bonus room, and the wall's framing is built with the addition (RoughWork.cs)
            if (job.IsRoughJob) BuildGarageWallWithDoor();
            else
            {
                var wall = Box("Drywall", new Vector3(0, FloorY + 1.375f, 0.062f), new Vector3(6f, 2.75f, 0.012f), M.Drywall);
                wall.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                NoCollider(wall);
                foreach (float x in new[] { -0.215f, 0.215f })
                    NoCollider(Box("Stud", new Vector3(x, FloorY + 1.375f, 0.11f), new Vector3(0.038f, 2.75f, 0.089f), M.Stud));
            }
            // drywall cut-out edge around the panel
            NoCollider(Box("Trim shadow", new Vector3(0, 0, 0.056f), new Vector3(0.43f, 0.83f, 0.002f), PanelArt.Mat(new Color(0.3f, 0.29f, 0.27f))));
        }

        // ---------- panel ----------

        void BuildPanel()
        {
            var p = job.Panel;
            // enclosure (painted steel can, Siemens-style proportions)
            NoCollider(Box("Back", new Vector3(0, 0, 0.05f), new Vector3(0.40f, 0.80f, 0.006f), M.Interior));
            NoCollider(Box("Left wall", new Vector3(-0.2f, 0, 0), new Vector3(0.006f, 0.80f, 0.1f), M.Enclosure));
            NoCollider(Box("Right wall", new Vector3(0.2f, 0, 0), new Vector3(0.006f, 0.80f, 0.1f), M.Enclosure));
            NoCollider(Box("Top wall", new Vector3(0, 0.4f, 0), new Vector3(0.406f, 0.006f, 0.1f), M.Enclosure));
            NoCollider(Box("Bottom wall", new Vector3(0, -0.4f, 0), new Vector3(0.406f, 0.006f, 0.1f), M.Enclosure));
            foreach (var (pos, size) in new[]
            {
                (new Vector3(-0.2f, 0, -0.05f), new Vector3(0.014f, 0.806f, 0.004f)), (new Vector3(0.2f, 0, -0.05f), new Vector3(0.014f, 0.806f, 0.004f)),
                (new Vector3(0, 0.4f, -0.05f), new Vector3(0.414f, 0.014f, 0.004f)), (new Vector3(0, -0.4f, -0.05f), new Vector3(0.414f, 0.014f, 0.004f)),
            })
            {
                var flange = Box("Flange", pos, size, M.Enclosure);
                // touch a probe to the bare metal of the can on either side (top and bottom stay clear of the knockout)
                if (Mathf.Abs(pos.x) > 0.1f) MakeClickable(flange, new ProbePoint { Node = Grid.Can, Name = "can (bare metal)" }, "Panel enclosure (the can)");
                else NoCollider(flange);
            }

            // concentric knockouts: stamped rings in the back corners and the top and bottom walls
            var koMat = PanelArt.Mat(PanelGray * 0.88f, 0.15f, 0.4f, true, 2f);
            foreach (var (kx, ky) in new[] { (-0.15f, 0.33f), (0.15f, 0.33f), (-0.15f, -0.33f), (0.15f, -0.33f), (-0.15f, -0.25f), (0.15f, -0.25f) })
            {
                NoCollider(Disk("Knockout ring", new Vector3(kx, ky, 0.0465f), 0.045f, 0.001f, koMat));
                NoCollider(Disk("Knockout", new Vector3(kx, ky, 0.046f), 0.03f, 0.001f, M.Interior));
            }
            foreach (float kx in new[] { -0.12f, -0.05f, 0.05f })
            foreach (float ky in new[] { 0.4f, -0.4f })
            {
                var ko = Disk("Knockout", new Vector3(kx, ky, -0.01f), 0.03f, 0.0075f, koMat);
                ko.transform.localRotation = Quaternion.identity;
                NoCollider(ko);
            }
            // keyhole mounting slots
            foreach (float ky in new[] { 0.35f, -0.35f }) NoCollider(Disk("Keyhole", new Vector3(0, ky, 0.0465f), 0.009f, 0.001f, M.SlotDark));

            // service conductors: two hots to the main lugs on top of the main breaker, neutral to the neutral lug on the right bar
            var alu = PanelArt.Mat(new Color(0.7f, 0.72f, 0.74f), 0.9f, 0.5f);
            StaticTube(new[] { new Vector3(-0.025f, 0.45f, -0.005f), new Vector3(-0.025f, 0.35f, -0.005f) }, 0.0085f, M.Black);
            StaticTube(new[] { new Vector3(0.025f, 0.45f, -0.005f), new Vector3(0.025f, 0.35f, -0.005f) }, 0.0085f, M.Black);
            StaticTube(new[] { new Vector3(0.0f, 0.45f, 0.012f), new Vector3(0.0f, 0.372f, 0.012f), new Vector3(NeutralBarX, 0.372f, 0.012f), new Vector3(NeutralBarX, 0.285f, 0.012f) }, 0.0085f, PanelArt.Mat(new Color(0.15f, 0.15f, 0.15f), 0f, 0.6f));
            NoCollider(Box("Neutral tape", new Vector3(0.0f, 0.415f, 0.006f), new Vector3(0.019f, 0.012f, 0.019f), M.White));
            foreach (float lx in new[] { -0.025f, 0.025f })
            {
                string leg = lx < 0 ? "L1" : "L2";
                var mainLug = Box("Main lug", new Vector3(lx, 0.34f, -0.004f), new Vector3(0.026f, 0.022f, 0.032f), M.Plastic);
                MakeClickable(mainLug, new ProbePoint { Node = lx < 0 ? Grid.LineL1 : Grid.LineL2, Name = $"main lug {leg}" },
                    $"Main breaker lug {leg} (line side: live even with the main off)");
                NoCollider(Disk("Main lug screw", new Vector3(lx, 0.34f, -0.021f), 0.01f, 0.003f, alu));
                // the incoming hot itself, for a clamp or a probe
                WireTarget(new Vector3(lx, 0.36f, -0.005f), new Vector3(lx, 0.45f, -0.005f), 0.017f,
                    new ProbePoint { Node = lx < 0 ? Grid.LineL1 : Grid.LineL2, Tag = "feeder:" + leg, Name = $"incoming {leg} conductor" }, $"Incoming {leg} conductor");
            }
            var neutralLug = Box("Neutral lug", new Vector3(NeutralBarX, 0.272f, -0.004f), new Vector3(0.026f, 0.022f, 0.026f), alu);
            MakeClickable(neutralLug, p.MainNeutralLug, "Main neutral lug (the incoming neutral lands here)");
            var feederN = new ProbePoint { Node = Grid.FeederNeutral, Tag = "feeder:N", Name = "incoming neutral conductor" };
            WireTarget(new Vector3(0f, 0.38f, 0.012f), new Vector3(0f, 0.45f, 0.012f), 0.017f, feederN, "Incoming neutral conductor");
            WireTarget(new Vector3(0.008f, 0.372f, 0.012f), new Vector3(NeutralBarX, 0.372f, 0.012f), 0.017f, feederN, "Incoming neutral conductor");
            WireTarget(new Vector3(NeutralBarX, 0.29f, 0.012f), new Vector3(NeutralBarX, 0.364f, 0.012f), 0.017f, feederN, "Incoming neutral conductor");

            // service or feeder ground lands on the lug at the top of the separate ground bar (left side of the can)
            serviceGroundMat = PanelArt.Mat(Copper, 1f, 0.6f);
            StaticTube(new[] { new Vector3(GroundBarX, 0.45f, 0.0f), new Vector3(GroundBarX, 0.36f, 0.0f) }, 0.0032f, serviceGroundMat);
            WireTarget(new Vector3(GroundBarX, 0.362f, 0f), new Vector3(GroundBarX, 0.45f, 0f), 0.008f,
                new ProbePoint { Node = Grid.FeederGround, Tag = "feeder:G", Name = "incoming ground conductor" }, "Incoming ground conductor");
            NoCollider(Box("Ground lug", new Vector3(GroundBarX, 0.35f, -0.004f), new Vector3(0.022f, 0.02f, 0.024f), alu));

            // main breaker: two-pole, across the top of the bus, handle out to the left
            var mainBody = Box("Main breaker", new Vector3(0, 0.282f, -0.012f), new Vector3(0.13f, 0.075f, 0.07f), M.BreakerBody);
            NoCollider(mainBody); Rounded.Soften(mainBody, 0.005f);
            NoCollider(Box("Main face", new Vector3(-0.015f, 0.282f, -0.048f), new Vector3(0.07f, 0.05f, 0.004f), M.BreakerFace));
            // the main's handle sits in a slot in the middle of its face and moves up (on) and down (off)
            var mh = Box("Main handle", new Vector3(-0.015f, MainHandleY, -0.059f), new Vector3(0.034f, 0.012f, 0.018f), M.Handle);
            mainHandle = mh.transform;
            mainClick = mh.AddComponent<Clickable>();
            mainClick.Target = "main";
            NoCollider(Box("Main handle slot", new Vector3(-0.015f, MainHandleY, -0.0505f), new Vector3(0.042f, 0.032f, 0.001f), M.SlotDark));
            NoCollider(Box("Main label", new Vector3(0.035f, 0.282f, -0.0475f), new Vector3(0.03f, 0.03f, 0.002f), M.White));
            worldLabels.Add((new Vector3(0.035f, 0.282f, -0.05f), "200A"));
            // v1.4 printing: the main's rating and brand, ON/OFF by its handle, the load center's rating label and the
            // hazard sticker on the back of the can (all made-up brand text)
            var ink = new Color(0.06f, 0.06f, 0.06f);
            Print(root, "200", new Vector3(0.035f, 0.287f, -0.0487f), 0.011f, ink, TextAnchor.MiddleCenter, 0.026f, FontStyle.Bold);
            Print(root, "MAIN", new Vector3(0.035f, 0.275f, -0.0487f), 0.006f, ink, TextAnchor.MiddleCenter, 0.026f);
            Print(root, "ON", new Vector3(-0.015f, 0.3015f, -0.0505f), 0.0055f, new Color(0.9f, 0.9f, 0.88f), TextAnchor.MiddleCenter, 0.03f, FontStyle.Bold);
            Print(root, "OFF", new Vector3(-0.015f, 0.2625f, -0.0505f), 0.0055f, new Color(0.9f, 0.9f, 0.88f), TextAnchor.MiddleCenter, 0.03f, FontStyle.Bold);
            Print(root, "SPARKZ", new Vector3(0.0f, 0.2495f, -0.0475f), 0.0075f, new Color(0.85f, 0.22f, 0.1f), TextAnchor.MiddleCenter, 0.06f, FontStyle.BoldAndItalic);
            var rating = LabelPlate(root, new Vector3(-0.03f, -0.3f, 0.0462f), new Vector2(0.13f, 0.075f), new Color(0.97f, 0.97f, 0.95f), ink,
                "SPARKZ  LOAD CENTER", "200 A MAIN BREAKER  120/240 V AC", "1 PHASE  3 WIRE  30 SPACES  60 CIRCUITS",
                "Suitable for use as service equipment", "Use Cu or Al wire, 60/75 C. Torque per breaker label.", "Short-circuit rating 22,000 A rms sym.");
            Print(rating, "SPARKZ", new Vector3(0, 0.0375f + 0.008f, -0.0006f), 0.012f, new Color(0.85f, 0.22f, 0.1f), TextAnchor.MiddleCenter, 0.1f, FontStyle.BoldAndItalic);
            DangerLabel(root, new Vector3(0.093f, -0.36f, 0.0462f), 0.062f);

            // black insulated interior: side rails, bus plate with alternating stab housings
            float busTop = SlotTop + SlotStep * 0.6f, busLen = SlotStep * (Levels.SlotCount / 2 + 0.4f);
            float busMid = busTop - busLen / 2f;
            NoCollider(Box("Interior base", new Vector3(0, busMid, 0.036f), new Vector3(0.21f, busLen + 0.02f, 0.02f), M.Plastic));
            foreach (float rx in new[] { -0.103f, 0.103f })
                NoCollider(Box("Side rail", new Vector3(rx, busMid, 0.004f), new Vector3(0.008f, busLen + 0.02f, 0.045f), M.Plastic));
            NoCollider(Box("Bus plate", new Vector3(0, busMid, 0.023f), new Vector3(0.05f, busLen, 0.004f), M.BusAluminum));
            // two aluminum phase bars (A and B) down the middle with a black insulating barrier between them
            foreach (float bx in new[] { -0.0065f, 0.0065f })
                NoCollider(Box("Phase bus", new Vector3(bx, busMid, 0.018f), new Vector3(0.009f, busLen, 0.006f), M.BusAluminum));
            NoCollider(Box("Phase barrier", new Vector3(0, busMid, 0.017f), new Vector3(0.002f, busLen, 0.009f), M.Plastic));

            for (int i = 0; i < p.Slots.Count; i++)
            {
                var slot = p.Slots[i];
                bool left = i % 2 == 0;
                int row = i / 2;
                float sx = left ? -SlotX : SlotX;
                float y = SlotTop - row * SlotStep;

                // stab: black insulator with a silver finger, phases alternate row by row
                float stabX = (row % 2 == 0 ? -1 : 1) * 0.008f;
                NoCollider(Box("Stab housing", new Vector3(left ? -0.03f : 0.03f, y, 0.012f), new Vector3(0.014f, SlotStep * 0.7f, 0.016f), M.Plastic));
                NoCollider(Box("Stab", new Vector3(stabX + (left ? -0.012f : 0.012f), y, 0.016f), new Vector3(0.012f, SlotStep * 0.35f, 0.006f), M.BusAluminum));
                var plate = Box($"Space {slot.Index}", new Vector3(sx, y, 0.024f), new Vector3(0.088f, SlotStep * 0.95f, 0.004f), M.Plastic);
                MakeClickable(plate, slot, $"Space {slot.Index} (empty)");

                BuildBreaker(slot, sx, y, left);

                var lugPos = new Vector3(left ? -LugX : LugX, y, -0.034f);
                var lug = ComboScrew($"Lug {slot.Lug.Id}", lugPos, 0.0095f, breakerGroups[slot].transform);
                screwColor[slot.Lug] = Brass;
                // the conductor goes into the wire window in the breaker's outer end, under the screw's clamp
                wireEntry[slot.Lug] = new Vector3(left ? -0.1012f : 0.1012f, y, -0.022f);
                MakeClickable(lug, slot.Lug, $"Breaker terminal, space {slot.Index}");
                terminalRenderers[slot.Lug] = lug.GetComponent<Renderer>();
                terminalPos[slot.Lug] = lugPos;
                torqueMarks[slot.Lug] = TorqueMark(lugPos, breakerGroups[slot].transform);

                if (slot.Preexisting)
                {
                    // existing house circuit: black wire from the lug, square out to the gutter and down out the bottom
                    float lane = (left ? -1 : 1) * (0.168f + row * 0.0012f);
                    var entry = wireEntry[slot.Lug];
                    // the second pole of an existing 240 V circuit carries the red conductor
                    StaticTube(new[] { entry - new Vector3(Mathf.Sign(entry.x) * 0.009f, 0, 0), entry, new Vector3(lane, y, -0.022f), new Vector3(lane, -0.43f, -0.022f) },
                        slot.Breaker != null && slot.Breaker.TwoPole ? 0.002f : 0.0016f, slot.PrimaryPole != null ? M.Red : M.Black);
                    int k = p.Circuits.FindIndex(c => c.Slot == slot || (c.TwoPole && c.Slot.SecondPole == slot));
                    if (k >= 0)
                    {
                        string which = p.Circuits[k].Slot == slot ? "H" : "H2";
                        var w = new ExistingWire { Circuit = k, Which = which, At = slot.Lug, Name = $"\"{p.Circuits[k].Label}\" {(which == "H2" ? "red hot" : "hot")}" };
                        string tip = $"Existing {(which == "H2" ? "red hot" : "hot")} for \"{p.Circuits[k].Label}\"";
                        float sgn = left ? -1f : 1f;
                        // two stretches you can click: between the breaker and the neutral bar, and out in the gutter past it
                        WireTarget(entry, new Vector3(sgn * 0.117f, y, -0.022f), 0.0035f, w, tip);
                        WireTarget(new Vector3(sgn * 0.133f, y, -0.022f), new Vector3(lane, y, -0.022f), 0.0035f, w, tip);
                    }
                }
            }

            // split neutral bars along both sides of the breakers, on insulators; separate ground bar on the left wall
            int half = p.NeutralBar.Count / 2;
            // existing neutrals run deep in the gutter, tucked behind the existing hots (which sit at z -0.022)
            BuildBar("Neutral bar L", p.NeutralBar.Take(half).ToList(), -NeutralBarX, SlotTop + 0.004f, NeutralStep, M.White, true, -0.174f, -1f);
            BuildBar("Neutral bar R", p.NeutralBar.Skip(half).ToList(), NeutralBarX, SlotTop + 0.004f, NeutralStep, M.White, true, 0.174f, 1f);
            // grounds enter the ground bar from its right side, the side facing the gutter where the new run comes down
            BuildBar("Ground bar", p.GroundBar, GroundBarX, 0.325f, GroundStep, M.Copper, false, -0.1635f, 1f);

            // green main bonding screw at the top of the right neutral bar: bonds the neutral to the can.
            // It ships installed; a feeder panel needs it out.
            var bondPos = new Vector3(NeutralBarX, SlotTop + 0.028f, -0.01f);
            NoCollider(Disk("Bond screw hole", bondPos + new Vector3(0, 0, 0.002f), 0.006f, 0.001f, M.SlotDark));
            bondScrew = new GameObject("Main bonding screw");
            bondScrew.transform.SetParent(root, false);
            var bond = ScrewHead("Bonding screw head", bondPos, 0.012f, PanelArt.Mat(new Color(0.1f, 0.55f, 0.2f), 0.6f, 0.5f), bondScrew.transform);
            MakeClickable(bond, "bond", "Green main bonding screw (neutral bar to the can)");
            worldLabels.Add((new Vector3(-NeutralBarX, -0.11f, -0.02f), "N"));
            worldLabels.Add((new Vector3(NeutralBarX, -0.11f, -0.02f), "N"));
            worldLabels.Add((new Vector3(GroundBarX, 0.1f, -0.02f), "GND"));
        }

        void BuildBreaker(BreakerSlot slot, float sx, float y, bool left)
        {
            // one-inch plug-in breaker lying sideways: clip end on the bus stab, load terminal at the outer end, handle in between
            var g = new GameObject($"Breaker {slot.Index}");
            g.transform.SetParent(root, false);
            breakerGroups[slot] = g;
            float h = SlotStep * 0.96f;
            var body = Box("Body", new Vector3(sx, y, -0.006f), new Vector3(0.086f, h, 0.052f), M.BreakerBody, g.transform);
            Rounded.Soften(body, 0.003f);   // molded case: soft edges
            breakerClicks[slot] = body.AddComponent<Clickable>();
            breakerClicks[slot].Target = slot;
            float faceX = sx + (left ? 0.012f : -0.012f);
            NoCollider(Box("Face", new Vector3(faceX, y, -0.034f), new Vector3(0.048f, h * 0.92f, 0.008f), M.BreakerFace, g.transform));
            NoCollider(Box("Mold line", new Vector3(sx + (left ? -0.016f : 0.016f), y, -0.0325f), new Vector3(0.002f, h * 0.9f, 0.004f), M.Plastic, g.transform));
            breakerHandles[slot] = BuildHandle(slot, g.transform, faceX, y, h);
            if (job.Panel.SlotBelow(slot) != null)
            {
                // a 2-pole breaker's single wide handle spans this space and the one below
                var tp = BuildHandle(slot, g.transform, faceX, y - SlotStep / 2f, h * 1.9f);
                tp.gameObject.SetActive(false);
                twoPoleHandles[slot] = tp;
            }
            // wire window under the load screw
            NoCollider(Box("Wire window", new Vector3(left ? -0.0985f : 0.0985f, y, -0.026f), new Vector3(0.002f, h * 0.45f, 0.012f), M.SlotDark, g.transform));
            // printed rating on the face between the handle and the bus side, and its type under it (set in RefreshVisuals)
            var amps = Print(g.transform, "", new Vector3(faceX + (left ? 0.0165f : -0.0165f), y + 0.004f, -0.0386f), 0.008f, new Color(0.05f, 0.05f, 0.05f), TextAnchor.MiddleCenter, 0.012f, FontStyle.Bold);
            var kind = Print(g.transform, "", new Vector3(faceX + (left ? 0.0165f : -0.0165f), y - 0.0055f, -0.0386f), 0.0042f, new Color(0.05f, 0.05f, 0.05f), TextAnchor.MiddleCenter, 0.013f);
            breakerPrint[slot] = (amps, kind);
            // v1.13: the fine print molded on a real breaker's face: its voltage and its interrupting rating
            NoCollider(Print(g.transform, "120/240V~  10kA", new Vector3(faceX + (left ? -0.0165f : 0.0165f), y, -0.0386f), 0.0026f, new Color(0.42f, 0.42f, 0.43f), TextAnchor.MiddleCenter, 0.013f).gameObject);
            var btn = Box("Test button", new Vector3(sx + (left ? -0.024f : 0.024f), y, -0.033f), new Vector3(0.008f, h * 0.45f, 0.006f), M.AfciButton, g.transform);
            NoCollider(btn);
            breakerButtons[slot] = btn;
        }

        /// <summary>
        /// Slim toggle lever: a recessed slot in the face, a narrow stem that pivots at the face, and a grip cap with
        /// cross ridges. The returned pivot is what RefreshVisuals tilts: toward the bus = on, straight out = tripped.
        /// </summary>
        Transform BuildHandle(BreakerSlot slot, Transform parent, float faceX, float y, float h)
        {
            NoCollider(Box("Handle slot", new Vector3(faceX, y, -0.0382f), new Vector3(0.019f, h * 0.66f, 0.0012f), M.SlotDark, parent));
            // raised collar around the slot, like the molded rim on a real breaker face
            foreach (float dy in new[] { -1f, 1f })
                NoCollider(Box("Slot rim", new Vector3(faceX, y + dy * h * 0.35f, -0.0386f), new Vector3(0.021f, h * 0.04f, 0.0012f), M.Plastic, parent));

            var pivot = new GameObject("Handle").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(faceX, y, -0.037f);
            NoCollider(Box("Stem", new Vector3(0, 0, -0.0055f), new Vector3(0.0055f, h * 0.56f, 0.011f), M.Handle, pivot));
            var grip = Box("Grip", new Vector3(0, 0, -0.0118f), new Vector3(0.0075f, h * 0.6f, 0.0032f), M.Handle, pivot);
            grip.GetComponent<BoxCollider>().size = new Vector3(2.4f, 1.3f, 4f);   // a bigger target than the lever itself
            var lc = grip.AddComponent<Clickable>();
            lc.Target = new LeverRef { Slot = slot };
            if (!leverClicks.ContainsKey(slot)) leverClicks[slot] = lc; else twoPoleClicks[slot] = lc;
            for (int i = 0; i < 4; i++)
                NoCollider(Box("Grip ridge", new Vector3(0, (i - 1.5f) * h * 0.12f, -0.0136f), new Vector3(0.0078f, h * 0.035f, 0.0009f), M.Plastic, pivot));
            return pivot;
        }

        GameObject TorqueMark(Vector3 screwPos, Transform parent)
        {
            // a dab of torque-seal lacquer across the screw head, the way electricians mark torqued screws
            var m = Box("Torque seal", screwPos + new Vector3(0.002f, -0.002f, -0.0026f), new Vector3(0.004f, 0.008f, 0.0012f), PanelArt.Mat(TorqueSeal, 0f, 0.8f), parent ? parent : root);
            m.transform.localRotation = Quaternion.Euler(0, 0, -30f);
            NoCollider(m);
            return m;
        }

        /// <param name="side">+1 or -1: which side of the bar the wires enter, the side facing the gutter they run in.</param>
        void BuildBar(string name, List<Terminal> terms, float x, float top, float step, Material existingWire, bool neutral, float existingLane, float side)
        {
            float midY = top - step * (terms.Count - 1) / 2f;
            NoCollider(Box(name, new Vector3(x, midY, 0.002f), new Vector3(0.012f, step * terms.Count + 0.012f, 0.012f), M.Bus));
            // neutral bars sit on insulators; the ground bar bolts straight to the can
            NoCollider(Box(name + " mount", new Vector3(x, midY, 0.028f), new Vector3(0.02f, step * terms.Count + 0.02f, 0.035f), neutral ? M.Plastic : M.Zinc));
            for (int i = 0; i < terms.Count; i++)
            {
                var t = terms[i];
                var pos = new Vector3(x, top - i * step, -0.006f);
                var s = ScrewHead($"{name} {t.Id}", pos, 0.009f, PanelArt.Mat(ScrewZinc, 0.85f, 0.55f));
                MakeClickable(s, t, $"{(neutral ? "Neutral" : "Ground")} bar terminal {t.Id}" + (t.PreexistingConductors > 0 ? " (in use)" : " (open)"));
                terminalRenderers[t] = s.GetComponent<Renderer>();
                terminalPos[t] = pos;
                // wire goes into the hole in the side of the bar; the screw on the front clamps it
                wireEntry[t] = new Vector3(x + side * 0.0068f, pos.y, 0.002f);
                NoCollider(Box("Bar hole", new Vector3(x + side * 0.0061f, pos.y, 0.002f), new Vector3(0.0006f, 0.0045f, 0.0045f), M.SlotDark));
                screwColor[t] = ScrewZinc;
                torqueMarks[t] = TorqueMark(pos, null);
                if (t.PreexistingConductors > 0)
                {
                    var circuits = job.Panel.Circuits;
                    var on = Enumerable.Range(0, circuits.Count).Where(k => neutral ? circuits[k].Neutral == t : circuits[k].Ground == t).ToList();
                    int n = Mathf.Max(1, t.PreexistingConductors);
                    for (int j = 0; j < n; j++)
                    {
                        // two or three grounds under one screw sit side by side in the hole
                        float dy = (j - (n - 1) / 2f) * 0.0024f;
                        float lane = existingLane + side * (i * 0.0004f + j * 0.0007f);
                        var entry = wireEntry[t] + new Vector3(0, dy, 0);
                        StaticTube(new[] { entry - new Vector3(side * 0.009f, 0, 0), entry, new Vector3(lane, entry.y, 0.002f), new Vector3(lane, -0.43f, 0.002f) }, neutral ? 0.0016f : 0.0011f, existingWire);
                        if (j >= on.Count) continue;
                        var c = circuits[on[j]];
                        string what = neutral ? "neutral" : "ground";
                        WireTarget(entry, new Vector3(lane, entry.y, 0.002f), n > 1 ? 0.0022f : 0.0035f,
                            new ExistingWire { Circuit = on[j], Which = neutral ? "N" : "G", At = t, Name = $"\"{c.Label}\" {what}" }, $"Existing {what} for \"{c.Label}\"");
                    }
                }
            }
        }

        void StaticTube(IList<Vector3> pts, float radius, Material mat)
        {
            var go = new GameObject("Wire");
            go.transform.SetParent(root, false);
            var mesh = new Mesh();
            PanelArt.Tube(mesh, PanelArt.RoundCorners(pts, 0.008f), radius);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ---------- the new NM cable ----------

        void BuildCable()
        {
            // jacket comes down through the knockout and is stripped just inside the panel
            jacketMat = PanelArt.Mat(Color.white, 0f, 0.35f);
            var jacket = jacketGo = new GameObject("Cable jacket");
            jacket.transform.SetParent(root, false);
            jacket.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "Jacket" };
            jacket.AddComponent<MeshRenderer>().sharedMaterial = jacketMat;
            var jc = jacket.AddComponent<CapsuleCollider>();
            jc.direction = 1; jc.radius = 0.01f; jc.height = 0.08f; jc.center = new Vector3(CableExit.x, 0.42f, -0.03f);
            MakeClickable(jacket, "knockout", "Cable entering through the knockout");

            var hole = Disk("Open knockout", new Vector3(CableExit.x, 0.404f, -0.03f), 0.024f, 0.002f, M.SlotDark);
            hole.transform.localRotation = Quaternion.identity;
            MakeClickable(hole, "knockout", "Knockout (needs a Romex connector)");

            // Romex (NM cable) connector: zinc body above the wall, locknut inside, saddle clamp with two screws. Built around
            // the knockout's center so the 3/4 in size can be shown bigger.
            var ko = new Vector3(CableExit.x, 0.404f, -0.03f);
            connector = new GameObject("Romex connector");
            connector.transform.SetParent(root, false);
            connector.transform.localPosition = ko;
            var c = connector.transform;
            var body = Disk("Body", new Vector3(0, 0.011f, 0), 0.026f, 0.022f, M.Zinc, c); body.transform.localRotation = Quaternion.identity;
            var nut = Disk("Locknut", new Vector3(0, -0.01f, 0), 0.032f, 0.004f, M.Zinc, c); nut.transform.localRotation = Quaternion.identity;
            var saddle = Box("Saddle", new Vector3(0, 0.028f, 0), new Vector3(0.03f, 0.006f, 0.022f), M.Zinc, c);
            NoCollider(saddle);
            foreach (float dx in new[] { -0.011f, 0.011f })
            {
                var screw = Disk("Clamp screw", new Vector3(dx, 0.034f, 0), 0.006f, 0.006f, M.Screw, c);
                screw.transform.localRotation = Quaternion.identity;
                NoCollider(screw);
            }
            MakeClickable(body, "knockout", "Romex connector");
            MakeClickable(nut, "knockout", "Romex connector locknut");

            // MC connector: taller die-cast body with one clamp screw across a strap, and a red anti-short bushing at the armor end
            mcConnector = new GameObject("MC connector");
            mcConnector.transform.SetParent(root, false);
            mcConnector.transform.localPosition = ko;
            var m = mcConnector.transform;
            var mbody = Disk("Body", new Vector3(0, 0.014f, 0), 0.03f, 0.028f, M.Zinc, m); mbody.transform.localRotation = Quaternion.identity;
            var mnut = Disk("Locknut", new Vector3(0, -0.01f, 0), 0.036f, 0.004f, M.Zinc, m); mnut.transform.localRotation = Quaternion.identity;
            NoCollider(Box("Strap", new Vector3(0, 0.026f, -0.012f), new Vector3(0.026f, 0.012f, 0.003f), M.Zinc, m));
            var mscrew = Disk("Clamp screw", new Vector3(0, 0.026f, -0.0145f), 0.007f, 0.003f, M.Screw, m); NoCollider(mscrew);
            var bush = Disk("Anti-short bushing", new Vector3(0, 0.033f, 0), 0.024f, 0.004f, M.Red, m); bush.transform.localRotation = Quaternion.identity; NoCollider(bush);
            MakeClickable(mbody, "knockout", "MC cable connector");
            MakeClickable(mnut, "knockout", "MC connector locknut");
            BuildConductors();
        }

        readonly Dictionary<Conductor, GameObject> nuts = new Dictionary<Conductor, GameObject>();

        void BuildConductors()
        {
            foreach (var t in ends.Values) Destroy(t.gameObject);
            foreach (var n in nuts.Values) if (n != null) Destroy(n);
            nuts.Clear();
            foreach (var c in job.Cable.Conductors.Concat(wireMeshes.Keys).Distinct().ToList())
            {
                var old = root.Find($"{c.Id} wire");
                if (old) Destroy(old.gameObject);
            }
            ends.Clear(); wireMeshes.Clear(); wireMats.Clear();
            foreach (var c in job.Cable.Conductors)
            {
                // stripped copper end, the part that goes under the screw; it is also what you click
                var end = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                end.name = $"{c.Id} end";
                end.transform.SetParent(root, false);
                end.transform.localScale = Vector3.one * 0.0085f;
                end.GetComponent<Renderer>().sharedMaterial = M.Copper;
                end.GetComponent<SphereCollider>().radius = 0.9f; // easier to grab than it looks
                MakeClickable(end, c, "");
                ends[c] = end.transform;

                var wire = new GameObject($"{c.Id} wire");
                wire.transform.SetParent(root, false);
                var mesh = new Mesh { name = c.Id };
                mesh.MarkDynamic();
                wire.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = c.Color == "bare" ? PanelArt.Mat(Copper, 1f, 0.6f) : PanelArt.Mat(BaseColor(c), 0f, c.IsWhite ? 0.62f : 0.7f);
                wire.AddComponent<MeshRenderer>().sharedMaterial = mat;
                wireMeshes[c] = mesh;
                wireMats[c] = mat;

                // black tape wrapped on a white wire that's used as a hot
                var tape = new GameObject($"{c.Id} tape");
                tape.transform.SetParent(root, false);
                var tm = new Mesh { name = c.Id + " tape" };
                tm.MarkDynamic();
                tape.AddComponent<MeshFilter>().sharedMesh = tm;
                tape.AddComponent<MeshRenderer>().sharedMaterial = M.Black;
                tapeMeshes[c] = tm;

                // a twist-on wire nut that caps a spare conductor (yellow for 14 and 12 AWG, red for bigger wire)
                var wn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wn.name = $"{c.Id} wire nut";
                wn.transform.SetParent(root, false);
                wn.transform.localScale = new Vector3(0.011f, 0.009f, 0.011f) * (job.Cable.Def.Awg <= 10 ? 1.25f : 1f);
                wn.GetComponent<Renderer>().sharedMaterial = job.Cable.Def.Awg <= 10 ? M.NutRed : M.NutYellow;
                NoCollider(wn);
                wn.SetActive(false);
                nuts[c] = wn;
            }
            RebuildJacket();
        }

        /// <summary>The cable's outer jacket coming down through the knockout: NM color, or ribbed aluminum armor for MC.</summary>
        void RebuildJacket()
        {
            var def = job.Cable.Def;
            if (jacketFor == def) return;
            jacketFor = def;
            float r = def.Kind == CableKind.MC ? 0.011f : def.Awg switch { 14 => 0.0075f, 12 => 0.0085f, 10 => 0.0095f, _ => 0.0125f };
            PanelArt.Tube(jacketGo.GetComponent<MeshFilter>().sharedMesh, new[] { new Vector3(CableExit.x, 0.6f, -0.03f), new Vector3(CableExit.x, 0.38f, -0.03f) }, r);
            jacketGo.GetComponent<MeshRenderer>().sharedMaterial = def.Kind == CableKind.MC ? M.Armor : jacketMat;
            jacketMat.color = JacketColor(def);
            if (jacketRings != null) Destroy(jacketRings);
            if (def.Kind == CableKind.MC)
            {
                jacketRings = new GameObject("Armor ridges");
                jacketRings.transform.SetParent(jacketGo.transform, false);
                for (float y = 0.385f; y < 0.6f; y += 0.007f)
                {
                    var ring = Disk("Ridge", new Vector3(CableExit.x, y, -0.03f), r * 2.15f, 0.0025f, M.Armor, jacketRings.transform);
                    ring.transform.localRotation = Quaternion.identity;
                    NoCollider(ring);
                }
            }
        }

        float WireRadius(Conductor c)
        {
            // over the insulation: 14 AWG about 2.9 mm, 12 about 3.4, 10 about 4, 6 AWG THHN about 6.2 mm; bare ground is thinner
            float r = job.Cable.Def.Awg switch { 14 => 0.00145f, 12 => 0.0017f, 10 => 0.002f, 8 => 0.0025f, _ => 0.0031f };
            if (c.Color == "bare") return r * 0.55f;
            if (c.Color == "green") return 0.002f;   // the insulated 10 AWG ground in 6/2 MC
            return r;
        }

        static Color BaseColor(Conductor c) => c.Color switch
        {
            "black" => new Color(0.03f, 0.03f, 0.03f),
            "white" => new Color(0.93f, 0.93f, 0.91f),
            "red" => new Color(0.7f, 0.06f, 0.05f),
            "green" => new Color(0.1f, 0.5f, 0.18f),
            _ => Copper,
        };

        /// <summary>The conductor's place in the cable: black 0, then red, then white, then the ground last.</summary>
        int IndexOf(Conductor c)
        {
            var list = job.Cable.Conductors.ToList();
            int i = list.IndexOf(c);
            return i < 0 ? 0 : i;
        }

        int ConductorCount => job.Cable.Conductors.Count();

        /// <summary>Where a loose end hangs when it isn't landed: fanned out below the connector.</summary>
        Vector3 RestPosition(Conductor c)
        {
            int k = IndexOf(c), n = ConductorCount;
            float x = 0.12f + k * (0.03f / Mathf.Max(1, n - 1));
            return new Vector3(x, k % 2 == 0 ? 0.31f : 0.3f, -0.07f);
        }

        /// <summary>What the new circuit feeds, on the wall beside the panel: a lamp for 120 V circuits, a baseboard heater,
        /// or a white wall-mounted EV charger. lampMat is the part that glows and lampLight the light it gives off.</summary>
        void BuildLoadDevice()
        {
            ClearEquipment();
            int children = root.childCount, labels = worldLabels.Count;
            if (BuildEquipment()) { }   // HVAC and tankless equipment, built where it really goes (Equipment.cs)
            else if (job.Kind == CircuitKind.EvCharger) BuildCharger();
            else if (job.Kind == CircuitKind.Heat240) BuildBaseboard();
            else if (job.Kind == CircuitKind.WaterHeater) BuildWaterHeaterDevice();
            else if (job.Kind == CircuitKind.AirConditioner) BuildAcDisconnect();
            else if (job.Kind == CircuitKind.Surge) BuildSurgeProtector();
            else if (job.Kind == CircuitKind.GenInlet) BuildGenInlet();   // v1.9 (GenInletWork.cs)
            else if (job.Split) BuildApplianceReceptacle();
            else if (job.Device == "dishwasher") BuildDishwasherBox();
            else if (job.Kind == CircuitKind.Motor240 || job.Device != "light") BuildDedicatedStandIn();   // v1.7 jobs
            else BuildLamp();
            if (!job.IsRepair && job.Box == null && !job.IsRoughJob) return;
            // a service call, a device job or a rough-in has no new circuit to power, so there's nothing on the wall beside the panel
            for (int i = children; i < root.childCount; i++) root.GetChild(i).gameObject.SetActive(false);
            worldLabels.RemoveRange(labels, worldLabels.Count - labels);
        }

        void BuildLamp()
        {
            // stand-in for the room: a porcelain lamp holder and bulb beside the panel that lights when the circuit works
            var baseGo = Disk("Lamp holder", new Vector3(0.33f, 0.25f, 0.04f), 0.07f, 0.03f, PanelArt.Mat(new Color(0.95f, 0.94f, 0.9f), 0f, 0.8f));
            MakeClickable(baseGo, "device", $"{job.Room} light (put your meter on it)");
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Room bulb";
            bulb.transform.SetParent(root, false);
            bulb.transform.localPosition = new Vector3(0.33f, 0.25f, -0.01f);
            bulb.transform.localScale = new Vector3(0.05f, 0.05f, 0.06f);
            NoCollider(bulb);
            lampMat = PanelArt.Mat(new Color(0.85f, 0.85f, 0.82f), 0f, 0.95f);
            bulb.GetComponent<Renderer>().sharedMaterial = lampMat;
            DeviceLight(bulb.transform, new Color(1f, 0.85f, 0.55f), 0.7f, 2.5f);
            deviceOff = new Color(0.85f, 0.85f, 0.82f); deviceOn = new Color(1f, 0.95f, 0.8f); deviceGlow = new Color(1f, 0.85f, 0.55f) * 2.2f;
            worldLabels.Add((new Vector3(0.33f, 0.19f, 0f), job.Room + " light"));
        }

        /// <summary>A box on the wall that stands in for where your circuit ends, with a green pilot light that comes on when
        /// the power test runs. Click it with your meter to read what it's getting.</summary>
        Transform BuildBoxDevice(string name, Vector3 at, Vector3 size, Color body, string label, string tooltip)
        {
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            g.localPosition = at;
            NoCollider(Box("Housing", Vector3.zero, size, PanelArt.Mat(body, 0.2f, 0.45f), g));
            lampMat = PanelArt.Mat(new Color(0.22f, 0.3f, 0.22f), 0f, 0.85f);
            NoCollider(Disk("Pilot light", new Vector3(size.x / 2f - 0.018f, size.y / 2f - 0.02f, -size.z / 2f - 0.002f), 0.012f, 0.004f, lampMat, g));
            DeviceLight(g, new Color(0.3f, 1f, 0.45f), 0.35f, 0.8f);
            lampLight.transform.localPosition = new Vector3(0, 0, -size.z);
            deviceOff = new Color(0.22f, 0.3f, 0.22f); deviceOn = new Color(0.45f, 1f, 0.55f); deviceGlow = new Color(0.2f, 1f, 0.35f) * 2.2f;
            // v1.3 detail: cover screws in the corners and the cover's seam
            foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                NoCollider(Disk("Cover screw", new Vector3(sx * (size.x / 2f - 0.01f), sy * (size.y / 2f - 0.01f), -size.z / 2f - 0.002f), 0.007f, 0.003f, M.Screw, g));
            NoCollider(Box("Cover seam", new Vector3(0, 0, -size.z / 2f + 0.004f), new Vector3(size.x + 0.003f, size.y + 0.003f, 0.002f), M.SlotDark, g));
            worldLabels.Add((at + new Vector3(0, -size.y / 2f - 0.03f, -0.06f), label));
            var hit = g.gameObject.AddComponent<BoxCollider>();
            hit.size = size;
            MakeClickable(g.gameObject, "device", tooltip);
            return g;
        }

        /// <summary>v1.8: a gray Type 2 surge protector on the wall just above the panel's top right knockout, its leads
        /// coming down a short nipple into the can, with two green PROTECTED lights that glow when it's powered.</summary>
        void BuildSurgeProtector()
        {
            var size = new Vector3(0.11f, 0.13f, 0.06f);
            var g = BuildBoxDevice("Surge protector", new Vector3(CableExit.x, 0.68f, 0.0f), size, new Color(0.6f, 0.61f, 0.62f),
                "Whole-home surge protector (Type 2)", "Surge protector: its leads come into the panel through the knockout below it (put your meter on it)");
            NoCollider(Disk("Second light", new Vector3(-size.x / 2f + 0.018f, size.y / 2f - 0.02f, -size.z / 2f - 0.002f), 0.012f, 0.004f, lampMat, g));
            Print(g, "SURGE PROTECTIVE DEVICE", new Vector3(0, -0.01f, -size.z / 2f - 0.003f), 0.008f, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter, size.x * 0.9f);
            Print(g, "TYPE 2   120/240 V   L1  L2  N  G", new Vector3(0, -0.03f, -size.z / 2f - 0.003f), 0.006f, new Color(0.2f, 0.2f, 0.22f), TextAnchor.MiddleCenter, size.x * 0.9f);
            Print(g, "PROTECTED", new Vector3(0, size.y / 2f - 0.038f, -size.z / 2f - 0.003f), 0.006f, new Color(0.1f, 0.35f, 0.15f), TextAnchor.MiddleCenter, size.x * 0.9f);
        }

        /// <summary>The water heater's own 240 V disconnect, on the wall beside the tank in the garage.</summary>
        void BuildWaterHeaterDevice()
        {
            var at = new Vector3(-2.05f, FloorY + 1.4f, 0.0f);
            var g = BuildBoxDevice("Water heater disconnect", at, new Vector3(0.13f, 0.19f, 0.07f), new Color(0.55f, 0.56f, 0.55f),
                "Water heater disconnect (240 V)", "Water heater disconnect: your circuit ends here (put your meter on it)");
            NoCollider(Box("Handle", new Vector3(0.05f, 0.0f, -0.04f), new Vector3(0.015f, 0.06f, 0.012f), M.Black, g));
            // flexible conduit down to the tank's junction box
            StaticTube(new List<Vector3> { at + new Vector3(0, -0.095f, -0.035f), at + new Vector3(0, -0.3f, -0.08f), at + new Vector3(-0.3f, -0.55f, -0.25f) }, 0.008f, M.Armor);
        }

        /// <summary>Stand-in for the condenser's disconnect: a gray pull-out box on the wall by the panel.</summary>
        void BuildAcDisconnect()
        {
            var g = BuildBoxDevice("A/C disconnect", new Vector3(0.4f, 0.12f, 0.016f), new Vector3(0.16f, 0.24f, 0.08f), new Color(0.6f, 0.61f, 0.6f),
                "To the A/C condenser out back (240 V)", $"A/C disconnect at the condenser: nameplate MCA {job.Mca:0.0} A, max breaker {job.Mocp} A (put your meter on it)");
            NoCollider(Box("Pull-out", new Vector3(0, -0.02f, -0.042f), new Vector3(0.1f, 0.12f, 0.006f), M.Black, g));
            NoCollider(Box("Label", new Vector3(0, 0.08f, -0.041f), new Vector3(0.11f, 0.03f, 0.002f), PanelArt.Mat(new Color(0.95f, 0.95f, 0.9f), 0f, 0.5f), g));
        }

        /// <summary>A 4-wire 30 A dryer (14-30R) or 50 A range (14-50R) receptacle on the wall by the panel.</summary>
        void BuildApplianceReceptacle()
        {
            bool dryer = job.Kind == CircuitKind.Dryer;
            var g = BuildBoxDevice(dryer ? "Dryer receptacle" : "Range receptacle", new Vector3(0.4f, 0.1f, 0.03f), new Vector3(0.13f, 0.13f, 0.052f), new Color(0.2f, 0.2f, 0.21f),
                dryer ? "Dryer receptacle (14-30R, 120/240 V)" : "Range receptacle (14-50R, 120/240 V)",
                (dryer ? "Dryer" : "Range") + " receptacle: X and Y are the hots, W the neutral, G the ground (put your meter on it)");
            var slot = M.SlotDark;
            NoCollider(Disk("Face", new Vector3(0, -0.005f, -0.027f), 0.085f, 0.004f, PanelArt.Mat(new Color(0.12f, 0.12f, 0.13f), 0f, 0.5f), g));
            NoCollider(Box("X slot", new Vector3(-0.022f, -0.008f, -0.03f), new Vector3(0.004f, 0.016f, 0.002f), slot, g));
            NoCollider(Box("Y slot", new Vector3(0.022f, -0.008f, -0.03f), new Vector3(0.004f, 0.016f, 0.002f), slot, g));
            NoCollider(Box("W slot", new Vector3(0, -0.03f, -0.03f), dryer ? new Vector3(0.012f, 0.004f, 0.002f) : new Vector3(0.004f, 0.014f, 0.002f), slot, g));
            NoCollider(Box("G hole", new Vector3(0, 0.017f, -0.03f), new Vector3(0.008f, 0.008f, 0.002f), slot, g));
        }

        /// <summary>The dishwasher's junction box, standing in for the dishwasher under the counter.</summary>
        void BuildDishwasherBox()
        {
            var g = BuildBoxDevice("Dishwasher junction box", new Vector3(0.36f, 0.16f, 0.035f), new Vector3(0.1f, 0.1f, 0.045f), new Color(0.9f, 0.9f, 0.88f),
                "Dishwasher (120 V)", "Dishwasher junction box: your circuit ends here (put your meter on it)");
            NoCollider(Box("Cover screw", new Vector3(0, 0, -0.024f), new Vector3(0.008f, 0.008f, 0.002f), M.Screw, g));
        }

        void DeviceLight(Transform at, Color color, float range, float intensity)
        {
            lampLight = at.gameObject.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.range = range;
            lampLight.intensity = intensity;
            lampLight.color = color;
            lampLight.enabled = false;
        }

        void BuildBaseboard()
        {
            // white enamel baseboard heater (shown on the wall beside the panel); its element glows when it heats
            var enamel = PanelArt.Mat(new Color(0.93f, 0.93f, 0.9f), 0.1f, 0.55f);
            var g = new GameObject("Baseboard heater").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(0.47f, -0.3f, 0.026f);
            MakeClickable(Box("Housing", Vector3.zero, new Vector3(0.36f, 0.16f, 0.06f), enamel, g), "device", $"{job.Room} baseboard heaters (put your meter on them)");
            NoCollider(Box("End cap L", new Vector3(-0.185f, 0, -0.002f), new Vector3(0.012f, 0.165f, 0.066f), enamel, g));
            NoCollider(Box("End cap R", new Vector3(0.185f, 0, -0.002f), new Vector3(0.012f, 0.165f, 0.066f), enamel, g));
            NoCollider(Box("Air slot", new Vector3(0, 0.072f, -0.031f), new Vector3(0.33f, 0.008f, 0.002f), M.SlotDark, g));
            lampMat = PanelArt.Mat(new Color(0.25f, 0.22f, 0.2f), 0.3f, 0.4f);
            for (int i = 0; i < 14; i++)   // fins of the heating element behind the grille
                NoCollider(Box("Fin", new Vector3(-0.15f + i * 0.023f, -0.03f, -0.031f), new Vector3(0.004f, 0.07f, 0.002f), lampMat, g));
            DeviceLight(g, new Color(1f, 0.45f, 0.15f), 0.5f, 1.2f);
            deviceOff = new Color(0.25f, 0.22f, 0.2f); deviceOn = new Color(0.9f, 0.35f, 0.1f); deviceGlow = new Color(1f, 0.35f, 0.08f) * 1.6f;
            worldLabels.Add((new Vector3(0.47f, -0.41f, 0f), job.Room + " baseboard heaters (240 V)"));
        }

        /// <summary>v1.7: where a dedicated circuit ends (a pump's control box, the receptacle behind a refrigerator, the
        /// floor heat thermostat), shown on the wall beside the panel with a pilot light and a printed label.</summary>
        void BuildDedicatedStandIn()
        {
            bool motor = job.Kind == CircuitKind.Motor240;
            string label = job.Device switch
            {
                "well pump" => "Well pump control box (240 V)",
                "pool pump" => "Pool pump switch box (240 V)",
                "floor heat thermostat" => "Floor heat thermostat (120 V)",
                "door opener" => "Garage door opener receptacle",
                _ => $"{Cap(job.Device)} receptacle (dedicated)",
            };
            var body = motor ? new Color(0.55f, 0.58f, 0.6f) : new Color(0.93f, 0.93f, 0.9f);
            var size = motor ? new Vector3(0.16f, 0.22f, 0.08f) : new Vector3(0.09f, 0.13f, 0.045f);
            var g = BuildBoxDevice("Dedicated circuit end", new Vector3(0.42f, 0.0f, 0.0f), size, body, label, $"{label} (put your meter on it)");
            Print(g, motor ? (job.Device == "well pump" ? "PUMP CONTROL  1 HP  230 V" : "POOL PUMP  1.5 HP  230 V") : job.Device.ToUpperInvariant(),
                  new Vector3(0, -size.y / 2f + 0.03f, -size.z / 2f - 0.003f), 0.011f, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter, size.x * 0.9f);
        }

        /// <summary>A white, glossy, rounded wall charger in the style of the popular home Level 2 units (no brand):
        /// slim body, a glass-look face with a thin light bar, and a cable that loops down to a holster.</summary>
        void BuildCharger()
        {
            var gloss = PanelArt.Mat(new Color(0.95f, 0.95f, 0.94f), 0.05f, 0.88f);
            var face = PanelArt.Mat(new Color(0.98f, 0.98f, 0.97f), 0.1f, 0.95f);
            var g = new GameObject("Wall charger").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(0.42f, 0.06f, 0.0f);
            const float w = 0.15f, h = 0.34f, d = 0.085f, r = 0.03f;
            float z = 0.056f - d / 2f;
            // rounded-corner body: two crossed boxes plus a cylinder at each corner
            NoCollider(Box("Body V", new Vector3(0, 0, z), new Vector3(w - 2 * r, h, d), gloss, g));
            NoCollider(Box("Body H", new Vector3(0, 0, z), new Vector3(w, h - 2 * r, d), gloss, g));
            foreach (var (cx, cy) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            {
                var corner = Disk("Corner", new Vector3(cx * (w / 2 - r), cy * (h / 2 - r), z), 2 * r, d, gloss, g);
                NoCollider(corner);
            }
            // glass-look front, a hair proud of the body, with a soft rounded top and bottom
            NoCollider(Box("Face", new Vector3(0, 0, z - d / 2 - 0.0015f), new Vector3(w - 0.022f, h - 0.03f, 0.003f), face, g));
            // thin vertical light bar on the face
            lampMat = PanelArt.Mat(new Color(0.75f, 0.78f, 0.8f), 0f, 0.9f);
            NoCollider(Box("Light bar", new Vector3(w / 2 - 0.026f, 0.02f, z - d / 2 - 0.0035f), new Vector3(0.004f, 0.1f, 0.002f), lampMat, g));
            // cable exits the bottom, loops down and comes back up to the connector in its holster
            var cableMat = PanelArt.Mat(new Color(0.2f, 0.2f, 0.21f), 0f, 0.5f);
            var p0 = g.localPosition + new Vector3(0, -h / 2 + 0.005f, z);
            StaticTube(PanelArt.RoundCorners(new List<Vector3> {
                p0, p0 + new Vector3(0, -0.12f, -0.02f), p0 + new Vector3(-0.05f, -0.3f, -0.04f), p0 + new Vector3(0.06f, -0.34f, -0.05f),
                p0 + new Vector3(0.13f, -0.24f, -0.03f), p0 + new Vector3(0.13f, -0.16f, -0.02f) }, 0.04f), 0.0065f, cableMat);
            var holster = g.localPosition + new Vector3(0.13f, -h / 2 - 0.13f, 0.04f);
            NoCollider(Box("Holster", holster, new Vector3(0.05f, 0.07f, 0.03f), gloss));
            NoCollider(Box("Plug handle", holster + new Vector3(0, 0.02f, -0.025f), new Vector3(0.03f, 0.09f, 0.025f), gloss));
            NoCollider(Box("Plug tip", holster + new Vector3(0, -0.028f, -0.025f), new Vector3(0.022f, 0.02f, 0.02f), PanelArt.Mat(new Color(0.12f, 0.12f, 0.13f), 0f, 0.6f)));
            DeviceLight(g, new Color(0.3f, 1f, 0.45f), 0.4f, 1.2f);
            lampLight.transform.localPosition = Vector3.zero;
            deviceOff = new Color(0.75f, 0.78f, 0.8f); deviceOn = new Color(0.35f, 1f, 0.5f); deviceGlow = new Color(0.2f, 1f, 0.4f) * 2.5f;
            worldLabels.Add((g.localPosition + new Vector3(0, h / 2 + 0.02f, -0.05f), "Wall charger (240 V)"));
            // click the charger to turn its current switch, so you don't need the menus while walking
            var hit = g.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0, 0, z);
            hit.size = new Vector3(w, h, d);
            MakeClickable(g.gameObject, "charger", "Wall charger");
        }

        /// <summary>Sets the charger's internal current switch. The inspector checks it, so a change needs a new sign-off.</summary>
        void SetCharger(int amps)
        {
            job.ChargerSetting = amps;
            Say($"You set the charger's current switch to {amps} A." + (job.ChargerRequested > 0 ? $" The owner asked for {job.ChargerRequested} A." : ""));
            ClearIfChanged();
        }

        // ================= per-frame visuals =================

        void Update()
        {
            if (job == null) return;
            UpdateWalk();
            UpdateHouse();
            UpdateCameraRect();
            UpdatePower();
            UpdateFlashlight();
            UpdateLightShadows();
            if (Site != null && Time.frameCount % 15 == 0) CheckEmpties();   // a coil you just finished goes on the pile once you let go

            if (held != null)
            {
                var ray = cam.ScreenPointToRay(ScreenMouse());
                var plane = new Plane(Vector3.back, new Vector3(0, 0, -0.06f));
                if (ends.TryGetValue(held, out var heldEnd) && plane.Raycast(ray, out float d)) heldEnd.position = ray.GetPoint(d);
            }
            UpdateBoxHeld();
            foreach (var c in job.Cable.Conductors)
            {
                ends[c].gameObject.SetActive(job.CableRun);
                if (!job.CableRun) { wireMeshes[c].Clear(); continue; }
                if (c != held) ends[c].position = c.LandedOn != null ? wireEntry[c.LandedOn] : RestPosition(c);
                // copper should not show where the wire disappears into a breaker
                ends[c].GetComponent<Renderer>().enabled = (c == held || c.LandedOn == null) && !c.Capped;
                DrawWire(c, ends[c].position);
                if (nuts.TryGetValue(c, out var wn))
                {
                    bool capped = c.Capped && c.LandedOn == null;
                    wn.SetActive(capped);
                    if (capped) wn.transform.position = ends[c].position + new Vector3(0, -0.004f, 0);
                }
            }
            foreach (var kv in nuts) if (!job.CableRun && kv.Value != null) kv.Value.SetActive(false);
        }

        /// <summary>
        /// Neat routing: down out of the connector, across the top, down the side gutter, then a 90 degree bend straight into the terminal.
        /// Each conductor gets its own lane so they lie side by side instead of on top of each other.
        /// </summary>
        void DrawWire(Conductor c, Vector3 end)
        {
            int k = IndexOf(c);                        // black, (red), white, ground
            float rad = WireRadius(c), scale = Mathf.Max(1f, job.Cable.Def.Awg <= 8 ? 1.9f : 1f);
            var start = CableExit + new Vector3((k - (ConductorCount - 1) / 2f) * 0.0045f * scale, 0, 0);
            var pts = new List<Vector3> { start };

            if (c.LandedOn != null && c != held)
            {
                bool leftSide = end.x < 0;
                // the hot rides in front; the neutral (and bare ground) are tucked in behind it,
                // a hair to the outside, so from the front the black wire covers them
                // a second hot (the red, or a re-marked white) rides beside the black instead of tucking behind it
                bool hot2 = c == job.Cable.Hot2, isHot = c == job.Cable.Hot, neutral = c == job.Cable.Neutral;
                float depth = (isHot ? 0f : hot2 ? 0.004f : neutral ? 0.0075f : 0.013f) * scale;
                float offset = (isHot ? 0f : hot2 ? 0.0045f : neutral ? 0.0018f : 0.0032f) * scale;
                float topY = 0.358f - offset;
                float lane = leftSide ? -NewLaneX - offset : NewLaneX + offset;
                float z = WireZ + depth;
                pts.Add(new Vector3(start.x, topY, z));
                pts.Add(new Vector3(lane, topY, z));
                pts.Add(new Vector3(lane, end.y, z));
                // 90 degree bend out of the gutter, straight into the side of the breaker or bar
                float inward = Mathf.Sign(lane - end.x);            // the side the wire arrives from
                pts.Add(new Vector3(Mathf.Lerp(lane, end.x, 0.35f), end.y, end.z));
                pts.Add(end);
                pts.Add(end - new Vector3(inward * 0.009f, 0, 0)); // inside the lug or bar hole
            }
            else
            {
                // loose or held: a short drop out of the connector, then toward the hand
                float z = Mathf.Min(end.z, WireZ);
                pts.Add(new Vector3(start.x, Mathf.Max(end.y, start.y - 0.03f), z));
                if (Mathf.Abs(end.x - start.x) > 0.002f) pts.Add(new Vector3(end.x, Mathf.Max(end.y, start.y - 0.03f), z));
                pts.Add(end);
            }
            PanelArt.Tube(wireMeshes[c], PanelArt.RoundCorners(pts, 0.009f), rad);

            // re-identified white: a wrap of black tape on the stretch you can see before it goes into the breaker
            var tm = tapeMeshes[c];
            if (c.Reidentified && pts.Count >= 3)
            {
                Vector3 a, b;
                if (c.LandedOn != null && c != held) { a = pts[pts.Count - 3]; b = pts[pts.Count - 2]; }
                else { b = pts[pts.Count - 1]; a = b + (pts[pts.Count - 2] - b).normalized * 0.03f; }
                PanelArt.Tube(tm, new[] { Vector3.Lerp(a, b, 0.15f), Vector3.Lerp(a, b, 0.85f) }, rad * 1.2f);
            }
            else tm.Clear();

            bool overheating = powered && NewCircuitOn && lastPower != null && lastPower.WireOverheated && c.Role != ConductorRole.Ground;
            var m = wireMats[c];
            if (overheating)
            {
                var glow = Color.Lerp(new Color(1f, 0.15f, 0f), new Color(1f, 0.55f, 0.1f), Mathf.PingPong(Time.time * 2f, 1f));
                m.color = Color.Lerp(BaseColor(c), glow, 0.6f);
                PanelArt.SetEmission(m, glow * 1.5f);
            }
            else
            {
                m.color = BaseColor(c);
                PanelArt.SetEmission(m, Color.black);
            }
        }

        void RefreshVisuals()
        {
            MarkPowerDirty();   // anything that changed the panel changes what's live
            RefreshInterlock();
            foreach (var kv in breakerGroups)
            {
                var slot = kv.Key;
                bool has = slot.Breaker != null;
                kv.Value.SetActive(has);
                if (!has) continue;
                breakerClicks[slot].Tooltip = slot.Preexisting
                    ? $"Space {slot.Index}: {slot.Breaker.Name}, existing circuit \"{slot.ExistingLabel}\""
                    : $"Space {slot.Index}: {slot.Breaker.Name} (your new breaker). Click with the hand to remove it.";
                breakerButtons[slot].SetActive(slot.Breaker.Protection != Protection.Standard);
                if (breakerPrint.TryGetValue(slot, out var pr))
                {
                    var bd = slot.Breaker;
                    pr.amps.text = bd.Amps.ToString();
                    pr.kind.text = bd.BrandFamily != Catalog.PanelBrand ? "ARCWELL" : bd.Protection switch
                    { Protection.AFCI => "AFCI", Protection.GFCI => "GFCI", Protection.DualFunction => "DF", _ => bd.TwoPole ? "2-POLE" : "SPARKZ" };
                }
            }
            RefreshLevers();
            foreach (var kv in terminalRenderers)
            {
                var t = kv.Key;
                bool ours = t.Landed.Count > 0;
                kv.Value.material.color = ours && !t.Tight ? Loose : screwColor[t]; // snugged = normal color, no torque seal
                torqueMarks[t].SetActive(ours && t.Torqued);
            }
            connector.SetActive(job.Cable.ConnectorInstalled && job.Cable.ConnectorKind == CableKind.NM);
            mcConnector.SetActive(job.Cable.ConnectorInstalled && job.Cable.ConnectorKind == CableKind.MC);
            connector.transform.localScale = mcConnector.transform.localScale = Vector3.one * (job.Cable.ConnectorLarge ? 1.35f : 1f);
            RebuildJacket();
            jacketGo.SetActive(job.CableRun);
            bondScrew.SetActive(job.Panel.BondingScrewInstalled);
            serviceGroundMat.color = Copper; // bare copper in both eras: feeder EGC (2026) or GEC (2023)
            bool lit = powered && NewCircuitOn && lastPower != null && lastPower.LightOn;
            lampLight.enabled = lit;
            lampMat.color = lit ? deviceOn : deviceOff;
            PanelArt.SetEmission(lampMat, lit ? deviceGlow : Color.black);
        }

        void UpdateCameraRect()
        {
            float s = Screen.height / 900f;
            if (!PanelsShown || WindowOpen) { cam.pixelRect = new Rect(0, 0, Screen.width, Screen.height); return; }   // the panels hide behind a window
            float left = LeftPanelW * s, right = RightPanelW * s;
            float w = Mathf.Max(100f, Screen.width - left - right);
            cam.pixelRect = new Rect(left, 0, w, Screen.height);
        }

        /// <summary>Where you're pointing: the crosshair while walking with the mouse locked, otherwise the mouse.</summary>
        Vector3 ScreenMouse() => LookLocked && cam != null ? (Vector3)cam.pixelRect.center : new Vector3(rawMouse.x, Screen.height - rawMouse.y, 0);

        // ================= input =================

        void HandleSceneClick(int button)
        {
            if (button == 1)
            {
                if (Site != null && held == null && RoughRightClick()) return;
                if (held != null) DropHeld();
                else if (heldItem != null) PutBack();
                return;
            }

            var hit = RaycastClickable();
            if (hit == null) { if (held != null) DropHeld(); return; }
            var target = hit.Target;

            // the table and tool belt are always reachable, even with the power on
            if (target is Pickup p) { PickUp(p); return; }
            if (target is HouseUse use) { use.Do(); return; }
            if (target as string == "truck") { OpenTruck(TruckTab.Stock); return; }

            var kind = heldItem?.Kind ?? HeldKind.None;
            // levers work any time you aren't holding a wire, even with a tool or meter in your other hand, live or not:
            // that's what the dead front is for
            if (held == null && target as string == "main") { FlipMain(); return; }
            if (held == null && target is LeverRef lr) { FlipLever(lr.Slot); return; }
            if (held == null && target as string == "interlock") { ToggleInterlock(); return; }
            // test instruments only touch: they read whatever you click and never change anything
            // the bonus room on a rough-in job (RoughWork.cs)
            if (Site != null && RoughClick(target, kind)) return;
            if (kind == HeldKind.Meter) { MeterClick(target); return; }
            if (kind == HeldKind.Pen) { PenClick(target); return; }
            if (kind == HeldKind.Clamp) { ClampClick(target); return; }

            // the device box out in the house (BoxWork.cs)
            if (IsBoxTarget(target))
            {
                if (held != null && !IsBoxWire(held)) { Say("That wire belongs in the panel. Right-click to let go of it."); return; }
                BoxClick(target, kind);
                ClearIfChanged(); RefreshVisuals(); CheckRepairAfterPower();
                return;
            }
            if (held != null && IsBoxWire(held)) { Say($"You're holding the {BoxWireName(held)}: land it on a screw in the box or push it into a connector. Right-click lets go."); return; }

            if (target is ReceptacleRef rr)
            {
                if (held == null && kind == HeldKind.None) PressGfci(rr);
                else Say("That's a receptacle. Test it with your meter or voltage pen, or use an empty hand on a GFCI's buttons.");
                return;
            }
            if (target as string == "charger")
            {
                int i = System.Array.IndexOf(Job.ChargerSettings, job.ChargerSetting);
                SetCharger(Job.ChargerSettings[(i + 1) % Job.ChargerSettings.Length]);
                return;
            }
            if (AcFuseClick(target)) return;   // the fusible A/C disconnect's door and fuse clips (Equipment.cs)
            if (target as string == "device") { Say($"The {job.Device} your new circuit feeds. Put your meter on it to see what it's getting."); return; }
            // working live is allowed, but slips and live terminals can zap you (see Work and Zap)

            // a click on a landed wire end acts on its terminal when you hold a screwdriver or another wire
            if (target is Conductor landed && landed.LandedOn != null && (held != null || kind == HeldKind.Driver))
                target = landed.LandedOn;
            // with a screwdriver, a click on one of the house's existing wires works the screw that holds it
            if (target is ExistingWire ew && kind == HeldKind.Driver) target = ew.At;

            if (target as string == "bond")
            {
                if (kind != HeldKind.Driver || heldItem.Driver == DriverKind.Square2 || heldItem.Driver == DriverKind.Phillips2)
                { Say("The green bonding screw needs a flat-blade screwdriver."); return; }
                if (!Work(WorkAction.BondScrew)) return;
                job.Panel.BondingScrewInstalled = !job.Panel.BondingScrewInstalled;
                Say(job.Panel.BondingScrewInstalled ? "Bonding screw installed: the neutral bar is now bonded to the can." : "Bonding screw removed: the neutral bar is isolated from the can.");
                ClearIfChanged(); RefreshVisuals();
                return;
            }

            switch (kind)
            {
                case HeldKind.Driver:
                    if (target is Terminal tt && (tt.Landed.Count > 0 || tt.PreexistingConductors > 0))
                    {
                        if (!DriverFits(heldItem.Driver, tt, out var why)) { Say(why); break; }
                        if (IsLiveLug(tt) && !Insulated) { Zap("Your screwdriver touched a live breaker terminal."); break; }
                        bool torque = heldItem.Driver == DriverKind.Torque;
                        if (!Work(torque ? WorkAction.Torque : WorkAction.Snug)) break;
                        bool existing = tt.Landed.Count == 0, wasLoose = !tt.Tight;
                        if (torque) tt.Torqued = true; else tt.Snug = true;
                        string tn = TerminalName(tt);
                        if (existing && wasLoose) Say(LooseFound(tt, torque));
                        else if (existing) Say($"The {tn} was already tight" + (torque ? ": you re-torqued it to the label value." : "."));
                        else if (torque) Say($"Torqued the {tn} to the value on the label.");
                        else Say($"Snugged the {tn} by hand. Code wants it torqued to the label value with a torque tool.");
                    }
                    else if (target as string == "knockout" && job.Cable.ConnectorInstalled)
                        Say("The connector's clamp screws are tight on the cable.");
                    else Say("Click a terminal screw with a wire on it (or the wire itself) to tighten it.");
                    break;

                case HeldKind.Connector:
                    if (target as string == "knockout")
                    {
                        var ck = heldItem.ConnectorKind;
                        bool large = heldItem.ConnectorLarge;
                        string cname = (large ? "3/4 in " : "3/8 in ") + (ck == CableKind.MC ? "MC connector" : "Romex connector");
                        if (job.Cable.ConnectorInstalled && job.Cable.ConnectorKind == ck && job.Cable.ConnectorLarge == large) { Say($"There is already a {cname} in that knockout."); break; }
                        if (!Work(WorkAction.InstallConnector)) break;
                        bool swap = job.Cable.ConnectorInstalled;
                        job.Cable.ConnectorInstalled = true;
                        job.Cable.ConnectorKind = ck;
                        job.Cable.ConnectorLarge = large;
                        string fit = !job.CableRun ? "" : job.Cable.Def.LargeConnector == large ? " Clamp tightened on the cable."
                            : large ? " It's loose on this small cable: the clamp can't grip it." : " The cable is too big to fit through it.";
                        Say((swap ? $"Swapped the old connector for a {cname}" : $"{cname} installed in the knockout") + ", locknut tight." + (job.CableRun ? fit : " Now pull the cable through it."));
                        PutBack();
                    }
                    else Say("Click the knockout at the top right of the panel.");
                    break;

                case HeldKind.Tape:
                    {
                        Conductor w = target as Conductor;
                        if (target is Terminal tw) w = tw.Landed.FirstOrDefault(x => x.IsWhite);
                        if (w == null) { Say("Click the end of the white wire (or the terminal it's on) to wrap it with black tape."); break; }
                        if (!w.IsWhite) { Say("Tape is for re-marking a white wire that's used as a hot. This one doesn't need it."); break; }
                        if (w.Reidentified) { w.Reidentified = false; Say("Peeled the black tape off the white wire."); break; }
                        if (!Work(WorkAction.Test)) break;
                        w.Reidentified = true;
                        Say(w.Role == ConductorRole.Hot
                            ? "Wrapped black tape around the white wire: it's now marked as a hot (200.7(C)(1))."
                            : "Wrapped black tape around the white wire. On this job it's the neutral, though: a taped white means hot, so the inspector won't like that.");
                    }
                    break;

                case HeldKind.Cable:
                    if (target as string == "knockout")
                    {
                        if (job.Cable.Def.Leads) { Say("The surge protector's own leads come in through that knockout. This job needs no cable."); break; }
                        if (job.CableRun && job.Cable.Def == heldItem.Cable) { Say("That cable is already pulled in."); break; }
                        int have = profile.Truck.Count(heldItem.Cable.Id);
                        if (have < job.CableFeet)
                        {
                            Say($"Not enough {heldItem.Cable.Short} left: {have} ft on the truck, and this run takes {job.CableFeet} ft ({job.RunMeters * 3.281:0} ft each way plus the ends). Get more at the supply house (truck screen, T).");
                            break;
                        }
                        if (!Work(WorkAction.PullCable)) break;
                        held = null;
                        job.ChangeCable(heldItem.Cable);
                        job.CableRun = true;
                        BuildConductors();
                        Say($"Pulled {job.CableFeet} ft of {heldItem.Cable.Name} into the panel and stripped the jacket." +
                            (heldItem.Cable.Wires >= 3 ? " It has a red too: land what the circuit uses and cap a spare with a wire nut." : ""));
                        PutBack();
                    }
                    else Say("Click the knockout at the top right of the panel to pull the cable in.");
                    break;

                case HeldKind.WireNut:
                    {
                        Conductor w = target as Conductor;
                        if (target is Terminal tw2) w = tw2.Landed.FirstOrDefault();
                        if (w == null) { Say("Click the bare end of a conductor that isn't landed to twist a wire nut onto it."); break; }
                        if (w.LandedOn != null) { Say($"The {Describe(w)} is landed on {w.LandedOn.Id}. Take it off with an empty hand first, then cap it."); break; }
                        if (w.Capped) { w.Capped = false; Say($"Twisted the wire nut off the {Describe(w)}."); break; }
                        if (profile.Truck.Count("wirenut") <= job.Cable.Conductors.Count(x => x.Capped)) { Say("You're out of wire nuts. Get a box at the supply house."); break; }
                        if (!Work(WorkAction.Test)) break;
                        w.Capped = true;
                        Say($"Twisted a wire nut onto the {Describe(w)}: a spare, capped and folded back in the gutter.");
                    }
                    break;

                case HeldKind.Breaker:
                    if (target is BreakerSlot bs)
                    {
                        var why = job.WhyCantInstall(bs, heldItem.Breaker);
                        if (why != null) { Say(why); break; }
                        if (!Work(WorkAction.InstallBreaker)) break;
                        var old = job.NewBreakerSlot;
                        if (old != null) { ReturnBreaker(old.Breaker); levers.Remove(old); job.RemoveBreaker(old); }
                        job.InstallBreaker(bs, heldItem.Breaker);
                        levers[bs] = LeverState.Off;   // new breakers go in with the lever off
                        Say($"Snapped the {heldItem.Breaker.Name} onto the bus in space {bs.Index}" + (heldItem.Breaker.TwoPole ? $" and {bs.Index + 2}" : "") + ". Its lever is OFF.");
                        heldItem.Consumed = true;
                        heldItem = null;
                    }
                    else Say("Click an empty breaker space.");
                    break;

                default:
                    HandClick(target);
                    break;
            }
            ClearIfChanged();
            RefreshVisuals();
            CheckRepairAfterPower();
        }

        void HandClick(object target)
        {
            if (held == null)
            {
                if (target is ExistingWire w0) { Say($"The house's {w0.Name}, on the {TerminalName(w0.At)}. Test it with your meter or clamp, or tighten its screw with a screwdriver."); return; }
                if (target is ProbePoint pp0) { Say($"The {pp0.Name}. Test it with your meter, pen or clamp."); return; }
                if (target is Terminal t0 && t0.Landed.Count == 0 && t0.PreexistingConductors > 0)
                { Say($"The {TerminalName(t0)}: the house's wiring is landed here. Tighten it with a screwdriver, or test it with your meter."); return; }
                if (target is Conductor c) { job.Unland(c); held = c; Say($"Holding the {Describe(c)}. Click a terminal to land it, right-click to let go."); return; }
                if (target is Terminal t && t.Landed.Count > 0) { held = t.Landed[0]; job.Unland(held); Say($"Holding the {Describe(held)}."); return; }
                if (target is BreakerSlot s0 && s0.Breaker != null && !s0.Primary.Preexisting)
                {
                    var s = s0.Primary;
                    if (powered && StateOf(s) == LeverState.On) Zap("You pulled a breaker that was still ON off the live bus and drew an arc. Turn it off first.");
                    if (!Work(WorkAction.RemoveBreaker)) return;
                    ReturnBreaker(s.Breaker);
                    levers.Remove(s);
                    job.RemoveBreaker(s);
                    Say("Pulled the breaker off the bus and set it back on the table.");
                    return;
                }
                if (target as string == "knockout") Say(job.CableRun ? "Pick up a screwdriver to work on the connector." : "Bring a coil of Romex from the table to pull the cable in.");
                return;
            }
            if (target is ExistingWire || target is ProbePoint) { Say("Land your wire on a terminal screw: a breaker, the neutral bar or the ground bar."); return; }
            if (target is Terminal term)
            {
                if (term == job.Panel.MainNeutralLug) { Say("That's the main neutral lug for the incoming neutral. It isn't listed for branch-circuit wires: land your neutral on the neutral bar."); return; }
                if (IsLiveLug(term)) { Zap("You pushed a bare copper end into a breaker that's ON. It arced in your hand."); return; }
                if (!Work(WorkAction.LandWire)) return;
                job.Land(held, term);
                Say($"Landed the {Describe(held)} on {term.Id}. Now tighten it: grab a screwdriver from the tool bag.");
                held = null;
            }
            else if (target is Conductor other && other != held) { held = other; job.Unland(other); }
        }

        void DropHeld()
        {
            if (held == null) return;
            held = null;
            Say("Let go of the wire.");
        }

        Clickable RaycastClickable()
        {
            var ray = cam.ScreenPointToRay(ScreenMouse());
            if (!cam.pixelRect.Contains(ScreenMouse())) return null;
            var hits = Physics.RaycastAll(ray, walkMode ? 2.6f : 10f).OrderBy(h => h.distance);   // arm's reach while walking
            foreach (var h in hits)
            {
                var c = h.collider.GetComponent<Clickable>();
                if (c == null && ((1 << h.collider.gameObject.layer) & (HouseLayers | AdditionMask)) != 0) return null;   // a wall is in the way
                if (c == null || !h.collider.gameObject.activeInHierarchy) continue;
                if (held != null && c.Target == held) continue; // the held end follows the mouse; look past it
                lastHit = h.point;   // where a meter probe lands
                return c;
            }
            return null;
        }

        static string Describe(Conductor c) => $"{c.Color} {Rule.Name(c.Role)} wire";

        // ================= actions =================

        string status = "";
        void Say(string s) => status = s;
        void ClearResults() { lastReport = null; lastPower = null; approved = false; }

        /// <summary>After a click: drop the inspector's sign-off and the power test only if the work actually changed.
        /// Looking, misclicks and failed attempts keep them.</summary>
        void ClearIfChanged()
        {
            string now = JobFingerprint();
            if (approved && now != approvedPrint) { approved = false; lastReport = null; Say(status + " (That changed your work: call the inspector again.)"); }
            if (lastPower != null && JobFingerprint(false) != powerPrint) lastPower = null;
        }

        void CallInspector()
        {
            if (job.IsRepair) { Say("This is a service call: there's no new work for the inspector to sign off. Find the problem, fix it, and finish the call (F)."); return; }
            held = null;
            lastReport = Inspector.Inspect(job, edition);
            lastReportIsSelfCheck = false;
            approvedPrint = JobFingerprint();
            inspectionCalls++;
            approved = lastReport.Passed;
            firstTry = lastReport.Passed && inspectionCalls == 1;
            string xpNote = lastReport.Passed ? AwardInspectionXp() : "";
            string next = job.IsRoughJob ? (CanFinish ? " Ready for drywall. Press F (or Finish job) to get paid." : " Next: " + RoughBlocker())
                : job.IsDeviceJob ? (CanFinish ? " Press F (or Finish job) to get paid." : " Next: " + DeviceBlocker())
                : CanFinish ? " The day already ran fine: press Finish job and get paid."
                : powered && NewCircuitOn ? " Flip your breaker off and on to run the day again, then finish the job."
                : " Turn the main and your breaker on to run the day, then finish the job to get paid.";
            Say(lastReport.Passed ? "Inspection passed." + xpNote + next
                                  : $"Inspection failed with {lastReport.Violations.Count} red tag(s)." + (PanelsShown ? " Read them on the right." : " Press Tab to read them on the right.") + " Fix them and call again (you lose the first-try bonus).");
        }

        // Code knowledge 2+: check your own work against the code book. It does not count as an inspection.
        void SelfCheck()
        {
            held = null;
            lastReport = Inspector.Inspect(job, edition);
            lastReportIsSelfCheck = true;
            Work(WorkAction.Test);
            Say(lastReport.Passed ? "Self-check: you can't find anything wrong. Call the inspector." : $"Self-check: you spot {lastReport.Violations.Count} problem(s).");
        }

        bool lastReportIsSelfCheck;
        bool ShowRedTagHints => profile.Rank == Rank.Apprentice || profile.Level(Skill.CodeKnowledge) >= 3;

        // ================= UI =================

        GUIStyle wrap, title, small, good, warn, danger, worldLabel, breakerLabel, knockoutLabel, materialLabel, mainLabel;
        static readonly Color LabelBlue = new Color(0.4f, 0.72f, 1f);   // bright blue: the color of every label in the world but the breakers' and the main's

        void Styles()
        {
            if (wrap != null) return;
            wrap = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 14, richText = true };
            title = new GUIStyle(wrap) { fontSize = 18, fontStyle = FontStyle.Bold };
            small = new GUIStyle(wrap) { fontSize = 12 };
            good = new GUIStyle(wrap); good.normal.textColor = new Color(0.55f, 0.95f, 0.55f);
            warn = new GUIStyle(wrap); warn.normal.textColor = new Color(1f, 0.8f, 0.35f);
            danger = new GUIStyle(wrap); danger.normal.textColor = new Color(1f, 0.45f, 0.4f);
            worldLabel = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            worldLabel.normal.textColor = LabelBlue;   // every label in the world is blue, except the breakers' amps and MAIN ON/OFF
            breakerLabel = new GUIStyle(worldLabel);
            breakerLabel.normal.textColor = Color.white;
            knockoutLabel = new GUIStyle(worldLabel) { fontSize = 14 };
            materialLabel = new GUIStyle(worldLabel) { fontSize = 13 };
            mainLabel = new GUIStyle(worldLabel) { fontSize = 13 };
            materialLabel.normal.textColor = LabelBlue;
        }

        void OnGUI()
        {
            if (job == null) return;
            Styles();
            GUI.matrix = Matrix4x4.identity;
            var e = Event.current;
            rawMouse = e.mousePosition;
            float s = Screen.height / 900f;
            shiftHeld = e.shift;
            HandleKeys(e);
            if (!PanelsShown && GUIUtility.keyboardControl != 0) GUIUtility.keyboardControl = 0;   // the directory box is hidden: stop typing in it

            bool windowOpen = careerOpen || lastPayout != null || truckOpen || boardOpen;
            bool overScene = !windowOpen && cam != null && (LookLocked || cam.pixelRect.Contains(ScreenMouse()));
            // left click acts; right-drag looks around; a right click without dragging puts things down
            if (e.type == EventType.MouseDown && overScene)
            {
                GUIUtility.keyboardControl = 0;   // clicking the scene ends typing in the directory box
                if (e.button == 0) HandleSceneClick(0);
                if (e.button == 1) rightDrag = 0f;
                e.Use();
            }
            if (e.type == EventType.MouseDrag && e.button == 1 && !windowOpen && !LookLocked)
            {
                if (walkMode) { fpYaw += e.delta.x * 0.25f; fpPitch = Mathf.Clamp(fpPitch + e.delta.y * 0.25f, -80f, 85f); }
                else OrbitBy(e.delta);
                rightDrag += e.delta.magnitude; e.Use();
            }
            if (e.type == EventType.MouseUp && e.button == 1 && overScene) { if (rightDrag < 4f) HandleSceneClick(1); e.Use(); }
            if (e.type == EventType.ScrollWheel && overScene)
            {
                if (walkMode) fpFov = Mathf.Clamp(fpFov + e.delta.y * 2f, 22f, 70f);   // lean in on small terminals
                else Zoom(e.delta.y);
                e.Use();
            }

            // hover tooltip
            hoverText = null;
            if (overScene && cam != null)
            {
                var hc = RaycastClickable();
                if (hc != null) hoverText = TooltipFor(hc);
            }

            DrawWorldLabels();

            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float vw = Screen.width / s;
            // with a window up (career, truck, payday) the side panels step aside, so a click on the window can't land on a
            // panel button underneath it; the walking HUD has no buttons, so it stays
            if (PanelsShown && !windowOpen)
            {
                LeftPanel(new Rect(0, 0, LeftPanelW, 900));
                RightPanel(new Rect(vw - RightPanelW, 0, RightPanelW, 900));
            }
            else DrawWalkHud(vw);
            if (!windowOpen) DrawMeterReadout(vw);
            if (careerOpen) DrawCareerWindow(vw);
            else if (boardOpen && lastPayout == null) DrawJobBoard(vw);
            else if (truckOpen) DrawTruckWindow(vw);
            else if (lastPayout != null) DrawPayday(vw);

            if (hoverText != null)
            {
                var m = (LookLocked ? new Vector2(Screen.width / 2f, Screen.height / 2f) : rawMouse) / s;
                var size = small.CalcSize(new GUIContent(hoverText));
                GUI.Box(new Rect(m.x + 16, m.y + 10, Mathf.Min(size.x + 12, 360), 24), "");
                GUI.Label(new Rect(m.x + 22, m.y + 12, 360, 24), hoverText, small);
            }
            // a zap flashes the screen white-blue, then red
            float since = Time.time - zapTime;
            if (since < 0.5f)
            {
                var old = GUI.color;
                GUI.color = since < 0.08f ? new Color(0.8f, 0.9f, 1f, 0.7f) : new Color(1f, 0.1f, 0.05f, 0.35f * (1f - since / 0.5f));
                GUI.DrawTexture(new Rect(0, 0, Screen.width / s, Screen.height / s), Texture2D.whiteTexture);
                GUI.color = old;
            }
            // the payoff button sits right in the middle of the bottom of the view, where it can't scroll away
            if (CanFinish && !windowOpen)
            {
                float mid = PanelsShown ? LeftPanelW + (vw - LeftPanelW - RightPanelW) / 2f : vw / 2f;
                var old = GUI.color; GUI.color = new Color(0.55f, 1f, 0.55f);
                if (GUI.Button(new Rect(mid - 170, 900 - 72, 340, 50), "<b>Finish job and get paid (F)</b>", new GUIStyle(GUI.skin.button) { fontSize = 18, richText = true })) FinishJob();
                GUI.color = old;
            }
            if (heldItem != null && overScene)
            {
                var m = (LookLocked ? new Vector2(Screen.width / 2f, Screen.height / 2f) : rawMouse) / s;
                GUI.Label(new Rect(m.x + 18, m.y - 22, 360, 22), "In hand: " + heldItem.Name, good);
            }
        }

        string TooltipFor(Clickable c)
        {
            if (Site != null && RoughTooltip(c.Target) is string rough) return rough;
            if (c.Target is ReceptacleRef rr) return ReceptacleTooltip(rr);
            if (c.Target as string == "charger")
                return $"Wall charger, current switch at {job.ChargerSetting} A (the owner asked for {job.ChargerRequested} A): click to change";
            if (!string.IsNullOrEmpty(c.Tooltip) && !(c.Target is Terminal)) return c.Tooltip;
            if (c.Target is Conductor bw && IsBoxWire(bw)) return BoxWireTip(bw);
            if (c.Target is Terminal bt && job.Box != null && job.Box.Has(bt)) return TermTip(bt);
            if (c.Target is Conductor cd) return Describe(cd) + (cd.LandedOn != null ? $" on {cd.LandedOn.Id}" + (cd.LandedOn.Torqued ? ", torqued" : ", not torqued") : "");
            if (c.Target is Terminal t)
            {
                string state = t.Landed.Count == 0 ? "" : t.Torqued ? " - torqued" : " - not torqued";
                return c.Tooltip + state;
            }
            return c.Tooltip;
        }

        void DrawWorldLabels()
        {
            if (cam == null) return;
            foreach (var (pos, text) in worldLabels) WorldLabel(pos, text);
            DrawEquipLabels();
            DrawPickupLabels();
            DrawBoxLabels();
            if (worldLabelsBucket.text != null) WorldLabel(worldLabelsBucket.at, worldLabelsBucket.text);
            if (bucketShown) WorldLabel(new Vector3(bucketPos.x, FloorY + 0.5f, bucketPos.z), "Your bucket", materialLabel, 120);
            if (mainHandle != null)
            {
                mainLabel.normal.textColor = powered ? new Color(1f, 0.45f, 0.4f) : new Color(0.55f, 0.95f, 0.55f);
                WorldLabel(mainHandle.position + new Vector3(0f, 0.024f, -0.02f), powered ? "MAIN ON" : "MAIN OFF", mainLabel, 110);
            }
            // holding the Romex or a connector: point out where it goes in
            DrawRoughLabels();
            if (Site == null && heldItem != null && (heldItem.Kind == HeldKind.Cable || heldItem.Kind == HeldKind.Connector))
            {
                string hint = heldItem.Kind == HeldKind.Connector
                    ? (job.Cable.ConnectorInstalled ? "Knockout (connector already in)" : "KNOCKOUT: click to install connector")
                    : "KNOCKOUT: click to pull cable in";
                WorldLabel(new Vector3(CableExit.x, 0.43f, -0.04f), hint, knockoutLabel, 260);
            }
            WorldLabel(new Vector3(0, 0.47f, -0.02f), job.Panel.IsServiceEquipment ? "From utility meter" : "Feeder from outdoor service disconnect");
            // label sits beside the ground wire on the left, not by the incoming Romex
            WorldLabel(new Vector3(GroundBarX + 0.06f, 0.385f, -0.02f), job.Panel.IsServiceEquipment ? "Copper GEC to ground rods" : "Copper feeder ground (EGC)");
            foreach (var slot in job.Panel.Slots.Where(x => x.Breaker != null && x.PrimaryPole == null))
            {
                // amperage printed beside the breaker handle, e.g. "15A": to the left on the left column, to the right on the right column
                var hp = ActiveHandle(slot).position;
                var p = hp + new Vector3(hp.x < 0 ? -0.018f : 0.018f, 0f, -0.006f);
                WorldLabel(p, slot.Breaker.Amps + "A", breakerLabel, 120);
            }
        }

        void WorldLabel(Vector3 world, string text) => WorldLabel(world, text, worldLabel, 120);

        void WorldLabel(Vector3 world, string text, GUIStyle style, float width)
        {
            bool inHouse = walkMode ? !InGarage && !Outside : boxView && boxRoom != null;
            if (inHouse && world.z > -4.1f) return;    // garage labels don't show through the house walls
            if (!inHouse && world.z < -4.1f) return;   // nor the house's (the box, your bucket) through the garage wall
            if (HiddenByAdditionWall(world)) return;   // the bonus room's labels stay on their side of the garage wall
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0 || !cam.pixelRect.Contains(new Vector2(sp.x, sp.y))) return;
            var r = new Rect(sp.x - width / 2, Screen.height - sp.y - 11, width, 22);
            if (style != worldLabel && style != breakerLabel)
            {
                // dark backing so the hint stands out against the gray can
                var old = GUI.color; GUI.color = new Color(0, 0, 0, 0.65f);
                GUI.DrawTexture(new Rect(r.x + 10, r.y, r.width - 20, r.height), Texture2D.whiteTexture);
                GUI.color = old;
            }
            GUI.Label(r, text, style);
        }

        void LeftPanel(Rect r)
        {
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 20));
            leftScroll = GUILayout.BeginScrollView(leftScroll);   // long work orders and the EV settings can run past the bottom
            DrawCareerHud();
            GUILayout.Space(4);
            GUILayout.Label(job.Title, title);
            GUILayout.Label($"Customer: {job.Customer}, {housePlan?.Name ?? "a ranch"}", small);
            if (job.IsRepair)
            {
                GUILayout.Label("<b>The owner says:</b> " + job.Complaint, wrap);
                GUILayout.Label($"Service call fee: ${job.Fee}. Track it down with your meter (bonus), fix it, put every breaker back on, and finish the call.", small);
            }
            else GUILayout.Label("Work order: " + job.WorkOrder, small);
            if (job.Kind == CircuitKind.EvCharger)
            {
                GUILayout.Label($"<b>Charger current setting</b> (switch inside the charger): {job.ChargerSetting} A", wrap);
                int cur = System.Array.IndexOf(Job.ChargerSettings, job.ChargerSetting);
                int pick = GUILayout.Toolbar(cur, Job.ChargerSettings.Select(a => a + "A").ToArray());
                if (pick != cur) SetCharger(Job.ChargerSettings[pick]);
            }
            GUILayout.Label(job.Panel.IsServiceEquipment
                ? "2023 NEC: this panel is the service disconnect. The utility feeds it directly and the grounding electrode conductor runs to the ground rods."
                : "2026 NEC: the house now has an outdoor emergency service disconnect, which feeds this panel. That makes it a feeder panel: neutrals and grounds stay separate here.", small);

            GUILayout.Space(6);
            GUILayout.Label("<b>Code era</b>" + (job.IsRepair ? " (set for this call; it changes on the next work order)" : ""), wrap);
            int era = GUILayout.Toolbar(edition == CodeEdition.NEC2026 ? 0 : 1, new[] { "2026 NEC", "2023 NEC" });
            var newEd = era == 0 ? CodeEdition.NEC2026 : CodeEdition.NEC2023;
            if (newEd != edition && job.IsRepair) { edition = newEd; Say($"Code era set to the {Inspector.EditionName(edition)} for your next work order."); }
            else if (newEd != edition) { edition = newEd; Levels.ApplyEdition(job, edition); ClearResults(); RefreshVisuals(); Say($"Code era changed to the {Inspector.EditionName(edition)}. Call the inspector again, then run the day."); }

            GUILayout.Space(6);
            GUILayout.Label("<b>In your hand</b>", wrap);
            GUILayout.Label(heldItem != null ? heldItem.Name : held != null ? $"The {Describe(held)}" : "Nothing", heldItem != null || held != null ? good : small);
            if (heldItem != null && GUILayout.Button("Put it back")) PutBack();

            GUILayout.Space(6);
            GUILayout.Label("<b>Look at</b>", wrap);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Panel")) ViewPanel();
            if (GUILayout.Button("Table")) ViewTable();
            if (GUILayout.Button("Tool belt")) ViewBag();
            if (GUILayout.Button("Van")) ViewVan();
            if (job.IsDeviceJob && GUILayout.Button("Box")) ViewBox();
            if (job.IsRoughJob && GUILayout.Button("Room")) ViewAddition();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Truck stock, supply house and upgrades (T)")) OpenTruck(TruckTab.Stock);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(walkMode ? "Inspect view (V)" : "Walk (V)")) ToggleWalk();
            if (walkMode && CanLockLook && GUILayout.Button("Back to walking (Tab)")) { cursorFree = false; GUIUtility.keyboardControl = 0; }
            GUILayout.EndHorizontal();

            // the box you're working in (on a service call, once you've found it and opened it up)
            if (job.Box != null && (job.IsDeviceJob || !job.Box.PlateOn)) DrawBoxPanel();
            if (job.IsRoughJob) DrawRoughPanel();
            else if (job.IsDeviceJob)
            {
                GUILayout.Space(6);
                GUILayout.Label($"Materials off your truck: ${job.MaterialCost}", wrap);
                GUILayout.Label(tableDevices.Count + tableBags.Count == 0
                    ? "Your bucket is empty. Walk out to your van in the driveway and bring in what this job needs."
                    : "In your bucket: " + BucketSummary() + ".", small);
                GUILayout.Space(8);
                if (GUILayout.Button(inspectionCalls == 0 ? "Call the inspector" : $"Call the inspector (call #{inspectionCalls + 1})", GUILayout.Height(34))) CallInspector();
                if (profile.Level(Skill.CodeKnowledge) >= 2 && GUILayout.Button("Self-check against the code book")) SelfCheck();
            }
            else if (!job.IsRepair)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>Panel directory</b> for your new breaker", wrap);
                var label = GUILayout.TextField(job.DirectoryLabel, 30);
                if (label != job.DirectoryLabel) { job.DirectoryLabel = label; ClearIfChanged(); }
                GUILayout.Label("Press Enter when you're done typing.", small);

                GUILayout.Space(6);
                GUILayout.Label($"Materials off your truck: ${job.MaterialCost}" + (job.CableRun ? $"  ({job.CableFeet} ft of {job.Cable.Def.Short})" : ""), wrap);
                GUILayout.Label(tableBreakers.Count + tableCables.Count + tableBags.Count == 0
                    ? "The table is empty. Walk out to your van in the driveway and bring in what this job needs."
                    : $"On the table: {tableBreakers.Count} breaker(s), {tableCables.Count} coil(s), {tableBags.Count} bag(s).", small);
                GUILayout.Space(8);
                if (GUILayout.Button(inspectionCalls == 0 ? "Call the inspector" : $"Call the inspector (call #{inspectionCalls + 1})", GUILayout.Height(34))) CallInspector();
                if (profile.Level(Skill.CodeKnowledge) >= 2 && GUILayout.Button("Self-check against the code book")) SelfCheck();
            }
            GUILayout.Space(4);
            DrawLeverStatus();
            if (CanFinish)
            {
                var old = GUI.color; GUI.color = new Color(0.55f, 1f, 0.55f);
                if (GUILayout.Button(job.IsRepair ? "Finish the call and get paid" : "Finish job and get paid", GUILayout.Height(38))) FinishJob();
                GUI.color = old;
            }
            else
            {
                GUI.enabled = false;
                GUILayout.Button(job.IsRepair ? "Finish the call and get paid" : "Finish job and get paid", GUILayout.Height(38));
                GUI.enabled = true;
                GUILayout.Label("Next: " + FinishBlocker(), warn);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start this job over")) NewJob(false);
            if (GUILayout.Button("Skip / pick work (N)")) boardOpen = true;
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void RightPanel(Rect r)
        {
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 20));
            GUILayout.Label(status, wrap);
            GUILayout.Space(6);
            // what's left before you can get paid
            bool ran = lastPower != null && lastPower.Satisfied;
            GUILayout.Label("<b>To get paid</b>", wrap);
            if (job.IsRepair) DrawRepairChecklist();
            else if (job.IsRoughJob) DrawRoughChecklist();
            else if (job.IsDeviceJob) DrawDeviceChecklist();
            else
            {
                GUILayout.Label((approved ? "[x] " : "[  ] ") + "Inspector signed off", approved ? good : small);
                if (GenJob) GUILayout.Label((!powered && NewCircuitOn ? "[x] " : "[  ] ") + "On the generator: main OFF, generator breaker ON", !powered && NewCircuitOn ? good : small);
                else GUILayout.Label((powered && NewCircuitOn ? "[x] " : "[  ] ") + "Main ON and your breaker ON", powered && NewCircuitOn ? good : small);
                GUILayout.Label((ran ? "[x] " : "[  ] ") + (job.Kind == CircuitKind.EvCharger ? "Overnight charge ran as ordered" : "The day ran safely"), ran ? good : small);
            }
            GUILayout.Space(6);
            logScroll = GUILayout.BeginScrollView(logScroll, GUILayout.Height(560));
            if (lastReport != null)
            {
                GUILayout.Label((lastReportIsSelfCheck ? "Your self-check" : "Inspection") + $" under the {Inspector.EditionName(lastReport.Edition)}: {lastReport.RulesChecked} rules checked", title);
                if (lastReport.Passed) GUILayout.Label(lastReportIsSelfCheck ? "Nothing wrong that you can see." : "PASSED. No violations.", good);
                foreach (var v in lastReport.Violations)
                    GUILayout.Label(ShowRedTagHints || lastReportIsSelfCheck
                        ? $"<b>{(lastReportIsSelfCheck ? "PROBLEM" : "RED TAG")}  {v.Section}</b>\n{v.Message}"
                        : $"<b>RED TAG  {v.Section}</b>\n{v.Title}. (Raise Code knowledge to 3 for the inspector's full notes.)", danger);
            }
            if (lastPower != null)
            {
                GUILayout.Label(job.Kind == CircuitKind.EvCharger ? "Power test: an overnight charge" : job.Kind == CircuitKind.Surge ? "Power test: the protector's status lights" : job.Kind == CircuitKind.GenInlet ? "Power test: the house on the generator" : $"Power test: a day in the {job.Room.ToLowerInvariant()}", title);
                if (profile.Has("ohmline-clamp")) GUILayout.Label($"Clamp meter on your hot: peak {lastPower.PeakAmps:0.0} A", warn);
                foreach (var ev in lastPower.Events)
                    GUILayout.Label(ev.Text, ev.Severity == EventSeverity.Good ? good : ev.Severity == EventSeverity.Danger ? danger : ev.Severity == EventSeverity.Warning ? warn : wrap);
                GUILayout.Label(lastPower.Safe ? "Result: safe." : "Result: UNSAFE.", lastPower.Safe ? good : danger);
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            if (job.IsRoughJob) { GUILayout.Label($"<b>{GameVersion.GameName}: how to play</b>   ({GameVersion.Title})\n" + RoughHowTo, small); GUILayout.EndArea(); return; }
            if (job.Box != null && (job.IsDeviceJob || !job.Box.PlateOn)) { GUILayout.Label($"<b>{GameVersion.GameName}: how to play</b>   ({GameVersion.Title})\n" + BoxHowTo, small); GUILayout.EndArea(); return; }
            GUILayout.Label($"<b>{GameVersion.GameName}: how to play</b>   ({GameVersion.Title})\n" +
                "The panel starts live. You can work hot, but slips and live terminals zap you (energy and pay). Click the main breaker's lever to turn it off, and back on when you're done. Click your breaker's lever to turn it on; a tripped lever resets by clicking it to OFF, then ON.\n" +
                "Your van is in the driveway, out the open garage door. Click it (or press T beside it) to put this job's materials on the table, buy stock at the supply house, and upgrade the van. Each job's breaker, cable and connector come off the truck when you finish.\n" +
                "Your tools are on your belt. Click something to pick it up; right-click puts it back.\n" +
                "Breaker: click an empty space. A 2-pole breaker (240 V) takes that space and the one below it. Cable coil or connector: click the knockout at the top right. MC cable needs an MC connector; 8 and 6 AWG need the 3/4 in size.\n" +
                "240 V jobs on 2-wire cable use the white as a second hot: wrap it with the tape on your belt. On 3-wire cable (black, red, white) cap the one the circuit doesn't use with a wire nut. Dryers and ranges use all four.\n" +
                "Empty hand: click a wire end, then a terminal to land it. Click your breaker to take it out.\n" +
                "Screwdriver: click a terminal to tighten it. Only the torque screwdriver meets 110.14(D); loose screws glow orange, torqued ones get a green torque-seal mark.\n" +
                "Pen: beeps near anything live. Multimeter: click a point for the red probe and another for the black, or click a receptacle for all three readings; M switches volts and ohms (ohms with the power off). Clamp meter: click a conductor.\n" +
                "Service calls: test receptacles in the room the owner names, then work back to the panel. Volts across one connection (a wire and its own screw) means a bad connection: tighten it. Empty hand on a GFCI presses TEST or RESET.\n" +
                "Energy drains as you work; low energy means fumbles. Buzz pouches, water and lunch refill it. More than 2 pouches a day makes fine work jittery.\n" +
                "Walking: WASD move, Shift run, mouse look, left click or E to use, right click or Q to put back, 1-7 grab a tool from your belt (or look down and click it), Tab frees the mouse for these menus, V switches to the inspect camera (right-drag orbit, scroll zoom). Scroll while walking to lean in.", small);
            GUILayout.EndArea();
        }
    }
}
