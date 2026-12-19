// Panel swaps (v1.1): the garage subpanel on the right wall. Turn its breaker off in the main panel, take the cover off,
// take every wire off the old panel, take it down, hang a new load center, pull new SER if the feeder is the old 3-wire
// kind, snap new breakers in, land the feeder and every circuit, take the bonding screw out, torque, fill out the
// directory, cover on.
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public partial class GameController
    {
        bool SubJob => job?.Box != null && job.Box.Place == BoxPlace.Subpanel;

        void SetUpSubpanelSite()
        {
            // the garage's right wall, between the workbench and the shelves
            boxPos = new Vector3(2.993f, FloorY + 1.45f, -0.52f);
            boxRot = Quaternion.LookRotation(Vector3.right);
            boxLayer = 0;
            bucketPos = new Vector3(2.55f, FloorY, -1.0f);
        }

        static DiscBox SubGeom(DeviceDef d)
        {
            int rows = Mathf.Max(4, d.Spaces / 2);
            float bot = 0.12f - rows * 0.032f - 0.1f;
            return new DiscBox { W = 0.17f, Top = 0.27f, Bot = Mathf.Min(-0.2f, bot), Deep = 0.095f, LineY = 0.2f, BladeY = 0.12f, LoadY = bot, LugX = 0.04f };
        }

        static Vector3 SpacePos(int space) =>
            new Vector3(space % 2 == 1 ? -0.035f : 0.035f, 0.12f - ((space - 1) / 2) * 0.032f, -0.03f);

        void BuildSubpanelSite(DeviceBox b)
        {
            var t = boxRig;
            var d = b.Current;
            var g = SubGeom(d?.Def ?? Devices.Get("lc125"));
            float ceil = CeilingY - boxPos.y;
            // the feeder comes down from the ceiling into the top; the branch circuits leave through the top and bottom
            var f = b.Line;
            var fTop = new Vector3(0f, g.Top, -0.035f);
            StaticBoxTube("Feeder", new[] { new Vector3(0, ceil, -0.035f), fTop + new Vector3(0, 0.02f, 0) }, f.Awg <= 4 ? 0.012f : 0.009f, bm.InsBlack);
            Rod("Feeder connector", t, fTop + new Vector3(0, 0.008f, 0), Vector3.up, 0.03f, 0.016f, bm.Steel);
            boxLabels.Add((new Vector3(0.05f, g.Top + 0.08f, -0.05f), f.What + (f.Wire("G") == null ? " (3-wire)" : "")));
            for (int k = 0; k < f.Wires.Count; k++) boxAnchor[f.Wires[k]] = new Vector3((k - 1.5f) * 0.009f, g.Top - 0.012f, -0.035f);
            int i = 0;
            foreach (var c in b.Branches)
            {
                bool up = i % 2 == 0;
                float x = (up ? -1 : 1) * (0.06f + (i / 2) * 0.025f) * (i % 4 < 2 ? 1 : -1);
                x = Mathf.Clamp(x, -0.15f, 0.15f);
                var at = new Vector3(x, up ? g.Top : g.Bot, -0.03f);
                var far = new Vector3(x, up ? ceil : -(boxPos.y - FloorY) + 0.3f, -0.03f);
                StaticBoxTube("Branch cable", new[] { far, at + new Vector3(0, up ? 0.02f : -0.02f, 0) }, 0.005f, JacketFor(c.Awg));
                for (int k = 0; k < c.Wires.Count; k++) boxAnchor[c.Wires[k]] = at + new Vector3((k - 1) * 0.004f, up ? -0.012f : 0.012f, -0.005f);
                i++;
            }
            if (d == null)
            {
                Hit(t, new Vector3(0, 0, -0.004f), new Vector3(0.34f, 0.54f, 0.01f), new BoxPart { What = "wallspot" }, "Where the panel goes (hold the new load center and click here)");
                BuildSubCover(b, g, null);
                return;
            }
            bool old = d.Old;
            var can = old ? bm.SteelDark : bm.Steel;
            float w = g.W, deep = g.Deep, cy = (g.Top + g.Bot) / 2f, hgt = g.Top - g.Bot;
            Cube("Panel back", t, new Vector3(0, cy, -0.001f), new Vector3(w * 2f, hgt, 0.002f), can);
            Cube("Panel side", t, new Vector3(-w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), can);
            Cube("Panel side", t, new Vector3(w, cy, -deep / 2f), new Vector3(0.002f, hgt, deep), can);
            Cube("Panel top", t, new Vector3(0, g.Top, -deep / 2f), new Vector3(w * 2f, 0.002f, deep), can);
            Cube("Panel bottom", t, new Vector3(0, g.Bot, -deep / 2f), new Vector3(w * 2f, 0.002f, deep), can);
            Hit(t, new Vector3(0, cy, -0.003f), new Vector3(w * 2f, hgt, 0.004f), new BoxPart { What = "body", Device = d },
                old ? "The old Arcwell panel (once every wire is off, empty hand takes it down)" : "The new load center, screwed to the wall");
            // the bus: two legs down the middle
            int rows = d.Def.Spaces / 2;
            Cube("Bus", t, new Vector3(0, 0.12f - (rows - 1) * 0.016f, -0.012f), new Vector3(0.03f, rows * 0.032f + 0.02f, 0.006f), bm.Tin);
            // main lugs at the top of the bus, the neutral bar on the left, the ground bar on the right
            foreach (var (code, x) in new[] { ("L1", -g.LugX), ("L2", g.LugX) })
            {
                var term = d.T(code);
                var at = new Vector3(x, g.LineY, -0.03f);
                Cube("Main lug", t, at, new Vector3(0.02f, 0.02f, 0.02f), bm.Tin);
                Rod("Lug screw", t, at + new Vector3(0, 0, -0.011f), Vector3.back, 0.009f, 0.002f, bm.Nickel);
                boxTerm[term] = at; boxTermFrom[term] = Vector3.up;
                Hit(t, at + new Vector3(0, 0, -0.004f), new Vector3(0.024f, 0.024f, 0.02f), term, TermTip(term));
            }
            boxLabels.Add((new Vector3(0, g.LineY + 0.03f, -0.05f), "MAIN LUGS  L1 L2"));
            var nl = d.T("NL");
            var nlat = new Vector3(-w + 0.04f, g.LineY, -0.025f);
            Cube("Neutral lug", t, nlat, new Vector3(0.018f, 0.02f, 0.018f), bm.Tin);
            boxTerm[nl] = nlat; boxTermFrom[nl] = Vector3.up;
            Hit(t, nlat + new Vector3(0, 0, -0.004f), new Vector3(0.022f, 0.024f, 0.02f), nl, TermTip(nl));
            float barTop = 0.15f, barBot = g.LoadY + 0.06f, barCy = (barTop + barBot) / 2f, barLen = barTop - barBot;
            foreach (var (code, x, label) in new[] { ("NB", -w + 0.04f, "NEUTRAL"), ("GB", w - 0.04f, "GROUND") })
            {
                var term = d.T(code);
                var at = new Vector3(x, barCy, -0.02f);
                Cube(label + " bar", t, at, new Vector3(0.01f, barLen, 0.01f), bm.Tin);
                int screws = Mathf.Max(8, term.Landed.Count);
                for (int s = 0; s < screws; s++)
                    Rod("Bar screw", t, at + new Vector3(0, barLen / 2f - 0.01f - s * (barLen - 0.02f) / (screws - 1), -0.006f), Vector3.back, 0.006f, 0.002f, code == "GB" ? bm.GreenScrew : bm.Nickel);
                boxTerm[term] = at; boxTermFrom[term] = x < 0 ? Vector3.right : Vector3.left;
                Hit(t, at, new Vector3(0.02f, barLen, 0.02f), term, TermTip(term));
                boxLabels.Add((at + new Vector3(0, barLen / 2f + 0.02f, -0.01f), label));
            }
            if (!old)
            {
                // the green bonding screw, through the neutral bar into the can
                var bs = new Vector3(-w + 0.04f, barTop + 0.012f, -0.026f);
                if (d.Bonded) Rod("Bonding screw", t, bs, Vector3.back, 0.008f, 0.012f, bm.GreenScrew);
                else Cube("Bonding screw hole", t, bs + new Vector3(0, 0, 0.005f), new Vector3(0.005f, 0.005f, 0.001f), bm.Slot);
                Hit(t, bs, new Vector3(0.018f, 0.014f, 0.02f), new BoxPart { What = "bond", Device = d },
                    d.Bonded ? "Green bonding screw: IN (ties the neutral bar to the can; a screwdriver takes it out)" : "Bonding screw hole: screw OUT (the neutral bar is isolated)");
                if (d.Bonded) boxLabels.Add((bs + new Vector3(0.03f, 0.012f, -0.01f), "BOND"));
            }
            // breakers
            for (int sp = 1; sp <= d.Def.Spaces; sp++)
            {
                var pos = SpacePos(sp);
                string id = d.Brk[sp - 1];
                if (id == "=") continue;
                if (id == null)
                {
                    Hit(t, pos, new Vector3(0.06f, 0.028f, 0.03f), new BoxPart { What = "space" + sp, Device = d }, $"Space {sp}: empty (a breaker from your bucket snaps in here)");
                    continue;
                }
                var def = Catalog.Breaker(id);
                float h = def.TwoPole ? 0.062f : 0.03f;
                var c = pos + new Vector3(0, def.TwoPole ? -0.016f : 0f, 0);
                Cube("Breaker", t, c, new Vector3(0.062f, h - 0.002f, 0.03f), old ? bm.SteelDark : bm.Handle);
                Cube("Breaker handle", t, c + new Vector3(0, 0, -0.018f), new Vector3(0.012f, h * 0.6f, 0.008f), bm.Insulator);
                boxLabels.Add((c + new Vector3(0, 0, -0.03f), def.Amps + (def.TwoPole ? "A 2P" : "A")));
                Hit(t, c + new Vector3(0, 0, -0.01f), new Vector3(0.04f, h, 0.03f), new BoxPart { What = "space" + sp, Device = d },
                    $"{(old ? "Old " : "")}{def.Name} in space {sp}{(def.TwoPole ? " and " + (sp + 2) : "")}" + (old ? "" : " (empty hand pulls it once its wires are off)"));
                foreach (int s in def.TwoPole ? new[] { sp, sp + 2 } : new[] { sp })
                {
                    var term = d.T("B" + s);
                    var sc = SpacePos(s) + new Vector3(s % 2 == 1 ? -0.026f : 0.026f, 0, -0.016f);
                    Rod("Breaker screw", t, sc, Vector3.back, 0.006f, 0.002f, bm.Nickel);
                    boxTerm[term] = sc; boxTermFrom[term] = s % 2 == 1 ? Vector3.left : Vector3.right;
                    Hit(t, sc, new Vector3(0.014f, 0.014f, 0.012f), term, TermTip(term));
                }
            }
            boxLabels.Add((new Vector3(0, g.Top - 0.02f, -0.06f), old ? "ARCWELL (obsolete)" : $"{Catalog.PanelBrand} {d.Def.Amps} A"));
            BuildSubCover(b, g, d);
        }

        /// <summary>The dead front: on the panel, or leaning against the wall by your bucket.</summary>
        void BuildSubCover(DeviceBox b, DiscBox g, BoxDevice d)
        {
            var t = boxRig;
            if (b.PlateOn && d != null)
            {
                var cov = Cube("Panel cover", t, new Vector3(0, (g.Top + g.Bot) / 2f, -g.Deep - 0.002f), new Vector3(g.W * 2f + 0.03f, g.Top - g.Bot + 0.03f, 0.003f), d.Old ? bm.SteelDark : bm.Steel);
                cov.AddComponent<BoxCollider>();
                MakeClickable(cov, new BoxPart { What = "pcover" }, "The panel's cover (a screwdriver takes its four screws out)");
                // the circuit directory card (filled out once you've done it) and the brand on the cover
                var dir = new System.Collections.Generic.List<string> { "CIRCUIT DIRECTORY" };
                int n = 1;
                foreach (var c in b.Branches) dir.Add(b.DirectoryDone && !d.Old ? $"{n++}  {c.Label}" : d.Old ? $"{n++}  ????" : $"{n++}  ________");
                LabelPlate(t, new Vector3(0.1f, (g.Top + g.Bot) / 2f, -g.Deep - 0.0045f), new Vector2(0.08f, 0.12f), d.Old ? new Color(0.85f, 0.8f, 0.65f) : new Color(0.97f, 0.97f, 0.95f), new Color(0.1f, 0.12f, 0.3f), dir.ToArray());
                Print(t, d.Old ? "ARCWELL" : "SPARKZ", new Vector3(0, g.Top - 0.03f, -g.Deep - 0.0045f), 0.02f, d.Old ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.85f, 0.22f, 0.1f), TextAnchor.MiddleCenter, 0.15f, FontStyle.BoldAndItalic);
                Print(t, d.Old ? "LOAD CENTER" : $"{d.Def.Amps} A MAIN LUG LOAD CENTER  120/240 V", new Vector3(0, g.Top - 0.05f, -g.Deep - 0.0045f), 0.008f, new Color(0.15f, 0.15f, 0.15f), TextAnchor.MiddleCenter, 0.2f);
                if (b.DirectoryDone) boxLabels.Add((new Vector3(0.1f, (g.Top + g.Bot) / 2f + 0.08f, -g.Deep - 0.01f), "Directory filled out"));
                return;
            }
            var at = RL(bucketPos + new Vector3(0.33f, 0.3f, 0.12f));
            var go = Cube("Panel cover (off)", t, at, new Vector3(0.37f, 0.57f, 0.004f), d != null && d.Old ? bm.SteelDark : bm.Steel, Quaternion.Euler(-10f, 0, 0));
            go.AddComponent<BoxCollider>();
            MakeClickable(go, new BoxPart { What = "pcover" }, "The panel's cover (click to put it back on, once every wire is landed)");
        }

        /// <summary>Clicks on the subpanel's parts with an empty hand or a screwdriver. Returns true when handled.</summary>
        bool SubClick(BoxPart p, HeldKind kind)
        {
            var b = job.Box;
            switch (p.What)
            {
                case "pcover":
                    if (b.PlateOn)
                    {
                        if (kind != HeldKind.Driver) { Say("The cover's held on with four screws: use a screwdriver."); return true; }
                        if (!Work(WorkAction.Snug, BoxLive, BoxSlip)) return true;
                        b.PlateOn = false;
                        Say(b.Old != null
                            ? $"You took the cover off. Inside: the {b.Line.What} feeder on the main lugs, and {b.Branches.Count()} circuits with every neutral and ground together on one bar." + (b.Line.Wire("G") == null ? " The feeder has no ground wire: its bare neutral has been doing double duty." : "")
                            : "You took the cover off.");
                    }
                    else
                    {
                        if (b.Current == null || !b.Current.InBox) { Say("There's no panel on the wall to cover."); return true; }
                        if (b.LooseEnds.Any()) { Say("A wire's end is still loose in there. Land it first."); return true; }
                        b.PlateOn = true;
                        Say("You screwed the cover back on." + (b.DirectoryDone ? "" : " Fill out the circuit directory on the door (left panel)."));
                    }
                    return true;
                case "bond":
                {
                    var d = p.Device;
                    if (kind != HeldKind.Driver) { Say("The bonding screw takes a screwdriver."); return true; }
                    if (!Work(WorkAction.BondScrew, BoxLive, BoxSlip)) return true;
                    d.Bonded = !d.Bonded;
                    Say(d.Bonded ? "You drove the green bonding screw back in: the neutral bar is tied to the can again. That's for service equipment, not a subpanel."
                                 : "You backed the green bonding screw out and set it aside. The neutral bar is isolated from the can now, the way a subpanel has to be.");
                    return true;
                }
                default:
                    if (p.What.StartsWith("space") && int.TryParse(p.What.Substring(5), out int sp))
                    {
                        var d = p.Device;
                        if (d.Old) { Say("The old breakers come out with the old panel."); return true; }
                        if (kind == HeldKind.Driver) { Say("The breakers snap on and off the bus by hand. Their terminal screws take a screwdriver."); return true; }
                        if (d.Brk[Sub.TopSpace(d, sp) - 1] == null) { Say("Pick up a breaker from your bucket and click this space to snap it in."); return true; }
                        var why = Sub.WhyCantPull(d, sp);
                        if (why != null) { Say(why); return true; }
                        if (!Work(WorkAction.RemoveBreaker, BoxLive)) return true;
                        var def = Sub.Pull(d, sp);
                        ReturnBreaker(def);
                        bucketDirty = true;
                        Say($"You pulled the {def.Name} off the bus. It's back by your bucket.");
                        return true;
                    }
                    if (p.What == "wallspot") { Say(DeviceBlocker() ?? "The new load center goes here."); return true; }
                    return false;
            }
        }

        /// <summary>A breaker from your bucket on a space of the new panel.</summary>
        void SubSnapBreaker(object target)
        {
            var b = job.Box;
            var def = heldItem.Breaker;
            if (!(target is BoxPart p) || !p.What.StartsWith("space") || !int.TryParse(p.What.Substring(5), out int sp))
            { Say("Click an empty space in the new panel."); return; }
            var why = Sub.WhyCantSnap(p.Device, sp, def);
            if (why != null) { Say(why); return; }
            if (!Work(WorkAction.InstallBreaker, BoxLive)) return;
            Sub.Snap(p.Device, sp, def);
            heldItem.Consumed = true;
            heldItem = null;
            Say($"Snapped the {def.Name} onto the bus in space {sp}" + (def.TwoPole ? $" and {sp + 2}" : "") + ". Land its circuit's hot" + (def.TwoPole ? "s" : "") + " on its terminal" + (def.TwoPole ? "s" : "") + ".");
        }

        void PullNewFeeder(string id)
        {
            var b = job.Box;
            var why = Sub.WhyCantPullFeeder(b, id);
            if (why != null) { Say(why); return; }
            if (BoxCircuitOn) { Say($"Turn the \"{BoxSlot.ExistingLabel}\" breaker in the main panel OFF first: the feeder's other end lands on it."); return; }
            int feet = Sub.FeederFeetFor(b);
            int have = profile.Truck.Count(id);
            if (have < feet) { Say($"This run takes {feet} ft and you have {have} ft of {Sub.FeederName(id)} on the truck. Get more at the supply house."); return; }
            if (!Work(WorkAction.PullCable)) return;
            string was = b.Line.What;
            Sub.PullFeeder(b, id, feet);
            MarkPowerDirty();
            RebuildBoxRig();
            Say($"You pulled out the old {was} and pulled {feet} ft of {Sub.FeederName(id)} from the main panel across the ceiling, landed it on the same 60 A 2-pole breaker there (ground on the main panel's ground bar), and stapled it. Its black, red, white and bare ends hang above the panel.");
        }

        string SubBlocker(bool onHand)
        {
            var b = job.Box;
            if (b.Old != null)
            {
                if (b.PlateOn) return BoxCircuitOn ? $"Turn the \"{BoxSlot.ExistingLabel}\" breaker in the main panel OFF, then take the subpanel's cover off (screwdriver)." : "Take the subpanel's cover off (a screwdriver on it).";
                if (b.Old.Wires.Any()) return "Take every wire off the old panel: the feeder on the main lugs and neutral lug, the hots off the old breakers, the neutrals and grounds off its bar (empty hand on each).";
                return "Take the old panel down (empty hand on it).";
            }
            if (b.Line.Wire("G") == null && b.FeederId == null)
                return "The feeder is the old 3-wire kind: no ground. Bring 4-wire aluminum SER from your van (sized for the 60 A breaker) and pull it in (left panel).";
            if (b.New == null)
                return onHand ? "Pick up the new load center from your bucket and click the wall where the old one was." : "Bring a load center from your van (T beside it): it goes in your bucket. Not on the truck? The supply house has them under Panels and feeders.";
            var d = b.New;
            if (d.Bonded) return "Take the green bonding screw out (screwdriver): in a subpanel the neutral bar stays isolated.";
            int need = b.Branches.Count(c => c.Wire("H").LandedOn == null);
            if (need > 0 && !d.Brk.Any(x => x == null) ) return "The panel's full. Pull a breaker you don't need.";
            if (b.LooseEnds.Any())
                return "Land the feeder (black and red on the main lugs, white on the neutral lug, bare on the ground bar), then each circuit: snap a breaker in for it, its hot on the breaker, its white on the neutral bar, its bare on the ground bar. A 240 V circuit takes a 2-pole breaker.";
            if (b.Terminals.Any(t => t.Landed.Count > 0 && !t.Torqued)) return "Torque every lug and terminal to the label (torque screwdriver on each).";
            if (!b.DirectoryDone) return "Fill out the circuit directory (left panel).";
            if (!b.PlateOn) return "Put the cover back on (empty hand on it, by your bucket).";
            return null;
        }

        void DrawSubPanelButtons()
        {
            var b = job.Box;
            GUILayout.Label($"Feeder: {b.Line.What}{(b.Line.Wire("G") == null ? ", 3-wire, no ground" : ", 4-wire")}. Circuits: {string.Join(", ", b.Branches.Select(c => c.Label + " (" + c.Awg + " AWG" + (c.TwoHots ? ", 240 V" : "") + ")"))}.", small);
            foreach (var id in tableBags.Where(Sub.IsFeeder).Distinct().ToList())
                if (GUILayout.Button($"Pull in new {Sub.FeederName(id)} ({Sub.FeederFeetFor(b)} ft)")) PullNewFeeder(id);
            if (b.New != null && !b.DirectoryDone && GUILayout.Button("Fill out the circuit directory"))
            {
                var d = b.New;
                if (b.Branches.Any(c => c.Wire("H").LandedOn == null || !d.Terminals.Contains(c.Wire("H").LandedOn))) Say("Land every circuit first, so you know which breaker is which.");
                else
                {
                    b.DirectoryDone = true;
                    Say("You wrote each circuit on the directory: " + string.Join(", ", b.Branches.Select(c => $"{Sub.SpaceOf(c.Wire("H").LandedOn)}: {c.Label}")) + ".");
                }
            }
        }
    }
}
