using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>Captures de contrôle du manoir (plans coupés à 2 m au-dessus de chaque niveau + vues extérieures) dans Logs/manoir_*.png.</summary>
    public static class ManoirCaptures
    {
        [MenuItem("Last Light/Manoir/Captures de contrôle")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var man = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Manoir");
            var lightGo = new GameObject("TmpLight"); var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Directional; lt.intensity = 1.6f; lightGo.transform.rotation = Quaternion.Euler(55, 30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f);
            RenderSettings.fog = false;
            var camGo = new GameObject("TmpCam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
            Directory.CreateDirectory("Logs");

            // plans : on masque les niveaux supérieurs, les plafonds, la toiture et le sol du village
            string[] order = { "SousSol", "RDC", "Etage1", "Etage2", "Grenier" };
            var sol = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Sol");
            var toit = man.Find("Exterieur");
            for (int i = 0; i < order.Length; i++)
            {
                for (int j = 0; j < order.Length; j++) man.Find(order[j]).gameObject.SetActive(j <= i);
                foreach (var t in man.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Plafond" || t.name == "Charpente")) t.gameObject.SetActive(false);
                toit.gameObject.SetActive(false); if (sol != null) sol.SetActive(i > 0);
                cam.orthographic = true; cam.orthographicSize = 11.5f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 60f;
                camGo.transform.position = man.TransformPoint(15f, 30f, 10f);
                camGo.transform.rotation = man.rotation * Quaternion.Euler(90, 0, 0);
                Shot(cam, $"Logs/manoir_plan_{order[i]}.png", 1500, 1000);
            }
            foreach (var t in man.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            if (sol != null) sol.SetActive(true);
            cam.orthographic = false; cam.fieldOfView = 55; cam.nearClipPlane = 0.1f; cam.farClipPlane = 300f;
            foreach (var (name, pos, look) in new[] {
                ("ext_avant", new Vector3(32f, 10f, 48f), new Vector3(15f, 5f, 10f)),
                ("ext_arriere", new Vector3(-6f, 9f, -22f), new Vector3(15f, 3f, 5f)),
                ("int_hall", new Vector3(15f, 2.4f, 19.2f), new Vector3(15f, 3.5f, 9f)),
                ("int_grenier", new Vector3(2f, 13.0f, 10f), new Vector3(20f, 12.5f, 10f)),
                ("int_galerie", new Vector3(11.8f, 6.2f, 19f), new Vector3(16f, 3f, 10f)) })
            {
                camGo.transform.position = man.TransformPoint(pos);
                camGo.transform.rotation = Quaternion.LookRotation(man.TransformPoint(look) - man.TransformPoint(pos));
                Shot(cam, $"Logs/manoir_{name}.png", 1280, 800);
            }
            Debug.Log("[Manoir] Captures écrites dans Logs/");
        }

        static void Shot(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }
    }
}
