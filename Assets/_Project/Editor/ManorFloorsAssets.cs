using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Matériaux (textures procédurales faites maison, tuilables) et meubles simples (primitives) pour les étages du manoir.
    /// Les meubles simples sont PROVISOIRES : ils comblent ce qui manque dans les packs (baignoire, lavabo, WC, lits d'enfant…).
    /// </summary>
    public static partial class ManorFloors
    {
        static Material matPapier, matLambris, matParquet, matPlafond;
        static Material matNoir, matMarche, matBoisSombre, matRampe;
        static Material matPapierRose, matPapierBleu, matPapierVert, matCarrelage, matCarrelageSol;
        static Material matBeton, matBrique, matPlanches, matPoutre, matPlafondCave;
        static Material matEmail, matMetal, matCuivre, matLaiton, matTissu, matMatelas, matCouvRose, matCouvBleu, matBoisClair, matPeintRouge, matMiroir, matVerreBouteille, matAmpoule, matBraise;

        static void MakeMaterials()
        {
            Directory.CreateDirectory(MatDir);
            matPapier = AssetDatabase.LoadAssetAtPath<Material>(ManoirMat + "M_Manoir_PapierPeint.mat");
            matLambris = AssetDatabase.LoadAssetAtPath<Material>(ManoirMat + "M_Manoir_Lambris.mat");
            matParquet = AssetDatabase.LoadAssetAtPath<Material>(ManoirMat + "M_Manoir_Parquet.mat");
            matPlafond = AssetDatabase.LoadAssetAtPath<Material>(ManoirMat + "M_Manoir_Plafond.mat");

            matNoir = Unlit("M_Etage_Noir", Color.black);
            matMarche = Lit("M_Etage_Marche", matParquet.GetTexture("_BaseMap") as Texture2D, new Color(0.8f, 0.72f, 0.66f), 0.4f);
            matBoisSombre = Lit("M_Etage_BoisSombre", matLambris.GetTexture("_BaseMap") as Texture2D, new Color(0.85f, 0.8f, 0.78f), 0.3f);
            matRampe = Lit("M_Etage_Rampe", null, new Color(0.16f, 0.09f, 0.05f), 0.55f);

            matPapierRose = Lit("M_Etage_PapierRose", Tex("T_PapierRose", PapierRose), Color.white, 0.12f);
            matPapierBleu = Lit("M_Etage_PapierBleu", Tex("T_PapierBleu", PapierBleu), Color.white, 0.12f);
            matPapierVert = Lit("M_Etage_PapierVert", Tex("T_PapierVert", PapierVert), Color.white, 0.12f);
            matCarrelage = Lit("M_Etage_Carrelage", Tex("T_Carrelage", Carrelage), Color.white, 0.55f);
            matCarrelageSol = Lit("M_Etage_CarrelageSol", Tex("T_CarrelageSol", CarrelageSol), Color.white, 0.45f);
            matBeton = Lit("M_Etage_Beton", Tex("T_Beton", Beton), Color.white, 0.15f);
            matBrique = Lit("M_Etage_Brique", Tex("T_Brique", Brique), Color.white, 0.1f);
            matPlanches = Lit("M_Etage_Planches", Tex("T_Planches", Planches), Color.white, 0.1f);
            matPoutre = Lit("M_Etage_Poutre", Tex("T_Poutre", Poutre), Color.white, 0.15f);
            matPlafondCave = Lit("M_Etage_PlafondCave", Tex("T_Planches", Planches), new Color(0.6f, 0.58f, 0.55f), 0.05f);

            matEmail = Lit("M_Etage_Email", null, new Color(0.78f, 0.77f, 0.72f), 0.75f);
            matMetal = Lit("M_Etage_MetalRouille", null, new Color(0.22f, 0.2f, 0.18f), 0.3f, 0.7f);
            matCuivre = Lit("M_Etage_Cuivre", null, new Color(0.45f, 0.26f, 0.15f), 0.45f, 0.9f);
            matLaiton = Lit("M_Etage_Laiton", null, new Color(0.6f, 0.46f, 0.22f), 0.6f, 0.9f);
            matTissu = Lit("M_Etage_DrapBlanc", null, new Color(0.62f, 0.6f, 0.55f), 0.05f);
            matMatelas = Lit("M_Etage_Matelas", null, new Color(0.6f, 0.57f, 0.5f), 0.05f);
            matCouvRose = Lit("M_Etage_CouvertureRose", null, new Color(0.55f, 0.3f, 0.34f), 0.05f);
            matCouvBleu = Lit("M_Etage_CouvertureBleue", null, new Color(0.2f, 0.27f, 0.42f), 0.05f);
            matBoisClair = Lit("M_Etage_BoisClair", matParquet.GetTexture("_BaseMap") as Texture2D, new Color(1.3f, 1.2f, 1.1f), 0.3f);
            matPeintRouge = Lit("M_Etage_PeintureRouge", null, new Color(0.45f, 0.1f, 0.08f), 0.35f);
            matMiroir = Lit("M_Etage_Miroir", null, new Color(0.35f, 0.37f, 0.38f), 0.95f, 1f);
            matVerreBouteille = Lit("M_Etage_VerreBouteille", null, new Color(0.05f, 0.14f, 0.07f), 0.85f);
            matAmpoule = Lit("M_Etage_Ampoule", null, new Color(1f, 0.85f, 0.6f), 0.6f);
            matAmpoule.EnableKeyword("_EMISSION"); matAmpoule.SetColor("_EmissionColor", new Color(1.6f, 1.1f, 0.6f)); EditorUtility.SetDirty(matAmpoule);
            matBraise = Lit("M_Etage_Braise", null, new Color(0.3f, 0.08f, 0.02f), 0.3f);
            matBraise.EnableKeyword("_EMISSION"); matBraise.SetColor("_EmissionColor", new Color(1.4f, 0.35f, 0.05f)); EditorUtility.SetDirty(matBraise);
        }

        static Material Lit(string name, Texture2D tex, Color col, float smooth, float metal = 0f)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color col)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", col); m.SetFloat("_Cull", 0f); // visible des deux côtés
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ textures procédurales
        delegate Color Pixel(float u, float v);

        static Texture2D Tex(string name, Pixel f, int size = 512)
        {
            string path = $"{MatDir}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing; // déjà générée
            var t = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = f((float)x / size, (float)y / size);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 512; imp.mipmapEnabled = true; imp.anisoLevel = 4;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y, int seed) { float h = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int W(int i) => ((i % period) + period) % period;
            float a = Hash(W(x0), W(y0), seed), b = Hash(W(x0 + 1), W(y0), seed), c = Hash(W(x0), W(y0 + 1), seed), d = Hash(W(x0 + 1), W(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float u, float v, int period, int seed) { float s = 0, a = 0.5f; for (int o = 0; o < 4; o++) { s += a * Noise(u, v, period << o, seed + o); a *= 0.5f; } return s / 0.9375f; }
        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }
        static float Frac(float x) => x - Mathf.Floor(x);

        static Color Crasse(Color c, float u, float v, int seed)
        {
            float sale = Fbm(u, v, 4, seed);
            float coulure = Smooth(0.55f, 0.8f, Noise(u, v * 0.15f, 16, seed + 7)) * (1 - v) * 0.5f;
            return c * (0.7f + 0.45f * sale) * (1 - coulure);
        }

        static Color PapierRose(float u, float v)
        {
            // rose passé à rayures claires et petites fleurs (chambre de fille)
            Color fond = new Color(0.50f, 0.34f, 0.35f), raie = new Color(0.60f, 0.47f, 0.45f), fleur = new Color(0.42f, 0.2f, 0.24f), coeur = new Color(0.62f, 0.55f, 0.36f);
            float s = Frac(u * 8f);
            Color c = Color.Lerp(fond, raie, Smooth(0.2f, 0.17f, Mathf.Abs(s - 0.5f)) * 0.7f);
            float fu = Frac(u * 8f + 0.5f) - 0.5f, fv = Frac(v * 6f + (Mathf.FloorToInt(u * 8f + 0.5f) % 2) * 0.5f) - 0.5f;
            float r = Mathf.Sqrt(fu * fu + fv * fv), ang = Mathf.Atan2(fv, fu);
            c = Color.Lerp(c, fleur, Smooth(0.10f, 0.08f, r - 0.035f * Mathf.Cos(ang * 5f)) * 0.85f);
            c = Color.Lerp(c, coeur, Smooth(0.03f, 0.02f, r));
            return Crasse(c, u, v, 31);
        }

        static Color PapierBleu(float u, float v)
        {
            // bleu nuit passé, petites étoiles jaunies (chambre de garçon)
            Color fond = new Color(0.20f, 0.26f, 0.36f), etoile = new Color(0.62f, 0.56f, 0.36f);
            float cu = Frac(u * 6f + (Mathf.FloorToInt(v * 6f) % 2) * 0.5f) - 0.5f, cv = Frac(v * 6f) - 0.5f;
            float ax = Mathf.Abs(cu), ay = Mathf.Abs(cv);
            float star = Smooth(0.022f, 0.01f, ax * ay * 4f + Mathf.Max(ax, ay) * 0.08f) * Smooth(0.14f, 0.12f, Mathf.Max(ax, ay));
            float fine = Smooth(0.03f, 0.0f, Mathf.Abs(Frac(v * 24f) - 0.5f) - 0.46f) * 0.08f;
            Color c = Color.Lerp(fond, etoile, Mathf.Clamp01(star)) + new Color(fine, fine, fine);
            return Crasse(c, u, v, 41);
        }

        static Color PapierVert(float u, float v)
        {
            // vert-de-gris à losanges (salle de jeux, boudoir)
            Color fond = new Color(0.22f, 0.30f, 0.24f), motif = new Color(0.40f, 0.42f, 0.30f);
            float cu = Frac(u * 5f) - 0.5f, cv = Frac(v * 4f) - 0.5f;
            float d = Mathf.Abs(cu) + Mathf.Abs(cv);
            float m = Smooth(0.42f, 0.40f, d) - Smooth(0.36f, 0.34f, d);
            float dot = Smooth(0.06f, 0.04f, Mathf.Sqrt(cu * cu + cv * cv));
            return Crasse(Color.Lerp(fond, motif, Mathf.Clamp01(m + dot) * 0.8f), u, v, 51);
        }

        static Color Carrelage(float u, float v)
        {
            // faïence blanc cassé 8 x 8, joints sales, éclats
            float gu = Frac(u * 8f), gv = Frac(v * 8f); int ix = Mathf.FloorToInt(u * 8f), iy = Mathf.FloorToInt(v * 8f);
            float joint = Smooth(0.05f, 0.025f, Mathf.Min(Mathf.Min(gu, 1 - gu), Mathf.Min(gv, 1 - gv)));
            Color tile = new Color(0.78f, 0.80f, 0.74f) * (0.9f + 0.12f * Hash(ix, iy, 61));
            float tache = Smooth(0.55f, 0.75f, Fbm(u, v, 4, 62));
            tile = Color.Lerp(tile, new Color(0.45f, 0.42f, 0.30f), tache * 0.5f);
            return Color.Lerp(tile, new Color(0.22f, 0.21f, 0.17f), joint);
        }

        static Color CarrelageSol(float u, float v)
        {
            // damier noir et blanc usé
            int ix = Mathf.FloorToInt(u * 8f), iy = Mathf.FloorToInt(v * 8f);
            float gu = Frac(u * 8f), gv = Frac(v * 8f);
            Color c = ((ix + iy) & 1) == 0 ? new Color(0.72f, 0.70f, 0.64f) : new Color(0.09f, 0.09f, 0.09f);
            c *= 0.9f + 0.15f * Hash(ix, iy, 71);
            float joint = Smooth(0.03f, 0.012f, Mathf.Min(Mathf.Min(gu, 1 - gu), Mathf.Min(gv, 1 - gv)));
            c = Color.Lerp(c, new Color(0.18f, 0.17f, 0.15f), joint);
            return c * (0.75f + 0.35f * Fbm(u, v, 4, 72));
        }

        static Color Beton(float u, float v)
        {
            float n = Fbm(u, v, 8, 81), tache = Smooth(0.55f, 0.75f, Fbm(u, v, 3, 82));
            float fissure = Smooth(0.015f, 0.0f, Mathf.Abs(Noise(u, v, 6, 83) - 0.5f)) * 0.6f;
            Color c = new Color(0.40f, 0.39f, 0.36f) * (0.75f + 0.4f * n);
            c = Color.Lerp(c, new Color(0.18f, 0.17f, 0.14f), tache * 0.55f);
            return c * (1 - fissure);
        }

        static Color Brique(float u, float v)
        {
            const int rows = 10;
            int row = Mathf.FloorToInt(v * rows); float rv = Frac(v * rows);
            float bu = u * 4f + (row % 2) * 0.5f; int col = Mathf.FloorToInt(bu); float cu = Frac(bu);
            float mortier = Mathf.Max(Smooth(0.12f, 0.06f, Mathf.Min(rv, 1 - rv)), Smooth(0.05f, 0.025f, Mathf.Min(cu, 1 - cu)));
            Color b = new Color(0.36f, 0.18f, 0.12f) * (0.75f + 0.45f * Hash(col, row, 91));
            b *= 0.85f + 0.3f * Fbm(u, v, 16, 92);
            Color c = Color.Lerp(b, new Color(0.38f, 0.36f, 0.32f), mortier);
            float salpetre = Smooth(0.6f, 0.8f, Fbm(u, v, 4, 93)) * (1 - v);
            return Color.Lerp(c, new Color(0.55f, 0.55f, 0.5f), salpetre * 0.45f);
        }

        static Color Planches(float u, float v)
        {
            // planches brutes grisées (grenier)
            const int rows = 6;
            int row = Mathf.FloorToInt(v * rows); float rv = Frac(v * rows);
            Color bois = new Color(0.33f, 0.27f, 0.20f) * (0.75f + 0.45f * Hash(row, 0, 101));
            float grain = Noise(u * 0.7f + row * 0.2f, v * 4f, 64, 102) * 0.6f + Fbm(u, v, 16, 103) * 0.4f;
            float fente = Smooth(0.05f, 0.0f, Mathf.Min(rv, 1 - rv));
            float noeud = Smooth(0.05f, 0.02f, Mathf.Abs(Noise(u, v, 8, 104) - 0.8f));
            return bois * (0.65f + 0.55f * grain) * (1 - 0.75f * fente) * (1 - 0.3f * noeud);
        }

        static Color Poutre(float u, float v)
        {
            Color bois = new Color(0.20f, 0.13f, 0.08f);
            float grain = Noise(u * 0.3f, v * 10f, 64, 111) * 0.6f + Fbm(u, v, 8, 112) * 0.4f;
            float fente = Smooth(0.01f, 0.0f, Mathf.Abs(Noise(u * 0.2f, v * 3f, 32, 113) - 0.5f)) * 0.7f;
            return bois * (0.7f + 0.6f * grain) * (1 - fente);
        }

        // ------------------------------------------------------------------ meubles simples (PROVISOIRES), faits de primitives
        static GameObject cur;
        static void P(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3 euler = default, string n = null)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n ?? t.ToString();
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(cur.transform, false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
        static void BX(float x0, float y0, float z0, float x1, float y1, float z1, Material m) =>
            P(PrimitiveType.Cube, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, y1 - y0, z1 - z0), m);

        static void SavePrefab(string name)
        {
            var b = BoundsOf(cur);
            var bc = cur.AddComponent<BoxCollider>();
            bc.center = b.center - cur.transform.position; bc.size = b.size;
            foreach (var t in cur.GetComponentsInChildren<Transform>()) SetStatic(t.gameObject);
            PrefabUtility.SaveAsPrefabAsset(cur, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(cur);
        }

        /// <summary>Crée (ou recrée) les meubles simples. Origine au sol, face avant vers +z, dos vers -z.</summary>
        [MenuItem("Last Light/Manoir étages/0. Recréer les meubles simples")]
        public static void MakePrefabs()
        {
            if (matEmail == null) MakeMaterials();
            Directory.CreateDirectory(PrefabDir);

            // Baignoire sur pieds : longueur en x (1,65 m), profondeur 0,75 m
            cur = new GameObject("Baignoire");
            BX(-0.82f, 0.16f, -0.37f, 0.82f, 0.62f, 0.37f, matEmail);
            BX(-0.86f, 0.60f, -0.40f, 0.86f, 0.66f, 0.40f, matEmail);                 // rebord
            BX(-0.74f, 0.40f, -0.29f, 0.74f, 0.661f, 0.29f, matMetal);                 // fond (eau croupie)
            foreach (var x in new[] { -0.7f, 0.7f }) foreach (var z in new[] { -0.28f, 0.28f })
                    P(PrimitiveType.Sphere, new Vector3(x, 0.08f, z), new Vector3(0.12f, 0.16f, 0.12f), matLaiton);
            P(PrimitiveType.Cylinder, new Vector3(-0.8f, 0.78f, 0), new Vector3(0.04f, 0.12f, 0.04f), matLaiton);
            P(PrimitiveType.Cylinder, new Vector3(-0.74f, 0.88f, 0), new Vector3(0.03f, 0.06f, 0.03f), matLaiton, new Vector3(0, 0, 90));
            SavePrefab("Baignoire");

            // Lavabo sur colonne + miroir (dos contre le mur)
            cur = new GameObject("Lavabo");
            P(PrimitiveType.Cylinder, new Vector3(0, 0.36f, -0.06f), new Vector3(0.16f, 0.36f, 0.16f), matEmail);
            BX(-0.28f, 0.72f, -0.2f, 0.28f, 0.86f, 0.2f, matEmail);
            BX(-0.22f, 0.80f, -0.14f, 0.22f, 0.861f, 0.15f, matMetal);
            P(PrimitiveType.Cylinder, new Vector3(0, 0.93f, -0.16f), new Vector3(0.03f, 0.07f, 0.03f), matLaiton);
            BX(-0.27f, 1.15f, -0.21f, 0.27f, 1.85f, -0.18f, matRampe);                 // cadre
            BX(-0.23f, 1.19f, -0.18f, 0.23f, 1.81f, -0.175f, matMiroir);               // glace
            SavePrefab("Lavabo");

            // WC à réservoir
            cur = new GameObject("WC");
            P(PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0.05f), new Vector3(0.32f, 0.2f, 0.42f), matEmail);
            P(PrimitiveType.Cylinder, new Vector3(0, 0.41f, 0.07f), new Vector3(0.38f, 0.015f, 0.46f), matRampe);
            BX(-0.2f, 0.38f, -0.22f, 0.2f, 0.78f, -0.08f, matEmail);
            P(PrimitiveType.Cylinder, new Vector3(0, 1.4f, -0.2f), new Vector3(0.04f, 0.6f, 0.04f), matMetal);
            BX(-0.22f, 1.95f, -0.24f, 0.22f, 2.1f, -0.1f, matEmail);                   // réservoir haut
            SavePrefab("WC");

            // Lits d'enfant (0,95 x 1,95 m), tête contre le mur (-z)
            foreach (var (nom, couv) in new[] { ("Lit_Enfant_Rose", matCouvRose), ("Lit_Enfant_Bleu", matCouvBleu) })
            {
                cur = new GameObject(nom);
                BX(-0.47f, 0.22f, -0.97f, 0.47f, 0.36f, 0.97f, matBoisSombre);         // cadre
                foreach (var x in new[] { -0.44f, 0.44f }) foreach (var z in new[] { -0.94f, 0.94f }) BX(x - 0.03f, 0, z - 0.03f, x + 0.03f, 0.25f, z + 0.03f, matBoisSombre);
                BX(-0.45f, 0.36f, -0.93f, 0.45f, 0.52f, 0.93f, matMatelas);
                BX(-0.46f, 0.50f, -0.35f, 0.46f, 0.56f, 0.95f, couv);                   // couverture
                BX(-0.3f, 0.52f, -0.9f, 0.3f, 0.64f, -0.6f, matTissu);                  // oreiller
                BX(-0.48f, 0.0f, -0.99f, 0.48f, 1.05f, -0.94f, matBoisSombre);         // tête
                BX(-0.48f, 0.0f, 0.94f, 0.48f, 0.72f, 0.99f, matBoisSombre);           // pied
                SavePrefab(nom);
            }

            // Coffre à jouets
            cur = new GameObject("Coffre_Jouets");
            BX(-0.4f, 0, -0.22f, 0.4f, 0.42f, 0.22f, matPeintRouge);
            BX(-0.42f, 0.42f, -0.24f, 0.42f, 0.47f, 0.24f, matBoisClair);
            SavePrefab("Coffre_Jouets");

            // Table et chaise d'enfant
            cur = new GameObject("Table_Enfant");
            BX(-0.35f, 0.46f, -0.3f, 0.35f, 0.5f, 0.3f, matBoisClair);
            foreach (var x in new[] { -0.31f, 0.31f }) foreach (var z in new[] { -0.26f, 0.26f }) BX(x - 0.02f, 0, z - 0.02f, x + 0.02f, 0.46f, z + 0.02f, matBoisClair);
            SavePrefab("Table_Enfant");
            cur = new GameObject("Chaise_Enfant");
            BX(-0.16f, 0.28f, -0.15f, 0.16f, 0.31f, 0.15f, matBoisClair);
            foreach (var x in new[] { -0.14f, 0.14f }) foreach (var z in new[] { -0.13f, 0.13f }) BX(x - 0.015f, 0, z - 0.015f, x + 0.015f, 0.28f, z + 0.015f, matBoisClair);
            BX(-0.16f, 0.31f, -0.16f, 0.16f, 0.62f, -0.13f, matBoisClair);
            SavePrefab("Chaise_Enfant");

            // Malle de grenier
            cur = new GameObject("Malle");
            BX(-0.48f, 0, -0.28f, 0.48f, 0.5f, 0.28f, matPoutre);
            BX(-0.49f, 0.46f, -0.29f, 0.49f, 0.56f, 0.29f, matPoutre);
            foreach (var x in new[] { -0.3f, 0.3f }) BX(x - 0.03f, -0.001f, -0.29f, x + 0.03f, 0.565f, 0.29f, matMetal);
            SavePrefab("Malle");

            // Meubles recouverts d'un drap : armoire, fauteuil, table
            cur = new GameObject("Drape_Armoire");
            BX(-0.5f, 0, -0.3f, 0.5f, 1.85f, 0.3f, matTissu);
            P(PrimitiveType.Cube, new Vector3(0, 0.12f, 0.02f), new Vector3(1.08f, 0.24f, 0.68f), matTissu, new Vector3(2, 0, 1));
            SavePrefab("Drape_Armoire");
            cur = new GameObject("Drape_Fauteuil");
            BX(-0.45f, 0, -0.4f, 0.45f, 0.48f, 0.42f, matTissu);
            P(PrimitiveType.Cube, new Vector3(0, 0.75f, -0.3f), new Vector3(0.86f, 0.6f, 0.22f), matTissu, new Vector3(-8, 0, 0));
            P(PrimitiveType.Sphere, new Vector3(-0.38f, 0.58f, 0.05f), new Vector3(0.2f, 0.25f, 0.8f), matTissu);
            P(PrimitiveType.Sphere, new Vector3(0.38f, 0.58f, 0.05f), new Vector3(0.2f, 0.25f, 0.8f), matTissu);
            SavePrefab("Drape_Fauteuil");
            cur = new GameObject("Drape_Table");
            BX(-0.7f, 0.68f, -0.4f, 0.7f, 0.76f, 0.4f, matTissu);
            P(PrimitiveType.Cube, new Vector3(0, 0.38f, 0), new Vector3(1.46f, 0.7f, 0.84f), matTissu, new Vector3(0, 0, 0));
            SavePrefab("Drape_Table");

            // Étagère de cave et casier à bouteilles
            cur = new GameObject("Etagere_Cave");
            foreach (var x in new[] { -0.78f, 0.78f }) foreach (var z in new[] { -0.2f, 0.2f }) BX(x - 0.025f, 0, z - 0.025f, x + 0.025f, 1.9f, z + 0.025f, matPoutre);
            foreach (var y in new[] { 0.1f, 0.55f, 1.0f, 1.45f, 1.88f }) BX(-0.8f, y - 0.025f, -0.22f, 0.8f, y, 0.22f, matPlanches);
            SavePrefab("Etagere_Cave");
            cur = new GameObject("Casier_Vin");
            foreach (var x in new[] { -0.6f, -0.2f, 0.2f, 0.6f }) BX(x - 0.02f, 0, -0.17f, x + 0.02f, 1.6f, 0.17f, matPoutre);
            for (int r = 0; r < 6; r++)
            {
                float y = 0.12f + r * 0.25f;
                BX(-0.62f, y - 0.1f, -0.17f, 0.62f, y - 0.08f, 0.17f, matPoutre);
                for (int c = 0; c < 6; c++)
                    if (Hash(r, c, 7) > 0.3f)
                        P(PrimitiveType.Cylinder, new Vector3(-0.5f + c * 0.2f, y, 0), new Vector3(0.075f, 0.15f, 0.075f), matVerreBouteille, new Vector3(90, 0, 0));
            }
            SavePrefab("Casier_Vin");

            // Caisse en bois
            cur = new GameObject("Caisse");
            BX(-0.4f, 0, -0.4f, 0.4f, 0.7f, 0.4f, matPlanches);
            foreach (var y in new[] { 0.05f, 0.35f, 0.65f })
            {
                BX(-0.42f, y - 0.04f, -0.42f, 0.42f, y + 0.04f, -0.4f, matPoutre);
                BX(-0.42f, y - 0.04f, 0.4f, 0.42f, y + 0.04f, 0.42f, matPoutre);
            }
            SavePrefab("Caisse");

            // Chaudière (sous-sol), porte à braises
            cur = new GameObject("Chaudiere");
            P(PrimitiveType.Cylinder, new Vector3(0, 0.8f, 0), new Vector3(0.8f, 0.8f, 0.8f), matMetal);
            P(PrimitiveType.Sphere, new Vector3(0, 1.6f, 0), new Vector3(0.8f, 0.3f, 0.8f), matMetal);
            BX(-0.18f, 0.25f, 0.33f, 0.18f, 0.55f, 0.41f, matBraise);
            P(PrimitiveType.Cylinder, new Vector3(0, 1.88f, 0), new Vector3(0.18f, 0.3f, 0.18f), matMetal);
            SavePrefab("Chaudiere");

            AssetDatabase.SaveAssets();
            Debug.Log("[Manoir étages] Meubles simples créés dans " + PrefabDir);
        }
    }
}
