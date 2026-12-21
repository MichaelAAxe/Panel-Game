// v1.14: real photo-scanned 3D models (Poly Haven, CC0: free to use in a game, credited in CREDITS.md). Each one lives in
// Resources/Models as <id>.bytes (the mesh, baked by Tools~/bake_models.py: already in Unity's space, in meters, standing
// on the floor at its own center, FRONT FACING +Z) plus its maps per material: <id>_d (color), <id>_n (normal map) and
// <id>_m (metallic in red, ambient occlusion in green, smoothness in alpha). A second material's files are <id>_1_d and
// so on. Editor/ModelImport.cs sets how the editor imports those maps.
//
// Meshes and materials are loaded once and shared by every copy, for as long as the game runs: they are NOT the house's
// own materials (houseMats), so tearing a house down never destroys them. Spawn returns null when a model isn't in the
// project, and the caller builds its plain box furniture instead.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PanelGame
{
    public static class ModelLib
    {
        sealed class Model
        {
            public Mesh Mesh;
            public Material[] Mats;
            public Vector3 Min, Max;
            public Vector3 Size => Max - Min;
        }

        static readonly Dictionary<string, Model> cache = new Dictionary<string, Model>();

        /// <summary>Is the model in the project?</summary>
        public static bool Has(string id) => Get(id) != null;

        /// <summary>The model's own size in meters: width (x), height, depth (z, front to back). Zero when it's missing.</summary>
        public static Vector3 Size(string id) { var m = Get(id); return m != null ? m.Size : Vector3.zero; }

        /// <summary>The scale that fits a model to a box, w wide, h tall and d deep in the model's own axes (a part that's
        /// zero or less is left free). It scales evenly to the width (else the depth, else the height), then stretches the
        /// other axes toward their targets by at most the factor stretch, so a scan never gets squashed out of shape.</summary>
        public static Vector3 FitScale(string id, Vector3 fit, float stretch = 1.25f)
        {
            var m = Get(id);
            if (m == null) return Vector3.one;
            var size = m.Size;
            float sx = fit.x > 0f ? fit.x / size.x : 0f, sy = fit.y > 0f ? fit.y / size.y : 0f, sz = fit.z > 0f ? fit.z / size.z : 0f;
            float u = sx > 0f ? sx : sz > 0f ? sz : sy > 0f ? sy : 1f;
            stretch = Mathf.Max(1f, stretch);
            float Lim(float s) => s > 0f ? Mathf.Clamp(s, u / stretch, u * stretch) : u;
            return new Vector3(Lim(sx), Lim(sy), Lim(sz));
        }

        /// <summary>The size the model ends up after FitScale.</summary>
        public static Vector3 FittedSize(string id, Vector3 fit, float stretch = 1.25f) => Vector3.Scale(Size(id), FitScale(id, fit, stretch));

        /// <summary>Puts a copy of a model under parent: position is where its floor center goes (in the parent's space),
        /// yawDegrees turns its front (0 faces +z, 90 faces +x, 180 faces -z, -90 faces -x). fitSize: the box it should
        /// fill (see FitScale). backFlush keeps the model's back where the box's back would be when its depth comes out
        /// different (furniture against a wall). No collider. Null when the model isn't in the project.</summary>
        public static GameObject Spawn(Transform parent, int layer, string id, Vector3 position, float yawDegrees, Vector3? fitSize = null,
            float stretch = 1.25f, bool backFlush = false)
        {
            var m = Get(id);
            if (m == null) return null;
            var go = new GameObject(id) { layer = layer };
            go.transform.SetParent(parent, false);
            var rot = Quaternion.Euler(0f, yawDegrees, 0f);
            var scale = fitSize.HasValue ? FitScale(id, fitSize.Value, stretch) : Vector3.one;
            if (backFlush && fitSize.HasValue && fitSize.Value.z > 0f)
                position += rot * Vector3.forward * ((m.Size.z * scale.z - fitSize.Value.z) / 2f);
            go.transform.localPosition = position;   // the bake put the origin at the floor center (wall models: back center)
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = m.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = m.Mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        /// <summary>Yaw for a model whose front should face along x or z: sign +1 or -1.</summary>
        public static float Yaw(bool alongX, int sign) => alongX ? (sign > 0 ? 90f : -90f) : (sign > 0 ? 0f : 180f);

        static Model Get(string id)
        {
            if (cache.TryGetValue(id, out var m)) return m;
            m = null;
            try { m = Load(id); }
            catch (System.Exception e) { Debug.LogWarning($"[PanelGame] model '{id}' could not be read: {e.Message}"); }
            return cache[id] = m;
        }

        static Model Load(string id)
        {
            var asset = Resources.Load<TextAsset>("Models/" + id);
            if (asset == null) return null;
            using var br = new BinaryReader(new MemoryStream(asset.bytes));
            if (br.ReadByte() != 'P' || br.ReadByte() != 'G' || br.ReadByte() != 'M' || br.ReadByte() != '2') throw new InvalidDataException("not a PGM2 file");
            int subs = br.ReadInt32();
            if (subs < 1 || subs > 16) throw new InvalidDataException("bad submesh count");
            var model = new Model
            {
                Min = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                Max = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
            };
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int[]>(); var mats = new List<Material>();
            for (int s = 0; s < subs; s++)
            {
                int slot = br.ReadInt32(), flags = br.ReadInt32(), n = br.ReadInt32();
                var pMin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var pSize = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()) / 65535f;
                var uMin = new Vector2(br.ReadSingle(), br.ReadSingle());
                var uSize = new Vector2(br.ReadSingle(), br.ReadSingle()) / 65535f;
                int first = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    verts.Add(new Vector3(pMin.x + br.ReadUInt16() * pSize.x, pMin.y + br.ReadUInt16() * pSize.y, pMin.z + br.ReadUInt16() * pSize.z));
                    normals.Add(new Vector3(br.ReadSByte(), br.ReadSByte(), br.ReadSByte()).normalized);
                    uvs.Add(new Vector2(uMin.x + br.ReadUInt16() * uSize.x, uMin.y + br.ReadUInt16() * uSize.y));
                }
                int count = br.ReadInt32(), bytesPer = br.ReadInt32();
                var idx = new int[count];
                for (int i = 0; i < count; i++) idx[i] = first + (bytesPer == 2 ? br.ReadUInt16() : (int)br.ReadUInt32());
                tris.Add(idx);
                mats.Add(MakeMaterial(id, slot, (flags & 1) != 0));
            }
            var mesh = new Mesh { name = id };
            if (verts.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateTangents();   // the normal maps need them
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);    // the copy in main memory isn't needed again
            model.Mesh = mesh;
            model.Mats = mats.ToArray();
            return model;
        }

        static Material MakeMaterial(string id, int slot, bool cutout)
        {
            string name = "Models/" + id + (slot == 0 ? "" : "_" + slot);
            var m = PanelArt.Mat(Color.white, 0f, 0.3f);
            m.name = id + (slot == 0 ? "" : " " + slot) + " (scan)";
            var color = Resources.Load<Texture2D>(name + "_d");
            if (color != null) { color.anisoLevel = 4; m.mainTexture = color; }
            var normal = Resources.Load<Texture2D>(name + "_n");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            var mask = Resources.Load<Texture2D>(name + "_m");
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);   // red: metallic, alpha: smoothness
                m.SetFloat("_GlossMapScale", 1f);
                m.SetFloat("_Metallic", 1f);
                m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetTexture("_OcclusionMap", mask);       // green: ambient occlusion
                m.SetFloat("_OcclusionStrength", 0.8f);
            }
            if (cutout)   // leaves and fringe: cut out by the color map's alpha, both sides by geometry
            {
                m.SetFloat("_Mode", 1f);
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetInt("_ZWrite", 1);
                m.renderQueue = 2450;
            }
            return m;
        }
    }
}
