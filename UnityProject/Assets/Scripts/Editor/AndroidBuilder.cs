#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BookwormAdventures.Editor
{
    public static class AndroidBuilder
    {
        [MenuItem("Bookworm Adventures/Build Android APK")]
        public static void BuildApk()
        {
            if (!File.Exists("Assets/Scenes/MainGame.unity"))
            {
                BookwormProjectSetup.BuildCompleteGameScene();
            }

            // Refresh scripts cleanly (all PopCap sprites & audio are already imported)
            AssetDatabase.Refresh();

            // Use external Android SDK & OpenJDK 17, plus Unity's embedded NDK r27c
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string sdkPath = Path.Combine(home, "Library/Android/sdk");
            string jdkPath = "/opt/homebrew/opt/openjdk@17/libexec/openjdk.jdk/Contents/Home";

            if (Directory.Exists(sdkPath))
            {
                AndroidExternalToolsSettings.sdkRootPath = sdkPath;
                EditorPrefs.SetBool("SdkUseEmbedded", false);
                EditorPrefs.SetString("AndroidSdkRoot", sdkPath);
            }
            if (Directory.Exists(jdkPath))
            {
                AndroidExternalToolsSettings.jdkRootPath = jdkPath;
                EditorPrefs.SetBool("JdkUseEmbedded", false);
                EditorPrefs.SetString("JdkPath", jdkPath);
            }
            EditorPrefs.SetBool("NdkUseEmbedded", true);

            // Configure Android PlayerSettings for modern 64-bit & 32-bit Android phones
            PlayerSettings.companyName = "BookwormPort";
            PlayerSettings.productName = "Bookworm Adventures";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.bookworm.adventures.unity");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // IL2CPP + ARM64 ensures compatibility with all modern Android phones (Pixel 7+/Samsung S24+)
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);

            EditorUserBuildSettings.buildAppBundle = false;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            string outDir = Path.GetFullPath("../Builds");
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "BookwormAdventures.apk");

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainGame.unity" },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[AndroidBuilder] Building ARM64 Android APK -> {apkPath}");
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[AndroidBuilder] SUCCESS! APK built at {apkPath} ({report.summary.totalSize / (1024 * 1024f):0.1f} MB)");
            }
            else
            {
                Debug.LogError($"[AndroidBuilder] FAILED: {report.summary.result} ({report.summary.totalErrors} errors)");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }
    }
}
#endif
