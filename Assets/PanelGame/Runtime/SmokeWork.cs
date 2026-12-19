// v1.10: the hallway smoke alarm job. A round ceiling box with 14/3 in from the alarm before it and 14/3 on to the next;
// the alarm twists onto its mounting plate, and its plug-in harness (black, white, red interconnect) is wire-nutted to the
// cables in the box. Twist the old one off, swap the harness, twist the new one on and press TEST: every alarm sounds.
// The box rig on a ceiling: rig +z points up into the ceiling, -z hangs down into the room, +y is the room's "north".
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        bool smokeTested;
        AudioSource alarmSource;
        AudioClip alarmClip;

        /// <summary>Puts the box on the ceiling of the job's room (the hallway outside the bedrooms), off its light.</summary>
        void SetUpSmokeSite(DeviceBox b)
        {
            var r = rooms.FirstOrDefault(x => x.Name == b.Room) ?? rooms.FirstOrDefault(x => x.Use == RoomUse.Hall) ?? rooms[0];
            boxRoom = r;
            boxLayer = r.Layer;
            bool alongX = r.X1 - r.X0 >= r.Z1 - r.Z0;
            float off = Mathf.Min(0.7f, (alongX ? r.X1 - r.X0 : r.Z1 - r.Z0) * 0.3f);   // clear of the ceiling light in the middle
            boxPos = new Vector3(r.CX + (alongX ? off : 0f), HouseCeilY - 0.002f, r.CZ + (alongX ? 0f : off));
            // the house's own alarm in this room is the one the job swaps: take its place
            var prop = smokeProps.FirstOrDefault(p => p.room == r && p.body != null);
            if (prop.body != null)
            {
                boxPos = new Vector3(prop.pos.x, HouseCeilY - 0.002f, prop.pos.z);
                Hide(prop.body);
                if (prop.led != null) Hide(prop.led);
            }
            boxRot = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            bucketPos = new Vector3(boxPos.x + (alongX ? 0.35f : 0.25f), FloorY, boxPos.z + (alongX ? 0.2f : 0.35f));
        }

        void BuildSmokeSite(DeviceBox b)
        {
            var t = boxRig;
            // the round box's opening and the alarm's mounting plate, flush on the ceiling
            Rod("Box opening", t, new Vector3(0, 0, -0.0005f), Vector3.back, 0.1f, 0.001f, bm.Slot);
            Rod("Mounting plate", t, new Vector3(0, 0, -0.002f), Vector3.back, 0.125f, 0.002f, bm.White);
            Rod("Plate hole", t, new Vector3(0, 0, -0.0032f), Vector3.back, 0.07f, 0.001f, bm.Slot);
            Hit(t, new Vector3(0, 0, -0.004f), new Vector3(0.11f, 0.11f, 0.006f), new BoxPart { What = "jbox" }, "Ceiling box and the alarm's mounting plate (a new smoke alarm in your hand plugs in here)");
            // the 14/3 from the alarm before this one, and the 14/3 on to the next
            for (int k = 0; k < b.Cables.Count; k++) CableFromBack(b.Cables[k], new Vector3(k == 0 ? -0.022f : 0.022f, 0.018f, 0f));

            var d = b.Current;
            if (d == null || d.Def.Kind != DeviceKind.SmokeAlarm) return;
            bool on = b.PlateOn;
            // twisted on: snug to the plate; off: hanging below on its harness
            var c = on ? new Vector3(0, 0, -0.027f) : new Vector3(0.12f, -0.05f, -0.16f);
            var shell = d.Old ? bm.Ivory : bm.White;
            var body = Rod("Smoke alarm", t, c, Vector3.back, 0.14f, 0.044f, shell);
            Rod("Vent ring", t, c + new Vector3(0, 0, -0.0225f), Vector3.back, 0.12f, 0.001f, bm.Slot);
            Rod("Face", t, c + new Vector3(0, 0, -0.0232f), Vector3.back, 0.108f, 0.002f, shell);
            Rod("TEST button", t, c + new Vector3(0, 0, -0.0255f), Vector3.back, 0.03f, 0.004f, shell);
            bool power = BoxCheck.AlarmVolts(Power, d) > 100;
            Rod("Power light", t, c + new Vector3(0.035f, 0.0f, -0.0245f), Vector3.back, 0.005f, 0.002f, power ? bm.LedGreen : bm.Slot);
            if (d.Old) Rod("Battery door", t, c + new Vector3(-0.03f, 0.025f, -0.0244f), Vector3.back, 0.022f, 0.001f, bm.Ivory);
            NoCollider(body);
            string tip = d.Old
                ? (on ? "Old smoke alarm (2009, chirping): empty hand twists it off its plate" : "Old smoke alarm on its harness: once its wire nuts are off, empty hand takes it down")
                : (on ? $"{Cap(d.Name)}: empty hand twists it off its plate" : $"{Cap(d.Name)} on its harness: splice its leads, then empty hand twists it onto the plate");
            Hit(t, c, new Vector3(0.14f, 0.14f, 0.046f), new BoxPart { What = "alarm", Device = d }, tip);
            boxLabels.Add((c + new Vector3(0, -0.09f, 0), d.Old ? "Old alarm" : d.Def.Co ? "Smoke + CO" : "Smoke alarm"));
            // its harness: plugged into its back, the three leads up to the splices in the box
            for (int k = 0; k < d.Leads.Wires.Count; k++)
                boxAnchor[d.Leads.Wires[k]] = on ? new Vector3((k - 1) * 0.004f, 0.0f, -0.006f) : c + new Vector3((k - 1) * 0.004f, 0.0f, 0.023f);
        }

        /// <summary>An empty hand on the alarm: twist it off, take it down, or twist it on.</summary>
        void SmokeAlarmHand(BoxDevice d)
        {
            var b = job.Box;
            if (d == null) return;
            if (b.PlateOn)
            {
                b.PlateOn = false;
                Say(d.Old
                    ? $"You twisted the old alarm a quarter turn and it dropped off its plate, hanging on its harness. Inside the box: {b.Splices.Count} wire nuts, black, white and red with the old harness, and the two bare grounds."
                    : $"You twisted the {d.Name} off its plate. It hangs on its harness.");
                return;
            }
            if (d == b.Old) { BoxRemoveDevice(d); return; }
            if (!d.AllWires.Any()) { BoxRemoveDevice(d); return; }
            var loose = b.LooseEnds.FirstOrDefault();
            if (loose != null) { Say($"A {loose.Color} wire's end is loose. Splice or cap it before you fold the wires up into the box."); return; }
            b.PlateOn = true;
            Say($"You folded the splices up into the box and twisted the {d.Name} onto its plate until it clicked. " + (BoxCircuitOn ? "Its green light is " + (BoxCheck.AlarmVolts(Power, d) > 100 ? "on. Press TEST (left panel)." : "off: no 120 V on its harness.") : "Turn the circuit back on, then press TEST (left panel)."));
        }

        /// <summary>Hold TEST on the alarm in the box (left panel button).</summary>
        void PressSmokeTest()
        {
            var b = job.Box;
            var d = b.Current;
            if (d == null) { Say("There's no alarm up there to test."); return; }
            if (!Work(WorkAction.Test)) return;
            var (powered, fried, linked) = BoxCheck.Smoke(job, Power);
            if (fried)
            {
                PlayAlarm(true);
                Say("Every alarm in the house screams at once, then this one sputters and smells burnt: there's 120 V on the red interconnect. Kill the circuit: the red goes only with the reds.");
                return;
            }
            if (d.Old) { PlayAlarm(false, 1); Say("The old alarm gives a weak, short beep. It's past its ten years: its sensor can't be trusted."); return; }
            if (!powered)
            {
                PlayAlarm(false, 1);
                Say($"The alarm beeps on its sealed battery, and the rest of the house stays quiet. Its green power light is off ({BoxCheck.AlarmVolts(Power, d):0} V on its harness)." + (BoxCircuitOn ? " Check its black and white." : " The circuit's breaker is off."));
                return;
            }
            if (!linked)
            {
                PlayAlarm(false, 3);
                Say($"BEEP BEEP BEEP: this alarm sounds, but the other {b.Alarms - 1} in the house don't. The interconnect isn't through: its red lead has to be spliced with both cables' reds.");
                return;
            }
            PlayAlarm(false, 3);
            Say($"BEEP BEEP BEEP: this alarm sounds, and a second later the other {b.Alarms - 1} across the house join in" + (d.Def.Co ? ". Then the CO test: four quick beeps from it." : ".") + " Let go and they all quiet down.");
            if (b.New != null && b.Old == null && b.PlateOn) smokeTested = true;
        }

        /// <summary>The temporal-three pattern smoke alarms sound: three half-second beeps at about 3 kHz, then a pause.
        /// A burnt-out one screeches. Made in code.</summary>
        void PlayAlarm(bool harsh, int beeps = 3)
        {
            if (cam == null) return;
            if (alarmSource == null) { alarmSource = cam.gameObject.AddComponent<AudioSource>(); alarmSource.playOnAwake = false; alarmSource.spatialBlend = 0f; }
            const int rate = 22050;
            if (alarmClip == null)
            {
                var data = new float[rate * 3];
                for (int i = 0; i < data.Length; i++)
                {
                    float tm = i / (float)rate;
                    int beat = (int)(tm / 0.5f);
                    bool onBeat = beat % 2 == 0 && beat < 5;
                    float env = onBeat ? Mathf.Clamp01(Mathf.Min((tm - beat * 0.5f) * 200f, (beat * 0.5f + 0.5f - tm) * 200f)) : 0f;
                    data[i] = env * 0.18f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 3100f * tm)) * 0.6f;
                }
                alarmClip = AudioClip.Create("Smoke alarm", data.Length, 1, rate, false);
                alarmClip.SetData(data, 0);
            }
            alarmSource.pitch = harsh ? 0.82f : 1f;
            alarmSource.Stop();
            alarmSource.clip = alarmClip;
            alarmSource.Play();
            if (beeps < 3) alarmSource.SetScheduledEndTime(UnityEngine.AudioSettings.dspTime + 0.5 * (2 * beeps - 1));
        }
    }
}
