// v1.11: swap a bedroom's ceiling light for a ceiling fan. The switch leg from the door comes into a light-duty pancake
// box (14/2 for one switch, or 14/3 for two with the red capped). Drop the old fixture, unsplice it and take it down, put a
// fan brace and fan-rated box in through the hole, hang the fan on its bracket's hook, splice black to black, blue (the
// light kit) to red or in with the blacks, white to white and green to bare, push the canopy up and try it.
// The box rig on a ceiling: rig +z points up into the ceiling, -z hangs down into the room, +y is the room's "north".
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        bool fanTested, fanSwitchOn;
        Transform fanHub;
        Material fanGlow, fanBronze, fanBlade;

        bool FanJob => job?.Box != null && job.Box.Place == BoxPlace.CeilingFan;

        /// <summary>Puts the box where the room's ceiling light is, and takes that light down.</summary>
        void SetUpFanSite(DeviceBox b)
        {
            var r = rooms.FirstOrDefault(x => x.Name == b.Room) ?? rooms.FirstOrDefault(x => x.Use == RoomUse.Bedroom) ?? rooms[0];
            boxRoom = r;
            boxLayer = r.Layer;
            boxPos = new Vector3(r.CX, HouseCeilY - 0.002f, r.CZ);
            var mine = ceilingFixtures.Where(f => f.room == r).OrderBy(f => f.hub != null ? 1 : 0).ThenBy(f => (new Vector2(f.pos.x - r.CX, f.pos.z - r.CZ)).sqrMagnitude).ToList();
            if (mine.Count > 0)
            {
                var f = mine[0];
                boxPos = new Vector3(f.pos.x, HouseCeilY - 0.002f, f.pos.z);
                foreach (var go in f.parts) if (go != null) Hide(go);
                if (f.hub != null) foreach (var rd in f.hub.GetComponentsInChildren<Renderer>()) Hide(rd.gameObject);
            }
            boxRot = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            bucketPos = new Vector3(boxPos.x + 0.55f, FloorY, boxPos.z + 0.45f);
            fanTested = false; fanSwitchOn = false; fanHub = null;
        }

        void BuildFanSite(DeviceBox b)
        {
            var t = boxRig;
            if (fanGlow == null)
            {
                fanGlow = Glow(new Color(1f, 0.93f, 0.8f));
                fanBronze = PanelArt.Mat(new Color(0.17f, 0.12f, 0.09f), 0.6f, 0.5f);
                fanBlade = PanelArt.Mat(new Color(0.32f, 0.22f, 0.15f), 0f, 0.45f);
            }
            // the box in the ceiling: a 1/2 in deep pancake box, or the fan-rated box on its brace
            Rod("Box opening", t, new Vector3(0, 0, -0.0005f), Vector3.back, 0.102f, 0.001f, bm.Slot);
            Rod("Box rim", t, new Vector3(0, 0, -0.0012f), Vector3.back, 0.108f, 0.0015f, b.FanRated ? bm.SteelDark : bm.Steel);
            if (b.FanRated) Cube("Fan box stamp", t, new Vector3(0, 0.035f, 0.0005f), new Vector3(0.05f, 0.008f, 0.001f), bm.Label);
            boxLabels.Add((new Vector3(-0.09f, 0.06f, 0), b.FanRated ? "Fan-rated box (on a brace)" : "Pancake box (light duty)"));
            Hit(t, new Vector3(0, 0, -0.004f), new Vector3(0.1f, 0.1f, 0.006f), new BoxPart { What = "jbox" },
                b.FanRated ? "Fan-rated box on a brace, marked ACCEPTABLE FOR FAN SUPPORT (a fan in your hand hangs on its bracket)"
                           : "Light-duty pancake box: no fan rating on it (a fan brace in your hand replaces it)");
            CableFromBack(b.Line, new Vector3(-0.02f, 0.02f, 0f));

            var d = b.Current;
            if (d == null) return;
            bool up = b.PlateOn;
            if (d.Def.Kind == DeviceKind.LightFixture)
            {
                // the old flush light: up on the ceiling, or dropped and hanging on its leads
                var c = up ? new Vector3(0, 0, -0.012f) : new Vector3(0.25f, -0.06f, -0.2f);
                var lb = Rod("Light base", t, c, Vector3.back, 0.34f, 0.02f, bm.White);
                var dome = Rod("Light dome", t, c + new Vector3(0, 0, -0.03f), Vector3.back, 0.29f, 0.05f, bm.Ivory);
                NoCollider(lb); NoCollider(dome);
                Hit(t, c + new Vector3(0, 0, -0.02f), new Vector3(0.3f, 0.3f, 0.06f), new BoxPart { What = "fan", Device = d },
                    up ? "Old flush light: empty hand takes the dome off and drops it from the box" : "Old flush light on its leads: once its wire nuts are off, empty hand takes it down");
                boxLabels.Add((c + new Vector3(0, -0.19f, 0), "Old light"));
                for (int k = 0; k < d.Leads.Wires.Count; k++)
                    boxAnchor[d.Leads.Wires[k]] = up ? new Vector3((k - 1) * 0.004f, 0f, -0.008f) : c + new Vector3((k - 1) * 0.004f, 0f, 0.012f);
                return;
            }
            if (d.Def.Kind != DeviceKind.CeilingFan) return;
            // the fan: on its bracket with the canopy up, or hanging on the bracket's side hook with the canopy slid down
            Cube("Mounting bracket", t, new Vector3(0, 0, -0.004f), new Vector3(0.115f, 0.018f, 0.004f), bm.Steel);
            var top = up ? Vector3.zero : new Vector3(0.2f, 0f, -0.02f);
            float canopyZ = up ? -0.04f : -0.15f;
            var canopy = Rod("Fan canopy", t, top + new Vector3(0, 0, canopyZ), Vector3.back, 0.15f, 0.075f, fanBronze);
            var rod = Rod("Downrod", t, top + new Vector3(0, 0, -0.17f), Vector3.back, 0.022f, 0.3f, fanBronze);
            NoCollider(canopy); NoCollider(rod);
            var hub = new GameObject("Fan hub").transform;
            hub.SetParent(t, false);
            hub.localPosition = top + new Vector3(0, 0, -0.35f);
            hub.localRotation = Quaternion.identity;
            NoCollider(Rod("Motor", hub, Vector3.zero, Vector3.back, 0.25f, 0.12f, fanBronze));
            float span = d.Def.Inches * 0.0254f / 2f;
            for (int i = 0; i < 5; i++)
            {
                var arm = new GameObject("Blade arm").transform;
                arm.SetParent(hub, false);
                arm.localRotation = Quaternion.Euler(0, 0, i * 72f);
                NoCollider(Cube("Blade iron", arm, new Vector3(0, 0.17f, 0.01f), new Vector3(0.03f, 0.14f, 0.01f), fanBronze));
                var blade = Cube("Blade", arm, new Vector3(0, (0.22f + span) / 2f, 0.008f), new Vector3(0.13f, span - 0.2f, 0.008f), fanBlade, Quaternion.Euler(0, 10f, 0));
                NoCollider(blade);
            }
            fanHub = hub;
            bool lit = fanSwitchOn && b.Old == null && BoxCheck.Fan(job, Power).light > 100;
            NoCollider(Rod("Light kit", t, top + new Vector3(0, 0, -0.45f), Vector3.back, 0.18f, 0.09f, lit ? fanGlow : bm.Ivory));
            string tip = up ? $"{Cap(d.Name)}: empty hand lowers its canopy to get at the splices"
                            : $"{Cap(d.Name)} on the bracket's hanging hook: splice its leads, then empty hand hangs it on the bracket and pushes the canopy up";
            Hit(t, top + new Vector3(0, 0, -0.3f), new Vector3(0.26f, 0.26f, 0.32f), new BoxPart { What = "fan", Device = d }, tip);
            boxLabels.Add((top + new Vector3(0, -0.16f, -0.35f), $"{d.Def.Inches} in fan"));
            // its leads come out the top of the downrod (black, blue, white, green)
            for (int k = 0; k < d.Leads.Wires.Count; k++)
                boxAnchor[d.Leads.Wires[k]] = up ? new Vector3((k - 1.5f) * 0.004f, 0f, -0.008f) : top + new Vector3((k - 1.5f) * 0.004f, 0f, -0.03f);
        }

        /// <summary>An empty hand on the light or the fan: drop it, take it down, or hang it and push the canopy up.</summary>
        void FanHand(BoxDevice d)
        {
            var b = job.Box;
            if (d == null) return;
            if (b.PlateOn)
            {
                b.PlateOn = false;
                if (d.Old)
                    Say($"You twisted off the glass dome, backed out the two screws and dropped the old light. It hangs on its wires. In the box: wire nuts on black, white and bare-to-green{(b.TwoSwitches ? ", and a red capped by itself" : "")}. "
                        + (b.FanRated ? "" : "The box is a 1/2 in deep pancake box screwed to the side of a joist, with no fan rating stamped in it."));
                else Say("You loosened the canopy screws and let the canopy slide down the downrod. The splices are right there.");
                return;
            }
            if (d == b.Old) { BoxRemoveDevice(d); return; }
            if (!d.AllWires.Any()) { BoxRemoveDevice(d); return; }
            var loose = b.LooseEnds.FirstOrDefault();
            if (loose != null) { Say($"A {loose.Color} wire's end is loose. Splice it or cap it before you fold the splices up into the box."); return; }
            b.PlateOn = true;
            Say("You lifted the fan off the hanging hook, seated its hanger ball in the bracket, folded the splices up into the box, and pushed the canopy up and screwed it tight."
                + (b.FanRated ? "" : " The box flexes when you push on it: it was made for a light.")
                + (BoxCircuitOn ? " Now flip the wall switch on (left panel)." : " Turn the circuit back on, then try it (left panel)."));
        }

        /// <summary>The wall switches by the door: flip them on and watch, or off.</summary>
        void FlipFanSwitches()
        {
            var b = job.Box;
            var d = b.Current;
            if (fanSwitchOn) { fanSwitchOn = false; Say(b.TwoSwitches ? "You flipped both switches by the door off." : "You flipped the switch by the door off."); return; }
            if (!Work(WorkAction.Test)) return;
            fanSwitchOn = true;
            string sw = b.TwoSwitches ? "both switches by the door" : "the switch by the door";
            if (d == null) { Say($"You flipped {sw} on. Nothing's on the box."); return; }
            if (d.Old)
            {
                double v = Power.Volts(PanelGame.Core.Grid.BoxNode(d.Leads.Wire("H")), PanelGame.Core.Grid.BoxNode(d.Leads.Wire("N")));
                Say(v > 100 ? $"You flipped {sw} on: the old light comes on. That circuit's live: kill it at the panel before you take it down." : $"You flipped {sw} on: the old light stays dark. The circuit's off.");
                return;
            }
            var (fan, light, split) = BoxCheck.Fan(job, Power);
            if (fan < 100 && light < 100) { Say($"You flipped {sw} on: nothing. The fan gets {fan:0} V." + (BoxCircuitOn ? " Check the black, white and blue." : " The circuit's breaker is off.")); return; }
            if (fan < 100) { Say($"You flipped {sw} on: the light kit comes on, but the fan doesn't turn ({fan:0} V on its black lead)."); return; }
            if (light < 100) { Say($"You flipped {sw} on: the fan spins up, but its light kit stays dark ({light:0} V on its blue lead)."); return; }
            if (b.TwoSwitches && !split) { Say("You flipped the left switch: the fan and its light both come on. The right switch does nothing. The light kit's blue should be on the red, so the right switch runs the light."); return; }
            Say(b.TwoSwitches ? "Left switch: the fan spins up. Right switch: its light kit comes on. Each one does its own thing, like the customer wanted."
                              : "The fan spins up and its light kit comes on. The pull chains pick the speed and the light.");
            if (b.New != null && b.Old == null && b.PlateOn) fanTested = true;
        }

        /// <summary>Spins the fan's blades while its switch is on and its motor has power.</summary>
        void UpdateFanJob(float dt)
        {
            if (!FanJob || fanHub == null || !fanSwitchOn) return;
            var d = job.Box.New;
            if (d == null || d.Def.Kind != DeviceKind.CeilingFan || !job.Box.PlateOn) return;
            if (BoxCheck.Fan(job, Power).fan < 100) return;
            fanHub.Rotate(0f, 0f, 160f * dt, Space.Self);
        }
    }
}
