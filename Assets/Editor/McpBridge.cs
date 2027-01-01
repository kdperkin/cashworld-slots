// McpBridge — a tiny file-driven editor bridge so an external tool can drive this Unity project
// WITHOUT the Unity AI Assistant. It watches a command file at <project>/_mcp/command.txt and,
// on a new command id, runs it and writes the outcome to <project>/_mcp/result.txt.
//
// Command file format (one line):   <id>|<action>|<arg>
//   ping                      -> reports it is alive + the project path
//   refresh                   -> AssetDatabase.Refresh(), then reports compiling state + error count
//   errors                    -> reports the most recent compile/console errors
//   play                      -> enter play mode
//   stop                      -> exit play mode
//   screenshot|<path>         -> render the main camera to a PNG at <path> (abs, or relative to project root)
//   build|<outDir>            -> WebGL build to <outDir> (default Builds/WebGL), then reports the result
//   menu|<menu path>          -> runs a Unity menu item, e.g. menu|CashWorld/Slots/Build Preview Scene
//   gameshot|<path>           -> play mode only: capture the Game view INCLUDING overlay UI (HUD, canvases)
//   testfire|on|off           -> play mode only: editor-only visual test fire (no server shot, no balance change)
//
// Nothing here depends on the AI Assistant package; it is pure editor scripting.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class McpBridge
{
    private static readonly string Root = Directory.GetParent(Application.dataPath).FullName;
    private static string Dir => Path.Combine(Root, "_mcp");
    private static string CmdPath => Path.Combine(Dir, "command.txt");
    private static string ResultPath => Path.Combine(Dir, "result.txt");

    private static string _lastId = "";
    private static double _nextPoll;
    private static readonly List<string> _errors = new List<string>();

    static McpBridge()
    {
        try { Directory.CreateDirectory(Dir); } catch { }
        EditorApplication.update += Tick;
        CompilationPipeline.assemblyCompilationFinished += OnAsmCompiled;
        Application.logMessageReceived += OnLog;
        // remember the id already on disk so we don't re-run an old command after a reload
        _lastId = ReadId();
    }

    private static void OnAsmCompiled(string asm, CompilerMessage[] msgs)
    {
        foreach (var m in msgs)
            if (m.type == CompilerMessageType.Error)
            {
                _errors.Add(m.message);
                if (_errors.Count > 40) _errors.RemoveAt(0);
            }
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception)
        {
            _errors.Add(msg);
            if (_errors.Count > 40) _errors.RemoveAt(0);
        }
    }

    private static string ReadId()
    {
        try
        {
            if (!File.Exists(CmdPath)) return "";
            var line = File.ReadAllText(CmdPath).Trim();
            int bar = line.IndexOf('|');
            return bar < 0 ? line : line.Substring(0, bar);
        }
        catch { return ""; }
    }

    private static void Tick()
    {
        if (EditorApplication.timeSinceStartup < _nextPoll) return;
        _nextPoll = EditorApplication.timeSinceStartup + 1.0;   // poll ~once a second

        string line;
        try
        {
            if (!File.Exists(CmdPath)) return;
            line = File.ReadAllText(CmdPath).Trim();
        }
        catch { return; }
        if (string.IsNullOrEmpty(line)) return;

        var parts = line.Split('|');
        string id = parts.Length > 0 ? parts[0] : "";
        if (string.IsNullOrEmpty(id) || id == _lastId) return;   // nothing new
        _lastId = id;

        string action = parts.Length > 1 ? parts[1].Trim().ToLowerInvariant() : "";
        string arg = parts.Length > 2 ? string.Join("|", parts.Skip(2)) : "";

        try { Run(id, action, arg); }
        catch (Exception e) { Write(id, "error", e.Message); }
    }

    private static void Run(string id, string action, string arg)
    {
        switch (action)
        {
            case "ping":
                Write(id, "ok", "alive; project=" + Root + "; playing=" + EditorApplication.isPlaying + "; compiling=" + EditorApplication.isCompiling);
                break;

            case "refresh":
                _errors.Clear();
                AssetDatabase.Refresh();
                Write(id, "ok", "refreshed; compiling=" + EditorApplication.isCompiling);
                break;

            case "errors":
                Write(id, "ok", _errors.Count == 0 ? "no errors" : (_errors.Count + " error(s):\n" + string.Join("\n", _errors.TakeLast(20))));
                break;

            case "play":
                if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
                Write(id, "ok", "entering play mode");
                break;

            case "stop":
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                Write(id, "ok", "exiting play mode");
                break;

            case "screenshot":
                Screenshot(id, arg);
                break;

            case "gameshot":
                GameShot(id, arg);
                break;

            case "testfire":
            {
                if (!EditorApplication.isPlaying) { Write(id, "error", "testfire needs play mode"); break; }
                var t = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("FishShooter.Gameplay.EditorTestFire")).FirstOrDefault(x => x != null);
                if (t == null) { Write(id, "error", "EditorTestFire not in this project"); break; }
                bool on = arg != "off";
                t.GetMethod("SetOn").Invoke(null, new object[] { on });
                Write(id, "ok", "testfire " + (on ? "on" : "off"));
                break;
            }

            case "build":
                BuildWebGL(id, arg);
                break;

            case "open":
                // re-reads a scene from disk (drops whatever the editor holds in memory), e.g. open|Assets/Slots/Scenes/CashWorldSlots_Preview.unity
                if (EditorApplication.isPlaying) { Write(id, "error", "in play mode"); break; }
                AssetDatabase.Refresh();
                EditorSceneManager.OpenScene(arg, OpenSceneMode.Single);
                Write(id, "ok", "opened " + arg);
                break;

            case "menu":
                // runs any Unity menu item, e.g. menu|CashWorld/Slots/Build Preview Scene
                bool ran = EditorApplication.ExecuteMenuItem(arg);
                Write(id, ran ? "ok" : "error", (ran ? "ran " : "not found: ") + arg);
                break;

            default:
                Write(id, "error", "unknown action: " + action);
                break;
        }
    }

    // Camera render WITH the screen-space overlay UI: overlay canvases are moved onto the camera for one frame.
    private static void GameShot(string id, string arg)
    {
        var cam = Camera.main;
        if (cam == null) { Write(id, "error", "no main camera"); return; }
        string path = string.IsNullOrEmpty(arg) ? Path.Combine(Root, "_mcp", "game.png") : arg;
        if (!Path.IsPathRooted(path)) path = Path.Combine(Root, path);
        var moved = new List<Canvas>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || !c.isRootCanvas || !c.isActiveAndEnabled || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = cam.nearClipPlane + 0.05f + 0.001f * (1000 - Mathf.Clamp(c.sortingOrder, -999, 999));
            moved.Add(c);
        }
        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
        var prev = cam.targetTexture;
        try
        {
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        finally
        {
            cam.targetTexture = prev;
            RenderTexture.active = null;
            foreach (var c in moved) if (c != null) c.renderMode = RenderMode.ScreenSpaceOverlay;
            UnityEngine.Object.DestroyImmediate(rt);
        }
        Write(id, "ok", "wrote " + path + " (" + moved.Count + " overlay canvases included)");
    }

    private static void Screenshot(string id, string arg)
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            cam = cams.Length > 0 ? cams[0] : null;
        }
        if (cam == null) { Write(id, "error", "no camera in scene"); return; }

        string path = string.IsNullOrEmpty(arg) ? Path.Combine(Root, "_mcp", "shot.png") : arg;
        if (!Path.IsPathRooted(path)) path = Path.Combine(Root, path);

        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = prev;
        RenderTexture.active = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        Write(id, "ok", "wrote " + path);
    }

    private static void BuildWebGL(string id, string arg)
    {
        string outDir = string.IsNullOrEmpty(arg) ? Path.Combine(Root, "Builds", "WebGL") : (Path.IsPathRooted(arg) ? arg : Path.Combine(Root, arg));
        // The slots game lives in its own scene; the template SampleScene in Build Settings is empty, so never ship that.
        const string slotsScene = "Assets/Slots/Scenes/CashWorldSlots_Preview.unity";
        var scenes = File.Exists(Path.Combine(Root, slotsScene))
            ? new[] { slotsScene }
            : EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { EditorSceneManager.GetActiveScene().path };
        if (EditorApplication.isPlaying) { Write(id, "error", "still in play mode; send stop first"); return; }
        // Web hosting: same file format as Galaxy Raid (.unityweb, unpacked by Unity's own loader, no special server headers).
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.nameFilesAsHashes = false;
        PlayerSettings.companyName = "CashWorld";
        PlayerSettings.productName = "CashWorld: Galaxy Fortune";


        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        var s = report.summary;
        Write(id, s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? "ok" : "error",
            "build " + s.result + "; errors=" + s.totalErrors + "; size=" + s.totalSize + "; out=" + outDir);
    }

    private static void Write(string id, string status, string message)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(ResultPath, id + "|" + status + "|" + DateTime.Now + "|" + message);
        }
        catch { }
    }
}
