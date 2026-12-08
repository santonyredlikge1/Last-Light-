using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Étape 1 : retire les meubles de toutes les maisons du village.
    /// Meuble = instance de prefab dont la source est dans Furniture/, ZNS3D/ ou "Asset pack for horror game"/,
    /// placée sous "Maisons" et sans Light. Les assets eux-mêmes ne sont pas supprimés.
    /// </summary>
    public static class ManoirMeubles
    {
        [MenuItem("Last Light/Manoir/1 - Vider les maisons")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var maisons = scene.GetRootGameObjects().First(r => r.name == "Maisons");

            var targets = maisons.GetComponentsInChildren<Transform>(true)
                .Where(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                .Where(t => ManoirAnalyse.FurnitureFolders.Any(f => ManoirAnalyse.Src(t.gameObject).StartsWith(f)))
                .ToList();

            int kept = 0;
            foreach (var house in maisons.transform.Cast<Transform>())
            {
                var mine = targets.Where(t => t.IsChildOf(house)).ToList();
                sb.AppendLine($"## {house.name} : {mine.Count(t => t.GetComponentInChildren<Light>(true) == null)} meubles supprimés");
                foreach (var g in mine.GroupBy(t => t.name).OrderBy(g => g.Key))
                    sb.AppendLine($"- {g.Key} x{g.Count()}  ({ManoirAnalyse.Src(g.First().gameObject)})");
            }

            foreach (var t in targets)
            {
                if (t == null) continue;
                if (t.GetComponentInChildren<Light>(true) != null) { kept++; sb.AppendLine("GARDÉ (contient une Light) : " + ManoirAnalyse.PathOf(t)); continue; }
                Object.DestroyImmediate(t.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            sb.AppendLine($"\nTotal supprimés : {targets.Count - kept}, gardés : {kept}");

            // Autres scènes (hors Samples) : vérification en lecture seule.
            sb.AppendLine("\n## Autres scènes (lecture seule)");
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p == ManoirAnalyse.ScenePath || p.StartsWith("Assets/Samples/")) continue;
                var s = EditorSceneManager.OpenScene(p, OpenSceneMode.Single);
                int n = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Count(t => PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject) &&
                                ManoirAnalyse.FurnitureFolders.Any(f => ManoirAnalyse.Src(t.gameObject).StartsWith(f)));
                sb.AppendLine($"- {p} : {n} meuble(s)");
            }

            // Prefabs de maisons (Flooded_Grounds) : meubles imbriqués ?
            int nested = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ThirdParty/Flooded_Grounds/Prefabs/Buildings" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.GetDependencies(p, true).Any(d => ManoirAnalyse.FurnitureFolders.Any(f => d.StartsWith(f)))) { nested++; sb.AppendLine("Prefab avec meuble imbriqué : " + p); }
            }
            sb.AppendLine($"- Prefabs de maisons contenant des meubles : {nested}");

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/manoir_meubles.txt", sb.ToString());
            EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            Debug.Log("[Manoir] Meubles retirés, rapport : Logs/manoir_meubles.txt");
        }
    }
}
