using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Village: the guided path is closed by invisible walls ("Chemin guidé (barrières)/Murs invisibles"), but the
    /// fences along them have holes: the player is blocked by nothing visible. This menu walks along every invisible
    /// wall and, wherever nothing visible stands on the line (fence, house, wall...), adds fence pieces
    /// (same fence as the existing ones). Can be run again: the added fences are removed and placed again.
    /// </summary>
    public static class VillageFenceFiller
    {
        private const string ScenePath = "Assets/_Project/Scenes/VillageAbandonne.unity";
        private const string FencePrefab = "Assets/ThirdParty/Flooded_Grounds/Prefabs/Buildings/Structures1/Struct_Fence2_Mid_A.prefab";
        private const string AddedName = "Clôtures ajoutées (trous)";
        private const float Step = 0.25f;      // sampling along the walls (m)
        private const float MinGap = 0.75f;    // smaller holes are left alone

        [MenuItem("Last Light/Village/Boucher les trous des barrières")]
        public static void Fill()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FencePrefab);
            if (prefab == null) { EditorUtility.DisplayDialog("Village", "ÉCHEC : clôture introuvable :\n" + FencePrefab, "OK"); return; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var report = new StringBuilder();

            var wallsRoot = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(t => t.name == "Murs invisibles");
            if (wallsRoot == null) { EditorUtility.DisplayDialog("Village", "ÉCHEC : objet « Murs invisibles » introuvable.", "OK"); return; }
            Transform path = wallsRoot.parent;

            // previous run: removed
            foreach (var old in path.GetComponentsInChildren<Transform>(true).Where(t => t != null && t.name == AddedName).ToArray())
                Object.DestroyImmediate(old.gameObject);
            var added = new GameObject(AddedName).transform;
            added.SetParent(path, false);

            // length of one fence piece (along its local X) and its centre
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var pb = Bounds(probe);
            Object.DestroyImmediate(probe);
            float pieceLen = Mathf.Max(0.5f, pb.size.x);
            Vector3 pieceCenter = new Vector3(pb.center.x, 0f, pb.center.z);
            report.AppendLine($"Clôture : {pieceLen:0.0} m par morceau");

            // what can hide a hole: every visible thing of the scene, except the ground and huge objects
            var blockers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)
                            && r.bounds.size.x < 60f && r.bounds.size.z < 60f
                            && !r.name.ToLower().Contains("grass") && !r.name.ToLower().Contains("herbe"))
                .Select(r => r.bounds).ToList();

            var invisible = new HashSet<Collider>(wallsRoot.GetComponentsInChildren<Collider>(true));
            int pieces = 0, holes = 0;
            foreach (var box in wallsRoot.GetComponentsInChildren<BoxCollider>(true))
            {
                // the wall's long axis, on the ground
                Transform t = box.transform;
                Vector3 size = Vector3.Scale(box.size, t.lossyScale);
                bool alongZ = Mathf.Abs(size.z) >= Mathf.Abs(size.x);
                Vector3 axis = (alongZ ? t.forward : t.right); axis.y = 0f; axis.Normalize();
                float len = alongZ ? Mathf.Abs(size.z) : Mathf.Abs(size.x);
                Vector3 c = t.TransformPoint(box.center);
                Vector3 a = c - axis * len / 2f;

                // free samples (nothing visible on the line)
                int n = Mathf.Max(1, Mathf.RoundToInt(len / Step));
                var free = new bool[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = a + axis * (len * i / n);
                    float g = Ground(p, invisible);
                    var probeBox = new Bounds(new Vector3(p.x, g + 0.9f, p.z), new Vector3(0.7f, 1.0f, 0.7f));
                    free[i] = !blockers.Any(b => b.Intersects(probeBox) && b.max.y > g + 0.5f);
                }

                // holes → fence pieces
                int start = -1;
                for (int i = 0; i <= n + 1; i++)
                {
                    bool f = i <= n && free[i];
                    if (f && start < 0) start = i;
                    if (!f && start >= 0)
                    {
                        float s0 = len * start / n, s1 = len * (i - 1) / n;
                        if (s1 - s0 >= MinGap)
                        {
                            holes++;
                            pieces += PlaceRun(prefab, added, a, axis, s0, s1, pieceLen, pieceCenter, invisible);
                        }
                        start = -1;
                    }
                }
                report.AppendLine($"{box.name} ({len:0} m) : vérifié");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.Insert(0, $"OK : {holes} trou(s) bouché(s) avec {pieces} morceau(x) de clôture.\n");
            Debug.Log("[Village] " + report);
            EditorUtility.DisplayDialog("Village : barrières", report.ToString(), "OK");
        }

        private static int PlaceRun(GameObject prefab, Transform parent, Vector3 a, Vector3 axis, float s0, float s1,
                                    float pieceLen, Vector3 pieceCenter, HashSet<Collider> invisible)
        {
            // pieces end to end, slightly overlapping the visible things at both ends
            float runLen = s1 - s0 + 0.4f;
            int count = Mathf.Max(1, Mathf.CeilToInt(runLen / pieceLen - 0.15f));
            float used = count * pieceLen;
            float first = (s0 + s1) / 2f - used / 2f + pieceLen / 2f;
            var rot = Quaternion.LookRotation(Vector3.Cross(axis, Vector3.up)); // local X along the wall
            for (int k = 0; k < count; k++)
            {
                Vector3 mid = a + axis * (first + k * pieceLen);
                float g = Ground(mid, invisible);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.name = "Clôture_trou";
                go.transform.SetPositionAndRotation(new Vector3(mid.x, g, mid.z) - rot * pieceCenter, rot);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            return count;
        }

        /// <summary>Height of the ground under p (ignores the invisible walls and the fences).</summary>
        private static float Ground(Vector3 p, HashSet<Collider> invisible)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 20f, p.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (invisible.Contains(h.collider)) continue;
                if (h.collider.name.Contains("Fence") || h.collider.name.Contains("Clôture")) continue;
                if (h.collider.bounds.size.y > 1.5f && h.collider.bounds.size.x < 60f && h.collider.bounds.size.z < 60f) continue; // walls, houses: not the ground
                if (h.point.y > best) best = h.point.y;
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        private static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
