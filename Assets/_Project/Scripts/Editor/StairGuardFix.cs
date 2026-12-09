using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Menu "Last Light > Manoir étages > Corriger la collision au pied de l'escalier" : the invisible guard along the
    /// up flight ("..._Garde_Ouest") is a tilted box whose bottom end stuck out ~1 m into the corridor at head height,
    /// so you had to walk around the foot of the stairs. Its bottom end is cut (same fix as in ManorFloorsBuilder).
    /// Can be run again (the box is recomputed from its length).
    /// </summary>
    public static class StairGuardFix
    {
        private static readonly string[] Scenes = { "Manor_Basement", "Manor_GroundFloor", "Manor_FirstFloor", "Manor_SecondFloor", "Manor_Attic" };
        private const float Rise = 0.18f, Tread = 0.24f;

        [MenuItem("Last Light/Manoir étages/Corriger la collision au pied de l'escalier")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            foreach (var name in Scenes)
            {
                string path = $"Assets/_Project/Scenes/{name}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("_Garde_Ouest")))
                    {
                        var box = t.GetComponent<BoxCollider>();
                        if (box == null) continue;
                        // full length = size + what was already cut (center.z * 2)
                        float len = box.size.z + box.center.z * 2f;
                        float ang = Mathf.Atan2(Rise, Tread);
                        float cut = Mathf.Min(len * 0.5f, 1.7f * Mathf.Tan(ang));
                        box.size = new Vector3(box.size.x, box.size.y, len - cut);
                        box.center = new Vector3(0f, 0f, cut / 2f);
                        EditorUtility.SetDirty(box);
                        n++;
                    }
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                report.AppendLine($"{name} : {n} garde(s) corrigée(s)");
            }
            Debug.Log("[Escaliers]\n" + report);
            EditorUtility.DisplayDialog("Pied de l'escalier", report.ToString(), "OK");
        }
    }
}
