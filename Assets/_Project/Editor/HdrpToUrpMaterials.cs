using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Convertit en URP les matériaux d'un asset importé faits pour HDRP ou le Built-in (shader manquant => violet).
    /// Lit les propriétés sauvegardées du .mat (HDRP : _BaseColorMap, _MaskMap, _NormalMap... ; Built-in : _MainTex, _BumpMap...)
    /// et les recopie sur URP/Lit (ou URP/Unlit). Les shaders custom (Shader Graph HDRP) sont listés mais pas convertis.
    /// </summary>
    public static class HdrpToUrpMaterials
    {
        public const string Folder = "Assets/ThirdParty/FpsHorrorKit";

        [MenuItem("Last Light/Convertir matériaux FpsHorrorKit en URP")]
        public static void Run()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var sb = new StringBuilder(); int conv = 0, ok = 0, skipped = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                string sh = mat.shader != null ? mat.shader.name : "null";
                if (sh.StartsWith("Universal Render Pipeline/") || sh.StartsWith("Shader Graphs/") && mat.shader.isSupported) { ok++; continue; }

                var so = new SerializedObject(mat);
                Texture Tex(params string[] names) { foreach (var n in names) { var t = FindTex(so, n); if (t != null) return t; } return null; }
                Color? Col(params string[] names) { foreach (var n in names) { var c = FindCol(so, n); if (c.HasValue) return c; } return null; }
                float? Flt(params string[] names) { foreach (var n in names) { var f = FindFloat(so, n); if (f.HasValue) return f; } return null; }

                if (sh.StartsWith("Gazi Shaders/"))
                {
                    // Shader Graph du kit en HDTarget seulement : on garde couleur de base + normal map (le motif est perdu)
                    var bc = FindCol(so, "_Base_Color") ?? Color.gray; bc.a = 1;
                    var nm = FindTex(so, "_Normal_Map"); var til = FindCol(so, "_Tiling") ?? Color.white;
                    mat.shader = lit; mat.SetColor("_BaseColor", bc); mat.SetTexture("_BaseMap", null);
                    if (nm != null) { mat.SetTexture("_BumpMap", nm); mat.SetTextureScale("_BumpMap", new Vector2(til.r, til.g)); mat.EnableKeyword("_NORMALMAP"); }
                    mat.SetFloat("_Smoothness", 0.2f);
                    EditorUtility.SetDirty(mat); conv++; sb.AppendLine($"converti ({sh} -> URP/Lit, couleur seule) : {path}");
                    continue;
                }

                bool isHdrpUnlit = FindTex(so, "_UnlitColorMap") != null || (FindCol(so, "_UnlitColor").HasValue && !FindTex(so, "_BaseColorMap"));
                bool isParticle = sh.Contains("Particle");
                bool knownSource = sh.StartsWith("HDRP/") || sh.StartsWith("Standard") || sh.StartsWith("Legacy") || sh.StartsWith("Mobile") || sh.StartsWith("Particles")
                                   || sh.Contains("InternalErrorShader") || !mat.shader.isSupported;
                if (!knownSource) { skipped++; sb.AppendLine($"IGNORÉ ({sh}) : {path}"); continue; }

                var baseTex = Tex("_BaseColorMap", "_UnlitColorMap", "_MainTex", "_BaseMap");
                var baseCol = Col("_BaseColor", "_UnlitColor", "_Color") ?? Color.white;
                var normal = Tex("_NormalMap", "_BumpMap");
                var normalScale = Flt("_NormalScale", "_BumpScale") ?? 1f;
                var mask = Tex("_MaskMap");
                var metalTex = Tex("_MetallicGlossMap");
                var metal = Flt("_Metallic") ?? 0f;
                var smooth = Flt("_Smoothness", "_Glossiness") ?? 0.3f;
                var emisTex = Tex("_EmissiveColorMap", "_EmissionMap");
                var emisCol = Col("_EmissiveColor", "_EmissionColor");
                var cutoffOn = (Flt("_AlphaCutoffEnable") ?? 0f) > 0.5f || (Flt("_Mode") ?? 0f) == 1f;
                var cutoff = Flt("_AlphaCutoff", "_Cutoff") ?? 0.5f;
                var transparent = (Flt("_SurfaceType") ?? 0f) > 0.5f || (Flt("_Mode") ?? 0f) >= 2f;
                var tiling = TexScaleOffset(so, "_BaseColorMap") ?? TexScaleOffset(so, "_MainTex");

                mat.shader = isParticle ? particles : isHdrpUnlit ? unlit : lit;
                mat.SetTexture("_BaseMap", baseTex); mat.SetColor("_BaseColor", baseCol);
                if (tiling.HasValue) { mat.SetTextureScale("_BaseMap", new Vector2(tiling.Value.x, tiling.Value.y)); mat.SetTextureOffset("_BaseMap", new Vector2(tiling.Value.z, tiling.Value.w)); }
                if (mat.shader == lit)
                {
                    if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.SetFloat("_BumpScale", normalScale); mat.EnableKeyword("_NORMALMAP"); }
                    var mg = mask != null ? mask : metalTex;
                    if (mg != null) { mat.SetTexture("_MetallicGlossMap", mg); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                    if (mask != null) { mat.SetTexture("_OcclusionMap", mask); mat.EnableKeyword("_OCCLUSIONMAP"); } // AO = canal G, comme le MaskMap HDRP
                    mat.SetFloat("_Metallic", metal); mat.SetFloat("_Smoothness", smooth);
                    if (emisTex != null || (emisCol.HasValue && emisCol.Value.maxColorComponent > 0.01f))
                    {
                        var c = emisCol ?? Color.white;
                        if (sh.StartsWith("HDRP/") && c.maxColorComponent > 4f) c /= c.maxColorComponent / 2f; // HDRP en nits -> HDR raisonnable
                        mat.SetTexture("_EmissionMap", emisTex); mat.SetColor("_EmissionColor", c);
                        mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                }
                if (cutoffOn) { mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", cutoff); mat.EnableKeyword("_ALPHATEST_ON"); }
                if (transparent)
                {
                    mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
                    mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                }
                EditorUtility.SetDirty(mat); conv++;
                sb.AppendLine($"converti ({sh} -> {mat.shader.name}) : {path}");
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/conversion_urp.txt", $"Convertis {conv}, déjà URP {ok}, ignorés {skipped}\n" + sb);
            Debug.Log($"[URP] Convertis {conv}, déjà URP {ok}, ignorés {skipped} (Logs/conversion_urp.txt)");
        }

        static SerializedProperty Entry(SerializedObject so, string arr, string name)
        {
            var a = so.FindProperty("m_SavedProperties." + arr);
            if (a == null) return null;
            for (int i = 0; i < a.arraySize; i++) { var e = a.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("first").stringValue == name) return e.FindPropertyRelative("second"); }
            return null;
        }
        static Texture FindTex(SerializedObject so, string n) => Entry(so, "m_TexEnvs", n)?.FindPropertyRelative("m_Texture").objectReferenceValue as Texture;
        static Vector4? TexScaleOffset(SerializedObject so, string n)
        {
            var e = Entry(so, "m_TexEnvs", n); if (e == null) return null;
            var s = e.FindPropertyRelative("m_Scale").vector2Value; var o = e.FindPropertyRelative("m_Offset").vector2Value;
            return new Vector4(s.x, s.y, o.x, o.y);
        }
        static Color? FindCol(SerializedObject so, string n) { var e = Entry(so, "m_Colors", n); return e != null ? e.colorValue : (Color?)null; }
        static float? FindFloat(SerializedObject so, string n) { var e = Entry(so, "m_Floats", n); return e != null ? e.floatValue : (float?)null; }
    }
}
