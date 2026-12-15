#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BookwormAdventures.Editor
{
    /// <summary>
    /// Ensures all extracted PopCap OGG/WAV SFX & Voice clips preload audio data cleanly for Android,
    /// and streams BGM tracks efficiently.
    /// </summary>
    public class BookwormAudioImporter : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/"))
                return;

            var importer = (AudioImporter)assetImporter;
            bool isBgm = assetPath.Contains("/bgm_");

            var settings = importer.defaultSampleSettings;
            settings.loadType = isBgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !isBgm;
            importer.loadInBackground = false;
            importer.ClearSampleSettingOverride("Android");
        }

        [MenuItem("Bookworm Adventures/Reimport All Audio For Android")]
        public static void ReimportAllAudio()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Audio", ImportAssetOptions.ImportRecursive);
            Debug.Log("[BookwormAudioImporter] Reimported all PopCap audio clips with preloadAudioData=true!");
        }
    }
}
#endif
