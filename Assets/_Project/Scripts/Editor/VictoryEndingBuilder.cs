using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Menu "Last Light > Fin du jeu > Préparer la fin" : prepares the end of the game in Manor_GroundFloor.
    ///  - the EXIT door (Porte_Entree) waits for all the relics (ManorGoal), the office door is no longer locked;
    ///  - prefabs of the 4 dancing monsters (one African dance each);
    ///  - VictoryEnding with the sounds and materials (black room, confetti).
    /// </summary>
    public static class VictoryEndingBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Manor_GroundFloor.unity";
        private const string DanceDir = "Assets/_Project/Prefabs/Monsters/Dance";
        private const string AudioDir = "Assets/_Project/Audio/Ending";
        private const string ExitDoorName = "Porte_Entree";
        private const string OfficeDoorName = "Porte_Bureau";

        private static readonly (string folder, MonsterDance.Style style)[] Dancers =
        {
            ("Shadow", MonsterDance.Style.Logobi),
            ("Gollum", MonsterDance.Style.Ndombolo),
            ("Xenomorph", MonsterDance.Style.Azonto),
            ("Spider", MonsterDance.Style.GwaraGwara),
        };

        [MenuItem("Last Light/Fin du jeu/Préparer la fin")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new StringBuilder();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                EditorUtility.DisplayDialog("Fin du jeu", "ÉCHEC : scène introuvable : " + ScenePath, "OK");
                return;
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                EnsureFolder(DanceDir);

                // 1. dancing monsters -> prefabs
                var prefabs = new GameObject[Dancers.Length];
                for (int i = 0; i < Dancers.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Fin du jeu", "Danseur " + Dancers[i].folder, (float)i / (Dancers.Length + 2));
                    var go = MonsterTestSceneBuilder.BuildDancerFor(Dancers[i].folder, Dancers[i].style);
                    if (go == null) { report.AppendLine($"ÉCHEC danseur {Dancers[i].folder}"); continue; }
                    string path = $"{DanceDir}/Danseur_{Dancers[i].folder}.prefab";
                    prefabs[i] = PrefabUtility.SaveAsPrefabAsset(go, path);
                    Object.DestroyImmediate(go);
                    report.AppendLine($"OK danseur {Dancers[i].folder} : {Dancers[i].style}");
                }

                // 2. materials
                var black = MakeMaterial($"{DanceDir}/Fin_Noir.mat", "Universal Render Pipeline/Unlit", Color.black);
                var confetti = MakeMaterial($"{DanceDir}/Fin_Confettis.mat", "Universal Render Pipeline/Particles/Unlit", Color.white);
                if (confetti.HasProperty("_Cull")) confetti.SetFloat("_Cull", 0f); // paper seen from both sides
                EditorUtility.SetDirty(confetti);

                // 3. doors + ManorGoal
                var goal = Object.FindFirstObjectByType<ManorGoal>();
                if (goal == null) { report.AppendLine("ÉCHEC : pas de ManorGoal dans la scène."); return; }
                var doors = Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var exit = doors.FirstOrDefault(d => d.name == ExitDoorName);
                if (exit == null) { report.AppendLine($"ÉCHEC : porte {ExitDoorName} introuvable."); return; }
                SetRef(goal, "exitDoor", exit);
                SetString(exit, "sceneToLoad", "");
                SetBool(exit, "locked", true);
                report.AppendLine($"OK porte EXIT = {ExitDoorName} (attend toutes les reliques)");
                var office = doors.FirstOrDefault(d => d.name == OfficeDoorName);
                if (office != null)
                {
                    SetBool(office, "locked", false);
                    report.AppendLine($"OK {OfficeDoorName} n'est plus verrouillée");
                }

                // 4. VictoryEnding
                var ending = goal.GetComponent<VictoryEnding>();
                if (ending == null) ending = goal.gameObject.AddComponent<VictoryEnding>();
                var so = new SerializedObject(ending);
                var arr = so.FindProperty("dancers");
                var valid = prefabs.Where(p => p != null).ToArray();
                arr.arraySize = valid.Length;
                for (int i = 0; i < valid.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = valid[i];
                so.FindProperty("sinisterMusic").objectReferenceValue = Clip("Ending_Sinister", report);
                so.FindProperty("bamSound").objectReferenceValue = Clip("Ending_Bam", report);
                so.FindProperty("victoryMusic").objectReferenceValue = Clip("Ending_Victory", report);
                so.FindProperty("blackMaterial").objectReferenceValue = black;
                so.FindProperty("confettiMaterial").objectReferenceValue = confetti;
                so.ApplyModifiedPropertiesWithoutUndo();
                report.AppendLine("OK fin du jeu (VictoryEnding) sur " + goal.name);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Debug.Log("[Fin du jeu]\n" + report);
                EditorUtility.DisplayDialog("Fin du jeu", report.ToString(), "OK");
            }
        }

        private static AudioClip Clip(string name, StringBuilder report)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{name}.wav");
            if (c == null) report.AppendLine($"ÉCHEC son {name}.wav introuvable dans {AudioDir}");
            return c;
        }

        private static Material MakeMaterial(string path, string shader, Color color)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader) ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.shader = sh;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
