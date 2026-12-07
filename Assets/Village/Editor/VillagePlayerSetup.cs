using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Ajoute le joueur VR (XR Origin du Starter Assets) dans la scène du village, sur la place centrale.
    /// En Play sur PC, le XR Device Simulator est ajouté automatiquement (réglage XRI) : ZQSD/WASD + souris.
    /// </summary>
    public static class VillagePlayerSetup
    {
        const string RigPath = "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";

        [MenuItem("Last Light/Village/Ajouter le joueur VR")]
        public static void AddPlayer()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ManoirAnalyse.ScenePath)
                scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();

            var existing = roots.FirstOrDefault(r => r.name.StartsWith("XR Origin"));

            // point d'apparition : sur la place centrale, à côté de la fontaine, regard vers elle
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            var place = all.First(t => t.name == "Place_Centrale");
            var fontaine = all.FirstOrDefault(t => t.name == "Emplacement_Fontaine");
            Vector3 centre = fontaine != null ? fontaine.position : place.position;
            float rayon = 2f;
            if (fontaine != null)
            {
                var rs = fontaine.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); centre = b.center; rayon = Mathf.Max(b.extents.x, b.extents.z) + 1.5f; }
            }
            Physics.SyncTransforms();
            Vector3 top = new Vector3(centre.x, centre.y + 30f, centre.z - rayon);
            Vector3 spawn = new Vector3(top.x, place.position.y, top.z);
            string ground = "AUCUN SOL (le joueur va tomber !)";
            foreach (var h in Physics.RaycastAll(top, Vector3.down, 60f).OrderBy(h => h.distance))
                if (fontaine == null || !h.transform.IsChildOf(fontaine)) { spawn = h.point; ground = h.collider.name; break; }

            var rig = existing != null ? existing : (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath), scene);
            Undo.RecordObject(rig.transform, "Spawn joueur VR");
            rig.transform.SetPositionAndRotation(spawn + Vector3.up * 0.05f, Quaternion.identity); // regarde vers +Z = la fontaine

            if (!roots.Any(r => r.GetComponentInChildren<XRInteractionManager>(true) != null))
                new GameObject("XR Interaction Manager", typeof(XRInteractionManager));

            // l'ancien « Joueur » non-VR (script VillagePlayer jamais importé) + sa Main Camera feraient doublon
            foreach (var old in roots.Where(r => r.name == "Joueur" || r.name == "Main Camera")) old.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = rig;
            Debug.Log($"[Village] Joueur VR ajouté sur la place @ {spawn:F1}, sol = {ground}. Ancien Joueur désactivé.");
        }

        /// <summary>
        /// Réactive l'ancien « Joueur » (CharacterController + caméra) avec le script DesktopPlayer, au même endroit que le XR Origin.
        /// Sans casque : jeu au clavier/souris ; avec casque : DesktopPlayer se coupe et le XR Origin prend le relais.
        /// </summary>
        [MenuItem("Last Light/Village/Joueur clavier-souris")]
        public static void AddDesktopPlayer()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ManoirAnalyse.ScenePath)
                scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var joueur = roots.FirstOrDefault(r => r.name == "Joueur");
            var rig = roots.FirstOrDefault(r => r.name.StartsWith("XR Origin"));
            if (joueur == null) { Debug.LogError("[Village] Objet « Joueur » introuvable."); return; }

            Undo.RegisterFullObjectHierarchyUndo(joueur, "Joueur clavier-souris");
            int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(joueur);
            var dp = joueur.GetComponent<DesktopPlayer>();
            if (dp == null) dp = joueur.AddComponent<DesktopPlayer>();
            var so = new SerializedObject(dp);
            var cam = joueur.GetComponentInChildren<Camera>(true);
            so.FindProperty("cameraTransform").objectReferenceValue = cam != null ? cam.transform : null;
            so.FindProperty("xrOrigin").objectReferenceValue = rig;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (rig != null) joueur.transform.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
            joueur.SetActive(true);
            if (cam != null) cam.gameObject.SetActive(true);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = joueur;
            Debug.Log($"[Village] Joueur clavier-souris prêt @ {joueur.transform.position:F1} (scripts manquants retirés : {removed}).");
        }
    }
}
