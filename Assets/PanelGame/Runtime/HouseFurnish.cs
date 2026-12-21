// Furniture, ceiling lights, switches and the code-required receptacles for a generated house. Every room is laid
// out from its own walls: beds go against a wall with no door, the kitchen runs along the garage-side wall with the
// sink under the window, baths get a vanity with a GFCI beside it, the laundry gets its GFCI and 30 A dryer receptacle.
// Door swings, hatches and the path between doors are kept clear; if furniture would still cut a room off, it stops
// being solid rather than trap you.
using System.Collections.Generic;
using System.Linq;
using PanelGame.Core;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        static readonly Side[] AllSides = { Side.N, Side.S, Side.W, Side.E };
        readonly List<Rect> fTaken = new List<Rect>();
        readonly List<(Side s, float a0, float a1, float y0, float y1)> fWall = new List<(Side, float, float, float, float)>();
        System.Random fRng;

        void FurnitureMats()
        {
            wDark = HMat("walnut", new Color(0.33f, 0.21f, 0.13f), 0f, 0.45f, Planks, 1f);
            wLight = HMat("maple", new Color(0.72f, 0.56f, 0.38f), 0f, 0.4f, Planks, 1f);
            wWhite = HMat("white cabinet", new Color(0.93f, 0.93f, 0.9f), 0f, 0.5f);
            fabricGray = HMat("fabric gray", new Color(0.45f, 0.46f, 0.48f), 0f, 0.08f, Carpet, 2f);
            fabricBlue = HMat("fabric blue", new Color(0.22f, 0.32f, 0.5f), 0f, 0.08f, Carpet, 2f);
            bedding = HMat("bedding", new Color(0.92f, 0.92f, 0.9f), 0f, 0.1f, Carpet, 2f);
            black = HMat("black", new Color(0.05f, 0.05f, 0.05f), 0f, 0.5f);
            steel = HMat("stainless", new Color(0.74f, 0.75f, 0.77f), 0.85f, 0.65f);
            porcelain = HMat("porcelain", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f);
            granite = HMat("quartz", new Color(0.86f, 0.85f, 0.82f), 0f, 0.75f, PanelArt.Noise, 2f);
            brass = HMat("brass", new Color(0.75f, 0.62f, 0.35f), 0.9f, 0.6f);
            glassDark = HMat("tv glass", new Color(0.03f, 0.03f, 0.04f), 0.2f, 0.92f);
            rugMat = HMat("rug", new Color(0.55f, 0.35f, 0.3f), 0f, 0.05f, Carpet, 3f);
        }

        void FurnishGenerated()
        {
            FurnitureMats();
            fRng = new System.Random(housePlan.Seed * 7 + 3);
            foreach (var r in rooms)
            {
                var g = solids[Level.Main];
                int before = g.Count;
                BeginRoom(r);
                try
                {
                switch (r.Use)
                {
                    case RoomUse.Bedroom: GenBedroom(r, r.Name == "Main bedroom"); break;
                    case RoomUse.Office: GenOffice(r); break;
                    case RoomUse.Kitchen: GenKitchen(r); break;
                    case RoomUse.Dining: GenDining(r); break;
                    case RoomUse.Living: GenLiving(r); break;
                    case RoomUse.Bath: GenBath(r, r.Name.StartsWith("Main")); break;
                    case RoomUse.Laundry: GenLaundry(r); break;
                    case RoomUse.Utility: GenUtility(r); break;
                    case RoomUse.Hall: GenHall(r); break;
                }
                // every room's lights are on at least one switch: switch jobs and the dimmer job need one
                if (!wallDevices.Any(w => w.Switch && w.Controls == r)) AnySwitch(r);
                KeepPassable(r, before);
                }
                catch (System.Exception e)
                {
                    // one room going wrong shouldn't stop the house from being built
                    Debug.LogError($"[PanelGame] furnishing the {r.Name} of {housePlan.Id} failed: {e}");
                    if (!wallDevices.Any(w => w.Switch && w.Controls == r)) LightSwitch(r, Side.N, r.CX);
                }
            }
        }

        // ================= placing things against walls =================

        static bool ZW(Side s) => s == Side.N || s == Side.S;
        static float SA0(Room r, Side s) => ZW(s) ? r.X0 : r.Z0;
        static float SA1(Room r, Side s) => ZW(s) ? r.X1 : r.Z1;
        static float SLen(Room r, Side s) => SA1(r, s) - SA0(r, s);
        static float SDepth(Room r, Side s) => ZW(s) ? r.Z1 - r.Z0 : r.X1 - r.X0;
        static Side Opp(Side s) => s == Side.N ? Side.S : s == Side.S ? Side.N : s == Side.W ? Side.E : Side.W;
        /// <summary>Which way you face when you look at side s from inside the room: +1 or -1, along x or z.</summary>
        static (bool alongX, int sign) Toward(Side s) { var d = -Inward(s); return (d.x != 0f, d.x + d.z > 0f ? 1 : -1); }

        List<Opening> OpsOn(Room r, Side s)
        {
            bool z = ZW(s); float line = Line(r, s), a0 = SA0(r, s), a1 = SA1(r, s);
            return openings.Where(o => o.ZWall == z && Mathf.Abs(o.Line - line) < 0.01f && o.Center > a0 && o.Center < a1).ToList();
        }

        static bool Passage(Opening o) => o.Kind != OKind.Window;
        bool HasWalk(Room r, Side s) => OpsOn(r, s).Any(Passage);
        bool HasWindow(Room r, Side s) => OpsOn(r, s).Any(o => o.Kind == OKind.Window);

        /// <summary>A floor rectangle against side s: along from a - w/2 to a + w/2, from inset to inset + d out from the wall line.</summary>
        static Rect SRect(Room r, Side s, float a, float w, float inset, float d)
        {
            var p = WP(r, s, a - w / 2f, 0, inset); var q = WP(r, s, a + w / 2f, 0, inset + d);
            return Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.z, q.z), Mathf.Max(p.x, q.x), Mathf.Max(p.z, q.z));
        }

        /// <summary>A box against side s: along at a, w wide, d deep starting inset from the wall line.</summary>
        GameObject G(Room r, Side s, string name, float a, float inset, float w, float d, float y0, float h, Material m, bool solid = false)
        {
            var c = WP(r, s, a, 0, inset + d / 2f);
            return F(r, name, c.x, c.z, ZW(s) ? w : d, ZW(s) ? d : w, y0, h, m, solid);
        }

        bool FClear(Room r, Rect q)
        {
            const float e = 0.001f;
            if (q.xMin < r.X0 + WallT - e || q.xMax > r.X1 - WallT + e || q.yMin < r.Z0 + WallT - e || q.yMax > r.Z1 - WallT + e) return false;
            foreach (var t in fTaken) if (t.Overlaps(q)) return false;
            return true;
        }

        /// <summary>Is the wall face of side s clear from a0 to a1 and y0 to y1 (no door, window, picture, switch or cabinet)?</summary>
        bool FWallClear(Room r, Side s, float a0, float a1, float y0, float y1)
        {
            if (a0 < SA0(r, s) + WallT || a1 > SA1(r, s) - WallT) return false;
            foreach (var o in OpsOn(r, s))
                if (a1 > o.Center - o.Width / 2f - 0.08f && a0 < o.Center + o.Width / 2f + 0.08f && y1 > o.Bottom - 0.02f && y0 < o.Top + 0.08f) return false;
            foreach (var w in fWall)
                if (w.s == s && a1 > w.a0 && a0 < w.a1 && y1 > w.y0 && y0 < w.y1) return false;
            return true;
        }

        void FTake(Room r, Side s, float a, float w, float inset, float d, float wallTop = 0f)
        {
            fTaken.Add(SRect(r, s, a, w, inset, d));
            if (wallTop > 0f) fWall.Add((s, a - w / 2f, a + w / 2f, 0f, wallTop));
        }

        void FWallTake(Side s, float a, float w, float y0, float y1) => fWall.Add((s, a - w / 2f, a + w / 2f, y0, y1));

        /// <summary>Finds room for something w wide and d deep against side s, nearest the fraction pref along the wall.
        /// wallTop: how high it stands against the wall (it can't cover a window or a switch). Reserves the spot.</summary>
        bool FSpot(Room r, Side s, float w, float d, float wallTop, out float at, float pref = 0.5f, float gap = 0f, float keepClear = 0f)
        {
            at = 0f;
            float a0 = SA0(r, s) + WallT + w / 2f + 0.02f, a1 = SA1(r, s) - WallT - w / 2f - 0.02f;
            if (a1 < a0 || SDepth(r, s) < d + 2 * WallT + 0.2f) return false;
            float target = Mathf.Lerp(a0, a1, pref);
            var cands = new List<float>();
            for (float v = a0; v < a1; v += 0.05f) cands.Add(v);
            cands.Add(a1);
            foreach (var v in cands.OrderBy(v => Mathf.Abs(v - target)))
            {
                if (!FClear(r, SRect(r, s, v, w, WallT + gap, d + keepClear))) continue;
                if (wallTop > 0f && !FWallClear(r, s, v - w / 2f, v + w / 2f, 0f, wallTop)) continue;
                at = v;
                FTake(r, s, v, w, WallT + gap, d + keepClear, wallTop);
                return true;
            }
            return false;
        }

        /// <summary>The longest stretch of side s that's free d deep from the wall.</summary>
        (float a, float b) FRun(Room r, Side s, float d)
        {
            float best0 = 0, best1 = 0, cur = float.NaN;
            float lo = SA0(r, s) + WallT, hi = SA1(r, s) - WallT;
            for (float v = lo; v + 0.05f <= hi + 1e-4f; v += 0.05f)
            {
                bool free = FClear(r, SRect(r, s, v + 0.025f, 0.05f, WallT, d));
                if (free && float.IsNaN(cur)) cur = v;
                if ((!free || v + 0.1f > hi + 1e-4f) && !float.IsNaN(cur))
                {
                    float end = free ? v + 0.05f : v;
                    if (end - cur > best1 - best0) { best0 = cur; best1 = end; }
                    cur = float.NaN;
                }
            }
            return (best0, best1);
        }

        /// <summary>Starts a room: keeps every doorway's swing and walk-through clear, and the hatches.</summary>
        void BeginRoom(Room r)
        {
            fTaken.Clear(); fWall.Clear();
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(Passage))
                    fTaken.Add(SRect(r, s, o.Center, o.Width + 0.24f, 0f, o.Kind == OKind.Slider ? 0.9f : 1.0f));
            if (r.Contains(AtticHatch.x, AtticHatch.z)) fTaken.Add(new Rect(AtticHatch.x - 0.8f, AtticHatch.z - 0.75f, 1.6f, 1.5f));
            if (r.Contains(CrawlHatch.x, CrawlHatch.z)) fTaken.Add(new Rect(CrawlHatch.x - 0.45f, CrawlHatch.z - 0.9f, 0.9f, 1.8f));
        }

        Color FArt() => Color.HSVToRGB((float)fRng.NextDouble(), 0.3f + (float)fRng.NextDouble() * 0.35f, 0.45f + (float)fRng.NextDouble() * 0.4f);

        /// <summary>A picture on whichever wall has room for it.</summary>
        void FPicture(Room r, float w, float h, float y = 1.5f, Side? only = null)
        {
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
            {
                if (only.HasValue && s != only.Value) continue;
                float lo = SA0(r, s) + 0.4f + w / 2f, hi = SA1(r, s) - 0.4f - w / 2f;
                for (int t = 0; t < 8 && hi > lo; t++)
                {
                    float a = Mathf.Lerp(lo, hi, (float)fRng.NextDouble());
                    if (!FWallClear(r, s, a - w / 2f - 0.1f, a + w / 2f + 0.1f, y - h / 2f - 0.1f, y + h / 2f + 0.1f)) continue;
                    Picture(r, s, a, y, w, h, FArt());
                    FWallTake(s, a, w + 0.2f, y - h / 2f - 0.1f, y + h / 2f + 0.1f);
                    return;
                }
            }
        }

        /// <summary>v1.14: a scanned armchair with its back to side s, on the same 0.85 m square as the box one.</summary>
        bool FArmchair(Room r, Side s, float a, float inset, bool lounge)
        {
            var c = WP(r, s, a, 0, inset + 0.425f);
            var (alongX, sign) = Toward(s);
            return ArmchairModel(r, c.x, c.z, ModelLib.Yaw(alongX, -sign), lounge);
        }

        /// <summary>v1.14: the scanned wall clock, high on the first wall with room for it (nothing when the model is missing).</summary>
        void FClock(Room r, bool planned = true, Side? skip = null)
        {
            const float y = 2.02f;
            foreach (var s in AllSides)
                for (float a = SA0(r, s) + 0.6f; a < SA1(r, s) - 0.6f && s != skip; a += 0.25f)
                {
                    if (planned ? !FWallClear(r, s, a - 0.3f, a + 0.3f, y - 0.25f, y + 0.25f)
                                : OpsOn(r, s).Any(o => Mathf.Abs(o.Center - a) < o.Width / 2f + 0.4f && o.Top > y - 0.35f)) continue;
                    if (ClockModel(r, s, a, y) && planned) FWallTake(s, a, 0.5f, y - 0.25f, y + 0.25f);
                    return;
                }
        }

        void FPlant(Room r, float h = 1.1f)
        {
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 0.5f, 0.5f, 0f, out float a, fRng.NextDouble() < 0.5 ? 0f : 1f, 0.05f))
                {
                    var c = WP(r, s, a, 0, WallT + 0.3f);
                    Plant(r, c.x, c.z, h);
                    return;
                }
        }

        // ================= lights and switches =================

        /// <summary>A switch on the latch side of a doorway, inside room r, for controls' lights.</summary>
        bool SwitchBy(Room r, Side s, Opening o, Room controls = null)
        {
            float lo = o.Center - o.Width / 2f, hi = o.Center + o.Width / 2f;
            bool latchHigh = o.Kind != OKind.Door || o.Hinge < 0;
            var tries = latchHigh ? new[] { hi + 0.17f, lo - 0.17f, hi + 0.32f, lo - 0.32f } : new[] { lo - 0.17f, hi + 0.17f, lo - 0.32f, hi + 0.32f };
            foreach (float t in tries)
            {
                if (!FWallClear(r, s, t - 0.06f, t + 0.06f, 1.1f, 1.3f)) continue;
                LightSwitch(r, s, t, controls);
                FWallTake(s, t, 0.14f, 0f, 1.35f);   // nothing tall in front of a switch
                fTaken.Add(SRect(r, s, t, 0.3f, 0f, 0.35f));
                return true;
            }
            return false;
        }

        /// <summary>The room's switch by its main way in: a door that swings into it, else any doorway.</summary>
        void MainSwitch(Room r)
        {
            var all = AllSides.SelectMany(s => OpsOn(r, s).Where(Passage).Select(o => (s, o)))
                .OrderBy(p => p.o.Kind == OKind.Door && p.o.Into == r.Index ? 0 : p.o.Kind == OKind.Door || p.o.Kind == OKind.Cased ? 1 : 2).ToList();
            foreach (var (s, o) in all) if (SwitchBy(r, s, o)) return;
        }

        void AnySwitch(Room r)
        {
            foreach (var s in AllSides)
                for (float t = SA0(r, s) + 0.3f; t < SA1(r, s) - 0.3f; t += 0.1f)
                    if (FWallClear(r, s, t - 0.06f, t + 0.06f, 1.1f, 1.3f)) { LightSwitch(r, s, t); FWallTake(s, t, 0.14f, 0f, 1.35f); return; }
            LightSwitch(r, Side.N, r.CX);   // a crowded room still gets one
        }

        float LightRange(Room r, float scale = 1f) => (Mathf.Max(r.X1 - r.X0, r.Z1 - r.Z0) * 0.9f + 1f) * scale;

        void FlushLit(Room r, float x, float z, float range = 0f)
        {
            FlushLight(r, x, z);
            RoomLight(r, new Vector3(x, HouseCeilY - 0.35f, z), range > 0f ? range : LightRange(r));
        }

        /// <summary>Recessed cans on a grid about 6 ft apart, with one or two lights to brighten the room.</summary>
        void Cans(Room r, float spacing = 1.8f)
        {
            float w = r.X1 - r.X0, d = r.Z1 - r.Z0;
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / spacing)), nz = Mathf.Max(1, Mathf.RoundToInt(d / spacing));
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
                CanLight(r, r.X0 + w * (i + 0.5f) / nx, r.Z0 + d * (j + 0.5f) / nz);
            bool wide = w > d;
            if (Mathf.Max(w, d) > 5.5f)
                foreach (float f in new[] { 0.3f, 0.7f })
                    RoomLight(r, new Vector3(wide ? r.X0 + w * f : r.CX, HouseCeilY - 0.45f, wide ? r.CZ : r.Z0 + d * f), LightRange(r, 0.65f), 1.0f);
            else RoomLight(r, new Vector3(r.CX, HouseCeilY - 0.45f, r.CZ), LightRange(r), 1.15f);
        }

        /// <summary>A floor register near an outside wall (under a window when there is one).</summary>
        void FRegister(Room r)
        {
            foreach (var s in AllSides.OrderByDescending(s => HasWindow(r, s)))
            {
                var win = OpsOn(r, s).FirstOrDefault(o => o.Kind == OKind.Window);
                float a = win != null ? win.Center : (SA0(r, s) + SA1(r, s)) / 2f;
                if (OpsOn(r, s).Any(o => Passage(o) && Mathf.Abs(o.Center - a) < o.Width / 2f + 0.3f)) continue;
                var c = WP(r, s, a, 0, WallT + 0.22f);
                Register(r, c.x, c.z, ZW(s));
                return;
            }
        }

        // ================= rooms =================

        void GenBedroom(Room r, bool main)
        {
            float minDim = Mathf.Min(r.X1 - r.X0, r.Z1 - r.Z0);
            float bw = main ? 1.55f : minDim > 3.3f ? 1.37f : 1.0f, bl = bw > 1.5f ? 2.05f : 1.95f;
            var cover = main ? HMat("quilt", new Color(0.36f, 0.42f, 0.5f), 0f, 0.1f, Carpet, 2f)
                : HMat("quilt " + r.Index, Color.HSVToRGB((float)fRng.NextDouble(), 0.4f, 0.6f), 0f, 0.1f, Carpet, 2f);
            Side head = Side.N; float at = 0f; bool placed = false, stands = true;
            var order = AllSides.OrderBy(s => HasWalk(r, s) ? 1 : 0).ThenBy(s => HasWindow(r, s) ? 1 : 0).ThenByDescending(s => SLen(r, s)).ToList();
            foreach (var s in order)
            {
                if (FSpot(r, s, bw + 1.0f, bl + 0.06f, 0f, out at, 0.5f, 0f, 0.6f)) { head = s; placed = true; break; }
            }
            if (!placed)
                foreach (var s in order)
                    if (FSpot(r, s, bw + 0.1f, bl + 0.06f, 0f, out at, 0.5f, 0f, 0.5f)) { head = s; placed = true; stands = false; break; }
            if (placed)
            {
                var c = WP(r, head, at, 0, WallT + 0.06f + bl / 2f);
                bool alongZ = ZW(head);
                int headSign = head == Side.N || head == Side.E ? 1 : -1;
                var rugC = WP(r, head, at, 0, WallT + 0.06f + bl * 0.62f);
                float rw = bw + 1.1f, rd = bl * 0.85f;
                Rug(r, rugC.x, rugC.z, alongZ ? rw : rd, alongZ ? rd : rw, main ? HMat("main rug", new Color(0.82f, 0.8f, 0.75f), 0f, 0.05f, Carpet, 3f) : null);
                Bed(r, c.x, c.z, bw, bl, alongZ, headSign, cover);
                if (stands)
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        var n = WP(r, head, at + sgn * (bw / 2f + 0.27f), 0, WallT + 0.22f);
                        Nightstand(r, n.x, n.z);
                    }
                if (FWallClear(r, head, at - 0.6f, at + 0.6f, 1.3f, 1.95f))
                {
                    Picture(r, head, at, 1.62f, main ? 1.1f : 0.7f, 0.5f, FArt());
                    FWallTake(head, at, 1.2f, 1.3f, 1.95f);
                }
            }
            // dresser (with the TV over it in the main bedroom), closet doors, and odds and ends
            float dw = main ? 1.4f : 0.9f;
            foreach (var s in AllSides.OrderBy(s => placed && s == Opp(head) ? 0 : 1))
            {
                if (placed && s == head) continue;
                if (!FSpot(r, s, dw, 0.48f, main ? 2.0f : 0.85f, out float a, 0.5f, 0.02f, 0.5f)) continue;
                var c = WP(r, s, a, 0, WallT + 0.02f + 0.24f);
                Dresser(r, c.x, c.z, dw, 0.48f, 0.8f, ZW(s));
                if (main) Tv(r, s, a, 1.45f, 1.0f);
                break;
            }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
            {
                if (placed && s == head) continue;
                float cw = main ? 2.0f : 1.6f;
                if (!FSpot(r, s, cw, 0.03f, 2.1f, out float a, fRng.NextDouble() < 0.5 ? 0f : 1f, 0f, 0.6f)) continue;
                int panels = Mathf.RoundToInt(cw / 0.4f);
                for (int i = 0; i < panels; i++) OnWall(r, s, "Bifold panel", a - cw / 2f + 0.2f + i * 0.4f, 1.0f, 0.39f, 2.0f, 0.03f, wWhite);
                break;
            }
            if (main)
            {
                foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                    if (FSpot(r, s, 0.85f, 0.85f, 0.9f, out float a, fRng.NextDouble() < 0.5 ? 0.1f : 0.9f, 0.05f))
                    {
                        if (!FArmchair(r, s, a, WallT + 0.05f, true))
                        {
                            G(r, s, "Armchair", a, WallT + 0.05f, 0.85f, 0.85f, 0f, 0.45f, fabricBlue, true);
                            G(r, s, "Armchair back", a, WallT + 0.05f, 0.85f, 0.15f, 0.45f, 0.45f, fabricBlue);
                        }
                        break;
                    }
                CeilingFan(r, r.CX, r.CZ);
                RoomLight(r, new Vector3(r.CX, HouseCeilY - 0.65f, r.CZ), LightRange(r));
            }
            else
            {
                if (r.Name.StartsWith("Kid"))
                    foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                        if (FSpot(r, s, 0.75f, 0.42f, 0.5f, out float a, 0.2f, 0.03f))
                        {
                            G(r, s, "Toy box", a, WallT + 0.03f, 0.75f, 0.42f, 0f, 0.45f, HMat("toy box", new Color(0.85f, 0.3f, 0.15f), 0f, 0.4f), true);
                            break;
                        }
                foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                    if (FSpot(r, s, 1.1f, 0.55f, 0.8f, out float a, 0.5f, 0.02f, 0.55f))
                    {
                        Desk(r, s, a, 1.1f, 0.55f, false);
                        break;
                    }
                FlushLit(r, r.CX, r.CZ);
            }
            FPicture(r, 0.5f, 0.6f);
            SmokeAlarm(r, r.CX + 0.9f, r.CZ);   // a smoke alarm in every sleeping room, IRC R314.3
            FRegister(r);
            MainSwitch(r);
        }

        /// <summary>A desk against side s with a chair pulled up to it, and a monitor if it's an office.</summary>
        void Desk(Room r, Side s, float a, float w, float d, bool monitor)
        {
            var c = WP(r, s, a, 0, WallT + 0.02f + d / 2f);
            var (alongX, sign) = Toward(s);
            // an office gets the scanned steel desk, its drawer side toward the chair
            if (monitor) Table(r, c.x, c.z, ZW(s) ? w : d, ZW(s) ? d : w, 0.75f, wLight, true, "metal_office_desk", ModelLib.Yaw(alongX, -sign));
            else Table(r, c.x, c.z, ZW(s) ? w : d, ZW(s) ? d : w, 0.75f, wLight);
            var ch = WP(r, s, a, 0, WallT + 0.02f + d + 0.15f);
            Chair(r, ch.x, ch.z, sign, alongX, monitor ? fabricGray : wLight);
            if (!monitor) return;
            G(r, s, "Monitor stand", a, WallT + 0.08f, 0.2f, 0.15f, 0.75f, 0.08f, black);
            G(r, s, "Monitor", a, WallT + 0.1f, 0.62f, 0.03f, 0.86f, 0.38f, black);
            G(r, s, "Monitor screen", a, WallT + 0.13f, 0.58f, 0.002f, 0.88f, 0.34f, HMat("monitor screen", new Color(0.12f, 0.2f, 0.35f), 0f, 0.9f));
            G(r, s, "Keyboard", a, WallT + 0.32f, 0.42f, 0.15f, 0.75f, 0.02f, black);
        }

        void GenOffice(Room r)
        {
            foreach (var s in AllSides.OrderByDescending(s => HasWindow(r, s)).ThenBy(_ => fRng.Next()))
                if (FSpot(r, s, 1.4f, 0.7f, 0.8f, out float a, 0.5f, 0.02f, 0.7f)) { Desk(r, s, a, 1.4f, 0.7f, true); break; }
            for (int k = 0; k < 2; k++)
                foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                    if (FSpot(r, s, 1.0f, 0.32f, 1.85f, out float a, fRng.NextDouble() < 0.5 ? 0.15f : 0.85f, 0.02f))
                    {
                        var c = WP(r, s, a, 0, WallT + 0.02f + 0.16f);
                        Bookshelf(r, c.x, c.z, 1.0f, 0.32f, 1.8f, ZW(s));
                        break;
                    }
            Rug(r, r.CX, r.CZ, (r.X1 - r.X0) * 0.5f, (r.Z1 - r.Z0) * 0.5f, HMat("office rug", new Color(0.4f, 0.42f, 0.45f), 0f, 0.05f, Carpet, 3f));
            FPlant(r, 1.0f);
            FPicture(r, 0.9f, 0.5f, 1.6f);
            FlushLit(r, r.CX, r.CZ);
            SmokeAlarm(r, r.CX + 0.9f, r.CZ);
            FRegister(r);
            MainSwitch(r);
        }

        void GenKitchen(Room r)
        {
            var shaker = HMat("shaker " + Mathf.Abs(housePlan.Seed % 4), new[] { new Color(0.24f, 0.32f, 0.42f), new Color(0.93f, 0.93f, 0.9f), new Color(0.35f, 0.42f, 0.33f), new Color(0.45f, 0.33f, 0.22f) }[Mathf.Abs(housePlan.Seed % 4)], 0f, 0.45f);
            var subway = HMat("subway tile", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f, Tile, 6f);
            MainSwitch(r);   // switch first, so the counter run doesn't swallow its spot by the hallway
            // the counter run: the garage-side wall if it's long enough (that's where the plumbing is), else the longest free wall
            Side s = Side.N; float ra = 0, rb = 0;
            foreach (var cand in new[] { Side.N }.Concat(AllSides.Where(x => x != Side.N).OrderByDescending(x => SLen(r, x))))
            {
                var (a, b) = FRun(r, cand, 0.66f);
                if (b - a >= 2.6f) { s = cand; ra = a; rb = b; break; }
            }
            if (rb - ra < 2.6f) { Cans(r); FRegister(r); return; }
            float L = rb - ra;
            var win = OpsOn(r, s).FirstOrDefault(o => o.Kind == OKind.Window && o.Center > ra && o.Center < rb);
            bool fridgeLow = win == null || win.Center > (ra + rb) / 2f;   // the fridge goes at the end away from the window
            float P(float t) => fridgeLow ? ra + t : rb - t;              // t: distance from the fridge end
            float zIn = WallT;
            // fridge
            float fr = P(0.45f);
            G(r, s, "Fridge", fr, zIn, 0.88f, 0.76f, 0f, 1.78f, steel, true);
            G(r, s, "Fridge seam", fr, zIn + 0.76f, 0.006f, 0.01f, 0.75f, 1.0f, black);
            G(r, s, "Freezer seam", fr, zIn + 0.76f, 0.88f, 0.01f, 0.72f, 0.01f, black);
            foreach (float dx in new[] { -0.04f, 0.04f }) G(r, s, "Fridge handle", fr + dx, zIn + 0.77f, 0.02f, 0.03f, 0.85f, 0.7f, steel);
            OnWall(r, s, "Cabinet over fridge", fr, 2.08f, 0.88f, 0.36f, 0.6f, wWhite);
            FWallTake(s, fr, 0.9f, 0f, 2.3f);
            // range, sink and dishwasher along the rest
            float t0 = 0.92f;
            bool roomy = L >= 3.6f;
            float tR = t0 + (roomy ? 0.3f : 0f) + 0.38f;                   // range center
            float sMin = tR + 0.38f + 0.3f + 0.4f, sMax = L - 0.4f - 0.62f - 0.05f;
            bool dish = sMax >= sMin;
            if (!dish) sMax = L - 0.45f;
            float tW = win != null ? Mathf.Abs(win.Center - P(0f)) : (sMin + sMax) / 2f;
            float tS = Mathf.Clamp(tW, sMin, Mathf.Max(sMin, sMax));
            if (tS + 0.4f > L) { tS = L - 0.4f; }
            bool range = tS - 0.4f >= tR + 0.38f + 0.05f;
            // base cabinets and countertop in two pieces around the range
            void Base(float t1, float t2)
            {
                // the sink base is its own cabinet (Fixtures.cs), so the run breaks around it
                if (tS > t1 && tS < t2) { if (tS - 0.42f - t1 > 0.05f) BaseRun(t1, tS - 0.42f); if (t2 - tS - 0.42f > 0.05f) BaseRun(tS + 0.42f, t2); }
                else BaseRun(t1, t2);
            }
            void BaseRun(float t1, float t2)
            {
                if (t2 - t1 < 0.05f) return;
                float a = (P(t1) + P(t2)) / 2f, w = t2 - t1;
                G(r, s, "Base cabinets", a, zIn, w, 0.6f, 0.1f, 0.77f, shaker, true);
                G(r, s, "Toe kick", a, zIn, w, 0.54f, 0f, 0.1f, black);
                G(r, s, "Countertop", a, zIn, w, 0.65f, 0.87f, 0.04f, granite);
                for (float t = t1 + 0.5f; t < t2 - 0.1f; t += 0.5f) G(r, s, "Cabinet seam", P(t), zIn + 0.6f, 0.006f, 0.01f, 0.12f, 0.7f, black);
            }
            if (range)
            {
                Base(t0, tR - 0.38f);
                Base(tR + 0.38f, L);
                float a = P(tR);
                G(r, s, "Range", a, zIn, 0.76f, 0.66f, 0f, 0.92f, steel, true);
                G(r, s, "Cooktop", a, zIn + 0.03f, 0.74f, 0.6f, 0.92f, 0.01f, glassDark);
                G(r, s, "Oven window", a, zIn + 0.66f, 0.5f, 0.005f, 0.3f, 0.3f, glassDark);
                OnWall(r, s, "Microwave", a, 1.62f, 0.76f, 0.42f, 0.38f, steel);
                OnWall(r, s, "Microwave door", a, 1.62f, 0.5f, 0.3f, 0.385f, glassDark);
                FWallTake(s, a, 0.8f, 0f, 2.3f);
            }
            else Base(t0, L);
            float sa = P(tS);
            KitchenSinkReal(r, s, sa, zIn, shaker, granite);
            FWallTake(s, sa, 0.8f, 0.9f, 1.4f);
            if (dish) G(r, s, "Dishwasher", P(tS + 0.73f), zIn + 0.6f, 0.6f, 0.01f, 0.1f, 0.75f, steel);
            // uppers and backsplash wherever the wall is clear (not over the window, fridge or range)
            for (float t = t0; t < L - 0.05f; t += 0.05f)
            {
                float t1 = t;
                while (t < L - 0.05f && FWallClear(r, s, Mathf.Min(P(t), P(t + 0.05f)), Mathf.Max(P(t), P(t + 0.05f)), 1.45f, 2.25f)) t += 0.05f;
                if (t - t1 >= 0.3f)
                {
                    OnWall(r, s, "Upper cabinets", (P(t1) + P(t)) / 2f, 1.85f, t - t1, 0.75f, 0.33f, wWhite);
                    OnWall(r, s, "Backsplash", (P(t1) + P(t)) / 2f, 1.17f, t - t1, 0.55f, 0.008f, subway);
                }
            }
            FWallTake(s, (P(t0) + P(L)) / 2f, L - t0, 1.45f, 2.3f);
            // countertop receptacles: GFCI, 210.8(A)(6), about every 4 ft so no point on the counter is more than 2 ft away, 210.52(C)(1)
            float last = -9f;
            int placed = 0;
            for (float t = t0 + 0.3f; t < L - 0.15f; t += 0.1f)
            {
                if (t - last < 1.15f) continue;
                if (range && Mathf.Abs(t - tR) < 0.5f) continue;
                if (Mathf.Abs(t - tS) < 0.5f) continue;
                float a = P(t);
                if (!FWallClear(r, s, a - 0.05f, a + 0.05f, 1.02f, 1.18f)) continue;
                Outlet(r, s, a, 1.1f, OutletStyle.Gfci, 0.008f);
                FWallTake(s, a, 0.1f, 1.02f, 1.18f);
                last = t; placed++;
            }
            if (placed == 0) Outlet(r, s, P(t0 + 0.2f), 1.1f, OutletStyle.Gfci, 0.008f);
            fTaken.Add(SRect(r, s, (ra + rb) / 2f, L, 0f, 0.66f + 0.9f));   // standing room in front of the counter
            // an island if there's room for it and a walkway around it
            float islandIn = zIn + 0.66f + 1.05f;
            if (SDepth(r, s) >= 3.9f && L >= 3.2f)
            {
                float iw = Mathf.Min(2.0f, L - 1.4f), ia = (P(t0) + P(L)) / 2f;
                if (FClear(r, SRect(r, s, ia, iw + 0.2f, islandIn - 0.05f, 1.9f)))
                {
                    G(r, s, "Island", ia, islandIn, iw, 0.9f, 0.1f, 0.78f, shaker, true);
                    G(r, s, "Island toe kick", ia, islandIn + 0.03f, iw - 0.06f, 0.84f, 0f, 0.1f, black);
                    G(r, s, "Island top", ia, islandIn, iw + 0.1f, 1.1f, 0.88f, 0.04f, granite);
                    int stools = Mathf.Max(2, Mathf.FloorToInt(iw / 0.65f));
                    for (int i = 0; i < stools; i++)
                    {
                        float a = ia - iw / 2f + iw * (i + 0.5f) / stools;
                        var st = WP(r, s, a, 0, islandIn + 1.35f);
                        var (stX, stSign) = Toward(s);   // you sit facing the island
                        if (!StoolModel(r, st.x, st.z, ModelLib.Yaw(stX, stSign)))
                        {
                            HC(r, "Stool seat", new Vector3(st.x, FloorY + 0.66f, st.z), 0.38f, 0.05f, wDark);
                            HC(r, "Stool post", new Vector3(st.x, FloorY + 0.33f, st.z), 0.05f, 0.62f, black);
                            HC(r, "Stool foot", new Vector3(st.x, FloorY + 0.01f, st.z), 0.36f, 0.02f, black);
                        }
                        var pd = WP(r, s, a, 0, islandIn + 0.45f);
                        Tube(r.T, r.Layer, "Pendant cord", new Vector3(pd.x, HouseCeilY, pd.z), new Vector3(pd.x, HouseCeilY - 0.7f, pd.z), 0.008f, black);
                        HC(r, "Pendant", new Vector3(pd.x, HouseCeilY - 0.8f, pd.z), 0.22f, 0.2f, black);
                        HC(r, "Pendant glow", new Vector3(pd.x, HouseCeilY - 0.905f, pd.z), 0.18f, 0.01f, GlowMat(r, new Color(1f, 0.92f, 0.78f)));
                    }
                }
            }
            FClock(r);
            Cans(r);
            FRegister(r);
        }

        void GenDining(Room r)
        {
            float w = r.X1 - r.X0, d = r.Z1 - r.Z0;
            bool longX = w >= d;
            float tl = Mathf.Min(1.8f, Mathf.Max(w, d) - 2.0f), tw = 0.95f;
            if (tl < 1.0f) tl = 1.0f;
            float tx = longX ? tl : tw, tz = longX ? tw : tl;
            Rug(r, r.CX, r.CZ, tx + 1.2f, tz + 1.2f);
            Table(r, r.CX, r.CZ, tx, tz, 0.76f, wDark);
            int per = tl >= 1.6f ? 2 : 1;
            for (int i = 0; i < per; i++)
            {
                float off = per == 1 ? 0f : (i - 0.5f) * 1.0f;
                foreach (int side in new[] { -1, 1 })
                {
                    if (longX) Chair(r, r.CX + off, r.CZ + side * (tw / 2f + 0.25f), -side, false, wDark);
                    else Chair(r, r.CX + side * (tw / 2f + 0.25f), r.CZ + off, -side, true, wDark);
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                if (longX) Chair(r, r.CX + side * (tl / 2f + 0.25f), r.CZ, -side, true, wDark);
                else Chair(r, r.CX, r.CZ + side * (tl / 2f + 0.25f), -side, false, wDark);
            }
            fTaken.Add(new Rect(r.CX - tx / 2f - 0.55f, r.CZ - tz / 2f - 0.55f, tx + 1.1f, tz + 1.1f));
            // chandelier
            var c = new Vector3(r.CX, 0, r.CZ);
            Tube(r.T, r.Layer, "Chandelier chain", new Vector3(c.x, HouseCeilY, c.z), new Vector3(c.x, HouseCeilY - 0.6f, c.z), 0.01f, brass);
            HC(r, "Chandelier body", new Vector3(c.x, HouseCeilY - 0.68f, c.z), 0.12f, 0.16f, brass);
            var glow = GlowMat(r, new Color(1f, 0.9f, 0.7f));
            for (int i = 0; i < 5; i++)
            {
                float ang = i * 72f * Mathf.Deg2Rad;
                var tip = new Vector3(c.x + Mathf.Cos(ang) * 0.32f, HouseCeilY - 0.7f, c.z + Mathf.Sin(ang) * 0.32f);
                Tube(r.T, r.Layer, "Arm", new Vector3(c.x, HouseCeilY - 0.74f, c.z), tip, 0.015f, brass);
                HC(r, "Candle", tip + new Vector3(0, 0.06f, 0), 0.05f, 0.12f, glow);
            }
            HC(r, "Ceiling medallion", new Vector3(c.x, HouseCeilY - 0.006f, c.z), 0.4f, 0.012f, wWhite);
            RoomLight(r, new Vector3(c.x, HouseCeilY - 0.6f, c.z), LightRange(r));
            // switches by the front door and by the kitchen
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(o => o.Kind == OKind.FrontDoor)) SwitchBy(r, s, o);
            MainSwitch(r);
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 1.4f, 0.45f, 0.9f, out float a, 0.5f, 0.02f))
                {
                    var b = WP(r, s, a, 0, WallT + 0.02f + 0.225f);
                    float buffetTop = Dresser(r, b.x, b.z, 1.4f, 0.45f, 0.85f, ZW(s));   // buffet
                    HC(r, "Vase", new Vector3(b.x, FloorY + buffetTop + 0.12f, b.z), 0.12f, 0.24f, HMat("vase", new Color(0.2f, 0.45f, 0.5f), 0f, 0.8f));
                    break;
                }
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(o => o.Kind == OKind.FrontDoor))
                {
                    var m = WP(r, s, o.Center, 0, WallT + 0.3f);
                    F(r, "Front door mat", m.x, m.z, ZW(s) ? 0.8f : 0.5f, ZW(s) ? 0.5f : 0.8f, 0f, 0.012f, HMat("door mat", new Color(0.3f, 0.25f, 0.2f), 0f, 0.05f, Carpet, 3f));
                }
            FPlant(r, 1.2f);
            FPicture(r, 0.5f, 0.7f, 1.55f);
            FRegister(r);
        }

        void GenLiving(Room r)
        {
            MainSwitch(r);
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(o => o.Kind == OKind.Slider)) SwitchBy(r, s, o);
            // media wall: the longest wall with no doorway, TV over a console; the sofa faces it
            bool tv = false; Side ts = Side.W; float ta = 0f;
            foreach (var s in AllSides.OrderBy(s => HasWalk(r, s) ? 1 : 0).ThenBy(s => HasWindow(r, s) ? 1 : 0).ThenByDescending(s => SLen(r, s)))
                if (FSpot(r, s, 1.7f, 0.45f, 2.05f, out ta, 0.5f, 0.02f)) { ts = s; tv = true; break; }
            if (tv)
            {
                var cc = WP(r, ts, ta, 0, WallT + 0.02f + 0.225f);
                if (!ConsoleModel(r, cc.x, cc.z, 1.7f, 0.45f, 0.55f, ZW(ts)))
                    F(r, "TV console", cc.x, cc.z, ZW(ts) ? 1.7f : 0.45f, ZW(ts) ? 0.45f : 1.7f, 0f, 0.55f, wDark, true);
                Tv(r, ts, ta, 1.35f, 1.4f);
                var sp = WP(r, ts, ta + 0.65f, 0, WallT + 0.25f);
                HC(r, "Speaker", new Vector3(sp.x, FloorY + 0.63f, sp.z), 0.1f, 0.16f, black);
                float depth = SDepth(r, ts) - 2 * WallT;
                float dist = Mathf.Min(3.3f, depth - 0.6f);   // TV wall to the sofa's center
                bool sofa = false;
                for (float dd = dist; dd >= 2.2f && !sofa; dd -= 0.2f)
                    foreach (float shift in new[] { 0f, -0.3f, 0.3f, -0.6f, 0.6f })
                    {
                        var q = SRect(r, ts, ta + shift, 2.3f, WallT + dd - 0.5f, 1.0f);
                        if (!FClear(r, q)) continue;
                        fTaken.Add(q);
                        var sc = WP(r, ts, ta + shift, 0, WallT + dd);
                        var (alongX, sign) = Toward(ts);
                        Sofa(r, sc.x, sc.z, 2.2f, alongX, sign, fabricGray);
                        var tc = WP(r, ts, ta + shift, 0, WallT + dd - 1.0f);
                        Table(r, tc.x, tc.z, ZW(ts) ? 1.2f : 0.6f, ZW(ts) ? 0.6f : 1.2f, 0.42f, wDark);
                        var rc = WP(r, ts, ta + shift, 0, WallT + dd - 0.9f);
                        Rug(r, rc.x, rc.z, ZW(ts) ? 3.0f : 2.2f, ZW(ts) ? 2.2f : 3.0f, HMat("living rug", new Color(0.7f, 0.62f, 0.5f), 0f, 0.05f, Carpet, 3f));
                        fTaken.Add(SRect(r, ts, ta + shift, 1.4f, WallT + dd - 1.35f, 0.75f));
                        sofa = true;
                        break;
                    }
            }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 0.85f, 0.85f, 0.9f, out float a, fRng.NextDouble() < 0.5 ? 0.1f : 0.9f, 0.1f))
                {
                    if (!FArmchair(r, s, a, WallT + 0.1f, false))
                    {
                        G(r, s, "Armchair", a, WallT + 0.1f, 0.85f, 0.85f, 0f, 0.45f, fabricBlue, true);
                        G(r, s, "Armchair back", a, WallT + 0.1f, 0.85f, 0.15f, 0.45f, 0.45f, fabricBlue);
                    }
                    break;
                }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 1.2f, 0.32f, 1.85f, out float a, 0.5f, 0.02f))
                {
                    var c = WP(r, s, a, 0, WallT + 0.02f + 0.16f);
                    Bookshelf(r, c.x, c.z, 1.2f, 0.32f, 1.8f, ZW(s));
                    break;
                }
            FPlant(r, 1.3f);
            FPlant(r, 0.9f);
            FPicture(r, 1.0f, 0.6f, 1.6f);
            CeilingFan(r, r.CX, r.CZ);
            Cans(r, 2.2f);
            SmokeAlarm(r, r.CX + 1.2f, r.CZ + 0.8f);
            FRegister(r);
        }

        void GenBath(Room r, bool main)
        {
            MainSwitch(r);
            var doorSide = AllSides.FirstOrDefault(s => HasWalk(r, s));
            var tile = HMat("subway tile", new Color(0.96f, 0.96f, 0.95f), 0f, 0.85f, Tile, 6f);
            // tub (hall bath) or a glass shower (main bath) on the far wall
            bool wet = false;
            if (!main)
                foreach (var s in AllSides.OrderBy(s => s == Opp(doorSide) ? 0 : 1).ThenBy(s => HasWindow(r, s) ? 1 : 0))
                {
                    float len = SLen(r, s) - 2 * WallT;
                    float tw = Mathf.Min(1.6f, len - 0.05f);
                    if (tw < 1.5f || !FSpot(r, s, tw, 0.76f, 0f, out float a, 0.5f)) continue;
                    BathtubReal(r, s, a, WallT, tw);
                    float tileTop = HasWindow(r, s) ? 1.45f : 2.0f;
                    OnWall(r, s, "Tub tile", a, (0.5f + tileTop) / 2f, tw, tileTop - 0.5f, 0.012f, tile);
                    Tube(r.T, r.Layer, "Curtain rod", WP(r, s, a - tw / 2f, FloorY + 1.95f, WallT + 0.78f), WP(r, s, a + tw / 2f, FloorY + 1.95f, WallT + 0.78f), 0.02f, steel);
                    G(r, s, "Shower curtain", a - tw / 4f, WallT + 0.77f, tw / 2f, 0.02f, 0.45f, 1.48f, HMat("curtain", new Color(0.85f, 0.9f, 0.92f), 0f, 0.1f, Carpet, 3f));
                    FWallTake(s, a, tw, 0f, 2.0f);
                    wet = true;
                    break;
                }
            if (!wet)
                foreach (var s in AllSides.OrderBy(s => s == Opp(doorSide) ? 0 : 1).ThenBy(s => HasWindow(r, s) ? 1 : 0))
                {
                    if (!FSpot(r, s, 0.9f, 0.9f, 2.0f, out float a, 0.0f) && !FSpot(r, s, 0.9f, 0.9f, 2.0f, out a, 1.0f)) continue;
                    var glass = HMat("shower glass", new Color(0.8f, 0.9f, 0.92f, 1f), 0.1f, 0.95f);
                    ShowerPanReal(r, s, a, WallT);
                    G(r, s, "Shower glass", a, WallT + 0.89f, 0.9f, 0.012f, 0.08f, 1.9f, glass);
                    OnWall(r, s, "Shower tile", a, 1.0f, 0.9f, 2.0f, 0.006f, tile);
                    // the side glass, on whichever end faces the room
                    bool lowFree = a - 0.45f - WallT - 0.1f > SA0(r, s);
                    float ga = lowFree ? a - 0.45f : a + 0.45f;
                    var gc = WP(r, s, ga, 0, WallT + 0.45f);
                    F(r, "Shower glass", gc.x, gc.z, ZW(s) ? 0.012f : 0.9f, ZW(s) ? 0.9f : 0.012f, 0.08f, 1.9f, glass);
                    break;
                }
            // vanity with a mirror, a light over it and the GFCI beside it (within 3 ft of the basin, 210.52(D); GFCI, 210.8(A)(1))
            float vw = main ? 1.5f : 0.9f;
            bool vanity = false;
            foreach (var w in new[] { vw, 0.9f, 0.6f })
            {
                foreach (var s in AllSides.OrderBy(s => HasWindow(r, s) ? 1 : 0).ThenBy(s => s == doorSide ? 1 : 0))
                {
                    if (!FSpot(r, s, w, 0.55f, 2.1f, out float a, 0.5f, 0f, 0.6f)) continue;
                    var wood = main ? wDark : wWhite;
                    VanityReal(r, s, a, WallT, w, 0.55f, 0.58f, w >= 1.4f ? 2 : 1, wood, granite);
                    OnWall(r, s, "Mirror", a, 1.5f, w - 0.1f, 0.7f, 0.01f, HMat("mirror", new Color(0.8f, 0.85f, 0.88f), 0.95f, 0.95f));
                    OnWall(r, s, "Vanity light", a, 2.0f, Mathf.Min(0.9f, w - 0.2f), 0.08f, 0.1f, GlowMat(r, new Color(1f, 0.95f, 0.85f)));
                    float oa = float.NaN;
                    foreach (float t in new[] { a + w / 2f + 0.15f, a - w / 2f - 0.15f })
                        if (FWallClear(r, s, t - 0.05f, t + 0.05f, 0.95f, 1.15f)) { oa = t; break; }
                    if (float.IsNaN(oa)) oa = a + w / 2f - 0.1f;   // on the backsplash, under the mirror
                    Outlet(r, s, oa, 1.05f, OutletStyle.Gfci);
                    vanity = true;
                    break;
                }
                if (vanity) break;
            }
            if (!vanity) Outlet(r, doorSide, SA0(r, doorSide) + 0.25f, 1.05f, OutletStyle.Gfci);
            // toilet, tank to the wall
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
            {
                if (!FSpot(r, s, 0.76f, 0.72f, 0.8f, out float a, fRng.NextDouble() < 0.5 ? 0.2f : 0.8f, 0f, 0.4f)) continue;
                ToiletReal(r, s, a, WallT, 0.72f);
                break;
            }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                for (float t = SA0(r, s) + 0.5f; t < SA1(r, s) - 0.5f; t += 0.2f)
                    if (FWallClear(r, s, t - 0.35f, t + 0.35f, 0.75f, 1.3f))
                    {
                        OnWall(r, s, "Towel bar", t, 1.2f, 0.6f, 0.025f, 0.06f, steel);
                        OnWall(r, s, "Towel", t, 1.0f, 0.4f, 0.4f, 0.05f, HMat("towel " + Mathf.Abs(housePlan.Seed % 3), new[] { new Color(0.2f, 0.45f, 0.55f), new Color(0.85f, 0.85f, 0.8f), new Color(0.55f, 0.3f, 0.3f) }[Mathf.Abs(housePlan.Seed % 3)], 0f, 0.1f, Carpet, 3f));
                        FWallTake(s, t, 0.7f, 0.75f, 1.3f);
                        goto towelDone;
                    }
            towelDone:
            Rug(r, r.CX, r.CZ, 0.9f, 0.6f, HMat("bath mat", new Color(0.85f, 0.85f, 0.82f), 0f, 0.05f, Carpet, 3f));
            ExhaustFan(r, r.CX + 0.35f, r.CZ);
            FlushLight(r, r.CX - 0.35f, r.CZ);
            RoomLight(r, new Vector3(r.CX, HouseCeilY - 0.4f, r.CZ), LightRange(r));
        }

        void GenLaundry(Room r)
        {
            // switches by the garage door and the hallway door
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(Passage)) SwitchBy(r, s, o);
            var white = HMat("appliance white", new Color(0.95f, 0.95f, 0.94f), 0.1f, 0.7f);
            var door = HMat("washer door", new Color(0.25f, 0.28f, 0.32f), 0.4f, 0.9f);
            // the pair on the wall with no doors (west, where the plan keeps automatic receptacles off), front-loaders facing the room
            bool pair = false;
            foreach (var s in new[] { Side.W }.Concat(AllSides.Where(x => x != Side.W).OrderBy(x => HasWalk(r, x) ? 1 : 0)))
            {
                if (!FSpot(r, s, 1.5f, 0.72f, 2.3f, out float a, 0.5f, 0.02f, 0.5f)) continue;
                var names = new[] { (a - 0.375f, "Washer"), (a + 0.375f, "Dryer") };
                foreach (var (x, name) in names)
                {
                    G(r, s, name, x, WallT + 0.02f, 0.7f, 0.69f, 0f, 0.98f, white, true);
                    var ph = WP(r, s, x, FloorY + 0.48f, WallT + 0.72f);
                    var porthole = HC(r, name + " door", ph, 0.44f, 0.03f, door, ZW(s) ? new Vector3(90, 0, 0) : new Vector3(0, 0, 90));
                    porthole.transform.localScale = new Vector3(0.44f, 0.015f, 0.44f);
                    G(r, s, name + " controls", x, WallT + 0.68f, 0.6f, 0.03f, 0.82f, 0.12f, HMat("control panel", new Color(0.8f, 0.8f, 0.8f), 0.4f, 0.6f));
                }
                float wa = a - 0.375f;
                OnWall(r, s, "Washer box", wa, 1.15f, 0.3f, 0.22f, 0.03f, porcelain);
                var hv = WP(r, s, wa - 0.08f, FloorY + 1.15f, WallT + 0.04f); var cv = WP(r, s, wa + 0.08f, FloorY + 1.15f, WallT + 0.04f);
                var axis = ZW(s) ? new Vector3(90, 0, 0) : new Vector3(0, 0, 90);
                HC(r, "Hot valve", hv, 0.03f, 0.03f, HMat("red valve", new Color(0.75f, 0.1f, 0.08f), 0f, 0.5f), axis);
                HC(r, "Cold valve", cv, 0.03f, 0.03f, HMat("blue valve", new Color(0.12f, 0.3f, 0.7f), 0f, 0.5f), axis);
                float ga = FWallClear(r, s, a - 0.9f, a - 0.8f, 1.05f, 1.25f) ? a - 0.85f : a + 0.1f;
                Outlet(r, s, ga, 1.15f, OutletStyle.Gfci);   // laundry receptacles need GFCI, 210.8(A)(10)
                Outlet(r, s, a + 0.375f, 1.15f, OutletStyle.Dryer);   // 30 A, 4-wire dryer receptacle
                OnWall(r, s, "Upper cabinets", a, 1.95f, 1.5f, 0.6f, 0.33f, wWhite);
                pair = true;
                break;
            }
            if (!pair)
            {
                // a tight laundry closet still gets its receptacles
                Outlet(r, Side.W, r.CZ - 0.4f, 1.15f, OutletStyle.Gfci);
                Outlet(r, Side.W, r.CZ + 0.4f, 1.15f, OutletStyle.Dryer);
            }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 0.55f, 0.6f, 1.1f, out float a, 0.9f, 0.02f))
                {
                    UtilitySinkReal(r, s, a, WallT, 0.55f, 0.6f);
                    break;
                }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 0.45f, 0.35f, 0f, out float a, 0.1f, 0.03f))
                {
                    G(r, s, "Laundry basket", a, WallT + 0.03f, 0.45f, 0.35f, 0f, 0.3f, HMat("basket", new Color(0.85f, 0.85f, 0.8f), 0f, 0.3f));
                    break;
                }
            // coat hooks by the garage door
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(o => Passage(o) && Mathf.Abs(o.Line - (float)Houses.GarageZ) < 0.01f && o.ZWall))
                {
                    var m = WP(r, s, o.Center, 0, WallT + 0.45f);
                    Rug(r, m.x, m.z, 0.8f, 0.5f, HMat("door mat", new Color(0.3f, 0.25f, 0.2f), 0f, 0.05f, Carpet, 3f));
                    foreach (float t in new[] { o.Center + o.Width / 2f + 0.75f, o.Center - o.Width / 2f - 0.75f })
                        if (FWallClear(r, s, t - 0.45f, t + 0.45f, 1.3f, 1.8f))
                        {
                            for (int i = 0; i < 4; i++) OnWall(r, s, "Coat hook", t - 0.33f + i * 0.22f, 1.7f, 0.025f, 0.06f, 0.06f, black);
                            OnWall(r, s, "Jacket", t - 0.11f, 1.4f, 0.3f, 0.55f, 0.08f, HMat("jacket", new Color(0.5f, 0.15f, 0.1f), 0f, 0.15f));
                            break;
                        }
                }
            FlushLit(r, r.CX, r.CZ);
        }

        void GenUtility(Room r)
        {
            var cabinet = HMat("furnace", new Color(0.78f, 0.76f, 0.7f), 0.3f, 0.4f);
            var galv = HMat("galvanized", new Color(0.68f, 0.7f, 0.7f), 0.75f, 0.45f, PanelArt.Noise, 2f);
            MainSwitch(r);
            foreach (var s in AllSides.OrderBy(s => HasWalk(r, s) ? 1 : 0))
                if (FSpot(r, s, 0.6f, 0.76f, 2.44f, out float a, 0f, 0.05f, 0.6f))
                {
                    G(r, s, "Air handler stand", a, WallT + 0.05f, 0.6f, 0.76f, 0f, 0.1f, HMat("stand", new Color(0.3f, 0.3f, 0.3f), 0.4f, 0.3f), true);
                    G(r, s, "Air handler", a, WallT + 0.07f, 0.55f, 0.72f, 0.1f, 1.3f, cabinet, true);
                    G(r, s, "Supply plenum", a, WallT + 0.1f, 0.5f, 0.6f, 1.4f, 1.04f, galv);
                    G(r, s, "Filter slot", a, WallT + 0.79f, 0.5f, 0.03f, 0.2f, 0.04f, black);
                    float da = a + 0.55f < SA1(r, s) - 0.2f ? a + 0.55f : a - 0.55f;
                    OnWall(r, s, "Furnace disconnect", da, 1.4f, 0.12f, 0.18f, 0.07f, HMat("disconnect", new Color(0.55f, 0.56f, 0.55f), 0.2f, 0.4f));
                    FWallTake(s, da, 0.2f, 1.2f, 1.6f);
                    break;
                }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 1.1f, 0.75f, 0.9f, out float a, 0.5f, 0.03f))
                {
                    G(r, s, "Chest freezer", a, WallT + 0.03f, 1.1f, 0.75f, 0f, 0.85f, porcelain, true);
                    G(r, s, "Freezer lid seam", a, WallT + 0.02f, 1.12f, 0.77f, 0.75f, 0.01f, HMat("seam", new Color(0.6f, 0.6f, 0.6f), 0f, 0.4f));
                    break;
                }
            var shelfSteel = HMat("shelf steel", new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.35f);
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 1.2f, 0.45f, 1.9f, out float a, 1f, 0.02f))
                {
                    // v1.14: a scanned steel shelving unit when it's in the project (the paint cans stand on its real shelves)
                    var sc = WP(r, s, a, FloorY, WallT + 0.02f + 0.225f);
                    var (shX, shSign) = Toward(s);
                    var tops = ShelvingModel(r.T, r.Layer, sc, ModelLib.Yaw(shX, -shSign), 1.2f, 0.45f, 1.85f);
                    for (int k = 0; k < 4; k++)
                    {
                        float y = tops != null ? tops[k] - 0.015f : 0.15f + k * 0.5f;
                        if (tops == null) G(r, s, "Shelf", a, WallT + 0.02f, 1.2f, 0.45f, y, 0.02f, shelfSteel);
                        for (int i = 0; i < 3; i++)
                        {
                            var p = WP(r, s, a - 0.4f + i * 0.4f, FloorY + y + 0.11f, WallT + 0.245f);
                            HC(r, "Paint can", p, 0.17f, 0.19f, HMat("paint can " + ((k + i) % 3), new[] { new Color(0.85f, 0.85f, 0.85f), new Color(0.6f, 0.65f, 0.75f), new Color(0.8f, 0.75f, 0.6f) }[(k + i) % 3], 0.7f, 0.5f));
                        }
                    }
                    if (tops == null) foreach (float da in new[] { -0.58f, 0.58f }) G(r, s, "Upright", a + da, WallT + 0.02f, 0.03f, 0.45f, 0f, 1.85f, shelfSteel);
                    G(r, s, "Shelving", a, WallT + 0.02f, 1.2f, 0.45f, 0f, 0.02f, shelfSteel, true).GetComponent<Renderer>().enabled = tops == null;
                    break;
                }
            foreach (var s in AllSides.OrderBy(_ => fRng.Next()))
                if (FSpot(r, s, 0.38f, 0.26f, 0.6f, out float a, 0.3f, 0.03f))
                {
                    G(r, s, "Dehumidifier", a, WallT + 0.03f, 0.38f, 0.26f, 0f, 0.6f, porcelain);
                    break;
                }
            // bare-bulb keyless lampholder: utility rooms rarely get a nicer fixture
            HC(r, "Lampholder", new Vector3(r.CX, HouseCeilY - 0.04f, r.CZ), 0.11f, 0.07f, porcelain);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "Bulb"; bulb.layer = r.Layer; bulb.transform.SetParent(r.T, false);
            bulb.transform.position = new Vector3(r.CX, HouseCeilY - 0.12f, r.CZ);
            bulb.transform.localScale = Vector3.one * 0.07f;
            bulb.GetComponent<Renderer>().sharedMaterial = GlowMat(r, new Color(1f, 0.95f, 0.8f));
            NoCollider(bulb);
            RoomLight(r, new Vector3(r.CX, HouseCeilY - 0.4f, r.CZ), LightRange(r));
            if (r.Contains(CrawlHatch.x, CrawlHatch.z)) CrawlHatchTop(r);
        }

        void GenHall(Room r)
        {
            bool alongX = r.X1 - r.X0 >= r.Z1 - r.Z0;
            float len = alongX ? r.X1 - r.X0 : r.Z1 - r.Z0;
            // switches at both ends: by the doorway at each end of the hall
            var ways = AllSides.SelectMany(s => OpsOn(r, s).Where(Passage).Select(o => (s, o))).ToList();
            if (ways.Count > 0)
            {
                var lo = ways.OrderBy(p => alongX ? (p.o.ZWall ? p.o.Center : p.o.Line) : (p.o.ZWall ? p.o.Line : p.o.Center)).First();
                var hi = ways.OrderBy(p => alongX ? (p.o.ZWall ? p.o.Center : p.o.Line) : (p.o.ZWall ? p.o.Line : p.o.Center)).Last();
                SwitchBy(r, hi.s, hi.o);
                if (hi.o != lo.o) SwitchBy(r, lo.s, lo.o);
            }
            Rug(r, r.CX, r.CZ, alongX ? len - 1.2f : 0.8f, alongX ? 0.8f : len - 1.2f, HMat("runner", new Color(0.45f, 0.18f, 0.15f), 0f, 0.05f, Carpet, 4f));
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 3.2f));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                var p = alongX ? new Vector3(Mathf.Lerp(r.X0, r.X1, t), 0, r.CZ) : new Vector3(r.CX, 0, Mathf.Lerp(r.Z0, r.Z1, t));
                if (r.Contains(AtticHatch.x, AtticHatch.z) && Mathf.Abs(p.x - AtticHatch.x) < 0.95f && Mathf.Abs(p.z - AtticHatch.z) < 0.6f)
                    p += alongX ? new Vector3(p.x < AtticHatch.x ? -0.95f : 0.95f, 0, 0) : new Vector3(0, 0, p.z < AtticHatch.z ? -0.95f : 0.95f);
                FlushLit(r, p.x, p.z, 3.8f);
            }
            float sx = r.CX + (alongX ? 0.6f : 0f), sz = r.CZ + (alongX ? 0f : 0.6f);
            if (r.Contains(AtticHatch.x, AtticHatch.z) && Mathf.Abs(sx - AtticHatch.x) < 0.9f) sx = AtticHatch.x + (sx < AtticHatch.x ? -1.0f : 1.0f);
            SmokeAlarm(r, sx, sz);   // outside the bedrooms, IRC R314.3
            // thermostat, pictures, and a linen closet at the end
            foreach (var s in AllSides.Where(s => ZW(s) == alongX))
            {
                bool done = false;
                for (float t = (SA0(r, s) + SA1(r, s)) / 2f, k = 0; k < 40 && !done; k++, t += (k % 2 == 0 ? 1 : -1) * k * 0.1f)
                    if (FWallClear(r, s, t - 0.1f, t + 0.1f, 1.35f, 1.65f))
                    {
                        OnWall(r, s, "Thermostat", t, 1.5f, 0.1f, 0.1f, 0.025f, porcelain);
                        HB(r, "Thermostat screen", WP(r, s, t, FloorY + 1.51f, WallT + 0.026f), WS(s, 0.06f, 0.04f, 0.002f), HMat("thermostat screen", new Color(0.2f, 0.5f, 0.75f), 0f, 0.9f));
                        FWallTake(s, t, 0.2f, 1.35f, 1.65f);
                        done = true;
                    }
                if (done) break;
            }
            for (int i = 0; i < 3; i++) FPicture(r, 0.5f, 0.5f);
            foreach (var s in AllSides.Where(s => ZW(s) != alongX))
                if (FWallClear(r, s, (SA0(r, s) + SA1(r, s)) / 2f - 0.45f, (SA0(r, s) + SA1(r, s)) / 2f + 0.45f, 0f, 2.1f))
                {
                    float c = (SA0(r, s) + SA1(r, s)) / 2f;
                    OnWall(r, s, "Linen closet door", c, 1.02f, 0.8f, 2.03f, 0.035f, HMat("door", new Color(0.96f, 0.96f, 0.94f), 0f, 0.45f));
                    HC(r, "Closet knob", WP(r, s, c + 0.3f, FloorY + 0.95f, WallT + 0.06f), 0.055f, 0.05f, HMat("brushed nickel", new Color(0.72f, 0.72f, 0.7f), 0.85f, 0.6f), ZW(s) ? new Vector3(90, 0, 0) : new Vector3(0, 0, 90));
                    break;
                }
            if (r.Contains(AtticHatch.x, AtticHatch.z)) AtticHatchBelow(r);
            if (r.Contains(CrawlHatch.x, CrawlHatch.z)) CrawlHatchTop(r);
        }

        // ================= keep every room walkable =================

        /// <summary>If this room's furniture cuts off a doorway, a switch or a hatch you could reach without it, the
        /// furniture stops being solid (you'd rather brush through a chair than be trapped behind a bed).</summary>
        void KeepPassable(Room r, int before)
        {
            var g = solids[Level.Main];
            if (g.Count == before) return;
            const float cell = 0.1f, rad = PlayerRadius;
            int nx = Mathf.CeilToInt((r.X1 - r.X0) / cell), nz = Mathf.CeilToInt((r.Z1 - r.Z0) / cell);
            var near = new List<(Rect q, bool furniture)>();
            var area = Rect.MinMaxRect(r.X0 - 0.5f, r.Z0 - 0.5f, r.X1 + 0.5f, r.Z1 + 0.5f);
            for (int i = 0; i < g.Count; i++)
            {
                var q = Rect.MinMaxRect(g[i].xMin - rad, g[i].yMin - rad, g[i].xMax + rad, g[i].yMax + rad);
                if (q.Overlaps(area)) near.Add((q, i >= before));
            }
            bool[,] Grid(bool withFurniture)
            {
                var b = new bool[nx, nz];
                for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var p = new Vector2(r.X0 + (i + 0.5f) * cell, r.Z0 + (j + 0.5f) * cell);
                    foreach (var (q, f) in near)
                        if ((withFurniture || !f) && q.Contains(p)) { b[i, j] = true; break; }
                }
                return b;
            }
            (int, int)? Cell(bool[,] b, Vector3 w)
            {
                int ci = Mathf.Clamp(Mathf.FloorToInt((w.x - r.X0) / cell), 0, nx - 1), cj = Mathf.Clamp(Mathf.FloorToInt((w.z - r.Z0) / cell), 0, nz - 1);
                for (int d = 0; d <= 3; d++)
                for (int i = ci - d; i <= ci + d; i++)
                for (int j = cj - d; j <= cj + d; j++)
                    if (i >= 0 && j >= 0 && i < nx && j < nz && !b[i, j]) return (i, j);
                return null;
            }
            bool[,] Reach(bool[,] b, (int, int) from)
            {
                var seen = new bool[nx, nz];
                var q = new Queue<(int, int)>();
                q.Enqueue(from); seen[from.Item1, from.Item2] = true;
                while (q.Count > 0)
                {
                    var (i, j) = q.Dequeue();
                    foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int a = i + di, c = j + dj;
                        if (a < 0 || c < 0 || a >= nx || c >= nz || seen[a, c] || b[a, c]) continue;
                        seen[a, c] = true; q.Enqueue((a, c));
                    }
                }
                return seen;
            }
            var targets = new List<Vector3>();
            foreach (var s in AllSides)
                foreach (var o in OpsOn(r, s).Where(Passage)) targets.Add(WP(r, s, o.Center, 0, 0.32f));
            foreach (var wd in wallDevices.Where(w => w.Room == r)) targets.Add(WP(r, wd.Side, wd.Along, 0, 0.5f));
            if (r.Contains(AtticHatch.x, AtticHatch.z)) targets.Add(AtticHatch);
            if (r.Contains(CrawlHatch.x, CrawlHatch.z)) targets.Add(CrawlHatch + new Vector3(0, 0, -0.6f));
            if (targets.Count < 2) return;
            var bare = Grid(false);
            int k0 = targets.FindIndex(t => Cell(bare, t).HasValue);
            if (k0 < 0) return;
            var bareReach = Reach(bare, Cell(bare, targets[k0]).Value);
            var full = Grid(true);
            var fs = Cell(full, targets[k0]);
            bool ok = fs.HasValue;
            if (ok)
            {
                var fullReach = Reach(full, fs.Value);
                foreach (var t in targets)
                {
                    var cb = Cell(bare, t);
                    if (!cb.HasValue || !bareReach[cb.Value.Item1, cb.Value.Item2]) continue;   // couldn't reach it anyway
                    var cf = Cell(full, t);
                    if (!cf.HasValue || !fullReach[cf.Value.Item1, cf.Value.Item2]) { ok = false; break; }
                }
            }
            if (ok) return;
            Debug.Log($"[PanelGame] {r.Name}: furniture would block the way, so it isn't solid in this house.");
            g.RemoveRange(before, g.Count - before);
        }
    }
}
