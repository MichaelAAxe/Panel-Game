// v1.13: real photo-scanned materials (Poly Haven, CC0: free to use in a game, no credit needed, credited in CREDITS.md
// anyway). Each lives in Resources/ScanTex as a color map and an OpenGL normal map (_n), 1K. The color maps of the ones the
// game tints were evened out to a neutral gray around white, so the material's own color still decides the paint, the
// stain or the concrete's shade, and the scan adds the real detail: drywall mud and roller stipple, trowel marks and
// pores in the slab, plywood veneer grain, oak boards with real seams. The editor imports the _n files as normal maps
// (Editor/ScanTexImport.cs). When a file is missing, the game falls back to the textures it draws in code.
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public static class ScanTex
    {
        public sealed class Set
        {
            public Texture2D Albedo, Normal;
            /// <summary>How many meters of the real surface one copy of the texture covers.</summary>
            public float Meters;
            /// <summary>The color map's average brightness: the material's color is raised to make up for it.</summary>
            public float Mean = 1f;
        }

        // id, real size in meters (from Poly Haven's scan dimensions), average brightness of the evened-out color map
        static readonly Dictionary<string, (float meters, float mean)> known = new Dictionary<string, (float, float)>
        {
            { "plastered_wall", (2.0f, 0.957f) },
            { "concrete_floor_worn_001", (3.0f, 0.886f) },
            { "plywood", (0.5f, 0.741f) },
            { "wood_floor", (1.7f, 0.836f) },
            { "leafy_grass", (2.0f, 1f) },
        };

        static readonly Dictionary<string, Set> cache = new Dictionary<string, Set>();
        static readonly Dictionary<Texture2D, Texture2D> normalFor = new Dictionary<Texture2D, Texture2D>();

        /// <summary>The scanned set, or null if it isn't in the project.</summary>
        public static Set Get(string id)
        {
            if (cache.TryGetValue(id, out var s)) return s;
            var a = Resources.Load<Texture2D>("ScanTex/" + id);
            if (a == null || !known.TryGetValue(id, out var k)) return cache[id] = null;
            var n = Resources.Load<Texture2D>("ScanTex/" + id + "_n");
            a.wrapMode = TextureWrapMode.Repeat;
            a.anisoLevel = 8;
            if (n != null) { n.wrapMode = TextureWrapMode.Repeat; n.anisoLevel = 8; normalFor[a] = n; }
            return cache[id] = new Set { Albedo = a, Normal = n, Meters = k.meters, Mean = k.mean };
        }

        /// <summary>The scanned normal map that goes with a scanned color map (null for textures drawn in code).</summary>
        public static Texture2D NormalFor(Texture2D albedo) => albedo != null && normalFor.TryGetValue(albedo, out var n) ? n : null;
    }
}
