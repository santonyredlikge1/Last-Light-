using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>Habillage de la villa d'origine (Pref_Villa1_B) avec FpsHorrorKit. Analyse = lecture seule + captures dans Logs/.</summary>
    public static partial class VillaDeco
    {
        static Transform FindVilla(UnityEngine.SceneManagement.Scene s) =>
            s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Pref_Villa1_B");

        [MenuItem("Last Light/Villa/Analyse + captures")]
        public static void Analyse()
        {
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var villa = FindVilla(scene);
            var sb = new StringBuilder();
            sb.AppendLine($"villa pos {villa.position:F2} rotY {villa.eulerAngles.y:F0}");
            foreach (Transform c in villa)
            {
                var rs = c.GetComponentsInChildren<Renderer>(true);
                string b = "-";
                if (rs.Length > 0)
                {
                    var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    Vector3 mn = villa.InverseTransformPoint(bb.min), mx = villa.InverseTransformPoint(bb.max);
                    b = $"{Vector3.Min(mn, mx):F2}..{Vector3.Max(mn, mx):F2}";
                }
                sb.AppendLine($"{c.name}\tpos={c.localPosition:F2}\trotY={c.localEulerAngles.y:F0}\tbounds(local)={b}\tcol={c.GetComponentsInChildren<Collider>(true).Length}");
            }
            // prefabs du kit : taille
            sb.AppendLine("\n=== Kit prefabs (taille des bounds)");
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ThirdParty/FpsHorrorKit/Prefabs" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var rs = go.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) { sb.AppendLine($"{p}\t(no renderer)"); continue; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                var bb = inst.GetComponentsInChildren<Renderer>(true)[0].bounds; foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) bb.Encapsulate(r.bounds);
                var scripts = inst.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null).Select(m => m.GetType().Name).Distinct();
                sb.AppendLine($"{p}\tsize={bb.size:F2}\tcenter={bb.center:F2}\tlights={inst.GetComponentsInChildren<Light>(true).Length}\tscripts={string.Join(",", scripts)}");
                Object.DestroyImmediate(inst);
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/villa_pieces.txt", sb.ToString());

            // captures : plans coupés par niveau + vues
            var cam = TmpCam(out var lightGo);
            var all = villa.GetComponentsInChildren<Renderer>(true);
            var sol = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Sol");
            foreach (var cut in new[] { 2.5f, 6.5f, 10.5f, 14.5f })
            {
                foreach (var r in all) r.enabled = villa.InverseTransformPoint(r.bounds.center).y < cut && r.bounds.size.y < 30f && LocalMinY(villa, r) < cut - 1f;
                cam.orthographic = true; cam.orthographicSize = 22f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 200f;
                cam.transform.position = villa.TransformPoint(14, 60, 6); cam.transform.rotation = villa.rotation * Quaternion.Euler(90, 0, 0);
                Shot(cam, $"Logs/villa_plan_{cut:F1}.png", 1600, 1600);
            }
            foreach (var r in all) r.enabled = true;
            cam.orthographic = false; cam.fieldOfView = 60; cam.farClipPlane = 400;
            cam.transform.position = villa.TransformPoint(14, 12, 45); cam.transform.LookAt(villa.TransformPoint(14, 4, 6));
            Shot(cam, "Logs/villa_ext.png", 1280, 800);
            Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(lightGo);
            Debug.Log("[Villa] Analyse : Logs/villa_pieces.txt + captures");
        }

        static float LocalMinY(Transform villa, Renderer r) => Mathf.Min(villa.InverseTransformPoint(r.bounds.min).y, villa.InverseTransformPoint(r.bounds.max).y);

        public static Camera TmpCam(out GameObject lightGo)
        {
            lightGo = new GameObject("TmpLight"); var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Directional; lt.intensity = 1.5f; lightGo.transform.rotation = Quaternion.Euler(55, 30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.6f); RenderSettings.fog = false;
            var cam = new GameObject("TmpCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
            return cam;
        }

        public static void Shot(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
    }
}
