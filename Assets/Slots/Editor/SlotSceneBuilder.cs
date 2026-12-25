using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CashWorld.Slots.EditorTools
{
    /// <summary>
    /// Builds the CashWorld Slots preview scene: camera with glow (bloom), lights, and the slot machine with its
    /// 3D character symbols. Menu: CashWorld > Slots > Build Preview Scene.
    /// </summary>
    public static class SlotSceneBuilder
    {
        public const string ScenePath = "Assets/Slots/Scenes/CashWorldSlots_Preview.unity";
        private const string ProfilePath = "Assets/Slots/Settings/SlotsVolume.asset";

        [MenuItem("CashWorld/Slots/Build Preview Scene")]
        public static void Build()
        {
            CleanSymbolPrefabs();
            if (!AssetDatabase.IsValidFolder("Assets/Slots/Scenes")) AssetDatabase.CreateFolder("Assets/Slots", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Slots/Settings")) AssetDatabase.CreateFolder("Assets/Slots", "Settings");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.015f, 0.04f);
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 200f;
            cam.allowHDR = true;
            camGo.transform.position = new Vector3(0f, -0.1f, -21.5f);
            camGo.transform.LookAt(new Vector3(0f, -0.1f, 0f));
            camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<UniversalAdditionalCameraData>();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // lights: warm key, teal and magenta rims
            var key = new GameObject("Key Light").AddComponent<Light>();
            key.type = LightType.Directional; key.color = new Color(1f, 0.93f, 0.82f); key.intensity = 1.25f;
            key.transform.rotation = Quaternion.Euler(28f, -22f, 0f);
            key.shadows = LightShadows.None;
            AddPoint("Teal Rim", new Vector3(-9f, 3f, -5f), new Color(0.2f, 0.85f, 1f), 70f, 26f);
            AddPoint("Magenta Rim", new Vector3(9f, -2f, -5f), new Color(1f, 0.25f, 0.8f), 60f, 26f);
            AddPoint("Front Fill", new Vector3(0f, 1f, -10f), new Color(1f, 0.95f, 0.85f), 35f, 22f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.36f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.2f, 0.16f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.06f, 0.1f);

            // glow and colour grading
            var volGo = new GameObject("Post Processing");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = Profile();

            // the machine
            var machine = new GameObject("CashWorld Slots").AddComponent<GalaxySlotMachine>();
            machine.symbols = DefaultSymbols();
            machine.backdrop = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Background/Meshy/Backdrop_7.png");

            // decorative companions floating either side of the machine (separate instances; the reel symbols are untouched)
            // the models are posed in profile (Poseidon looks left, the mermaid looks right), so turn each to face the screen
            AddCompanion("Poseidon Companion", "NeptunesGoldenDominion", new Vector3(-9.8f, -0.2f, 0.4f), -90f, 0f);
            AddCompanion("Mermaid Companion", "NeonTreasureMermaid", new Vector3(9.8f, -0.2f, 0.4f), 90f, 2.1f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[CashWorld Slots] Preview scene built: " + ScenePath);
        }

        /// <summary>The character prefabs came from Galaxy Raid with its fish scripts attached; those scripts are not in this
        /// project, so remove the empty (missing) script slots. The slot machine only uses the models.</summary>
        [MenuItem("CashWorld/Slots/Clean Symbol Prefabs")]
        public static void CleanSymbolPrefabs()
        {
            int removed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                int n = 0;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) n += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); removed += n; }
                PrefabUtility.UnloadPrefabContents(root);
            }
            if (removed > 0) Debug.Log("[CashWorld Slots] Removed " + removed + " missing script slots from the symbol prefabs.");
        }

        private static void AddPoint(string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range;
            l.transform.position = pos;
        }

        private static VolumeProfile Profile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (existing) return existing;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, ProfilePath);
            var bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(1.35f); bloom.threshold.Override(0.95f); bloom.scatter.Override(0.68f);
            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.3f); vig.smoothness.Override(0.45f);
            var col = p.Add<ColorAdjustments>(true);
            col.postExposure.Override(0.35f); col.contrast.Override(12f); col.saturation.Override(14f);
            foreach (var comp in p.components) AssetDatabase.AddObjectToAsset(comp, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        /// <summary>A full-body character floating beside the machine, facing the player straight on. It is fitted to the
        /// reel height, given calm (non-glowing) material copies so its detail shows, and then floats gently in play.</summary>
        private static void AddCompanion(string name, string prefabName, Vector3 pos, float yaw, float phase)
        {
            var prefab = Char(prefabName);
            if (!prefab) { Debug.LogWarning("[CashWorld Slots] Companion prefab missing: " + prefabName); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);   // turned toward the screen
            FloatingCharacter.FitAndCentre(go, 4.4f);
            CalmMaterials(go, prefabName);
            go.AddComponent<CompanionHover>().phase = phase;
        }

        /// <summary>Gives the companion its own material copies with the glow turned off, so its shading and texture read
        /// clearly. Saved as assets, so the reel symbols that share the same prefab are not affected.</summary>
        private static void CalmMaterials(GameObject go, string tag)
        {
            const string dir = "Assets/Slots/Settings/Companions";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Slots/Settings", "Companions");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i]) continue;
                    var m = new Material(mats[i]) { name = tag + "_Calm_" + i };
                    m.SetColor("_EmissionColor", Color.black);
                    m.DisableKeyword("_EMISSION");
                    var path = dir + "/" + m.name + ".mat";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(m, path);
                    mats[i] = AssetDatabase.LoadAssetAtPath<Material>(path);
                }
                r.sharedMaterials = mats;
            }
        }

        private static GameObject Char(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/" + name + ".prefab");

        /// <summary>Symbols and the pay table shown to players (times the TOTAL bet). The server decides and pays every real spin
        /// (cashworld-backend/src/slots/paytable.js); keep these numbers in step with it. weight only shapes the blur while spinning.</summary>
        public static List<SlotSymbol> DefaultSymbols() => new List<SlotSymbol>
        {
            new SlotSymbol { id = "PurpleStarfish",       prefab = Char("PurpleStarfish"),       color = new Color(0.75f, 0.35f, 1f),  pays = new[] { 1, 2, 5 },     weight = 22 },
            new SlotSymbol { id = "MoonPuffer",           prefab = Char("MoonPuffer"),           color = new Color(0.55f, 0.8f, 1f),   pays = new[] { 1, 2, 5 },     weight = 22 },
            new SlotSymbol { id = "StarJelly",            prefab = Char("StarJelly"),            color = new Color(0.3f, 0.95f, 1f),   pays = new[] { 1, 3, 6 },     weight = 20 },
            new SlotSymbol { id = "RegalTideOtter",       prefab = Char("RegalTideOtter"),       color = new Color(0.25f, 1f, 0.75f),  pays = new[] { 1, 3, 8 },    weight = 15 },
            new SlotSymbol { id = "CyberSharkFrenzy",     prefab = Char("CyberSharkFrenzy"),     color = new Color(0.3f, 0.55f, 1f),   pays = new[] { 2, 5, 12 },    weight = 14 },
            new SlotSymbol { id = "NeonTreasureMermaid",  prefab = Char("NeonTreasureMermaid"),  color = new Color(1f, 0.35f, 0.75f),  pays = new[] { 2, 6, 15 },   weight = 11 },
            new SlotSymbol { id = "CelestialMedusa",      prefab = Char("CelestialMedusa"),      color = new Color(0.65f, 0.45f, 1f),  pays = new[] { 3, 10, 30 },   weight = 9 },
            new SlotSymbol { id = "NeonAbyssDragon",      prefab = Char("NeonAbyssDragon"),      color = new Color(1f, 0.3f, 0.35f),   pays = new[] { 5, 20, 75 },  weight = 7 },
            new SlotSymbol { id = "Wild", label = "WILD", prefab = Char("NeptunesGoldenDominion"), color = new Color(1f, 0.8f, 0.25f), pays = new[] { 10, 50, 250 }, weight = 4, wild = true },
            new SlotSymbol { id = "Bonus", label = "BONUS", prefab = Char("JackpotCrab"),        color = new Color(1f, 0.55f, 0.15f),  pays = new[] { 0, 0, 0 },       weight = 4, bonus = true },
        };
    }
}
