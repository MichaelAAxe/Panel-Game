// Service work (v1.0): the meter socket on the garage's driveway wall, the SEU up to the weatherhead, the service
// drop from the utility pole, and your extension ladder.
//  - Kill it: main OFF (so you never cut under load), ladder up, climb, cut the drop loose at the weatherhead
//    (both legs, then the neutral).
//  - Ringless socket: the cover holds the meter in, so the cover comes off first, then the meter pulls straight out.
//  - Old socket down, new 200 A socket up: line SEU on top (L1, L2), load SEU on the bottom (T1, T2), both bare
//    neutrals and the #4 copper GEC on the neutral block. Torque every lug.
//  - Meter in, cover on, back up the ladder: tap the drop on with insulated multi-tap connectors, neutral first.
// In real life the utility cuts and re-taps the drop (or pulls the meter for you): the work order says so.
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public partial class GameController
    {
        bool onLadder;
        const float LadderEyeY = FloorY + 2.62f;
        // the ladder leans on the wall past the socket, its feet out on the driveway
        static readonly Vector3 LadderFoot = new Vector3(-4.06f, FloorY, 0.18f), LadderTop = new Vector3(-3.36f, FloorY + 3.0f, 0.18f);
        static readonly Vector3 LadderStand = new Vector3(-4.02f, LadderEyeY, 0.18f);
        static readonly Vector3 PoleAt = new Vector3(-12.6f, FloorY, 3.6f);
        const float WeatherheadY = 1.42f;   // rig-local height of the weatherhead above the socket's center

        bool ServiceJob => job?.Box != null && job.Box.Place == BoxPlace.Service;

        void SetUpServiceSite()
        {
            // the socket on the driveway wall between the big door and the garage's back corner
            boxPos = new Vector3(-3.335f, FloorY + 1.5f, -0.42f);
            boxRot = Quaternion.LookRotation(Vector3.right);
            boxLayer = 0;
            bucketPos = new Vector3(-3.95f, FloorY, -0.95f);
            onLadder = false;
        }

        static DiscBox SocketGeom(DeviceDef d) => d.Amps >= 200
            ? new DiscBox { W = 0.14f, Top = 0.2f, Bot = -0.24f, Deep = 0.11f, LineY = 0.135f, BladeY = 0f, LoadY = -0.165f, LugX = 0.05f }
            : new DiscBox { W = 0.12f, Top = 0.17f, Bot = -0.2f, Deep = 0.1f, LineY = 0.115f, BladeY = 0f, LoadY = -0.14f, LugX = 0.045f };

        /// <summary>Rig-local point for a world point.</summary>
        Vector3 RL(Vector3 world) => boxRig.InverseTransformPoint(world);

        void BuildServiceSite(DeviceBox b)
        {
            var t = boxRig;
            var d = b.Current;
            var g = SocketGeom(d?.Def ?? Devices.Get("meter200"));
            float top = d != null ? g.Top : 0.2f, bot = d != null ? g.Bot : -0.24f;
            var alum = bm.Tin;

            // ---- the SEU up the siding to the weatherhead, strapped every couple of feet ----
            float seuR = 0.011f;
            StaticBoxTube("SEU to the weatherhead", new[] { new Vector3(0, top + 0.01f, -0.02f), new Vector3(0, WeatherheadY - 0.04f, -0.02f) }, seuR, bm.InsBlack);
            for (float y = top + 0.25f; y < WeatherheadY - 0.1f; y += 0.45f)
                Cube("SEU strap", t, new Vector3(0, y, -0.02f), new Vector3(0.04f, 0.012f, 0.026f), bm.Steel);
            Rod("Weatherhead", t, new Vector3(0, WeatherheadY, -0.024f), Vector3.up, 0.05f, 0.06f, bm.WpGray);
            Cube("Weatherhead cap", t, new Vector3(0, WeatherheadY + 0.035f, -0.03f), new Vector3(0.07f, 0.012f, 0.07f), bm.WpGray);
            // the drop's dead-end: a clevis and insulator on the wall above the weatherhead
            var clevis = new Vector3(0.0f, WeatherheadY + 0.22f, -0.04f);
            Cube("Clevis bracket", t, clevis + new Vector3(0, 0, 0.02f), new Vector3(0.03f, 0.05f, 0.04f), bm.Steel);
            Rod("Insulator", t, clevis, Vector3.up, 0.035f, 0.04f, bm.Insulator);
            var pole = RL(PoleAt + new Vector3(0.18f, 6.9f, 0));
            // the triplex sags from the pole to the clevis
            var drop = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float s = i / 12f;
                drop.Add(Vector3.Lerp(pole, clevis, s) + new Vector3(0, -0.55f * 4f * s * (1f - s), 0));
            }
            StaticBoxTube("Service drop", drop, 0.008f, bm.InsBlack);
            BuildPole();

            // ---- the drip loops and the taps (or cut ends) under the weatherhead ----
            string[] legs = { "H", "N", "H2" };
            for (int i = 0; i < 3; i++)
            {
                string w = legs[i];
                bool tapped = b.DropTapped.Contains(w);
                float x = (i - 1) * 0.07f;
                var seuEnd = new Vector3(x * 0.4f, WeatherheadY + 0.04f, -0.03f);
                var tap = new Vector3(x, WeatherheadY - 0.06f, -0.16f);
                var mat = w == "N" ? alum : bm.InsBlack;
                StaticBoxTube("SEU drip loop", new[] { seuEnd, seuEnd + new Vector3(0, 0.03f, -0.02f), tap + new Vector3(0, 0.05f, 0.04f), tap + new Vector3(0, 0, 0.012f) }, 0.0045f, mat);
                var dropEnd = tapped ? tap + new Vector3(0, 0, -0.012f) : tap + new Vector3(x * 0.3f, -0.07f, -0.05f);
                StaticBoxTube("Drop conductor", new[] { clevis + new Vector3(x * 0.2f, -0.01f, -0.01f), clevis + new Vector3(x, -0.08f, -0.08f), dropEnd + new Vector3(0, 0.05f, -0.03f), dropEnd }, 0.0045f, mat);
                if (tapped)
                {
                    Cube("Multi-tap connector", t, tap, new Vector3(0.03f, 0.05f, 0.03f), bm.InsBlack);
                    Cube("Tap port caps", t, tap + new Vector3(0, 0.0f, -0.016f), new Vector3(0.024f, 0.04f, 0.003f), bm.SteelDark);
                }
                else
                {
                    Cube("Cut end", t, tap + new Vector3(0, 0, 0.014f), new Vector3(0.008f, 0.008f, 0.004f), alum);
                    Cube("Cut end", t, dropEnd, new Vector3(0.008f, 0.008f, 0.004f), alum);
                }
                string name = w == "N" ? "neutral (bare messenger)" : w == "H" ? "leg A" : "leg B";
                Hit(t, tap + new Vector3(0, -0.01f, -0.01f), new Vector3(0.05f, 0.09f, 0.06f), new BoxPart { What = "tap" + w },
                    tapped ? $"Service drop {name}, tapped to the SEU (from the ladder: cut it loose)" : $"Service drop {name}, cut loose (from the ladder: tap it back on)");
                boxLabels.Add((tap + new Vector3(0, -0.06f, -0.02f), w == "N" ? "N" : w == "H" ? "A" : "B"));
            }

            // ---- the ladder ----
            BuildLadder();

            // ---- below the socket: the load side and the grounding electrode conductor ----
            if (edition == CodeEdition.NEC2026)
            {
                var sd = new Vector3(0.0f, -0.62f, -0.06f);
                Cube("Service disconnect", t, sd, new Vector3(0.22f, 0.3f, 0.11f), bm.WpGray);
                LabelPlate(t, sd + new Vector3(0, 0.08f, -0.0558f), new Vector2(0.12f, 0.05f), new Color(0.95f, 0.95f, 0.92f), new Color(0.06f, 0.06f, 0.06f),
                    "SERVICE DISCONNECT", "SPARKZ  200 A  120/240 V", "SUITABLE FOR USE AS SERVICE EQUIPMENT");
                DangerLabel(t, sd + new Vector3(0, -0.06f, -0.0558f), 0.09f);
                boxLabels.Add((sd + new Vector3(0, 0.2f, -0.06f), "SERVICE DISCONNECT"));
                StaticBoxTube("SEU to the service disconnect", new[] { new Vector3(-0.03f, bot - 0.01f, -0.03f), new Vector3(-0.03f, sd.y + 0.15f, -0.03f) }, seuR, bm.InsBlack);
            }
            else
            {
                // into the wall through a sill plate, to the panel inside
                StaticBoxTube("SEU into the wall", new[] { new Vector3(-0.03f, bot - 0.01f, -0.03f), new Vector3(-0.03f, bot - 0.2f, -0.03f), new Vector3(-0.03f, bot - 0.2f, 0.03f) }, seuR, bm.InsBlack);
                Cube("Sill plate", t, new Vector3(-0.03f, bot - 0.2f, -0.004f), new Vector3(0.06f, 0.05f, 0.008f), bm.WpGray);
            }
            var rod = new Vector3(0.12f, -FloorYFromBox() + 0.03f, -0.12f);
            StaticBoxTube("GEC to the ground rods", new[] { new Vector3(0.05f, bot - 0.01f, -0.03f), new Vector3(0.05f, bot - 0.1f, -0.03f), rod + new Vector3(0, 0.12f, 0.08f), rod + new Vector3(0, 0.03f, 0) }, 0.0025f, bm.Copper);
            Rod("Ground rod", t, rod, Vector3.up, 0.016f, 0.06f, bm.Copper2);
            Cube("Acorn clamp", t, rod + new Vector3(0, 0.03f, 0), new Vector3(0.025f, 0.02f, 0.025f), bm.Copper2);

            // cable anchors in the socket: line from the top hub, load and GEC out the bottom
            if (b.Line != null) for (int k = 0; k < b.Line.Wires.Count; k++) boxAnchor[b.Line.Wires[k]] = new Vector3((k - 1) * 0.008f, top - 0.012f, -0.03f);
            if (b.Load != null) for (int k = 0; k < b.Load.Wires.Count; k++) boxAnchor[b.Load.Wires[k]] = new Vector3(-0.03f + (k - 1) * 0.008f, bot + 0.012f, -0.03f);
            if (b.GecCable != null) boxAnchor[b.GecCable.Wire("G")] = new Vector3(0.05f, bot + 0.012f, -0.03f);

            if (d == null)
            {
                Hit(t, new Vector3(0, -0.02f, -0.004f), new Vector3(0.3f, 0.44f, 0.01f), new BoxPart { What = "wallspot" }, "Where the meter socket goes (hold the new socket and click here)");
                BuildMeter(b, g);
                BuildSocketCover(b, g, null);
                return;
            }

            // ---- the socket: a gray can, line lugs on top, the jaws, the neutral block, load lugs on the bottom ----
            bool old = d.Old;
            var can = old ? bm.SteelDark : bm.WpGray;
            float sw = g.W, deep = g.Deep, cy = (top + bot) / 2f, hgt = top - bot;
            Cube("Socket back", t, new Vector3(0, cy, -0.001f), new Vector3(sw * 2f, hgt, 0.002f), can);
            Cube("Socket side", t, new Vector3(-sw, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), can);
            Cube("Socket side", t, new Vector3(sw, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), can);
            Cube("Socket top", t, new Vector3(0, top, -deep / 2f), new Vector3(sw * 2f + 0.01f, 0.003f, deep + 0.008f), can);
            Cube("Socket bottom", t, new Vector3(0, bot, -deep / 2f), new Vector3(sw * 2f, 0.002f, deep), can);
            Rod("Top hub", t, new Vector3(0, top + 0.012f, -0.03f), Vector3.up, 0.04f, 0.025f, can);
            if (old) Cube("Rust streak", t, new Vector3(-sw * 0.5f, cy - 0.05f, -0.003f), new Vector3(0.05f, hgt * 0.6f, 0.001f), bm.Burnt);
            Cube("Jaw block", t, new Vector3(0, g.BladeY, -0.02f), new Vector3(0.12f, 0.1f, 0.03f), bm.Insulator);
            foreach (var (jx, jy) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                bool burned = old && d.WornOut && jx < 0 && jy > 0;
                Cube("Meter jaw", t, new Vector3(jx * 0.035f, g.BladeY + jy * 0.03f, -0.04f), new Vector3(0.01f, 0.022f, 0.016f), burned ? bm.Burnt : bm.Tin);
            }
            Hit(t, new Vector3(0, cy, -0.004f), new Vector3(sw * 2f, hgt, 0.006f), new BoxPart { What = "body", Device = d },
                old ? "The old meter socket (once the meter's out and the wires are off, empty hand takes it down)" : "The new meter socket, screwed to the wall");
            foreach (var code in new[] { "L1", "L2", "T1", "T2" })
            {
                var term = d.T(code);
                bool line = code[0] == 'L';
                var at = new Vector3(code[1] == '1' ? -g.LugX : g.LugX, line ? g.LineY : g.LoadY, -0.036f);
                Cube("Lug", t, at, new Vector3(0.018f, 0.016f, 0.016f), bm.Tin);
                Rod("Lug screw", t, at + new Vector3(0, 0, -0.0088f), Vector3.back, 0.008f, 0.0016f, bm.Nickel);
                boxTerm[term] = at;
                boxTermFrom[term] = line ? Vector3.up : Vector3.down;
                Hit(t, at + new Vector3(0, 0, -0.004f), new Vector3(0.02f, 0.02f, 0.016f), term, TermTip(term));
            }
            var nb = d.T("NB");
            var nat = new Vector3(sw - 0.03f, g.BladeY - 0.06f, -0.02f);
            Cube("Neutral block", t, nat, new Vector3(0.012f, 0.07f, 0.012f), alum);
            for (int i = 0; i < 3; i++) Rod("Neutral lug screw", t, nat + new Vector3(-0.007f, (i - 1) * 0.018f, 0), Vector3.left, 0.007f, 0.0016f, bm.Nickel);
            boxTerm[nb] = nat;
            boxTermFrom[nb] = Vector3.left;
            Hit(t, nat, new Vector3(0.018f, 0.076f, 0.018f), nb, TermTip(nb));
            boxLabels.Add((new Vector3(0, g.LineY + 0.022f, -0.05f), "LINE  L1 L2"));
            boxLabels.Add((new Vector3(0, g.LoadY - 0.024f, -0.05f), "LOAD  T1 T2"));
            boxLabels.Add((nat + new Vector3(0, 0.05f, -0.01f), "NEUTRAL"));
            BuildMeter(b, g);
            BuildSocketCover(b, g, d);
        }

        float FloorYFromBox() => boxPos.y - FloorY;

        /// <summary>The meter: in its jaws, or set down by your bucket.</summary>
        void BuildMeter(DeviceBox b, DiscBox g)
        {
            var t = boxRig;
            var at = b.MeterIn ? new Vector3(0, g.BladeY, -g.Deep - 0.04f) : RL(bucketPos + new Vector3(0.05f, 0.1f, 0.3f));
            var axis = b.MeterIn ? Vector3.back : Vector3.up;
            Rod("Meter base", t, at - axis * 0.035f, axis, 0.17f, 0.02f, bm.Steel);
            Rod("Meter glass", t, at, axis, 0.15f, 0.1f, bm.Bubble);
            Rod("Meter dial", t, at - axis * 0.01f, axis, 0.11f, 0.06f, bm.Label);
            if (b.MeterIn)
            {
                // the face plate behind the glass: the utility's name, the LCD reading and the meter's ratings
                var ink = new Color(0.06f, 0.06f, 0.06f);
                var f = at + new Vector3(0, 0, -0.0215f);
                NoCollider(Box("LCD", f + new Vector3(0, 0.012f, 0.0004f), new Vector3(0.05f, 0.016f, 0.0008f), PanelArt.Mat(new Color(0.55f, 0.6f, 0.5f), 0f, 0.7f), t));
                Print(t, "048213", f + new Vector3(0, 0.012f, -0.0004f), 0.012f, new Color(0.08f, 0.1f, 0.08f), TextAnchor.MiddleCenter, 0.046f);
                Print(t, "kWh", f + new Vector3(0.033f, 0.006f, 0), 0.006f, ink);
                Print(t, "UTILITY PROPERTY", f + new Vector3(0, 0.035f, 0), 0.006f, new Color(0.6f, 0.1f, 0.08f), TextAnchor.MiddleCenter, 0.07f, FontStyle.Bold);
                Print(t, "CL200  240 V  3W  FORM 2S\nKh 7.2  TA 30", f + new Vector3(0, -0.018f, 0), 0.0055f, ink, TextAnchor.MiddleCenter, 0.08f);
            }
            var go = new GameObject("Click meter");
            go.transform.SetParent(t, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = new Vector3(0.17f, 0.17f, 0.17f);
            MakeClickable(go, new BoxPart { What = "meter" }, b.MeterIn ? "The utility's meter (with the cover off, empty hand pulls it straight out)" : "The meter, set down by your bucket (empty hand plugs it back into the socket's jaws)");
            if (b.MeterIn) boxLabels.Add((at + new Vector3(0, 0.1f, -0.06f), "kWh"));
        }

        /// <summary>The ringless cover: on the socket around the meter, or leaning by your bucket.</summary>
        void BuildSocketCover(DeviceBox b, DiscBox g, BoxDevice d)
        {
            var t = boxRig;
            if (b.PlateOn && d != null)
            {
                float cy = (g.Top + g.Bot) / 2f, hgt = g.Top - g.Bot;
                var front = new Vector3(0, cy, -g.Deep - 0.002f);
                // a front with a round hole for the meter: drawn as four strips around the hole
                float hole = 0.085f;
                Cube("Cover", t, new Vector3(0, (g.Top + g.BladeY + hole) / 2f, front.z), new Vector3(g.W * 2f + 0.004f, g.Top - g.BladeY - hole, 0.002f), d.Old ? bm.SteelDark : bm.WpGray);
                Cube("Cover", t, new Vector3(0, (g.Bot + g.BladeY - hole) / 2f, front.z), new Vector3(g.W * 2f + 0.004f, g.BladeY - hole - g.Bot, 0.002f), d.Old ? bm.SteelDark : bm.WpGray);
                Cube("Cover", t, new Vector3(-(g.W + hole) / 2f, g.BladeY, front.z), new Vector3(g.W - hole, hole * 2f, 0.002f), d.Old ? bm.SteelDark : bm.WpGray);
                Cube("Cover", t, new Vector3((g.W + hole) / 2f, g.BladeY, front.z), new Vector3(g.W - hole, hole * 2f, 0.002f), d.Old ? bm.SteelDark : bm.WpGray);
                Cube("Sealing latch", t, new Vector3(0, g.Bot + 0.03f, front.z - 0.004f), new Vector3(0.02f, 0.03f, 0.006f), bm.Steel);
                Print(t, d.Old ? "ARCWELL  100 A" : "SPARKZ  200 A  RINGLESS", new Vector3(0, g.Top - 0.03f, front.z - 0.0013f), 0.012f, new Color(0.12f, 0.12f, 0.12f), TextAnchor.MiddleCenter, g.W * 1.7f, FontStyle.Bold);
                Print(t, "METER SOCKET  NEMA 3R", new Vector3(0, g.Top - 0.046f, front.z - 0.0013f), 0.008f, new Color(0.12f, 0.12f, 0.12f), TextAnchor.MiddleCenter, g.W * 1.7f);
                Hit(t, new Vector3(0, g.Bot + 0.05f, front.z - 0.004f), new Vector3(g.W * 2f, 0.07f, 0.01f), new BoxPart { What = "scover" }, "Meter socket cover (empty hand: lift the latch and take it off)");
                Hit(t, new Vector3(0, g.Top - 0.04f, front.z - 0.004f), new Vector3(g.W * 2f, 0.07f, 0.01f), new BoxPart { What = "scover" }, "Meter socket cover (empty hand: lift the latch and take it off)");
                return;
            }
            // off: leaning against the wall beside your bucket
            var at = RL(bucketPos + new Vector3(0.45f, 0.22f, 0.12f));
            var go = Cube("Socket cover (off)", t, at, new Vector3(0.26f, 0.42f, 0.004f), d != null && d.Old ? bm.SteelDark : bm.WpGray, Quaternion.Euler(-12f, 0, 0));
            go.AddComponent<BoxCollider>();
            MakeClickable(go, new BoxPart { What = "scover" }, "The meter socket's cover (empty hand puts it back on, once the meter's in)");
        }

        void BuildPole()
        {
            var u = new GameObject("Utility pole").transform;
            u.SetParent(boxRig, false);
            u.position = PoleAt;
            u.rotation = Quaternion.identity;
            var wood = PanelArt.Mat(new Color(0.36f, 0.27f, 0.18f), 0f, 0.2f);
            Rod("Pole", u, new Vector3(0, 4f, 0), Vector3.up, 0.28f, 8f, wood);
            Rod("Pole transformer", u, new Vector3(0.32f, 6.3f, 0), Vector3.up, 0.5f, 0.9f, bm.Steel);
            Cube("Crossarm", u, new Vector3(0, 7.6f, 0), new Vector3(0.12f, 0.1f, 2.2f), wood);
            Rod("Secondary rack", u, new Vector3(0.18f, 6.9f, 0), Vector3.up, 0.06f, 0.25f, bm.Insulator);
        }

        void BuildLadder()
        {
            var u = new GameObject("Ladder").transform;
            u.SetParent(boxRig, false);
            var axis = (LadderTop - LadderFoot);
            float len = axis.magnitude;
            u.position = LadderFoot;
            u.rotation = Quaternion.LookRotation(Vector3.Cross(axis.normalized, Vector3.forward), axis.normalized);   // local y up the rails
            var fiberglass = PanelArt.Mat(new Color(0.95f, 0.78f, 0.12f), 0f, 0.55f);
            foreach (float z in new[] { -0.21f, 0.21f })
                Cube("Ladder rail", u, new Vector3(0, len / 2f, z), new Vector3(0.03f, len, 0.025f), fiberglass);
            for (float y = 0.28f; y < len - 0.05f; y += 0.3f)
                Rod("Rung", u, new Vector3(0, y, 0), Vector3.forward, 0.03f, 0.42f, bm.Steel);
            var go = new GameObject("Click ladder");
            go.transform.SetParent(u, false);
            go.transform.localPosition = new Vector3(0, 1.0f, 0);
            go.AddComponent<BoxCollider>().size = new Vector3(0.1f, 2f, 0.46f);
            MakeClickable(go, new BoxPart { What = "ladder" }, onLadder ? "Your fiberglass extension ladder (click to climb down)" : "Your fiberglass extension ladder, footed and tied off under the weatherhead (click to climb)");
        }

        void ClimbLadder(bool up)
        {
            if (up == onLadder) return;
            if (up)
            {
                if (heldItem != null && heldItem.Kind == HeldKind.Device) { Say("Set that down first: three points of contact on a ladder."); return; }
                GoTo(Level.Main, LadderStand, 90f, null);
                onLadder = true;
                player.position = LadderStand;
                FacePoint(boxRig.TransformPoint(new Vector3(0, WeatherheadY - 0.06f, -0.16f)));
                Say("You climbed the ladder to the weatherhead. The drop's three conductors are tapped to the SEU's drip loops right in front of you: two insulated legs and the bare neutral messenger. Click the ladder to climb down.");
            }
            else
            {
                GoTo(Level.Main, new Vector3(LadderFoot.x - 0.2f, EyeY, LadderFoot.z - 0.6f), 90f, "You climbed back down the ladder.");
            }
        }

        /// <summary>Clicks on the service parts. Returns true when it handled the click.</summary>
        bool ServiceClick(BoxPart p, HeldKind kind)
        {
            var b = job.Box;
            switch (p.What)
            {
                case "ladder":
                    ClimbLadder(!onLadder);
                    return true;
                case "tapH": case "tapH2": case "tapN":
                {
                    string w = p.What.Substring(3);
                    if (!onLadder) { Say("The weatherhead is up under the eave: climb the ladder first (click it)."); return true; }
                    if (b.DropTapped.Contains(w))
                    {
                        var why = b.WhyCantCutDrop(w);
                        if (why != null) { Say(why); return true; }
                        if (powered && w != "N") { Say("Turn the main OFF first: never cut the drop under load. (Walk down and flip the main, then come back up.)"); return true; }
                        if (!Work(WorkAction.LandWire, w != "N" && !Insulated, "Your cutters bridged the live leg to the neutral messenger.")) return true;
                        b.CutDrop(w);
                        Say(w == "N" ? "You cut the neutral messenger loose last. The meter socket is dead now: check it with your meter before you open it."
                            : $"You cut {(w == "H" ? "leg A" : "leg B")} loose with your insulated cable cutters and bent the drop's end away from the SEU." + (b.DropTapped.Any(x => x != "N") ? " Now the other leg." : " Now the neutral."));
                        return true;
                    }
                    bool have = tableBags.Contains("tapline") && profile.Truck.Count("tapline") > b.TapsMade;
                    var whyT = b.WhyCantTapDrop(w, have);
                    if (whyT != null) { Say(have || whyT.StartsWith("Tap the neutral") ? whyT : whyT + " Bring the Tapline connectors from your van (Meter sockets and service at the supply house): they go in your bucket."); return true; }
                    if (b.New == null || !b.New.InBox || !b.PlateOn || !b.MeterIn || b.LooseEnds.Any())
                    { Say("Finish the socket first: every conductor landed and torqued, the meter in, the cover on. Then re-energize it."); return true; }
                    if (!Work(WorkAction.LandWire, w != "N" && b.DropTapped.Contains("N") && b.DropTapped.Count > 1 && !Insulated, "The drop's live leg touched your hand as you pushed it into the connector.")) return true;
                    b.TapDrop(w);
                    Say(w == "N" ? "You stripped the neutral messenger and the SEU's bare neutral, pushed them into a Tapline connector, torqued its set screws and capped the ports. Now the legs."
                        : $"Tapped {(w == "H" ? "leg A" : "leg B")} on with a Tapline connector: stripped, pushed in, set screws torqued, ports capped." + (b.DropTapped.Count == 3 ? " The service is back: climb down and turn the main ON." : ""));
                    return true;
                }
                case "meter":
                {
                    if (b.MeterIn)
                    {
                        var why = b.WhyCantPullMeter();
                        if (why != null) { Say(why); return true; }
                        if (powered && b.DropTapped.Count > 0) { Say("Not under load: turn the main OFF before you pull the meter (pulling it under load draws an arc across the jaws)."); return true; }
                        if (!Work(WorkAction.Test)) return true;
                        b.MeterIn = false;
                        Say("You rocked the meter out of its jaws and set it down by your bucket, glass up." + (b.DropTapped.Count > 0 ? " The line side is still live from the drop." : ""));
                    }
                    else
                    {
                        var why = b.WhyCantSetMeter();
                        if (why != null) { Say(why); return true; }
                        if (b.Current?.Old == true) { Say("Don't put the meter back in the old socket: it has a burned jaw. Replace it first."); return true; }
                        if (b.LooseEnds.Any()) { Say("Land every conductor first, then set the meter."); return true; }
                        if (!Work(WorkAction.Test)) return true;
                        b.MeterIn = true;
                        Say("You lined the meter's blades up with the jaws and pushed it in square. Now the cover.");
                    }
                    return true;
                }
                case "scover":
                {
                    if (b.PlateOn)
                    {
                        var why = b.WhyCantRemovePlate();
                        if (why != null) { Say(why); return true; }
                        if (!Work(WorkAction.Test)) return true;
                        b.PlateOn = false;
                        Say("You cut the utility's seal, lifted the latch and took the cover off. On a ringless socket the cover is what holds the meter in." + (b.MeterIn ? " The meter pulls straight out now." : ""));
                    }
                    else
                    {
                        if (b.Current == null || !b.Current.InBox) { Say("There's no socket on the wall to cover."); return true; }
                        if (!b.MeterIn) { Say("The meter goes in first: the cover holds it in."); return true; }
                        if (b.LooseEnds.Any()) { Say("A conductor is still loose in there."); return true; }
                        b.PlateOn = true;
                        Say("You put the cover on over the meter and snapped the latch shut. (The utility seals it.)");
                    }
                    return true;
                }
                case "wallspot":
                    Say(DeviceBlocker() ?? "The new meter socket goes here.");
                    return true;
            }
            return false;
        }

        /// <summary>The next step on a service job, or null to fall through to the common checks.</summary>
        string ServiceBlocker(bool onHand)
        {
            var b = job.Box;
            if (b.Old != null)
            {
                if (b.DropTapped.Count > 0)
                {
                    if (powered) return "Turn the main OFF first (never cut the drop under load).";
                    if (!onLadder) return "Climb the ladder to the weatherhead (click the ladder) and cut the drop loose.";
                    return "Cut the drop loose at the weatherhead: click each tap, both legs first (A and B), the neutral last.";
                }
                if (onLadder) return "The socket's dead. Climb down (click the ladder) and check it with your meter.";
                if (b.PlateOn) return "Take the meter socket's cover off (empty hand on it).";
                if (b.MeterIn) return "Pull the meter (empty hand on it).";
                if (b.Old.Wires.Any()) return "Take the two SEUs and the ground wire off the old socket's lugs (empty hand on each wire end).";
                return "Take the old socket off the wall (empty hand on it).";
            }
            if (b.New == null)
            {
                if (!onHand) return "Bring a 200 A meter socket from your van (T beside it): it goes in your bucket. Not on the truck? Order one at the supply house: Meter sockets and service.";
                return "Pick up the new meter socket from your bucket and click the wall where the old one was.";
            }
            if (b.LooseEnds.Any()) return "Land the conductors: the SEU from the weatherhead on LINE (L1, L2, top), the SEU going down on LOAD (T1, T2, bottom), both bare neutrals and the bare copper ground wire on the neutral block. Torque every lug.";
            if (!b.MeterIn) return "Plug the meter back in (empty hand on it, by your bucket).";
            if (!b.PlateOn) return "Put the cover back on over the meter (empty hand on it, by your bucket).";
            if (b.DropTapped.Count < 3)
            {
                if (!tableBags.Contains("tapline")) return "Bring Tapline insulated multi-tap connectors from your van (3 of them): they go in your bucket. Not on the truck? The supply house has them under Meter sockets and service.";
                if (!onLadder) return "Climb the ladder (click it) and tap the drop back on.";
                return "Tap the drop back on: the neutral first, then both legs.";
            }
            if (onLadder) return "Climb down (click the ladder).";
            return null;
        }
    }
}
