#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BookwormAdventures.Editor
{
    [Serializable]
    public class PopCapGlyphMetric
    {
        public int code;
        public string @char;
        public int x, y, w, h;
        public int advance, ox, oy;
    }

    [Serializable]
    public class PopCapFontMetricsFile
    {
        public string name;
        public int atlasWidth;
        public int atlasHeight;
        public int ascent;
        public int lineHeight;
        public int pointSize;
        public bool keepRgb;
        public PopCapGlyphMetric[] glyphs;
    }

    /// <summary>
    /// Builds genuine Unity Custom Bitmap Fonts (.fontsettings + UI/Default Material) directly from
    /// PopCap's original main.pak fonts (CooperBlack24, CooperBlack20, BlambotPro10, Humanst521BT13Bold, Humanst521BT11).
    /// </summary>
    public static class PopCapFontBuilder
    {
        private static readonly (string name, float scale, float lineSpacingMult)[] FontDefs =
        {
            ("CooperBlack24", 1.65f, 1.00f),
            ("CooperBlack20", 0.72f, 1.00f),
            ("BlambotPro10", 1.48f, 0.92f),
            ("Humanst521BT13Bold", 1.28f, 0.95f),
            ("Humanst521BT11", 1.25f, 1.02f),
        };

        [MenuItem("Bookworm Adventures/Build PopCap Bitmap Fonts")]
        public static void BuildAll()
        {
            AssetDatabase.Refresh();
            foreach (var (name, scale, lsMult) in FontDefs)
                BuildOneFont(name, scale, lsMult);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PopCapFontBuilder] Built all 5 official PopCap bitmap fonts cleanly!");
        }

        private static void BuildOneFont(string name, float scale, float lsMult)
        {
            string baseDir = "Assets/Resources/Fonts";
            string pngPath = $"{baseDir}/{name}.png";
            string jsonPath = $"{baseDir}/{name}_metrics.json";
            string matPath = $"{baseDir}/{name}.mat";
            string fontPath = $"{baseDir}/{name}.fontsettings";

            if (!File.Exists(jsonPath) || !File.Exists(pngPath))
            {
                Debug.LogError($"[PopCapFontBuilder] Missing {pngPath} or {jsonPath}");
                return;
            }

            // Configure font atlas TextureImporter for crisp uncompressed UI alpha rendering
            var ti = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            var metrics = JsonUtility.FromJson<PopCapFontMetricsFile>(File.ReadAllText(jsonPath));

            // Create/Update UI/Default Material (supports Text.color tinting, RectMask2D, Outline, and Android IL2CPP!)
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var uiShader = Shader.Find("UI/Default");
            if (mat == null)
            {
                mat = new Material(uiShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = uiShader;
            }
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);

            // Create/Update Unity Custom Bitmap Font asset
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null)
            {
                font = new Font(name);
                AssetDatabase.CreateAsset(font, fontPath);
            }
            font.material = mat;

            float aw = metrics.atlasWidth;
            float ah = metrics.atlasHeight;
            var infos = new CharacterInfo[metrics.glyphs.Length];
            for (int i = 0; i < metrics.glyphs.Length; i++)
            {
                var g = metrics.glyphs[i];
                var ci = new CharacterInfo();
                ci.index = g.code;
                ci.advance = Mathf.Max(1, Mathf.RoundToInt(g.advance * scale));

                if (g.w > 0 && g.h > 0)
                {
                    float u0 = g.x / aw;
                    float u1 = (g.x + g.w) / aw;
                    float vTop = 1f - (g.y / ah);
                    float vBot = 1f - ((g.y + g.h) / ah);
                    ci.uvBottomLeft = new Vector2(u0, vBot);
                    ci.uvBottomRight = new Vector2(u1, vBot);
                    ci.uvTopLeft = new Vector2(u0, vTop);
                    ci.uvTopRight = new Vector2(u1, vTop);

                    ci.minX = Mathf.RoundToInt(g.ox * scale);
                    ci.maxX = Mathf.RoundToInt((g.ox + g.w) * scale);
                    // Vertical coords relative to baseline (0 = baseline, +Y = up)
                    ci.maxY = Mathf.RoundToInt((metrics.ascent - g.oy) * scale);
                    ci.minY = Mathf.RoundToInt((metrics.ascent - g.oy - g.h) * scale);
                }
                else
                {
                    ci.uvBottomLeft = ci.uvBottomRight = ci.uvTopLeft = ci.uvTopRight = Vector2.zero;
                    ci.minX = ci.maxX = ci.minY = ci.maxY = 0;
                }
                infos[i] = ci;
            }
            font.characterInfo = infos;

            // Set line spacing, ascent, and default size via SerializedObject so Unity UI Text centers & wraps accurately
            var so = new SerializedObject(font);
            var propLine = so.FindProperty("m_LineSpacing");
            if (propLine != null) propLine.floatValue = Mathf.RoundToInt(metrics.lineHeight * scale * lsMult);
            var propAscent = so.FindProperty("m_Ascent");
            if (propAscent != null) propAscent.floatValue = Mathf.RoundToInt(metrics.ascent * scale);
            var propSize = so.FindProperty("m_FontSize");
            if (propSize != null) propSize.floatValue = Mathf.RoundToInt(metrics.pointSize * scale);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(font);

            Debug.Log($"[PopCapFontBuilder] Generated {fontPath} ({infos.Length} glyphs, scale={scale}, lineSpacing={Mathf.RoundToInt(metrics.lineHeight * scale * lsMult)})");
        }
    }
}
#endif
