#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace BookwormAdventures.Editor
{
    public static class AndroidBuilder
    {
        [MenuItem("Bookworm Adventures/Build Android APK (ARM64 Fast)")]
        public static void BuildApk()
        {
            BuildInternal(
                architectures: AndroidArchitecture.ARM64,
                outputFileName: "BookwormAdventures.apk",
                useReleaseKeystore: true);
        }

        [MenuItem("Bookworm Adventures/Build Universal Android APK (All Devices)")]
        public static void BuildUniversalApk()
        {
            BuildInternal(
                architectures: AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64,
                outputFileName: "BookwormAdventures-Universal.apk",
                useReleaseKeystore: true);
        }

        private static void BuildInternal(AndroidArchitecture architectures, string outputFileName, bool useReleaseKeystore)
        {
            if (!File.Exists("Assets/Scenes/MainGame.unity"))
            {
                BookwormProjectSetup.BuildCompleteGameScene();
            }

            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();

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

            // Universal Android compatibility: Android 6.0 Marshmallow (API 23) through Android 15/16 (Target API 35)!
            PlayerSettings.companyName = "BookwormPort";
            PlayerSettings.productName = "Bookworm Adventures";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.bookworm.adventures.unity");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)35;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            // IL2CPP + selected ABIs (Universal = ARMv7 32-bit + ARM64 64-bit + x86_64 Emulators/Chromebooks!)
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = architectures;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;

            // OpenGLES3 first + Vulkan fallback: 100% stable across old Android 6-9 GPUs AND modern Android 10-16 phones!
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });

            // Apply official Lex 512x512 App Icon (legacy + adaptive)
            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/BookwormAppIcon.png");
            if (iconTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { iconTex }, IconKind.Any);
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Application);
            }

            // Dedicated Release Keystore (V1+V2+V3 signed by Gradle/apksigner for Android 6 through Android 16!)
            // Reads passphrase from env var BWA_KEYSTORE_PASS or gitignored ../Keystore/keystore.pass
            string ksPath = Path.GetFullPath("../Keystore/bookworm_release.keystore");
            string ksPassFile = Path.GetFullPath("../Keystore/keystore.pass");
            string ksPass = Environment.GetEnvironmentVariable("BWA_KEYSTORE_PASS");
            if (string.IsNullOrEmpty(ksPass) && File.Exists(ksPassFile))
                ksPass = File.ReadAllText(ksPassFile).Trim();

            if (useReleaseKeystore && File.Exists(ksPath) && !string.IsNullOrEmpty(ksPass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ksPath;
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = "bookworm_release";
                PlayerSettings.Android.keyaliasPass = ksPass;
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
            }

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }

            string outDir = Path.GetFullPath("../Builds");
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, outputFileName);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainGame.unity" },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[AndroidBuilder] Building Android APK ({architectures}, API 23->35, GLES3+Vulkan) -> {apkPath}");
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
