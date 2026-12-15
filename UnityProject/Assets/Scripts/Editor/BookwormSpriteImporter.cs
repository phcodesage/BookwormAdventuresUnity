#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BookwormAdventures.Editor
{
    /// <summary>
    /// Automatically imports every extracted PopCap PNG under Assets/Resources/Sprites/ as a crisp Sprite,
    /// with 4096px max width and NPOT-preserved exact dimensions for multi-frame AnimSheets.
    /// </summary>
    public class BookwormSpriteImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Sprites/"))
                return;

            var importer = (TextureImporter)assetImporter;
            bool isAnimSheet = assetPath.Contains("/AnimSheets/");
            bool isCutscene = assetPath.Contains("/Cutscenes/");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = isAnimSheet ? 4096 : 2048;
            importer.textureCompression = (isAnimSheet || isCutscene)
                ? TextureImporterCompression.Compressed
                : TextureImporterCompression.Uncompressed;
        }

        [MenuItem("Bookworm Adventures/Reimport All PopCap Sprites")]
        public static void ReimportAllSprites()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Sprites", ImportAssetOptions.ImportRecursive);
            Debug.Log("[BookwormSpriteImporter] Reimported all PopCap sprites!");
        }
    }
}
#endif
