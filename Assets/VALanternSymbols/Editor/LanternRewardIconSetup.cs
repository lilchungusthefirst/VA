using System.IO;
using UnityEditor;
using UnityEngine;

namespace VALanternSymbols.Editor
{
    public static class LanternRewardIconSetup
    {
        private const string Folder = "Assets/VALanternSymbols/ArtV2/Icons";
        public static void AssignTo(LanternPuzzleHUD hud)
        {
            if (hud == null) return;
            Directory.CreateDirectory(Folder);
            hud.fuseIcon = Export(0, "GeneratorFuse");
            hud.wireIcon = Export(1, "WireSpool");
            if (hud.backpack == null && hud.lantern != null && hud.lantern.heldView != null)
                hud.backpack = hud.lantern.heldView.backpack;
            EditorUtility.SetDirty(hud);
            AssetDatabase.SaveAssets();
        }
        private static Sprite Export(int reward, string name)
        {
            string path = Folder + "/" + name + ".png";
            Texture2D texture = LanternRewardIcons.CreateTexture(reward);
            try { File.WriteAllBytes(path, texture.EncodeToPNG()); }
            finally { Object.DestroyImmediate(texture); }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 32;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
