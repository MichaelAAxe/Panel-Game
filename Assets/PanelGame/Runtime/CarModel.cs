// v1.6: the owner's sedan as real curved shapes instead of boxes: a lofted body (rounded nose and tail, a hood that
// slopes down, a trunk deck), a greenhouse with a raked windshield, painted roof and pillars, tires with a rounded
// sidewall and tread, five-spoke alloy rims, wheel wells, mirrors, door seams and handles, lamps. Built in code.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public static class CarModel
    {
        // ---- profile of the car along its length: t = -1 (rear bumper) to +1 (front bumper) ----
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        /// <summary>Top of the lower body (hood, beltline, trunk), meters above the ground.</summary>
        static float BodyTop(float t) =>
            Mathf.Lerp(0.98f, 0.74f, Smooth(0.5f, 1.0f, t))          // hood falls to the nose
            + 0.02f * Smooth(-0.3f, 0.2f, -t)                         // a slight rise toward the trunk
            - 0.16f * Smooth(-0.82f, -1.0f, t);                       // the trunk lid rounds down to the rear bumper
        static float BodyBottom(float t) => 0.2f + 0.14f * Smooth(0.82f, 1.0f, Mathf.Abs(t));

        /// <summary>Roofline over the cabin: windshield base at t = 0.4, roof from 0.16 to -0.26, rear glass to -0.56.</summary>
        static float RoofTop(float t)
        {
            const float roof = 1.43f;
            if (t > 0.16f) return Mathf.Lerp(roof, 0.97f, Mathf.Pow(Mathf.Clamp01((t - 0.16f) / 0.26f), 1.25f));
            if (t < -0.26f) return Mathf.Lerp(roof, 1.0f, Mathf.Pow(Mathf.Clamp01((-0.26f - t) / 0.32f), 1.1f));
            return roof + 0.015f * (1 - Mathf.Abs(t + 0.05f) / 0.21f);
        }
        const float CabinFront = 0.42f, CabinRear = -0.58f;

        /// <summary>The whole car: returns the root. Center of the footprint at center (on the floor), nose toward +x.</summary>
        public static Transform Build(Transform parent, Vector3 center, float len, float wid, Material paint, Material glass, Material tire, Material rim, Material black, Material chrome, Material lamp, Material tail)
        {
            var car = new GameObject("Car").transform;
            car.SetParent(parent, false);
            car.localPosition = center;
            float hl = len / 2f, hw = wid / 2f;

            // ---- lower body: superellipse slices along the length ----
            {
                const int S = 56, M = 32;
                var v = new List<Vector3>(); var tri = new List<int>();
                for (int i = 0; i <= S; i++)
                {
                    float t = -1f + 2f * i / S;
                    float pw = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 7f)), 1f / 7f);   // rounded corners in plan
                    float w = hw * Mathf.Max(pw, 0.02f) * (1f - 0.03f * t * t);
                    float yt = BodyTop(t), yb = BodyBottom(t), yc = (yt + yb) / 2f, hh = (yt - yb) / 2f;
                    for (int j = 0; j < M; j++)
                    {
                        float a = j * Mathf.PI * 2f / M;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float z = w * Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.35f);
                        float y = yc + hh * Mathf.Sign(sa) * Mathf.Pow(Mathf.Abs(sa), 0.4f);
                        // a little tumblehome: the upper sides lean in toward the beltline
                        if (sa > 0) z *= 1f - 0.05f * sa * sa;
                        v.Add(new Vector3(t * hl, y, z));
                    }
                }
                for (int i = 0; i < S; i++)
                for (int j = 0; j < M; j++)
                {
                    int a = i * M + j, b = i * M + (j + 1) % M, c = (i + 1) * M + j, d = (i + 1) * M + (j + 1) % M;
                    tri.AddRange(new[] { a, c, b, b, c, d });
                }
                CapEnds(v, tri, S, M);
                MeshPart(car, "Body", v, tri, paint, true);
            }

            // ---- greenhouse: glass with the roof and pillars painted ----
            {
                const int S = 40, M = 20;
                var v = new List<Vector3>(); var glassTri = new List<int>(); var paintTri = new List<int>();
                for (int i = 0; i <= S; i++)
                {
                    float t = Mathf.Lerp(CabinRear, CabinFront, i / (float)S);
                    float yb = BodyTop(t) - 0.03f, yt = RoofTop(t);
                    float wb = hw * 0.95f, wt = hw * 0.74f;
                    // a profile from the left beltline, up and over the roof, down to the right beltline (rounded at the top)
                    for (int j = 0; j <= M; j++)
                    {
                        float u = j / (float)M;              // 0 = left beltline, 1 = right
                        float a = Mathf.PI * u;              // half circle, squared off
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float z = -Mathf.Sign(ca) * Mathf.Pow(Mathf.Abs(ca), 0.45f);
                        float y = Mathf.Pow(sa, 0.3f);
                        float wAt = Mathf.Lerp(wb, wt, y);
                        v.Add(new Vector3(t * hl, Mathf.Lerp(yb, yt, y), z * wAt));
                    }
                }
                // v1.8.1: clear zones for each panel so the pillars and the glass read the way they do on a real sedan.
                // u runs across the cabin: the side windows (u < 0.17 or > 0.83), the A-pillars and roof rails at the corners,
                // and the windshield, roof and rear glass across the top. t runs from the rear (CabinRear) to the front.
                for (int i = 0; i < S; i++)
                {
                    float tm = Mathf.Lerp(CabinRear, CabinFront, (i + 0.5f) / S);
                    for (int j = 0; j < M; j++)
                    {
                        int a = i * (M + 1) + j, b = a + 1, c = a + M + 1, d = c + 1;
                        float um = (j + 0.5f) / M;
                        bool top = um > 0.24f && um < 0.76f;
                        bool corner = !top && um > 0.17f && um < 0.83f;
                        bool painted;
                        if (top) painted = tm < 0.17f && tm > -0.27f;                                    // the roof panel; windshield in front, rear glass behind
                        else if (corner) painted = true;                                                    // A-pillars, roof rails and the C-pillar edges
                        else painted = Mathf.Abs(tm + 0.05f) < 0.045f                                       // B-pillar between the doors
                                    || tm < -0.37f                                                          // the sedan's wide C-pillar
                                    || tm > 0.36f;                                                          // the A-pillar's foot by the mirror
                        (painted ? paintTri : glassTri).AddRange(new[] { a, b, c, b, d, c });
                    }
                }
                MeshPart2(car, "Cabin", v, glassTri, paintTri, glass, paint, black);
            }

            // ---- v1.8.1: an interior you can see through the tinted glass, and black trim around the windows ----
            {
                float zIn = hw * 0.62f;
                Box(car, "Cabin floor", new Vector3(-0.08f * hl, 0.62f, 0f), new Vector3(len * 0.46f, 0.06f, wid * 0.86f), black);
                Box(car, "Dashboard", new Vector3(0.33f * hl, 0.98f, 0f), new Vector3(0.36f, 0.16f, wid * 0.84f), black, 0.04f);
                foreach (float zs in new[] { -1f, 1f })
                {
                    Box(car, "Front seat", new Vector3(0.06f * hl, 0.78f, zs * zIn * 0.62f), new Vector3(0.5f, 0.12f, 0.5f), black, 0.05f);
                    Box(car, "Front seatback", new Vector3(-0.07f * hl, 1.05f, zs * zIn * 0.62f), new Vector3(0.12f, 0.55f, 0.48f), black, 0.05f)
                        .transform.localRotation = Quaternion.Euler(0, 0, 12f);
                    Box(car, "Headrest", new Vector3(-0.1f * hl, 1.38f, zs * zIn * 0.62f), new Vector3(0.1f, 0.14f, 0.24f), black, 0.04f);
                }
                Box(car, "Rear seat", new Vector3(-0.32f * hl, 0.8f, 0f), new Vector3(0.5f, 0.14f, wid * 0.78f), black, 0.05f);
                Box(car, "Rear seatback", new Vector3(-0.46f * hl, 1.06f, 0f), new Vector3(0.12f, 0.52f, wid * 0.78f), black, 0.05f)
                    .transform.localRotation = Quaternion.Euler(0, 0, 14f);
                var wheelRim = Disk(car, "Steering wheel", new Vector3(0.24f * hl, 1.1f, -zIn * 0.62f), 0.36f, 0.03f, black);
                wheelRim.transform.localRotation = Quaternion.Euler(0, 0, 62f);
                // window trim: a black strip along the beltline under the side glass, and around the windshield's base
                foreach (float zs in new[] { -1f, 1f })
                    Box(car, "Beltline trim", new Vector3((CabinFront + CabinRear) / 2f * hl, BodyTop(-0.08f) - 0.012f, zs * hw * 0.955f),
                        new Vector3((CabinFront - CabinRear) * hl * 0.9f, 0.018f, 0.012f), black, 0.004f);
                Box(car, "Cowl", new Vector3(CabinFront * hl - 0.02f, BodyTop(CabinFront) - 0.005f, 0f), new Vector3(0.1f, 0.02f, wid * 0.82f), black, 0.006f);
            }

            // ---- wheels: wells, tires, rims ----
            foreach (float wx in new[] { -0.64f, 0.62f })
            foreach (float s in new[] { -1f, 1f })
            {
                float x = wx * hl, r = 0.33f;
                float zBody = s * hw * (1f - 0.03f * wx * wx) * 0.985f;
                var well = Disk(car, "Wheel well", new Vector3(x, r + 0.01f, zBody + s * 0.002f), 0.8f, 0.004f, black);
                well.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                var wheel = new GameObject("Wheel").transform;
                wheel.SetParent(car, false);
                wheel.localPosition = new Vector3(x, r, zBody - s * 0.09f);
                wheel.localRotation = Quaternion.LookRotation(new Vector3(0, 0, s), Vector3.up);   // +z of the wheel points out
                var tm = Lathe(TireProfile(r, 0.225f), 48);
                MeshPart(wheel, "Tire", tm, tire, true);
                var rm = Lathe(RimProfile(0.215f), 48);
                MeshPart(wheel, "Rim", rm, rim, true);
                // five spokes and a center cap, just behind the rim's face
                for (int k = 0; k < 5; k++)
                {
                    var sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    sp.name = "Spoke"; Object.Destroy(sp.GetComponent<Collider>());
                    sp.transform.SetParent(wheel, false);
                    float ang = k * 72f;
                    sp.transform.localRotation = Quaternion.Euler(0, 0, ang);
                    sp.transform.localPosition = Quaternion.Euler(0, 0, ang) * new Vector3(0, 0.11f, 0.105f);
                    sp.transform.localScale = new Vector3(0.045f, 0.19f, 0.03f);
                    sp.GetComponent<Renderer>().sharedMaterial = rim;
                    Rounded.Soften(sp, 0.01f);
                }
                var cap = Disk(wheel, "Center cap", new Vector3(0, 0, 0.115f), 0.06f, 0.02f, chrome);
                cap.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                var rotor = Disk(wheel, "Brake rotor", new Vector3(0, 0, 0.02f), 0.28f, 0.02f, black);
                rotor.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }

            // ---- details ----
            foreach (float s in new[] { -1f, 1f })
            {
                float zs = s * hw * 0.99f;
                // door seams and handles
                foreach (float t in new[] { 0.34f, -0.05f, -0.42f })
                    Box(car, "Door seam", new Vector3(t * hl, 0.62f, zs + s * 0.004f), new Vector3(0.006f, 0.6f, 0.004f), black);
                foreach (float t in new[] { 0.08f, -0.26f })
                    Box(car, "Door handle", new Vector3(t * hl, 0.86f, zs + s * 0.012f), new Vector3(0.16f, 0.025f, 0.02f), chrome, 0.008f);
                // side mirrors
                var m = Box(car, "Mirror", new Vector3(CabinFront * hl - 0.12f, 1.05f, s * (hw + 0.07f)), new Vector3(0.12f, 0.1f, 0.16f), paint, 0.03f);
                Box(car, "Mirror glass", new Vector3(CabinFront * hl - 0.185f, 1.05f, s * (hw + 0.08f)), new Vector3(0.004f, 0.075f, 0.12f), chrome, 0.002f);
                // headlights and tail lights wrap the corners
                Box(car, "Headlight", new Vector3(hl - 0.1f, 0.68f, s * (hw - 0.28f)), new Vector3(0.16f, 0.09f, 0.42f), lamp, 0.03f).transform.localRotation = Quaternion.Euler(0, s * -12f, -14f);
                Box(car, "Tail light", new Vector3(-hl + 0.06f, 0.78f, s * (hw - 0.26f)), new Vector3(0.1f, 0.1f, 0.44f), tail, 0.025f).transform.localRotation = Quaternion.Euler(0, s * 10f, 0);
                // a rocker panel in black along the bottom
                Box(car, "Rocker", new Vector3(-0.02f * hl, 0.24f, s * hw * 0.975f), new Vector3(len * 0.46f, 0.06f, 0.03f), black, 0.015f);
            }
            Box(car, "Grille", new Vector3(hl - 0.035f, 0.52f, 0f), new Vector3(0.04f, 0.16f, 0.82f), black, 0.02f);
            Box(car, "Grille bar", new Vector3(hl - 0.015f, 0.56f, 0f), new Vector3(0.012f, 0.012f, 0.8f), chrome, 0.004f);
            Box(car, "Lower intake", new Vector3(hl - 0.03f, 0.33f, 0f), new Vector3(0.04f, 0.08f, 1.1f), black, 0.02f);
            Box(car, "Rear diffuser", new Vector3(-hl + 0.04f, 0.34f, 0f), new Vector3(0.04f, 0.07f, 1.2f), black, 0.02f);
            Box(car, "Wiper", new Vector3(CabinFront * hl - 0.03f, 1.0f, -0.25f), new Vector3(0.012f, 0.012f, 0.55f), black).transform.localRotation = Quaternion.Euler(0, 8f, 0);
            Box(car, "Wiper", new Vector3(CabinFront * hl - 0.03f, 1.0f, 0.35f), new Vector3(0.012f, 0.012f, 0.55f), black).transform.localRotation = Quaternion.Euler(0, 8f, 0);
            Box(car, "Third brake light", new Vector3(CabinRear * hl + 0.06f, 1.02f, 0f), new Vector3(0.03f, 0.025f, 0.3f), tail, 0.008f);
            return car;
        }

        /// <summary>Front (+x) of the bumper and its height, for the license plates.</summary>
        public static float NoseHeight => 0.5f;

        // ---------------- helpers ----------------

        static void CapEnds(List<Vector3> v, List<int> tri, int S, int M)
        {
            // fan the first and last rings shut (they're nearly a line already, the plan view pinches them)
            int c0 = v.Count; Vector3 s0 = Vector3.zero; for (int j = 0; j < M; j++) s0 += v[j]; v.Add(s0 / M);
            int c1 = v.Count; Vector3 s1 = Vector3.zero; for (int j = 0; j < M; j++) s1 += v[S * M + j]; v.Add(s1 / M);
            for (int j = 0; j < M; j++)
            {
                tri.AddRange(new[] { c0, j, (j + 1) % M });
                tri.AddRange(new[] { c1, S * M + (j + 1) % M, S * M + j });
            }
        }

        /// <summary>Tire cross-section (radius, axial position): tread across the top, rounded shoulders, sidewalls down
        /// to the bead, the outer side facing +z.</summary>
        static List<Vector2> TireProfile(float r, float w)
        {
            var p = new List<Vector2>();
            float rIn = r * 0.66f, hw = w / 2f;
            p.Add(new Vector2(rIn, -hw * 0.9f));
            for (int k = 0; k <= 8; k++)
            {
                float a = Mathf.Lerp(-Mathf.PI / 2f, 0f, k / 8f);
                p.Add(new Vector2(r - 0.035f + Mathf.Cos(a + Mathf.PI / 2f) * 0.0f + 0.035f * Mathf.Cos(a) - 0.0f, -hw + 0.035f + 0.035f * Mathf.Sin(a)));
            }
            p.Add(new Vector2(r, 0f));
            for (int k = 0; k <= 8; k++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI / 2f, k / 8f);
                p.Add(new Vector2(r - 0.035f + 0.035f * Mathf.Cos(a), hw - 0.035f + 0.035f * Mathf.Sin(a)));
            }
            p.Add(new Vector2(r * 0.86f, hw * 1.02f));   // the sidewall bulges a hair
            p.Add(new Vector2(rIn, hw * 0.9f));
            return p;
        }

        /// <summary>Rim: barrel and a dished face (outer side +z).</summary>
        static List<Vector2> RimProfile(float r)
        {
            return new List<Vector2>
            {
                new Vector2(r * 0.25f, 0.09f), new Vector2(r * 0.9f, 0.08f), new Vector2(r * 1.0f, 0.1f), new Vector2(r * 1.02f, 0.118f),
                new Vector2(r * 0.97f, 0.12f), new Vector2(r * 0.95f, 0.1f), new Vector2(r * 0.95f, -0.1f), new Vector2(r * 0.9f, -0.105f)
            };
        }

        /// <summary>Revolves a (radius, z) profile around the z axis.</summary>
        static Mesh Lathe(List<Vector2> prof, int seg)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            int P = prof.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int j = 0; j < P; j++) { v.Add(new Vector3(ca * prof[j].x, sa * prof[j].x, prof[j].y)); uv.Add(new Vector2(i * 12f / seg, j / (float)(P - 1))); }
            }
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < P - 1; j++)
            {
                int a = i * P + j, b = a + 1, c = a + P, d = c + 1;
                tri.AddRange(new[] { a, b, c, b, d, c });
            }
            var m = new Mesh { name = "Lathe" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            FixOutward(m, Vector3.zero, true);
            return m;
        }

        /// <summary>Flips triangles whose normals point toward the axis/center (so the mesh is lit from outside).</summary>
        static void FixOutward(Mesh m, Vector3 center, bool radial)
        {
            var v = m.vertices; var t = m.triangles; bool changed = false;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 mid = (a + b + c) / 3f;
                Vector3 outDir = radial ? new Vector3(mid.x, mid.y, 0f) : mid - center;
                if (outDir.sqrMagnitude < 1e-8f) continue;
                if (Vector3.Dot(n, outDir) < 0f) { (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); changed = true; }
            }
            if (changed) { m.triangles = t; m.RecalculateNormals(); m.RecalculateTangents(); }
        }

        static GameObject MeshPart(Transform parent, string name, List<Vector3> v, List<int> tri, Material mat, bool outward)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetTriangles(tri, 0);
            var uv = new List<Vector2>(); foreach (var p in v) uv.Add(new Vector2(p.x, p.y)); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            if (outward) FixOutward(m, m.bounds.center, false);
            return MeshPart(parent, name, m, mat, false);
        }

        static GameObject MeshPart(Transform parent, string name, Mesh m, Material mat, bool _)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<OwnedMesh>().Mesh = m;
            return go;
        }

        /// <summary>The cabin shell: glass and paint outside, and a dark headliner and pillar trim on the inside of the
        /// painted panels (their own vertices, facing in), so you never see through the roof from the other side.</summary>
        static void MeshPart2(Transform parent, string name, List<Vector3> v, List<int> triA, List<int> triB, Material a, Material b, Material lining)
        {
            Vector3 mid = Vector3.zero; foreach (var p in v) mid += p; mid /= v.Count; mid.y -= 0.3f;
            Orient(v, triA, mid); Orient(v, triB, mid);
            int n = v.Count;
            var all = new List<Vector3>(v); all.AddRange(v);
            var inner = new List<int>();
            for (int i = 0; i < triB.Count; i += 3) inner.AddRange(new[] { triB[i] + n, triB[i + 2] + n, triB[i + 1] + n });
            var m = new Mesh { name = name };
            m.SetVertices(all);
            var uv = new List<Vector2>(); foreach (var p in all) uv.Add(new Vector2(p.x, p.y)); m.SetUVs(0, uv);
            m.subMeshCount = 3;
            m.SetTriangles(triA, 0); m.SetTriangles(triB, 1); m.SetTriangles(inner, 2);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { a, b, lining };
            go.AddComponent<OwnedMesh>().Mesh = m;
        }

        static void Orient(List<Vector3> v, List<int> t, Vector3 center)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 mid = (a + b + c) / 3f;
                Vector3 o = mid - new Vector3(mid.x, center.y, 0f);   // away from the car's center line
                if (Vector3.Dot(n, o) < 0f) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, float round = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (round > 0f) Rounded.Soften(go, round);
            return go;
        }

        static GameObject Disk(Transform parent, string name, Vector3 pos, float dia, float thick, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(dia, thick / 2f, dia);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
