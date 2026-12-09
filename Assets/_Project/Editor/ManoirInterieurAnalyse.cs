using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>Lecture seule : dimensions des portes du kit et des matériaux candidats (Logs/manoir_portes.txt).</summary>
    public static class ManoirInterieurAnalyse
    {
        [MenuItem("Last Light/Manoir intérieur/Analyse des portes")]
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var p in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/ThirdParty/FpsHorrorKit/Models/Doors", "Assets/ThirdParty/FpsHorrorKit/Prefabs/Doors" })
                         .Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
                sb.AppendLine($"== {p}  scale={inst.transform.localScale}");
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    var r = t.GetComponent<Renderer>();
                    string b = r != null ? $"bounds min={r.bounds.min:F2} max={r.bounds.max:F2}" : "";
                    var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
                    sb.AppendLine($"  {Path(t, inst.transform)}  lpos={t.localPosition:F2} lrot={t.localEulerAngles:F0} lscale={t.localScale:F2}  {b}  [{comps}]");
                }
                Object.DestroyImmediate(inst);
            }
            sb.AppendLine("\n== Matériaux candidats");
            foreach (var q in new[] { "wall", "floor", "wood", "plank", "paper", "ceiling", "plaster", "brick", "tile" })
                foreach (var m in AssetDatabase.FindAssets(q + " t:Material").Select(AssetDatabase.GUIDToAssetPath).Distinct().Take(12))
                    sb.AppendLine($"  [{q}] {m}");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/manoir_portes.txt", sb.ToString());
            Debug.Log("[Manoir] Analyse des portes : Logs/manoir_portes.txt");
        }

        static string Path(Transform t, Transform root) => t == root ? t.name : Path(t.parent, root) + "/" + t.name;
    }
}
