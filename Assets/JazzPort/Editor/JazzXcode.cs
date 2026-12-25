// Finishes the Xcode project Unity writes: files visible in the Files app, controller support, the frameworks JazzNative.mm needs.
#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace JazzPort
{
    public static class JazzXcode
    {
        [PostProcessBuild(100)]
        public static void Finish(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string pf = Path.Combine(path, "Info.plist"); var pl = new PlistDocument(); pl.ReadFromFile(pf); var r = pl.root;
            r.SetBoolean("UIFileSharingEnabled", true); r.SetBoolean("LSSupportsOpeningDocumentsInPlace", true);
            r.SetBoolean("GCSupportsControllerUserInteraction", true); var pads = r.CreateArray("GCSupportedGameControllers"); pads.AddDict().SetString("ProfileName", "ExtendedGamepad");
            r.SetBoolean("UIRequiresFullScreen", true); r.SetBoolean("CADisableMinimumFrameDurationOnPhone", true); r.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            r.SetString("CFBundleDisplayName", "Jazzpunk"); pl.WriteToFile(pf);
            string xf = PBXProject.GetPBXProjectPath(path); var x = new PBXProject(); x.ReadFromFile(xf); string fw = x.GetUnityFrameworkTargetGuid();
            foreach (var f in new[] { "GameController.framework", "CoreHaptics.framework", "AVFoundation.framework" }) x.AddFrameworkToProject(fw, f, false);
            foreach (var t in new[] { fw, x.GetUnityMainTargetGuid() }) x.SetBuildProperty(t, "ENABLE_BITCODE", "NO");
            x.WriteToFile(xf);
        }
    }
}
#endif
