using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Menu "Last Light > Manoir étages > Rétrécir les escaliers" : makes the staircase narrower on the ground floor,
    /// 1st and 2nd floors (not the basement nor the attic). The whole "Manoir/Escalier" group (steps, rails, black
    /// cages, invisible walls, transitions) is squeezed towards the east wall (x 1.12), and the strip of the floor /
    /// ceiling hole left free on the west side is filled with the same floor and ceiling. Can be run again.
    /// </summary>
    public static class StairNarrower
    {
        // new width / old width (1.25 m today)
        private const float Factor = 0.7f;           // 1.25 m -> 0.875 m
        private const float X0 = -0.13f, X1 = 1.12f;  // staircase footprint (west stringer -> east wall)
        private const float SZ0 = 11.32f, SZ1 = 14.68f, CaveZ0 = 11.80f;
        private const float H = 2.6f;                 // ceiling height
        private const string FillName = "Escalier_Comblement";

        private static readonly (string scene, float floorHoleZ0)[] Scenes =
        {
            ("Manor_GroundFloor", CaveZ0),
            ("Manor_FirstFloor", SZ0),
            ("Manor_SecondFloor", SZ0),
        };

        [MenuItem("Last Light/Manoir étages/Rétrécir les escaliers (rez-de-chaussée, 1er, 2e)")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            float newX0 = X1 + (X0 - X1) * Factor;
            foreach (var (sceneName, floorZ0) in Scenes)
            {
                string path = $"Assets/_Project/Scenes/{sceneName}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) { report.AppendLine($"ÉCHEC {sceneName} : scène introuvable"); continue; }
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var manoir = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Manoir");
                var stairs = manoir != null ? manoir.transform.Find("Escalier") : null;
                if (stairs == null) { report.AppendLine($"ÉCHEC {sceneName} : Manoir/Escalier introuvable"); continue; }

                // materials of the floor and of the ceiling, taken from the slabs around the hole
                var floorMat = SlabMaterial(new Vector3(-0.6f, -0.05f, 13f));
                var ceilMat = SlabMaterial(new Vector3(-0.6f, H + 0.05f, 13f));

                // 1. squeeze the staircase towards the east wall (absolute values: running it again changes nothing)
                stairs.localScale = new Vector3(Factor, 1f, 1f);
                stairs.localPosition = new Vector3(X1 * (1f - Factor), 0f, 0f);

                // 2. fill the free strip of the holes (west side)
                var old = manoir.transform.Find(FillName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var fill = new GameObject(FillName).transform;
                fill.SetParent(manoir.transform, false);
                Slab(fill, "Sol", X0, newX0, -0.1f, 0f, floorZ0, SZ1, floorMat);
                Slab(fill, "Plafond", X0, newX0, H, H + 0.1f, SZ0, SZ1, ceilMat);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"OK {sceneName} : escalier {X1 - X0:F2} m -> {(X1 - X0) * Factor:F2} m de large " +
                                  $"(sol : {(floorMat != null ? floorMat.name : "matériau non trouvé")}, plafond : {(ceilMat != null ? ceilMat.name : "matériau non trouvé")})");
            }
            Debug.Log("[Escaliers]\n" + report);
            EditorUtility.DisplayDialog("Escaliers", report + "\nPense à relancer « Placer monstres, radio et tableaux » pour refaire le NavMesh.", "OK");
        }

        // a big flat renderer (floor / ceiling slab) containing this point
        private static Material SlabMaterial(Vector3 point)
        {
            var r = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .Where(m => m.bounds.Contains(point) && m.bounds.size.y < 0.5f && m.bounds.size.x > 5f)
                .OrderByDescending(m => m.bounds.size.x * m.bounds.size.z).FirstOrDefault();
            return r != null ? r.sharedMaterial : null;
        }

        private static void Slab(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            go.transform.localScale = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        }
    }
}
