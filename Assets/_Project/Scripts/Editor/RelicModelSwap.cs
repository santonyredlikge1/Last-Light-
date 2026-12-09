using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LastLight.EditorTools
{
    /// <summary>
    /// Replaces the relic model (the carved wooden elephant) by the team's Blender artifact
    /// (Models/Relique/3D blender object/Artéfact.fbx) inside Prefabs/Interactables/Relic.prefab.
    /// The new model gets the same size and position as the old one (fitted to the old
    /// collider box), the rune faces get glowing URP materials, and the red Glow light is kept.
    /// Every relic placed in the floors is an instance of this prefab, so all of them change.
    /// </summary>
    public static class RelicModelSwap
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Interactables/Relic.prefab";
        private const string ModelDir = "Assets/_Project/Models/Relique/3D blender object";
        private const string FbxPath = ModelDir + "/Artéfact.fbx";
        private const string MatDir = "Assets/_Project/Models/Relique/Materials";
        private const string NewChildName = "Artefact";

        // golden glow of the runes (multiplied by the rune texture)
        private static readonly Color RuneEmission = new Color(1f, 0.72f, 0.32f) * 0.55f;

        [MenuItem("Last Light/Reliques/Remplacer l'éléphant par l'artefact")]
        public static void Swap()
        {
            var report = new StringBuilder();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null)
            {
                EditorUtility.DisplayDialog("Reliques", "ÉCHEC : modèle introuvable :\n" + FbxPath, "OK");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform model = root.transform.Find("Model");
                var box = root.GetComponent<BoxCollider>();
                if (model == null || box == null)
                {
                    EditorUtility.DisplayDialog("Reliques", "ÉCHEC : 'Model' ou BoxCollider absent du prefab Relic.", "OK");
                    return;
                }

                // Target = the old model's box (the collider was fitted to the elephant).
                Vector3 targetCenter = box.center;
                float targetSize = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z));
                Bounds old = LocalBounds(root.transform, model);
                if (old.size.sqrMagnitude > 0f && model.Find(NewChildName) == null)
                {
                    targetCenter = old.center;
                    targetSize = Mathf.Max(old.size.x, Mathf.Max(old.size.y, old.size.z));
                }
                report.AppendLine($"Ancien modèle : {targetSize:0.00} m, centre {targetCenter}");

                // Remove the old model (elephant or a previous artifact).
                for (int i = model.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(model.GetChild(i).gameObject);
                model.localPosition = Vector3.zero;
                model.localRotation = Quaternion.identity;
                model.localScale = Vector3.one;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, model);
                inst.name = NewChildName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

                // Scale to the old size, then centre on the old centre.
                Bounds b = LocalBounds(root.transform, inst.transform);
                float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (size < 1e-5f)
                {
                    EditorUtility.DisplayDialog("Reliques", "ÉCHEC : le modèle n'a pas de maillage.", "OK");
                    return;
                }
                inst.transform.localScale = Vector3.one * (targetSize / size);
                b = LocalBounds(root.transform, inst.transform);
                inst.transform.localPosition += targetCenter - b.center;
                b = LocalBounds(root.transform, inst.transform);
                report.AppendLine($"Artefact : {size:0.00} m dans le fichier → échelle ×{targetSize / size:0.000}");

                // Materials: FaceNN → rune_NN.png, golden emission.
                int faces = 0, others = 0;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string n = mats[i] != null ? mats[i].name : "";
                        var m = Regex.Match(n, @"Face\s*0*(\d+)");
                        if (m.Success)
                        {
                            var mat = RuneMaterial(int.Parse(m.Groups[1].Value));
                            if (mat != null) { mats[i] = mat; faces++; }
                        }
                        else
                        {
                            mats[i] = OtherMaterial(mats[i], n);
                            others++;
                        }
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                report.AppendLine($"Matériaux : {faces} faces à runes (lumineuses), {others} autre(s)");

                // Collider and glow follow the new model.
                box.center = b.center;
                box.size = b.size;
                Transform glow = root.transform.Find("Glow");
                if (glow != null)
                {
                    glow.localPosition = new Vector3(b.center.x, b.max.y + 0.03f, b.center.z);
                    report.AppendLine("Lumière Glow gardée (rouge), au-dessus de l'artefact");
                }
                else report.AppendLine("ATTENTION : lumière Glow absente");

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report.AppendLine($"OK : taille {b.size.x:0.00} × {b.size.y:0.00} × {b.size.z:0.00} m");
                report.AppendLine("Toutes les reliques des étages utilisent maintenant l'artefact.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Reliques] " + report);
            EditorUtility.DisplayDialog("Reliques", report.ToString(), "OK");
        }

        private static Bounds LocalBounds(Transform space, Transform under)
        {
            bool any = false;
            var bb = new Bounds();
            Matrix4x4 toSpace = space.worldToLocalMatrix;
            foreach (var mf in under.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toSpace * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3(
                        (i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; }
                    else bb.Encapsulate(p);
                }
            }
            foreach (var smr in under.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Bounds wb = smr.bounds;
                Vector3 p = toSpace.MultiplyPoint3x4(wb.center);
                if (!any) { bb = new Bounds(p, wb.size); any = true; }
                else bb.Encapsulate(new Bounds(p, wb.size));
            }
            return bb;
        }

        private static Shader Lit()
        {
            return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private static void EnsureDir()
        {
            if (!AssetDatabase.IsValidFolder(MatDir))
                AssetDatabase.CreateFolder("Assets/_Project/Models/Relique", "Materials");
        }

        private static Material RuneMaterial(int index)
        {
            string tex = $"{ModelDir}/rune_{index:00}.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            if (t == null) return null;
            EnsureDir();
            string path = $"{MatDir}/Relique_Rune{index:00}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = mat == null;
            if (create) mat = new Material(Lit());
            else mat.shader = Lit();
            mat.SetTexture("_BaseMap", t);
            mat.SetTexture("_MainTex", t);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetFloat("_Metallic", 0.2f);
            mat.SetTexture("_EmissionMap", t);
            mat.SetColor("_EmissionColor", RuneEmission);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (create) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        // Non-rune parts (the small orbiting spheres): keep their colour, URP Lit, faint glow.
        private static Material OtherMaterial(Material src, string name)
        {
            EnsureDir();
            string safe = Regex.Replace(string.IsNullOrEmpty(name) ? "Autre" : name, @"[^A-Za-z0-9_]", "_");
            string path = $"{MatDir}/Relique_{safe}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = mat == null;
            if (create) mat = new Material(Lit());
            else mat.shader = Lit();
            Color col = new Color(0.85f, 0.65f, 0.3f);
            Texture tex = null;
            if (src != null)
            {
                if (src.HasProperty("_BaseColor")) col = src.GetColor("_BaseColor");
                else if (src.HasProperty("_Color")) col = src.GetColor("_Color");
                if (src.HasProperty("_BaseMap")) tex = src.GetTexture("_BaseMap");
                else if (src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
            }
            col.a = 1f;
            mat.SetColor("_BaseColor", col);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Smoothness", 0.5f);
            mat.SetColor("_EmissionColor", col * 0.35f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (create) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
