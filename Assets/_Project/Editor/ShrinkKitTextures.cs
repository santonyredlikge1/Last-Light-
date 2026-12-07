using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Réduit les textures d'un asset importé à 1024 px max et les réenregistre en JPG (ou PNG si alpha)
    /// pour alléger le dépôt Git LFS. Le .meta est conservé (même GUID, mêmes réglages d'import) => références intactes.
    /// </summary>
    public static class ShrinkKitTextures
    {
        const int Max = 1024;

        [MenuItem("Last Light/Réduire les textures de FpsHorrorKit")]
        public static void Run() => Shrink(HdrpToUrpMaterials.Folder);

        public static void Shrink(string folder)
        {
            var exts = new[] { ".png", ".exr", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff" };
            var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => exts.Contains(Path.GetExtension(p).ToLowerInvariant())).Distinct().ToList();
            // usages : sprites (fileID 21300000) et normal maps (_BumpMap / _NormalMap / _Normal_Map des matériaux)
            spriteGuids.Clear(); normalGuids.Clear();
            foreach (var f in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".prefab") || f.EndsWith(".unity") || f.EndsWith(".asset") || f.EndsWith(".mat")))
            {
                string txt = File.ReadAllText(f);
                foreach (System.Text.RegularExpressions.Match mm in System.Text.RegularExpressions.Regex.Matches(txt, @"fileID: 21300000, guid: (\w+)")) spriteGuids.Add(mm.Groups[1].Value);
                foreach (System.Text.RegularExpressions.Match mm in System.Text.RegularExpressions.Regex.Matches(txt, @"- _(?:BumpMap|NormalMap|Normal_Map|DetailNormalMap):\s+m_Texture: \{fileID: 2800000, guid: (\w+)")) normalGuids.Add(mm.Groups[1].Value);
            }
            var sb = new StringBuilder(); long before = 0, after = 0; var swaps = new List<(string src, string dst, byte[] data)>();

            AssetDatabase.StartAssetEditing();
            try { foreach (var p in paths) Prepare(p, true); } finally { AssetDatabase.StopAssetEditing(); }

            foreach (var p in paths)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (tex == null) { sb.AppendLine("ÉCHEC chargement : " + p); continue; }
                string ext = Path.GetExtension(p).ToLowerInvariant();
                bool hdr = ext == ".exr";
                var px = tex.GetPixels();
                bool linearToGamma = hdr && imp.sRGBTexture;
                bool alpha = imp.alphaSource != TextureImporterAlphaSource.None && px.Any(c => c.a < 0.98f);
                var outTex = new Texture2D(tex.width, tex.height, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
                if (linearToGamma) for (int i = 0; i < px.Length; i++) px[i] = px[i].gamma;
                outTex.SetPixels(px); outTex.Apply();
                byte[] data = alpha ? outTex.EncodeToPNG() : outTex.EncodeToJPG(92);
                Object.DestroyImmediate(outTex);
                string dst = Path.ChangeExtension(p, alpha ? ".png" : ".jpg");
                if (dst != p && (File.Exists(dst) || swaps.Any(s => s.dst == dst))) dst = Path.Combine(Path.GetDirectoryName(p), Path.GetFileNameWithoutExtension(p) + "_" + ext.TrimStart('.') + (alpha ? ".png" : ".jpg")).Replace('\\', '/');
                long b = new FileInfo(p).Length; before += b; after += data.Length;
                swaps.Add((p, dst, data));
                sb.AppendLine($"{p} ({b / 1024} Ko) -> {Path.GetFileName(dst)} {tex.width}x{tex.height} ({data.Length / 1024} Ko)");
            }

            // restaure les réglages d'import (type, sRGB, compression) avant d'échanger les fichiers
            AssetDatabase.StartAssetEditing();
            try { foreach (var p in paths) Prepare(p, false); } finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.SaveAssets();

            foreach (var (src, dst, data) in swaps)
            {
                File.WriteAllBytes(dst + ".tmp", data);
                if (dst != src) { File.Delete(src); File.Move(src + ".meta", dst + ".meta"); }
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(dst + ".tmp", dst);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/shrink_kit.txt", $"{swaps.Count} textures, {before / 1048576} Mo -> {after / 1048576} Mo\n" + sb);
            Debug.Log($"[Shrink] {swaps.Count} textures, {before / 1048576} Mo -> {after / 1048576} Mo (Logs/shrink_kit.txt)");
        }

        static readonly Dictionary<string, (TextureImporterType type, bool read, TextureImporterCompression comp, bool srgb)> saved =
            new Dictionary<string, (TextureImporterType, bool, TextureImporterCompression, bool)>();

        static readonly HashSet<string> spriteGuids = new HashSet<string>(), normalGuids = new HashSet<string>();

        static void Prepare(string p, bool forRead)
        {
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) return;
            if (forRead)
            {
                saved[p] = (imp.textureType, imp.isReadable, imp.textureCompression, imp.sRGBTexture);
                bool normal = imp.textureType == TextureImporterType.NormalMap;
                imp.textureType = TextureImporterType.Default;
                if (normal) imp.sRGBTexture = false;
                imp.isReadable = true; imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.maxTextureSize = Mathf.Min(imp.maxTextureSize, Max);            }
            else
            {
                // Réglages reconstruits d'après l'usage (un premier essai interrompu avait perdu les réglages d'origine)
                string guid = AssetDatabase.AssetPathToGUID(p), name = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                bool sprite = spriteGuids.Contains(guid) || p.Contains("/Png/");
                bool normal = !sprite && (normalGuids.Contains(guid) || name.Contains("_nor") || name.Contains("normal") || name.EndsWith("_n"));
                imp.textureType = sprite ? TextureImporterType.Sprite : normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (sprite) imp.spriteImportMode = SpriteImportMode.Single;
                imp.isReadable = false; imp.textureCompression = TextureImporterCompression.Compressed;
                imp.maxTextureSize = Mathf.Min(imp.maxTextureSize, Max);
            }
            imp.SaveAndReimport();
        }
    }
}
