// v1.4: printed text on things. Brand names, nameplates, warning stickers, breaker ratings and fuse markings are real
// text (TextMesh with the built-in font) drawn with Resources/LitText.shader, so the ink takes the scene's light and
// shadow like paint instead of glowing. Every brand is made up (Sparkz, Coolridge, Flowmark, Ampguard, Hearthline...).
using System.Collections.Generic;
using UnityEngine;

namespace PanelGame
{
    public sealed partial class GameController
    {
        static Font labelFont;
        static Shader litText;
        static readonly Dictionary<Color, Material> inkMats = new Dictionary<Color, Material>();
        const int PrintFontSize = 64;

        /// <summary>The built-in UI font (LegacyRuntime.ttf in Unity 2022.2 and later), or a system sans as a fallback.</summary>
        static Font LabelFont
        {
            get
            {
                if (labelFont != null) return labelFont;
                try { labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { labelFont = null; }
                if (labelFont == null) try { labelFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { labelFont = null; }
                if (labelFont == null) labelFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans", "DejaVu Sans" }, PrintFontSize);
                // the glyph atlas grows as new characters are printed: keep every ink pointed at the current one
                Font.textureRebuilt += f => { if (f == labelFont) foreach (var m in inkMats.Values) if (m != null) m.mainTexture = f.material.mainTexture; };
                return labelFont;
            }
        }

        /// <summary>A lit ink material in this color (shared per color).</summary>
        static Material Ink(Color c, float gloss = 0.3f)
        {
            if (inkMats.TryGetValue(c, out var m) && m != null) return m;
            if (litText == null) litText = Shader.Find("PanelGame/Lit Text");
            var font = LabelFont;
            if (litText != null)
            {
                m = new Material(litText) { name = "Ink", color = c, mainTexture = font.material.mainTexture };
                m.SetFloat("_Glossiness", gloss);
            }
            else
            {
                // no custom shader in this build: fall back to the font's own unlit text material, tinted
                m = new Material(font.material) { name = "Ink (unlit)", color = c };
            }
            inkMats[c] = m;
            return m;
        }

        static float TextWidth(string text, float charSize, FontStyle style)
        {
            var font = LabelFont;
            font.RequestCharactersInTexture(text, PrintFontSize, style);
            float w = 0, best = 0;
            foreach (char ch in text)
            {
                if (ch == '\n') { best = Mathf.Max(best, w); w = 0; continue; }
                if (font.GetCharacterInfo(ch, out var ci, PrintFontSize, style)) w += ci.advance;
            }
            return Mathf.Max(best, w) * charSize / 10f;
        }

        /// <summary>Prints text on a surface. The text faces local -z of parent (the front, by this game's convention);
        /// height is the line height in meters; maxWidth shrinks it to fit (0 = no limit). parent must not be scaled.</summary>
        TextMesh Print(Transform parent, string text, Vector3 localPos, float height, Color ink, TextAnchor anchor = TextAnchor.MiddleCenter,
            float maxWidth = 0f, FontStyle style = FontStyle.Normal, Quaternion? localRot = null, float gloss = 0.3f)
        {
            var go = new GameObject("Print: " + (text.Length > 24 ? text.Substring(0, 24) : text));
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.font = LabelFont;
            tm.fontSize = PrintFontSize;
            tm.fontStyle = style;
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft || anchor == TextAnchor.LowerLeft ? TextAlignment.Left
                : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight ? TextAlignment.Right : TextAlignment.Center;
            tm.lineSpacing = 0.9f;
            float cs = height * 10f / PrintFontSize;
            if (maxWidth > 0f)
            {
                float w = TextWidth(text, cs, style);
                if (w > maxWidth) cs *= maxWidth / w;
            }
            tm.characterSize = cs;
            tm.color = ink;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Ink(ink, gloss);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = parent != null ? parent.gameObject.layer : 0;
            return tm;
        }

        /// <summary>A printed label: a thin colored plate with lines of text on it, centered at localPos (its face toward
        /// local -z). Returns the plate's group, so a caller can tilt it.</summary>
        Transform LabelPlate(Transform parent, Vector3 localPos, Vector2 size, Color plate, Color ink, params string[] lines)
        {
            var g = new GameObject("Label").transform;
            g.SetParent(parent != null ? parent : root, false);
            g.localPosition = localPos;
            var p = Box("Label stock", Vector3.zero, new Vector3(size.x, size.y, 0.0008f), PanelArt.Mat(plate, 0f, 0.45f), g);
            NoCollider(p);
            float lh = Mathf.Min(size.y / Mathf.Max(1, lines.Length) * 0.78f, size.y * 0.5f);
            for (int i = 0; i < lines.Length; i++)
            {
                float y = size.y / 2f - (i + 0.5f) * size.y / lines.Length;
                bool head = i == 0 && lines.Length > 1;
                Print(g, lines[i], new Vector3(0, y, -0.0006f), lh * (head ? 1.05f : 0.9f), ink, TextAnchor.MiddleCenter, size.x * 0.92f, head ? FontStyle.Bold : FontStyle.Normal);
            }
            return g;
        }

        /// <summary>The standard yellow-and-black hazard sticker, sized w by h.</summary>
        Transform DangerLabel(Transform parent, Vector3 localPos, float w, string headline = "DANGER", string body = "HAZARDOUS VOLTAGE\nWill shock, burn or cause death.\nTurn off power before servicing.")
        {
            var g = new GameObject("Danger label").transform;
            g.SetParent(parent != null ? parent : root, false);
            g.localPosition = localPos;
            float h = w * 0.62f;
            NoCollider(Box("Label stock", Vector3.zero, new Vector3(w, h, 0.0008f), PanelArt.Mat(new Color(0.97f, 0.97f, 0.94f), 0f, 0.45f), g));
            NoCollider(Box("Header", new Vector3(0, h * 0.34f, -0.0005f), new Vector3(w * 0.96f, h * 0.26f, 0.0004f), PanelArt.Mat(headline == "DANGER" ? new Color(0.78f, 0.08f, 0.06f) : new Color(0.98f, 0.62f, 0.05f), 0f, 0.45f), g));
            Print(g, headline, new Vector3(0, h * 0.34f, -0.0009f), h * 0.2f, headline == "DANGER" ? Color.white : Color.black, TextAnchor.MiddleCenter, w * 0.8f, FontStyle.Bold);
            Print(g, body, new Vector3(0, -h * 0.13f, -0.0007f), h * 0.15f, new Color(0.05f, 0.05f, 0.05f), TextAnchor.MiddleCenter, w * 0.9f);
            return g;
        }
    }
}
