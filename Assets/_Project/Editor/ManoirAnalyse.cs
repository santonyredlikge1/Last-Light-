using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>Read-only analysis of the village scene (houses, furniture, Pref_Villa1_B). Writes Logs/manoir_analyse.txt.</summary>
    public static class ManoirAnalyse
    {
        public const string ScenePath = "Assets/_Project/Scenes/VillageAbandonne.unity";
        public static readonly string[] FurnitureFolders = { "Assets/ThirdParty/Furniture/", "Assets/ThirdParty/ZNS3D/", "Assets/ThirdParty/Asset pack for horror game/" };

        [MenuItem("Last Light/Manoir/Analyse (lecture seule)")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            sb.AppendLine("ROOTS: " + string.Join(", ", roots.Select(r => r.name)));

            foreach (var r in roots) Dump(sb, r.transform, 0, r.name == "Maisons" || r.name == "Grande_Maison_Villa1" ? 3 : 1);

            var villa = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Pref_Villa1_B");
            if (villa != null)
            {
                sb.AppendLine("\n=== Pref_Villa1_B");
                sb.AppendLine($"path={PathOf(villa)} pos={villa.position:F2} rot={villa.eulerAngles:F1} scale={villa.lossyScale:F2} children={villa.childCount} isPrefabInstanceRoot={PrefabUtility.IsAnyPrefabInstanceRoot(villa.gameObject)} src={Src(villa.gameObject)}");
                sb.AppendLine("world bounds: " + Bounds(villa.gameObject));
                foreach (Transform c in villa) sb.AppendLine($"  child {c.name} local={c.localPosition:F2} rot={c.localEulerAngles:F0} src={Src(c.gameObject)}");
            }

            sb.AppendLine("\n=== Bounds of houses / big groups");
            foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                if (t.name.StartsWith("Maison_") || t.name.StartsWith("Pref_") || t.name == "Grande_Maison_Villa1" || t.name == "Joueur" || t.name == "Rues" || t.name == "Place_Centrale" || t.name == "Limites_Carte" || t.name == "Sol")
                    sb.AppendLine($"{PathOf(t)} pos={t.position:F1} rot={t.eulerAngles.y:F0} bounds={Bounds(t.gameObject)}");

            sb.AppendLine("\n=== Furniture-pack objects anywhere in scene (outermost instances)");
            foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                string src = Src(t.gameObject);
                if (FurnitureFolders.Any(f => src.StartsWith(f)))
                    sb.AppendLine($"{PathOf(t)}  src={src} light={t.GetComponentInChildren<Light>(true) != null}");
            }

            sb.AppendLine("\n=== Other scenes");
            foreach (var g in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
                sb.AppendLine(AssetDatabase.GUIDToAssetPath(g));

            sb.AppendLine("\n=== House prefabs with nested furniture");
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ThirdParty/Flooded_Grounds/Prefabs" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var deps = AssetDatabase.GetDependencies(p, true).Where(d => FurnitureFolders.Any(f => d.StartsWith(f))).ToArray();
                if (deps.Length > 0) sb.AppendLine(p + " -> " + string.Join(", ", deps));
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/manoir_analyse.txt", sb.ToString());
            Debug.Log("[Manoir] Analyse écrite dans Logs/manoir_analyse.txt");
        }

        static void Dump(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name} [{t.childCount}] pos={t.position:F1} src={Src(t.gameObject)}");
            if (depth >= maxDepth) return;
            foreach (Transform c in t) Dump(sb, c, depth + 1, maxDepth);
        }

        public static string Src(GameObject go)
        {
            var s = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            return s != null ? AssetDatabase.GetAssetPath(s) : "-";
        }

        public static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        static string Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return "none";
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return $"min={b.min:F1} max={b.max:F1}";
        }
    }
}
