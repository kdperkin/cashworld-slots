#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace CashWorld.Shared.EditorTools
{
    /// <summary>
    /// CashWorld Cannon Type System (the arcade-wide lettering) -> TextMeshPro sprite set.
    /// Menu: CashWorld > Build Alphabet Letters.
    /// Input:  Assets/CashWorld/Alphabet/CashWorldAlphabet.png + .json (atlas and glyph metrics, built from the
    ///         CashWorld_Cannon_Alphabet_Pack: 50 glyphs A-Z, 0-9, $ % &amp; ! ? + - × ÷ = ★ . , :)
    /// Output: Assets/Resources/CashWorldAlphabet.asset, loaded at run time by CashWorldLetters.
    /// Shared by every CashWorld game: copy the Assets/CashWorld/Alphabet folder and CashWorldLetters.cs together.
    /// </summary>
    public static class CashWorldAlphabetBuilder
    {
        const string Folder = "Assets/CashWorld/Alphabet";
        const string AtlasPath = Folder + "/CashWorldAlphabet.png";
        const string JsonPath = Folder + "/CashWorldAlphabet.json";
        const string AssetPath = "Assets/Resources/CashWorldAlphabet.asset";

        [System.Serializable] class Glyph { public string @char; public string name; public int x, y, w, h; public float bearingX, bearingY, advance; }
        [System.Serializable] class Atlas { public int width, height; public float cap; public List<Glyph> glyphs; }

        [MenuItem("CashWorld/Build Alphabet Letters")]
        public static void Build()
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(AtlasPath);
            if (imp == null) { Debug.LogError("[CashWorld] Alphabet atlas missing: " + AtlasPath); return; }
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;                 // smooth when drawn smaller than the art
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 2048;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            var data = JsonUtility.FromJson<Atlas>(AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath).text);

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath) != null) AssetDatabase.DeleteAsset(AssetPath);

            var sa = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            sa.name = "CashWorldAlphabet";
            sa.spriteSheet = tex;
            sa.spriteInfoList = new List<TMP_Sprite>();
            AssetDatabase.CreateAsset(sa, AssetPath);

            // Current format version first, or TextMeshPro tries to upgrade it as an old-style sprite asset.
            // A capital comes out about as tall as normal capitals at the same font size.
            var so = new SerializedObject(sa);
            so.FindProperty("m_Version").stringValue = "1.1.0";
            var fi = so.FindProperty("m_FaceInfo");
            fi.FindPropertyRelative("m_PointSize").floatValue = data.cap / 0.72f;
            fi.FindPropertyRelative("m_Scale").floatValue = 1f;
            fi.FindPropertyRelative("m_AscentLine").floatValue = data.cap * 1.2f;
            fi.FindPropertyRelative("m_Baseline").floatValue = 0f;
            fi.FindPropertyRelative("m_DescentLine").floatValue = -data.cap * 0.2f;
            fi.FindPropertyRelative("m_LineHeight").floatValue = data.cap * 1.45f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "CashWorldAlphabet Material" };
            mat.SetTexture(ShaderUtilities.ID_MainTex, tex);
            AssetDatabase.AddObjectToAsset(mat, sa);
            sa.material = mat;

            var glyphs = sa.spriteGlyphTable;
            var chars = new List<TMP_SpriteCharacter>();
            uint index = 0;
            foreach (var g in data.glyphs)
            {
                var metrics = new GlyphMetrics(g.w, g.h, g.bearingX, g.bearingY, g.advance);
                var glyph = new TMP_SpriteGlyph(index, metrics, new GlyphRect(g.x, g.y, g.w, g.h), 1f, 0);
                glyphs.Add(glyph);
                uint code = string.IsNullOrEmpty(g.@char) ? '?' : (uint)char.ConvertToUtf32(g.@char, 0);
                chars.Add(new TMP_SpriteCharacter(code, glyph) { name = g.name });
                index++;
            }
            sa.spriteCharacterTable.AddRange(chars);
            sa.UpdateLookupTables();
            EditorUtility.SetDirty(sa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CashWorld] Alphabet letters built: {sa.spriteCharacterTable.Count} characters -> {AssetPath}");
        }

        /// <summary>Builds the letter set on first import, so a fresh checkout has it without a menu click.</summary>
        [InitializeOnLoadMethod]
        static void BuildIfMissing()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath) == null && AssetImporter.GetAtPath(AtlasPath) != null) Build();
            };
        }
    }
}
#endif
