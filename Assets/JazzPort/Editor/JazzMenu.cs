// Menu "Jazzpunk": 1 prepares and checks the converted project, 2 writes the Xcode project. Both also run from the command line:
// -executeMethod JazzPort.JazzMenu.PrepareBatch / BuildBatch
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace JazzPort
{
    public static class JazzMenu
    {
        [Serializable] class ClassCount { public int id = 0, count = 0; }
        [Serializable] class SceneInfo { public string path = "", navmesh = ""; public ClassCount[] classes = null; }
        [Serializable] class Expected { public SceneInfo[] scenes = null; }
        // what the saved class numbers are called now
        static readonly Dictionary<int, string> Names = new Dictionary<int, string> { {4,"Transform"},{20,"Camera"},{23,"MeshRenderer"},{33,"MeshFilter"},{54,"Rigidbody"},{59,"HingeJoint"},{64,"MeshCollider"},{65,"BoxCollider"},{81,"AudioListener"},{82,"AudioSource"},{95,"Animator"},{96,"TrailRenderer"},{102,"TextMesh"},{108,"Light"},{111,"Animation"},{119,"Projector"},
            {120,"LineRenderer"},{135,"SphereCollider"},{136,"CapsuleCollider"},{137,"SkinnedMeshRenderer"},{143,"CharacterController"},{153,"ConfigurableJoint"},{195,"NavMeshAgent"},{198,"ParticleSystem"},{199,"ParticleSystemRenderer"},{212,"SpriteRenderer"} };

        static string Root { get { return Path.GetDirectoryName(Application.dataPath); } }
        static StringBuilder report; static int problems;
        static void Say(string s) { report.AppendLine(s); Debug.Log("[Jazzpunk] " + s); }
        static void Bad(string s) { problems++; report.AppendLine("PROBLEM  " + s); Debug.LogWarning("[Jazzpunk] " + s); }

        [MenuItem("Jazzpunk/1. Prepare and check the project")]
        public static void Prepare()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool ok = PrepareAll();
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Jazzpunk", (ok ? "Finished without problems." : problems + " problems found.") + "\n\nThe report is in\n" + Root + "/JazzReport.txt", "OK");
        }
        public static void PrepareBatch() { EditorApplication.Exit(PrepareAll() ? 0 : 2); }
        static bool OnWindows { get { return Environment.GetCommandLineArgs().Contains("-jazzWindows"); } } // the test build on the PC

        static bool PrepareAll()
        {
            report = new StringBuilder(); problems = 0; Say("Unity " + Application.unityVersion + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            try
            {
                Settings();
                if (Environment.GetCommandLineArgs().Contains("-jazzFast")) { EditorUserBuildSettings.overrideTextureCompression = UnityEditor.Build.OverrideTextureCompression.ForceFastCompressor; Say("pictures: quick compression"); }
                if (!OnWindows && EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                {
                    Say("switching to iOS (this converts all pictures and sounds once)");
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS)) Bad("could not switch to iOS: is iOS Build Support installed?");
                }
                Shaders(); Assets(); Scenes();
            }
            catch (Exception e) { Bad("stopped: " + e); }
            finally { EditorUtility.ClearProgressBar(); }
            Say(problems + " problems"); File.WriteAllText(Root + "/JazzReport.txt", report.ToString()); AssetDatabase.SaveAssets();
            return problems == 0;
        }

        static void Settings()
        {
            var ios = NamedBuildTarget.iOS;
            PlayerSettings.companyName = "Jazzpunk"; PlayerSettings.productName = "Jazzpunk"; PlayerSettings.SetApplicationIdentifier(ios, "local.jazzpunk.game"); PlayerSettings.bundleVersion = "1.0.2"; PlayerSettings.iOS.buildNumber = "2";
            PlayerSettings.colorSpace = ColorSpace.Gamma; // what the game was made in
            PlayerSettings.SetScriptingBackend(ios, ScriptingImplementation.IL2CPP); PlayerSettings.SetApiCompatibilityLevel(ios, ApiCompatibilityLevel.NET_Unity_4_8); PlayerSettings.SetManagedStrippingLevel(ios, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad; PlayerSettings.iOS.targetOSVersionString = "14.0"; PlayerSettings.iOS.requiresFullScreen = true; PlayerSettings.iOS.hideHomeButton = false; PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            var pc = NamedBuildTarget.Standalone; PlayerSettings.SetScriptingBackend(pc, ScriptingImplementation.Mono2x); PlayerSettings.SetApiCompatibilityLevel(pc, ApiCompatibilityLevel.NET_Unity_4_8); PlayerSettings.SetManagedStrippingLevel(pc, ManagedStrippingLevel.Disabled);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720; PlayerSettings.runInBackground = true; PlayerSettings.resizableWindow = true;
            PlayerSettings.iOS.microphoneUsageDescription = "Jazzpunk contains code that can listen to the microphone. The game works without it.";
            PlayerSettings.statusBarHidden = true; PlayerSettings.muteOtherAudioSources = true; PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            Say("settings written");
        }

        static void Shaders()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Shader", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); var s = AssetDatabase.LoadAssetAtPath<Shader>(p);
                if (s == null) { Bad("shader not loaded: " + p); continue; }
                foreach (var m in ShaderUtil.GetShaderMessages(s)) if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Bad("shader " + s.name + " line " + m.line + ": " + m.message);
            }
            Say("shaders looked at");
        }

        static void Assets()
        {
            int meshes = 0, mats = 0, clips = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets" })) { var m = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(g)); meshes++; if (m == null) Bad("mesh not loaded: " + AssetDatabase.GUIDToAssetPath(g)); }
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); if (!p.EndsWith(".mat")) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(p); mats++;
                if (m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader") Bad("material without a shader: " + p); else if (m.shader.name == "Jazz/Missing") Bad("material with the stand-in shader: " + p);
            }
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" })) { var c = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)); clips++; if (c == null) Bad("animation not loaded: " + AssetDatabase.GUIDToAssetPath(g)); }
            Say(meshes + " meshes, " + mats + " materials, " + clips + " animations");
            foreach (var a in new[] { "JazzGame", "JazzGameFirst", "JazzScript", "JazzScriptFirst", "JazzShim" }) if (!AppDomain.CurrentDomain.GetAssemblies().Any(x => x.GetName().Name == a)) Bad("assembly not loaded: " + a);
        }

        static void Scenes()
        {
            var ex = JsonUtility.FromJson<Expected>(File.ReadAllText(Root + "/JazzExpected.json")); int n = 0;
            foreach (var s in ex.scenes)
            {
                if (!s.path.EndsWith(".unity")) continue;
                if (EditorUtility.DisplayCancelableProgressBar("Jazzpunk", s.path, (float)n++ / 28f)) { Bad("cancelled"); return; }
                var sc = EditorSceneManager.OpenScene("Assets/" + s.path, OpenSceneMode.Single); int before = problems; var have = new Dictionary<string, int>(); int lost = 0, noMesh = 0;
                foreach (var root in sc.GetRootGameObjects()) foreach (var c in root.GetComponentsInChildren<Component>(true))
                {
                    if (c == null) { lost++; continue; }
                    string t = c.GetType().Name; int k; have.TryGetValue(t, out k); have[t] = k + 1;
                }
                foreach (var c in s.classes)
                {
                    string t; if (!Names.TryGetValue(c.id, out t)) continue;
                    int k; have.TryGetValue(t, out k); if (k != c.count) Bad(s.path + ": " + k + " " + t + ", expected " + c.count);
                }
                foreach (var f in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true)) { var mf = f.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh == null) noMesh++; }
                if (!string.IsNullOrEmpty(s.navmesh)) Bake(s.navmesh, s.path);
                Say(s.path + ": " + have.Values.Sum() + " parts, " + lost + " without a script, " + noMesh + " renderers without a mesh" + (problems == before ? "" : "  <-- see above"));
                if (EditorSceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveScene(sc);
            }
        }

        // Unity 4's navigation data cannot be read any more, so the same walkable polygons are baked again. They already keep
        // their distance to walls, which is why the bake itself uses an almost zero radius.
        static void Bake(string name, string scene)
        {
            string src = Root + "/JazzNav/" + name + ".txt"; var v = new List<Vector3>(); var t = new List<int>(); float height = 2f, climb = 0.4f; var ci = CultureInfo.InvariantCulture;
            foreach (var l in File.ReadLines(src))
            {
                var p = l.Split(' ');
                if (p[0] == "v") v.Add(new Vector3(float.Parse(p[1], ci), float.Parse(p[2], ci), float.Parse(p[3], ci)));
                else if (p[0] == "t") { t.Add(int.Parse(p[1])); t.Add(int.Parse(p[2])); t.Add(int.Parse(p[3])); }
                else if (p[0] == "i") { height = float.Parse(p[2], ci); climb = float.Parse(p[3], ci); }
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var set = NavMesh.GetSettingsByIndex(0); set.agentRadius = 0.05f; set.agentHeight = height; set.agentClimb = climb; set.agentSlope = 60f; set.overrideVoxelSize = true; set.voxelSize = 0.15f; set.minRegionArea = 0f;
            var one = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = mesh, transform = Matrix4x4.identity, area = 0 };
            var b = mesh.bounds; b.Expand(4f);
            var data = NavMeshBuilder.BuildNavMeshData(set, new List<NavMeshBuildSource> { one }, b, Vector3.zero, Quaternion.identity);
            if (data == null) { Bad(scene + ": navigation bake failed"); return; }
            Directory.CreateDirectory(Application.dataPath + "/JazzPort/Nav"); string path = "Assets/JazzPort/Nav/" + Path.GetFileNameWithoutExtension(scene) + " " + name + ".asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(data, path); UnityEngine.Object.DestroyImmediate(mesh);
            var so = new SerializedObject(UnityEditor.AI.NavMeshBuilder.navMeshSettingsObject); var prop = so.FindProperty("m_NavMeshData");
            if (prop == null) { Bad(scene + ": no place for the navigation mesh"); return; }
            prop.objectReferenceValue = data; so.ApplyModifiedPropertiesWithoutUndo(); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Say(scene + ": navigation baked from " + t.Count / 3 + " triangles");
        }

        [MenuItem("Jazzpunk/2. Build for iPhone (writes an Xcode project)")]
        public static void Build()
        {
            string r = BuildAll(); if (!Application.isBatchMode) EditorUtility.DisplayDialog("Jazzpunk", r, "OK");
        }
        public static void BuildBatch() { PrepareAll(); string r = BuildAll(); Debug.Log("[Jazzpunk] " + r); EditorApplication.Exit(r.StartsWith("Done") ? 0 : 2); }

        // Only for looking at the game on a PC before anything goes to the phone
        public static void WindowsBatch()
        {
            PrepareAll(); // fresh scenes have no navigation meshes yet
            string dir = Root + "/WindowsTest"; if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
            var o = new BuildPlayerOptions { scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), locationPathName = dir + "/JazzTest.exe", target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.Development };
            string r = Report(BuildPipeline.BuildPlayer(o), dir); Debug.Log("[Jazzpunk] " + r); EditorApplication.Exit(r.StartsWith("Done") ? 0 : 2);
        }

        static string BuildAll()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS) return "The project is not set to iOS yet. Run \"1. Prepare and check the project\" first.";
            string dir = Root + "/XcodeProject"; if (Directory.Exists(dir)) Directory.Delete(dir, true); // Unity 2022.3.62 breaks an Xcode project it writes over
            Directory.CreateDirectory(dir);
            var o = new BuildPlayerOptions { scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), locationPathName = dir, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None };
            return Report(BuildPipeline.BuildPlayer(o), dir);
        }

        static string Report(UnityEditor.Build.Reporting.BuildReport rep, string dir)
        {
            var sum = rep.summary;
            var b = new StringBuilder("Unity " + Application.unityVersion + " build: " + sum.result + ", " + sum.totalErrors + " errors, " + sum.totalWarnings + " warnings, " + (sum.totalSize >> 20) + " MB, " + sum.totalTime + "\n");
            foreach (var st in rep.steps) foreach (var m in st.messages) if (m.type == LogType.Error || m.type == LogType.Exception) b.AppendLine(st.name + ": " + m.content);
            File.WriteAllText(Root + "/JazzBuildReport.txt", b.ToString());
            return sum.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? "Done. The result is in\n" + dir : "The build failed. The reasons are in\n" + Root + "/JazzBuildReport.txt";
        }
    }
}
