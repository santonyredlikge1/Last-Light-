using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using Object = UnityEngine.Object;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Génère le manoir victorien (ProBuilder) à la place des enfants de Pref_Villa1_B.
    /// Coordonnées locales du manoir en mètres : emprise x 0..30, z 0..20, façade principale en z = 20 (côté village),
    /// jardin en z = 0. Murs posés sur les axes (intérieur 0.2, extérieur 0.4).
    /// Passe 2 = structure (matériau Blockout), passe 3 = mêmes volumes + détails + matériaux finaux.
    /// Relancer une passe reconstruit tout le manoir (les retouches manuelles seraient perdues).
    /// </summary>
    public static class ManoirBuilder
    {
        const string MatDir = "Assets/Village/Manoir/Materials";
        const float T = 0.28f, RISE = 0.17f, SLAB = 0.25f;

        enum Op { Solid, Door, Window, Open, Rail }

        struct R
        {
            public float x0, z0, x1, z1;
            public R(float a, float b, float c, float d) { x0 = a; z0 = b; x1 = c; z1 = d; }
            public bool Has(float x, float z) => x > x0 + 1e-3f && x < x1 - 1e-3f && z > z0 + 1e-3f && z < z1 - 1e-3f;
            public bool Overlaps(R o) => o.x0 < x1 - 1e-4f && o.x1 > x0 + 1e-4f && o.z0 < z1 - 1e-4f && o.z1 > z0 + 1e-4f;
        }

        class Room
        {
            public string name, wall, floor; public R r; public bool noCeil;
            public List<R> floorRects; public List<R> holes = new List<R>(), ceilHoles = new List<R>();
            public List<R> dHoles = new List<R>(), dCeilHoles = new List<R>();
            public Transform t; public Level lv;
        }
        class Opening { public char o; public float c, a, b; public Op t; }
        class Level
        {
            public string name; public float y, h, wallTop, extBot, extTop; public Transform t;
            public List<Room> rooms = new List<Room>(); public List<Opening> ops = new List<Opening>();
            public Room this[string n] => rooms.First(r => r.name == n);
        }
        class MB
        {
            public Transform parent; public string name; public bool floor, collide, occluder;
            public List<Vector3> P = new List<Vector3>(); public List<int[]> F = new List<int[]>(); public List<Material> FM = new List<Material>();
        }
        class Seg { public float s, e; public Room rm, rp; public Op t; }

        static bool details;
        static Dictionary<string, Material> mats;
        static Dictionary<string, MB> mbs;
        static Transform manoir, ext;
        static StringBuilder log;

        [MenuItem("Last Light/Manoir/2 - Construire la structure")]
        public static void BuildStructure() => Build(false);

        [MenuItem("Last Light/Manoir/3 - Construire avec détails et matériaux")]
        public static void BuildDetails() => Build(true);

        // ------------------------------------------------------------------ main
        static void Build(bool det)
        {
            details = det; log = new StringBuilder(); mbs = new Dictionary<string, MB>();
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var villa = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Pref_Villa1_B");
            int removed = villa.childCount;
            while (villa.childCount > 0) Object.DestroyImmediate(villa.GetChild(0).gameObject);
            EnsureMaterials();

            manoir = new GameObject("Manoir").transform;
            manoir.SetParent(villa, false);
            manoir.localPosition = new Vector3(-1f, 0f, -4f);
            manoir.localRotation = Quaternion.identity;
            ext = Grp(manoir, "Exterieur");

            var L = DefineLevels();
            foreach (var l in L.Take(4)) { BuildWalls(l); }
            foreach (var l in L) BuildFloors(l);
            BuildStairs(L);
            BuildAttic(L[4], L[3]);
            BuildExterior();
            BuildBoiler(L[0]["Chaufferie"]);
            if (details) BuildDetailsPass(L);

            int meshes = Finalize();
            if (details) AssetDatabase.DeleteAsset(MatDir + "/Blockout.mat");
            AssetDatabase.SaveAssets();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var head = new StringBuilder();
            head.AppendLine($"Manoir généré (details={details}). Enfants supprimés de Pref_Villa1_B : {removed}. Objets ProBuilder : {meshes}.");
            head.AppendLine($"Manoir local pos {manoir.localPosition}, monde {manoir.position:F2}, rotY {manoir.eulerAngles.y:F0}");
            foreach (var l in L)
            {
                head.AppendLine($"\n## {l.name} : sol à y={l.y:F2} (local), hauteur {l.h:F2} m");
                foreach (var r in l.rooms)
                    head.AppendLine($"- {r.name} : {r.r.x1 - r.r.x0:F1} x {r.r.z1 - r.r.z0:F1} m  (x {r.r.x0}–{r.r.x1}, z {r.r.z0}–{r.r.z1})");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText(details ? "Logs/manoir_build_details.txt" : "Logs/manoir_build.txt", head.ToString() + "\n" + log);
            Debug.Log("[Manoir] Construction terminée, objets ProBuilder : " + meshes);
        }

        // ------------------------------------------------------------------ data
        static Level Lv(string name, float y, float h, float wallTop, float extBot, float extTop) =>
            new Level { name = name, y = y, h = h, wallTop = wallTop, extBot = extBot, extTop = extTop, t = Grp(manoir, name) };

        static Room Rm(Level l, string name, float x0, float z0, float x1, float z1, string wall, string floor)
        {
            var r = new Room { name = name, r = new R(x0, z0, x1, z1), wall = wall, floor = floor, lv = l, t = Grp(l.t, "Piece_" + name) };
            l.rooms.Add(r); return r;
        }
        static void D(Level l, char o, float c, float a, float b, Op t = Op.Door) => l.ops.Add(new Opening { o = o, c = c, a = a, b = b, t = t });
        static void W(Level l, char o, float c, params float[] starts) { foreach (var s in starts) D(l, o, c, s, s + 1.2f, Op.Window); }

        static List<Level> DefineLevels()
        {
            // Hauteurs : SS -3.06 (+3.0), RDC 0.85 (+3.4), E1 4.59 (+3.25), E2 8.16 (+3.0), Grenier 11.46.
            var ss = Lv("SousSol", -3.06f, 3.0f, 0.85f - SLAB, -3.06f - SLAB, 0.85f - SLAB);
            var rdc = Lv("RDC", 0.85f, 3.4f, 4.59f - SLAB, 0.85f - SLAB, 4.59f - SLAB);
            var e1 = Lv("Etage1", 4.59f, 3.25f, 8.16f - SLAB, 4.59f - SLAB, 8.16f - SLAB);
            var e2 = Lv("Etage2", 8.16f, 3.0f, 11.46f - SLAB, 8.16f - SLAB, 11.46f);
            var gr = Lv("Grenier", 11.46f, 2.5f, 13.96f, 11.46f, 13.96f);
            var landing = new List<R> { new R(9.3f, 0, 11, 2.8f) };

            // ---- Sous-sol (emprise x0-19, z0-11)
            Rm(ss, "Escalier_Service", 5, 0, 11, 2.8f, "Pierre", "Pierre").noCeil = true;
            Rm(ss, "Couloir_SS", 5, 2.8f, 11, 4.5f, "Pierre", "Pierre");
            Rm(ss, "Reserve", 0, 0, 5, 4.5f, "Pierre", "Pierre");
            Rm(ss, "Cellier", 0, 4.5f, 11, 11, "Pierre", "Pierre");
            Rm(ss, "Chaufferie", 11, 4.5f, 19, 11, "Pierre", "Pierre");
            Rm(ss, "Sas_Cave", 11, 0, 19, 4.5f, "Pierre", "Pierre");
            D(ss, 'z', 2.8f, 9.7f, 10.8f); D(ss, 'x', 5, 3.0f, 4.1f); D(ss, 'z', 4.5f, 7.0f, 8.1f);
            D(ss, 'x', 11, 3.0f, 4.1f); D(ss, 'x', 11, 7.5f, 8.6f); D(ss, 'z', 4.5f, 15.5f, 16.6f);
            D(ss, 'z', 0, 13.4f, 14.6f); // porte extérieure vers la descente de cave (jardin)

            // ---- RDC
            Rm(rdc, "Hall", 11, 8, 19, 20, "Boiserie", "Parquet_Sombre").noCeil = true; // double hauteur
            Rm(rdc, "Salon", 0, 11, 11, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(rdc, "Bibliotheque", 19, 11, 30, 20, "Boiserie", "Parquet_Sombre");
            Rm(rdc, "Bureau", 19, 4.5f, 30, 11, "Boiserie", "Parquet_Sombre");
            Rm(rdc, "Salle_A_Manger", 0, 4.5f, 11, 11, "Boiserie", "Parquet_Sombre");
            Rm(rdc, "Couloir_RDC", 11, 5, 19, 8, "Boiserie", "Parquet_Sombre");
            Rm(rdc, "Cuisine", 11, 0, 19, 5, "Plafond", "Carrelage");
            Rm(rdc, "Office", 0, 0, 5, 4.5f, "Plafond", "Carrelage");
            Rm(rdc, "Couloir_Service", 5, 2.8f, 11, 4.5f, "Plafond", "Parquet_Sombre");
            var esR = Rm(rdc, "Escalier_Service", 5, 0, 11, 2.8f, "Plafond", "Poutres"); esR.noCeil = true; esR.floorRects = landing;
            Rm(rdc, "Buanderie", 19, 0, 30, 4.5f, "Plafond", "Carrelage");
            D(rdc, 'z', 20, 14.4f, 15.6f);                                   // porte d'entrée
            D(rdc, 'x', 11, 15.2f, 16.4f); D(rdc, 'x', 19, 15.2f, 16.4f);     // hall -> salon / bibliothèque
            D(rdc, 'z', 8, 11.6f, 12.8f); D(rdc, 'z', 8, 17.2f, 18.4f);       // hall -> couloir (de part et d'autre de l'escalier)
            D(rdc, 'z', 11, 5.0f, 6.2f);                                      // salon -> salle à manger
            D(rdc, 'x', 11, 6.0f, 7.2f); D(rdc, 'x', 19, 6.0f, 7.2f);         // couloir -> salle à manger / bureau
            D(rdc, 'z', 11, 24.0f, 25.2f);                                    // bibliothèque -> bureau attenant
            D(rdc, 'z', 5, 14.4f, 15.6f);                                     // couloir -> cuisine
            D(rdc, 'x', 19, 1.5f, 2.7f);                                      // cuisine -> buanderie
            D(rdc, 'x', 11, 3.0f, 4.2f); D(rdc, 'x', 5, 3.0f, 4.2f);          // cuisine -> couloir de service -> office
            D(rdc, 'z', 2.8f, 9.7f, 10.8f);                                   // escalier de service
            D(rdc, 'z', 4.5f, 6.5f, 7.6f);                                    // couloir de service -> salle à manger
            D(rdc, 'z', 4.5f, 26.0f, 27.1f);                                  // buanderie -> bureau
            D(rdc, 'z', 0, 16.0f, 17.1f);                                     // porte de la cuisine sur le jardin
            W(rdc, 'z', 20, 2.5f, 7.0f, 12.2f, 16.6f, 21.8f, 26.3f);
            W(rdc, 'x', 0, 12.5f, 17.5f, 7.2f, 1.5f);
            W(rdc, 'x', 30, 12.5f, 17.5f, 7.2f, 1.5f);
            W(rdc, 'z', 0, 1.9f, 12.5f, 22.0f, 26.0f);

            // ---- Étage 1
            Rm(e1, "Lingerie", 0, 0, 5, 2.8f, "Plafond", "Parquet_Sombre");
            var es1 = Rm(e1, "Escalier_Service", 5, 0, 11, 2.8f, "Plafond", "Poutres"); es1.noCeil = true; es1.floorRects = landing;
            Rm(e1, "Couloir_E1", 0, 2.8f, 11, 4.5f, "Papier_Peint", "Parquet_Sombre");
            Rm(e1, "Nursery", 0, 4.5f, 6, 11, "Papier_Peint", "Parquet_Sombre");
            Rm(e1, "Salle_De_Bain", 6, 4.5f, 11, 11, "Plafond", "Carrelage");
            Rm(e1, "Chambre_Principale", 0, 11, 11, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e1, "Escalier_Principal", 11, 0, 19, 4.5f, "Boiserie", "Parquet_Sombre").ceilHoles.Add(new R(11.9f, 0.2f, 17.6f, 1.65f));
            Rm(e1, "Galerie", 11, 4.5f, 19, 8.4f, "Boiserie", "Parquet_Sombre");
            Rm(e1, "Galerie_Ouest", 11, 8.4f, 12.6f, 20, "Boiserie", "Parquet_Sombre");
            Rm(e1, "Galerie_Est", 17.4f, 8.4f, 19, 20, "Boiserie", "Parquet_Sombre");
            Rm(e1, "Vide_Hall", 12.6f, 8.4f, 17.4f, 20, "Boiserie", "Parquet_Sombre").floorRects = new List<R> { new R(13.8f, 8.4f, 16.2f, 8.9f) };
            Rm(e1, "Chambre_Bleue", 19, 11, 30, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e1, "Chambre_Verte", 19, 4.5f, 30, 11, "Papier_Peint", "Parquet_Sombre");
            Rm(e1, "Salon_Etage", 19, 0, 30, 4.5f, "Papier_Peint", "Parquet_Sombre");
            D(e1, 'z', 8.4f, 11, 12.6f, Op.Open); D(e1, 'z', 8.4f, 17.4f, 19, Op.Open);
            D(e1, 'z', 8.4f, 12.6f, 13.8f, Op.Rail); D(e1, 'z', 8.4f, 13.8f, 16.2f, Op.Open); D(e1, 'z', 8.4f, 16.2f, 17.4f, Op.Rail);
            D(e1, 'x', 12.6f, 8.4f, 20, Op.Rail); D(e1, 'x', 17.4f, 8.4f, 20, Op.Rail);
            D(e1, 'z', 4.5f, 12, 18, Op.Open);                                // palier de l'escalier principal
            D(e1, 'x', 11, 14.5f, 15.6f); D(e1, 'x', 19, 14.5f, 15.6f);
            D(e1, 'x', 11, 6.0f, 7.1f); D(e1, 'x', 19, 6.0f, 7.1f);
            D(e1, 'x', 11, 3.0f, 4.1f); D(e1, 'x', 19, 2.0f, 3.1f);
            D(e1, 'z', 2.8f, 1.8f, 2.9f); D(e1, 'z', 2.8f, 9.7f, 10.8f);
            D(e1, 'z', 4.5f, 2.4f, 3.5f); D(e1, 'z', 4.5f, 8.0f, 9.1f);
            D(e1, 'z', 11, 2.5f, 3.6f);                                       // nursery <-> chambre principale
            D(e1, 'z', 11, 24.0f, 25.1f); D(e1, 'z', 4.5f, 24.0f, 25.1f);
            W(e1, 'z', 20, 2.5f, 7.3f, 14.4f, 21.8f, 26.3f);
            W(e1, 'x', 0, 12.5f, 17.5f, 7.2f, 0.8f);
            W(e1, 'x', 30, 12.5f, 17.5f, 7.2f, 1.5f);
            W(e1, 'z', 0, 1.9f, 22.0f, 26.0f);

            // ---- Étage 2 (couloir en anneau de 1.2 m net)
            Rm(e2, "Debarras", 0, 0, 5, 4.5f, "Plafond", "Poutres");
            Rm(e2, "Escalier_Service", 5, 0, 11, 2.8f, "Plafond", "Poutres").floorRects = landing;
            Rm(e2, "Couloir_Service_E2", 5, 2.8f, 11, 4.5f, "Plafond", "Poutres");
            Rm(e2, "Palier_E2", 11, 0, 19, 4.5f, "Papier_Peint", "Parquet_Sombre").holes.Add(new R(11.9f, 0.2f, 17.6f, 1.65f));
            Rm(e2, "Salle_De_Bain_E2", 19, 0, 24.5f, 4.5f, "Plafond", "Carrelage");
            Rm(e2, "Lingerie_E2", 24.5f, 0, 30, 4.5f, "Plafond", "Poutres");
            Rm(e2, "Couloir_E2_Sud", 0, 4.5f, 30, 5.9f, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Couloir_E2_Ouest", 9.6f, 5.9f, 11, 20, "Papier_Peint", "Parquet_Sombre").ceilHoles.Add(new R(9.8f, 11, 10.8f, 12.4f));
            Rm(e2, "Couloir_E2_Est", 19, 5.9f, 20.4f, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Couloir_E2_Nord", 11, 18.6f, 19, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Chambre_Amis_1", 0, 12, 9.6f, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Chambre_Amis_2", 0, 5.9f, 9.6f, 12, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Chambre_Domestique_1", 11, 5.9f, 15, 12.2f, "Plafond", "Poutres");
            Rm(e2, "Chambre_Domestique_2", 15, 5.9f, 19, 12.2f, "Plafond", "Poutres");
            Rm(e2, "Chambre_Domestique_3", 11, 12.2f, 19, 18.6f, "Plafond", "Poutres");
            Rm(e2, "Chambre_Amis_3", 20.4f, 12, 30, 20, "Papier_Peint", "Parquet_Sombre");
            Rm(e2, "Chambre_Amis_4", 20.4f, 5.9f, 30, 12, "Papier_Peint", "Parquet_Sombre");
            D(e2, 'z', 5.9f, 9.6f, 11, Op.Open); D(e2, 'z', 5.9f, 19, 20.4f, Op.Open);
            D(e2, 'x', 11, 18.6f, 20, Op.Open); D(e2, 'x', 19, 18.6f, 20, Op.Open);
            D(e2, 'z', 4.5f, 6, 9, Op.Open); D(e2, 'z', 4.5f, 12, 18, Op.Open);
            D(e2, 'z', 4.5f, 1.9f, 3.0f); D(e2, 'z', 2.8f, 9.7f, 10.8f);
            D(e2, 'z', 4.5f, 21.0f, 22.1f); D(e2, 'z', 4.5f, 26.5f, 27.6f);
            D(e2, 'z', 5.9f, 4.0f, 5.1f); D(e2, 'x', 9.6f, 15.5f, 16.6f);
            D(e2, 'x', 11, 8.0f, 9.1f); D(e2, 'x', 19, 8.0f, 9.1f); D(e2, 'z', 18.6f, 14.5f, 15.6f);
            D(e2, 'x', 15, 10.0f, 11.1f);
            D(e2, 'x', 20.4f, 15.5f, 16.6f); D(e2, 'z', 5.9f, 25.0f, 26.1f);
            W(e2, 'z', 20, 2.5f, 6.5f, 14.4f, 22.5f, 26.5f);
            W(e2, 'x', 0, 15.5f, 8.5f, 1.5f);
            W(e2, 'x', 30, 15.5f, 8.5f, 1.5f);
            W(e2, 'z', 0, 1.9f, 21.0f, 26.5f);

            // ---- Grenier
            var g = Rm(gr, "Grenier", 0, 0, 30, 20, "Poutres", "Poutres"); g.noCeil = true;
            g.holes.Add(new R(9.8f, 11, 10.8f, 12.4f)); // trappe

            // ---- Trous dans les planchers (passe détails), plafond du dessous ouvert aussi
            e2["Chambre_Domestique_3"].dHoles.Add(new R(16, 15, 17, 15.8f)); e1["Vide_Hall"].dCeilHoles.Add(new R(16, 15, 17, 15.8f));
            e1["Salon_Etage"].dHoles.Add(new R(27, 1.5f, 28, 2.3f)); rdc["Buanderie"].dCeilHoles.Add(new R(27, 1.5f, 28, 2.3f));
            e2["Debarras"].dHoles.Add(new R(1, 1, 1.8f, 1.7f)); e1["Lingerie"].dCeilHoles.Add(new R(1, 1, 1.8f, 1.7f));

            return new List<Level> { ss, rdc, e1, e2, gr };
        }

        static Room Find(Level l, float x, float z) => l.rooms.FirstOrDefault(r => r.r.Has(x, z));

        // ------------------------------------------------------------------ walls
        static void BuildWalls(Level l)
        {
            var lines = new Dictionary<(char, int), List<Vector2>>();
            void AddL(char o, float c, float a, float b)
            {
                var k = (o, Mathf.RoundToInt(c * 100));
                if (!lines.TryGetValue(k, out var list)) lines[k] = list = new List<Vector2>();
                list.Add(new Vector2(a, b));
            }
            foreach (var r in l.rooms)
            {
                AddL('x', r.r.x0, r.r.z0, r.r.z1); AddL('x', r.r.x1, r.r.z0, r.r.z1);
                AddL('z', r.r.z0, r.r.x0, r.r.x1); AddL('z', r.r.z1, r.r.x0, r.r.x1);
            }
            foreach (var kv in lines)
            {
                char o = kv.Key.Item1; float c = kv.Key.Item2 / 100f;
                var ops = l.ops.Where(x => x.o == o && Mathf.Abs(x.c - c) < 1e-3f).ToList();
                var bps = new SortedSet<float>();
                foreach (var iv in kv.Value) { bps.Add(iv.x); bps.Add(iv.y); }
                foreach (var op in ops) { bps.Add(op.a); bps.Add(op.b); }
                var pts = bps.ToList();
                var segs = new List<Seg>();
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    float s = pts[i], e = pts[i + 1], mid = (s + e) / 2;
                    if (e - s < 1e-3f || !kv.Value.Any(iv => mid > iv.x && mid < iv.y)) continue;
                    var rm = o == 'x' ? Find(l, c - 0.3f, mid) : Find(l, mid, c - 0.3f);
                    var rp = o == 'x' ? Find(l, c + 0.3f, mid) : Find(l, mid, c + 0.3f);
                    if (rm == null && rp == null) continue;
                    var op = ops.FirstOrDefault(x => mid > x.a && mid < x.b);
                    var sg = new Seg { s = s, e = e, rm = rm, rp = rp, t = op != null ? op.t : Op.Solid };
                    var last = segs.LastOrDefault();
                    if (last != null && sg.t == Op.Solid && last.t == Op.Solid && Mathf.Abs(last.e - s) < 1e-3f && last.rm == rm && last.rp == rp) last.e = e;
                    else segs.Add(sg);
                }
                foreach (var sg in segs)
                {
                    bool isExt = sg.rm == null || sg.rp == null;
                    float th = isExt ? 0.4f : 0.2f;
                    bool runStart = !segs.Any(x => x != sg && Mathf.Abs(x.e - sg.s) < 1e-3f);
                    bool runEnd = !segs.Any(x => x != sg && Mathf.Abs(x.s - sg.e) < 1e-3f);
                    float s = sg.s - (runStart && sg.t == Op.Solid ? th / 2 : 0), e = sg.e + (runEnd && sg.t == Op.Solid ? th / 2 : 0);
                    var owner = sg.rm ?? sg.rp;
                    float bot = isExt ? l.extBot : l.y, top = isExt ? l.extTop : l.wallTop;
                    var mf = WallMF(l, o, owner.wall);
                    void Piece(string grp, float y0, float y1)
                    {
                        if (y1 - y0 < 1e-3f) return;
                        BoxL(Get(owner.t, grp, occluder: true), o, s, e, y0, y1, c - th / 2, c + th / 2, mf);
                    }
                    switch (sg.t)
                    {
                        case Op.Solid: Piece("Murs", bot, top); break;
                        case Op.Door: Piece("Murs", bot, l.y); Piece("Portes", l.y + 2.2f, top); break;
                        case Op.Window: Piece("Fenetres", bot, l.y + 0.9f); Piece("Fenetres", l.y + 2.4f, top); break;
                        case Op.Open: Piece("Murs", bot, l.y); break;
                        case Op.Rail: Piece("Murs", bot, l.y); RailLine(Get(owner.t, "Garde_Corps"), o, c, sg.s, sg.e, l.y); break;
                    }
                    if (details) WallDetails(l, o, c, sg, isExt, th, owner);
                }
            }
        }

        static Func<Vector3, Vector3, Material> WallMF(Level l, char o, string def) => (n, q) =>
        {
            bool side = o == 'x' ? Mathf.Abs(n.x) > 0.5f : Mathf.Abs(n.z) > 0.5f;
            if (!side) return Mat(def);
            var p = q + n * 0.3f; var r = Find(l, p.x, p.z);
            return Mat(r != null ? r.wall : "Facade");
        };

        // ------------------------------------------------------------------ floors / ceilings
        static void BuildFloors(Level l)
        {
            foreach (var r in l.rooms)
            {
                var holes = details ? r.holes.Concat(r.dHoles).ToList() : r.holes;
                foreach (var fr in r.floorRects ?? new List<R> { r.r })
                    foreach (var p in Minus(fr, holes))
                        Box(Get(r.t, "Sol", floor: true, occluder: true), new Vector3(p.x0, l.y - SLAB, p.z0), new Vector3(p.x1, l.y, p.z1),
                            (n, q) => n.y > 0.5f ? Mat(r.floor) : Mat("Plafond"));
                if (r.noCeil) continue;
                var ch = details ? r.ceilHoles.Concat(r.dCeilHoles).ToList() : r.ceilHoles;
                foreach (var p in Minus(r.r, ch))
                    Box(Get(r.t, "Plafond", occluder: true), new Vector3(p.x0, l.y + l.h, p.z0), new Vector3(p.x1, l.y + l.h + 0.05f, p.z1), One("Plafond"));
            }
        }

        static List<R> Minus(R r, List<R> holes)
        {
            var cur = new List<R> { r };
            foreach (var h in holes)
            {
                var next = new List<R>();
                foreach (var q in cur)
                {
                    if (!q.Overlaps(h)) { next.Add(q); continue; }
                    float hx0 = Mathf.Max(q.x0, h.x0), hx1 = Mathf.Min(q.x1, h.x1), hz0 = Mathf.Max(q.z0, h.z0), hz1 = Mathf.Min(q.z1, h.z1);
                    if (hx0 > q.x0) next.Add(new R(q.x0, q.z0, hx0, q.z1));
                    if (hx1 < q.x1) next.Add(new R(hx1, q.z0, q.x1, q.z1));
                    if (hz0 > q.z0) next.Add(new R(hx0, q.z0, hx1, hz0));
                    if (hz1 < q.z1) next.Add(new R(hx0, hz1, hx1, q.z1));
                }
                cur = next;
            }
            return cur;
        }

        // ------------------------------------------------------------------ stairs
        static void BuildStairs(List<Level> L)
        {
            // Grand escalier du hall : RDC -> palier -> galerie E1 (2 x 11 contremarches de 0.17)
            var hall = L[1]["Hall"];
            var m = Get(hall.t, "Escalier"); var rails = Get(hall.t, "Rampes_Escalier"); var col = Grp(hall.t, "Escalier_Collisions");
            Flight(m, rails, col, 'z', -1, 16.0f, 13.8f, 16.2f, 0.85f, RISE, 11, 0.85f, "Boiserie");
            Box(m, new Vector3(13.8f, 0.85f, 11.7f), new Vector3(16.2f, 2.72f, 13.2f), (n, q) => n.y > 0.5f ? Mat("Parquet_Sombre") : Mat("Boiserie"));
            ColBox(col, new Vector3(13.8f, 2.62f, 11.7f), new Vector3(16.2f, 2.72f, 13.2f));
            Flight(m, rails, col, 'z', -1, 11.7f, 13.8f, 16.2f, 2.72f, RISE, 11, 0.85f, "Boiserie", railStart: false);
            var gc = Get(L[2]["Vide_Hall"].t, "Garde_Corps");
            RailLine(gc, 'x', 13.84f, 8.4f, 8.9f, 4.59f); RailLine(gc, 'x', 16.16f, 8.4f, 8.9f, 4.59f);

            // Escalier principal E1 -> E2 (droit, 21 contremarches) dans Escalier_Principal
            var ep = L[2]["Escalier_Principal"];
            Flight(Get(ep.t, "Escalier"), Get(ep.t, "Rampes_Escalier"), Grp(ep.t, "Escalier_Collisions"), 'x', 1, 12.0f, 0.2f, 1.6f, 4.59f, RISE, 21, 4.59f, "Boiserie");
            var pal = Get(L[3]["Palier_E2"].t, "Garde_Corps");
            RailLine(pal, 'x', 11.9f, 0.2f, 1.65f, 8.16f); RailLine(pal, 'z', 1.65f, 11.9f, 17.6f, 8.16f);

            // Escalier de service (cage x5-11, z0-2.8), en U : volée A (z0.2-1.35) vers -x, demi-palier, volée B (z1.55-2.7) vers +x
            for (int k = 0; k < 3; k++)
            {
                var lo = L[k]; var hi = L[k + 1]; var room = lo["Escalier_Service"];
                float r = (hi.y - lo.y) / 22f, yMid = lo.y + 11 * r;
                var sm = Get(room.t, "Escalier"); var sr = Get(room.t, "Rampes_Escalier"); var sc = Grp(room.t, "Escalier_Collisions");
                Flight(sm, sr, sc, 'x', -1, 9.3f, 0.2f, 1.35f, lo.y, r, 11, float.NaN, "Poutres", railLow: false);
                Box(sm, new Vector3(5.1f, yMid - 0.2f, 0.2f), new Vector3(6.5f, yMid, 2.7f), One("Poutres"));
                ColBox(sc, new Vector3(5.1f, yMid - 0.1f, 0.2f), new Vector3(6.5f, yMid, 2.7f));
                Flight(sm, sr, sc, 'x', 1, 6.5f, 1.55f, 2.7f, yMid, r, 11, float.NaN, "Poutres", railLow: false);
                Box(Get(room.t, "Murs", occluder: true), new Vector3(6.5f, lo.y - 0.2f, 1.35f), new Vector3(9.3f, hi.y - SLAB, 1.55f), One(room.wall)); // mur d'échiffre
                log.AppendLine($"Escalier de service {lo.name}->{hi.name} : 22 contremarches de {r:F3} m");
            }
            var es2 = L[3]["Escalier_Service"];
            Box(Get(es2.t, "Murs", occluder: true), new Vector3(6.5f, 8.16f - 0.2f, 1.35f), new Vector3(9.3f, 11.16f, 1.55f), One(es2.wall));
            RailLine(Get(es2.t, "Garde_Corps"), 'x', 9.34f, 0.2f, 1.35f, 8.16f);
        }

        static Vector3 V(char axis, float along, float y, float lat) => axis == 'z' ? new Vector3(lat, y, along) : new Vector3(along, y, lat);

        /// <summary>Volée : n contremarches de "rise" depuis y0, première contremarche à "start", montée vers sign*axis.
        /// Marches sans collider ; une rampe BoxCollider invisible et lisse couvre la volée.</summary>
        static void Flight(MB m, MB rails, Transform col, char axis, int sign, float start, float l0, float l1, float y0, float rise, int n,
                           float solidBottom, string mat, bool railLow = true, bool railStart = true)
        {
            float end = start + sign * (n - 1) * T, y1 = y0 + n * rise;
            for (int i = 1; i < n; i++)
            {
                float top = y0 + i * rise, a = start + sign * (i - 1) * T, b = start + sign * i * T;
                float bot = float.IsNaN(solidBottom) ? top - rise - 0.2f : solidBottom;
                Box(m, V(axis, a, bot, l0), V(axis, b, top, l1), (nn, q) => nn.y > 0.5f ? Mat(mat == "Boiserie" ? "Parquet_Sombre" : mat) : Mat(mat));
            }
            // rampe invisible
            Vector3 S = V(axis, start, y0, (l0 + l1) / 2), E = V(axis, end, y1, (l0 + l1) / 2);
            var go = new GameObject("Rampe"); go.transform.SetParent(col, false);
            var rot = Quaternion.LookRotation(E - S, Vector3.up);
            go.transform.localRotation = rot; go.transform.localPosition = (S + E) / 2 - rot * Vector3.up * 0.05f;
            go.AddComponent<BoxCollider>().size = new Vector3(l1 - l0, 0.1f, (E - S).magnitude);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            // mains courantes des deux côtés
            foreach (float lx in new[] { l0 + 0.05f, l1 - 0.05f })
            {
                Bar(rails, V(axis, start, y0 + 0.95f, lx), V(axis, end, y1 + 0.95f, lx), 0.06f, 0.06f, Mat("Boiserie"));
                for (int i = 1; i < n; i++)
                {
                    float p = start + sign * (i - 0.5f) * T, top = y0 + i * rise;
                    float ry = y0 + 0.95f + (i - 0.5f) / (n - 1) * (y1 - y0) - 0.05f;
                    Box(rails, V(axis, p - 0.02f, top, lx - 0.02f), V(axis, p + 0.02f, ry, lx + 0.02f), One("Boiserie"));
                }
                if (railStart) Box(rails, V(axis, start - 0.05f, y0, lx - 0.05f), V(axis, start + 0.05f, y0 + 1.05f, lx + 0.05f), One("Boiserie"));
                Box(rails, V(axis, end - 0.05f, y1, lx - 0.05f), V(axis, end + 0.05f, y1 + 1.05f, lx + 0.05f), One("Boiserie"));
            }
        }

        // ------------------------------------------------------------------ attic
        static void BuildAttic(Level gr, Level e2)
        {
            var g = gr["Grenier"];
            var murs = Get(g.t, "Murs", occluder: true);
            // murs de genou (1.8 m) : bande praticable z 7.2-12.8, sous-pente ~14°
            Box(murs, new Vector3(0.2f, 11.46f, 7.1f), new Vector3(29.8f, 13.26f, 7.3f), One("Poutres"));
            Box(murs, new Vector3(0.2f, 11.46f, 12.7f), new Vector3(29.8f, 13.26f, 12.9f), One("Poutres"));
            // pignons
            foreach (float x in new[] { 0f, 30f })
            {
                Func<Vector3, Vector3, Material> mf = (n, q) => (x < 15 ? n.x < -0.5f : n.x > 0.5f) ? Mat("Facade") : Mat("Poutres");
                Prism(murs, new Vector3(x - 0.2f, 11.46f, -0.2f), new Vector3(x - 0.2f, 11.46f, 20.2f), new Vector3(x - 0.2f, 13.96f, 10f), new Vector3(0.4f, 0, 0), mf);
            }
            // charpente apparente
            var ch = Get(g.t, "Charpente");
            for (float x = 0.75f; x < 30f; x += 1.5f)
            {
                Bar(ch, new Vector3(x, 11.46f + 0.25f * 0.2f, 0.2f), new Vector3(x, 13.96f, 10f), 0.1f, 0.16f, Mat("Poutres"));
                Bar(ch, new Vector3(x, 13.96f, 10f), new Vector3(x, 11.46f + 0.25f * 0.2f, 19.8f), 0.1f, 0.16f, Mat("Poutres"));
            }
            for (float x = 3f; x < 30f; x += 6f) Box(ch, new Vector3(x - 0.06f, 13.35f, 7.6f), new Vector3(x + 0.06f, 13.5f, 12.4f), One("Poutres")); // entraits
            Box(ch, new Vector3(0.2f, 13.66f, 9.9f), new Vector3(29.8f, 13.96f, 10.1f), One("Poutres")); // faîtière
            Box(ch, new Vector3(0.2f, 13.26f, 7.05f), new Vector3(29.8f, 13.4f, 7.35f), One("Poutres"));  // sablières
            Box(ch, new Vector3(0.2f, 13.26f, 12.65f), new Vector3(29.8f, 13.4f, 12.95f), One("Poutres"));
            // garde-corps autour de la trappe (côté z=11 laissé ouvert pour sortir de l'échelle)
            var gc = Get(g.t, "Garde_Corps");
            RailLine(gc, 'x', 9.76f, 11.4f, 12.4f, 11.46f); RailLine(gc, 'x', 10.84f, 11.4f, 12.4f, 11.46f); RailLine(gc, 'z', 12.44f, 9.76f, 10.84f, 11.46f);
            var arr = new GameObject("Point_Arrivee_Grenier"); arr.transform.SetParent(g.t, false); arr.transform.localPosition = new Vector3(10.3f, 11.46f, 10.3f);

            // échelle escamotable (dépliée) depuis le couloir ouest de l'E2
            var co = e2["Couloir_E2_Ouest"];
            var ech = Get(co.t, "Echelle");
            Vector3 b0 = new Vector3(0, 8.16f, 10.2f), b1 = new Vector3(0, 12.3f, 11.6f);
            foreach (float x in new[] { 9.95f, 10.65f }) Bar(ech, new Vector3(x, b0.y + 0.05f, b0.z), new Vector3(x, b1.y, b1.z), 0.05f, 0.1f, Mat("Poutres"));
            for (float y = 8.45f; y < 12.1f; y += 0.3f)
            {
                float t = (y - b0.y) / (b1.y - b0.y), z = Mathf.Lerp(b0.z, b1.z, t);
                Box(ech, new Vector3(9.95f, y - 0.02f, z - 0.03f), new Vector3(10.65f, y + 0.02f, z + 0.03f), One("Poutres"));
            }
            var arr2 = new GameObject("Point_Depart_Echelle"); arr2.transform.SetParent(co.t, false); arr2.transform.localPosition = new Vector3(10.3f, 8.16f, 9.6f);
        }

        // ------------------------------------------------------------------ exterior
        static void BuildExterior()
        {
            // soubassement en pierre (0 -> 0.6, sous la dalle du RDC)
            var sb = Get(ext, "Soubassement", occluder: true);
            Box(sb, new Vector3(-0.25f, 0, -0.25f), new Vector3(30.25f, 0.6f, 0.2f), One("Pierre"));
            Box(sb, new Vector3(-0.25f, 0, 19.8f), new Vector3(30.25f, 0.6f, 20.25f), One("Pierre"));
            Box(sb, new Vector3(-0.25f, 0, 0.2f), new Vector3(0.2f, 0.6f, 19.8f), One("Pierre"));
            Box(sb, new Vector3(29.8f, 0, 0.2f), new Vector3(30.25f, 0.6f, 19.8f), One("Pierre"));

            // perron principal (porche + 5 marches + colonnes + auvent)
            var pp = Get(ext, "Perron_Principal");
            Box(pp, new Vector3(12.5f, 0, 20.2f), new Vector3(17.5f, 0.85f, 22.0f), One("Pierre"));
            var pm = Get(ext, "Marches_Perron"); var pr = Get(ext, "Rampes_Perron"); var pc = Grp(ext, "Perron_Collisions");
            Flight(pm, pr, pc, 'z', -1, 22.0f + 4 * T, 13.0f, 17.0f, 0f, RISE, 5, 0f, "Pierre");
            foreach (float x in new[] { 12.6f, 17.1f }) Box(pp, new Vector3(x, 0.85f, 21.6f), new Vector3(x + 0.3f, 4.0f, 21.9f), One("Boiserie"));
            Box(pp, new Vector3(12.3f, 4.0f, 20.2f), new Vector3(17.7f, 4.2f, 22.2f), One("Toiture"));
            var pg = Get(ext, "Garde_Corps_Perron");
            RailLine(pg, 'x', 12.55f, 20.2f, 22.0f, 0.85f); RailLine(pg, 'x', 17.45f, 20.2f, 22.0f, 0.85f);
            RailLine(pg, 'z', 21.95f, 12.5f, 13.0f, 0.85f); RailLine(pg, 'z', 21.95f, 17.0f, 17.5f, 0.85f);

            // perron de la cuisine (jardin)
            var pk = Get(ext, "Perron_Cuisine");
            Box(pk, new Vector3(15.6f, 0, -1.4f), new Vector3(17.6f, 0.85f, -0.2f), One("Pierre"));
            Flight(Get(ext, "Marches_Cuisine"), Get(ext, "Rampes_Cuisine"), Grp(ext, "Cuisine_Collisions"), 'z', 1, -1.4f - 4 * T, 15.6f, 17.6f, 0f, RISE, 5, 0f, "Pierre");

            // descente de cave extérieure (18 marches jusqu'au sous-sol) + trappe ouverte
            var dc = Get(ext, "Descente_Cave", occluder: true);
            Box(dc, new Vector3(12.8f, -3.31f, -6.0f), new Vector3(13.0f, 0.3f, -0.2f), One("Pierre"));
            Box(dc, new Vector3(15.0f, -3.31f, -6.0f), new Vector3(15.2f, 0.3f, -0.2f), One("Pierre"));
            Box(dc, new Vector3(13.0f, -3.31f, -1.2f), new Vector3(15.0f, -3.06f, -0.2f), One("Pierre"));
            Flight(Get(ext, "Marches_Cave"), Get(ext, "Rampes_Cave"), Grp(ext, "Cave_Collisions"), 'z', -1, -1.2f, 13.0f, 15.0f, -3.06f, RISE, 18, -3.31f, "Pierre");
            var tr = Get(ext, "Trappe_Cave");
            Box(tr, new Vector3(12.68f, 0.3f, -5.6f), new Vector3(12.74f, 1.3f, -1.4f), One("Poutres"));
            Box(tr, new Vector3(15.26f, 0.3f, -5.6f), new Vector3(15.32f, 1.3f, -1.4f), One("Poutres"));

            // toiture (2 pans + faîtage), pente ~14° : sous-face y = 11.46 + 0.25 z
            var to = Get(ext, "Toiture", collide: false);
            Func<Vector3, Vector3, Material> tmf = (n, q) => n.y < -0.3f ? Mat("Poutres") : Mat("Toiture");
            float yE = 11.46f - 0.25f * 0.6f;
            Hexa(to, new[] {
                new Vector3(-0.6f, yE, -0.6f), new Vector3(30.6f, yE, -0.6f), new Vector3(30.6f, 13.96f, 10f), new Vector3(-0.6f, 13.96f, 10f),
                new Vector3(-0.6f, yE + 0.2f, -0.6f), new Vector3(30.6f, yE + 0.2f, -0.6f), new Vector3(30.6f, 14.16f, 10f), new Vector3(-0.6f, 14.16f, 10f) }, tmf);
            Hexa(to, new[] {
                new Vector3(-0.6f, 13.96f, 10f), new Vector3(30.6f, 13.96f, 10f), new Vector3(30.6f, yE, 20.6f), new Vector3(-0.6f, yE, 20.6f),
                new Vector3(-0.6f, 14.16f, 10f), new Vector3(30.6f, 14.16f, 10f), new Vector3(30.6f, yE + 0.2f, 20.6f), new Vector3(-0.6f, yE + 0.2f, 20.6f) }, tmf);
            Box(to, new Vector3(-0.6f, 14.1f, 9.85f), new Vector3(30.6f, 14.28f, 10.15f), One("Toiture"));

            // souches de cheminée (côté ouest : salon + chambre principale ; côté est : bibliothèque)
            var cm = Get(ext, "Cheminees", collide: false);
            foreach (var xr in new[] { new Vector2(-1.0f, -0.2f), new Vector2(30.2f, 31.0f) })
            {
                Box(cm, new Vector3(xr.x, 0, 14.6f), new Vector3(xr.y, 15.2f, 16.4f), One("Facade"));
                Box(cm, new Vector3(xr.x - 0.1f, 15.2f, 14.5f), new Vector3(xr.y + 0.1f, 15.35f, 16.5f), One("Pierre"));
            }
        }

        static void BuildBoiler(Room ch)
        {
            float y = -3.06f;
            var m = Get(ch.t, "Chaudiere_Tuyaux");
            Box(m, new Vector3(16.2f, y, 8.8f), new Vector3(17.8f, y + 1.66f, 10.6f), One("Fer"));
            Box(m, new Vector3(16.4f, y + 1.66f, 9.0f), new Vector3(17.6f, y + 1.96f, 10.4f), One("Fer"));
            Box(m, new Vector3(16.6f, y + 0.46f, 8.74f), new Vector3(17.4f, y + 1.06f, 8.8f), One("Fer"));
            Box(m, new Vector3(16.9f, y + 1.96f, 9.6f), new Vector3(17.1f, -0.06f, 9.8f), One("Fer"));   // conduit
            Box(m, new Vector3(11.1f, -0.5f, 10.72f), new Vector3(16.9f, -0.38f, 10.84f), One("Fer"));   // tuyaux le long du mur nord
            Box(m, new Vector3(11.1f, -0.75f, 10.6f), new Vector3(16.2f, -0.63f, 10.72f), One("Fer"));
            Box(m, new Vector3(18.66f, -0.6f, 4.6f), new Vector3(18.78f, -0.48f, 10.84f), One("Fer"));
            foreach (float x in new[] { 12.0f, 14.0f }) Box(m, new Vector3(x, y + 0.3f, 10.72f), new Vector3(x + 0.12f, -0.38f, 10.84f), One("Fer"));
            Box(m, new Vector3(17.8f, y + 0.9f, 9.6f), new Vector3(18.66f, y + 1.02f, 9.72f), One("Fer"));
            Box(m, new Vector3(18.66f, y + 0.9f, 9.6f), new Vector3(18.78f, -0.48f, 9.72f), One("Fer"));
        }

        // ------------------------------------------------------------------ details (passe 3)
        static void WallDetails(Level l, char o, float c, Seg sg, bool isExt, float th, Room owner)
        {
            if (sg.t == Op.Door)
            {
                // chambranles moulurés des deux côtés (2 épaisseurs)
                var m = Get(owner.t, "Portes", occluder: true);
                foreach (int sd in new[] { -1, 1 })
                {
                    float f = c + sd * th / 2;
                    void Lay(float w, float inset, float d)
                    {
                        float c0 = Mathf.Min(f, f + sd * d), c1 = Mathf.Max(f, f + sd * d);
                        BoxL(m, o, sg.s - w - inset, sg.s - inset, l.y, l.y + 2.2f + w, c0, c1, One("Boiserie"));
                        BoxL(m, o, sg.e + inset, sg.e + w + inset, l.y, l.y + 2.2f + w, c0, c1, One("Boiserie"));
                        BoxL(m, o, sg.s - w - inset, sg.e + w + inset, l.y + 2.2f + inset, l.y + 2.2f + w + inset, c0, c1, One("Boiserie"));
                    }
                    Lay(0.14f, 0f, 0.03f); Lay(0.05f, 0.03f, 0.055f);
                    BoxL(m, o, sg.s - 0.2f, sg.e + 0.2f, l.y + 2.42f, l.y + 2.48f, Mathf.Min(f, f + sd * 0.08f), Mathf.Max(f, f + sd * 0.08f), One("Boiserie")); // corniche
                }
            }
            else if (sg.t == Op.Window && isExt)
            {
                // fenêtres condamnées : 3 planches clouées de travers, côté extérieur
                var m = Get(owner.t, "Fenetres", occluder: true);
                bool minusOut = o == 'x' ? Find(l, c - 0.3f, (sg.s + sg.e) / 2) == null : Find(l, (sg.s + sg.e) / 2, c - 0.3f) == null;
                float sd = minusOut ? -1 : 1, d0 = c + sd * (th / 2 + 0.005f), d1 = c + sd * (th / 2 + 0.035f);
                for (int i = 0; i < 3; i++)
                {
                    float yc = l.y + 1.15f + i * 0.5f, dy = (i % 2 == 0 ? 0.08f : -0.06f), A = sg.s - 0.1f, B = sg.e + 0.1f;
                    Vector3 P(float al, float y, float cr) => o == 'x' ? new Vector3(cr, y, al) : new Vector3(al, y, cr);
                    Hexa(m, new[] {
                        P(A, yc - dy - 0.09f, d0), P(B, yc + dy - 0.09f, d0), P(B, yc + dy - 0.09f, d1), P(A, yc - dy - 0.09f, d1),
                        P(A, yc - dy + 0.09f, d0), P(B, yc + dy + 0.09f, d0), P(B, yc + dy + 0.09f, d1), P(A, yc - dy + 0.09f, d1) }, One("Poutres"));
                }
                // appui de fenêtre en pierre
                BoxL(m, o, sg.s - 0.08f, sg.e + 0.08f, l.y + 0.84f, l.y + 0.9f, Mathf.Min(c, c + sd * (th / 2 + 0.08f)), Mathf.Max(c, c + sd * (th / 2 + 0.08f)), One("Pierre"));
            }
        }

        static void BuildDetailsPass(List<Level> L)
        {
            var rdc = L[1]; var e1 = L[2];
            Fireplace(rdc["Salon"], 0.2f, 1, 15.5f, rdc.y, rdc.y + rdc.h);
            Fireplace(rdc["Bibliotheque"], 29.8f, -1, 15.5f, rdc.y, rdc.y + rdc.h);
            Fireplace(e1["Chambre_Principale"], 0.2f, 1, 15.5f, e1.y, e1.y + e1.h);

            // planches cassées au bord des trous de plancher
            foreach (var l in L) foreach (var r in l.rooms) foreach (var h in r.dHoles)
            {
                var m = Get(r.t, "Sol", floor: true, occluder: true);
                Box(m, new Vector3(h.x0 - 0.05f, l.y - 0.04f, h.z0 + 0.15f), new Vector3(h.x0 + 0.4f, l.y - 0.01f, h.z0 + 0.3f), One("Poutres"));
                Box(m, new Vector3(h.x1 - 0.3f, l.y - 0.05f, h.z1 - 0.32f), new Vector3(h.x1 + 0.05f, l.y - 0.02f, h.z1 - 0.18f), One("Poutres"));
            }

            // casiers à vin du cellier (niches en pierre)
            var ce = L[0]["Cellier"]; var cm = Get(ce.t, "Casiers");
            for (int i = 1; i <= 4; i++) Box(cm, new Vector3(0.2f, -3.06f + i * 0.45f, 5.0f), new Vector3(0.65f, -3.06f + i * 0.45f + 0.05f, 10.5f), One("Pierre"));
            for (float z = 5.0f; z <= 10.51f; z += 1.1f) Box(cm, new Vector3(0.2f, -3.06f, z - 0.03f), new Vector3(0.65f, -3.06f + 1.85f, z + 0.03f), One("Pierre"));

            // bandeaux de façade (corniches entre étages)
            var bd = Get(ext, "Bandeaux", collide: false);
            foreach (float y in new[] { 4.34f, 7.91f, 11.3f })
            {
                Box(bd, new Vector3(-0.28f, y, -0.28f), new Vector3(30.28f, y + 0.16f, -0.2f), One("Pierre"));
                Box(bd, new Vector3(-0.28f, y, 20.2f), new Vector3(30.28f, y + 0.16f, 20.28f), One("Pierre"));
                Box(bd, new Vector3(-0.28f, y, -0.2f), new Vector3(-0.2f, y + 0.16f, 20.2f), One("Pierre"));
                Box(bd, new Vector3(30.2f, y, -0.2f), new Vector3(30.28f, y + 0.16f, 20.2f), One("Pierre"));
            }

            // points d'éclairage vides (pas de Light, pas de bake)
            int spots = 0;
            foreach (var l in L) foreach (var r in l.rooms)
            {
                if (r.name == "Vide_Hall") continue;
                float h = r.name == "Hall" ? 6.6f : (l.name == "Grenier" ? 2.2f : l.h - 0.3f);
                var go = new GameObject("LightSpot_" + r.name);
                go.transform.SetParent(r.t, false);
                go.transform.localPosition = new Vector3((r.r.x0 + r.r.x1) / 2, l.y + h, (r.r.z0 + r.r.z1) / 2);
                spots++;
            }
            foreach (var p in new[] { ("LightSpot_Porche", new Vector3(15, 3.8f, 21.2f)), ("LightSpot_Descente_Cave", new Vector3(14, -0.8f, -0.8f)), ("LightSpot_Perron_Cuisine", new Vector3(16.6f, 3.0f, -0.6f)) })
            {
                var go = new GameObject(p.Item1); go.transform.SetParent(ext, false); go.transform.localPosition = p.Item2; spots++;
            }
            log.AppendLine("LightSpots : " + spots);
        }

        static void Fireplace(Room r, float face, int d, float zc, float y, float ceil)
        {
            var m = Get(r.t, "Cheminee", occluder: true);
            Vector3 P(float dx, float yy, float z) => new Vector3(face + d * dx, yy, z);
            Box(m, P(0, y, zc - 1.0f), P(0.8f, y + 0.04f, zc + 1.0f), One("Pierre"));                 // âtre
            Box(m, P(0, y, zc - 0.85f), P(0.45f, y + 1.1f, zc - 0.55f), One("Pierre"));                // jambages
            Box(m, P(0, y, zc + 0.55f), P(0.45f, y + 1.1f, zc + 0.85f), One("Pierre"));
            Box(m, P(0, y, zc - 0.55f), P(0.1f, y + 0.85f, zc + 0.55f), One("Fer"));                   // fond noirci
            Box(m, P(0, y + 0.85f, zc - 0.55f), P(0.45f, y + 1.1f, zc + 0.55f), One("Pierre"));        // linteau
            Box(m, P(0, y + 1.1f, zc - 1.0f), P(0.55f, y + 1.18f, zc + 1.0f), One("Boiserie"));        // tablette
            Box(m, P(0, y + 1.18f, zc - 0.8f), P(0.35f, ceil, zc + 0.8f), One(r.wall));                 // manteau / coffre
        }

        // ------------------------------------------------------------------ geometry helpers
        static Material Mat(string n) => mats[details ? n : "Blockout"];
        static Func<Vector3, Vector3, Material> One(string n) { var m = Mat(n); return (a, b) => m; }

        static Transform Grp(Transform p, string name)
        {
            var t = p.Find(name); if (t != null) return t;
            var go = new GameObject(name); go.transform.SetParent(p, false); return go.transform;
        }

        static MB Get(Transform parent, string name, bool floor = false, bool collide = true, bool occluder = false)
        {
            string k = parent.GetInstanceID() + "/" + name;
            if (!mbs.TryGetValue(k, out var m)) mbs[k] = m = new MB { parent = parent, name = name, floor = floor, collide = collide, occluder = occluder };
            return m;
        }

        static void BoxL(MB m, char o, float a0, float a1, float y0, float y1, float c0, float c1, Func<Vector3, Vector3, Material> mf) =>
            Box(m, o == 'x' ? new Vector3(c0, y0, a0) : new Vector3(a0, y0, c0), o == 'x' ? new Vector3(c1, y1, a1) : new Vector3(a1, y1, c1), mf);

        static void Box(MB m, Vector3 p, Vector3 q, Func<Vector3, Vector3, Material> mf)
        {
            var a = Vector3.Min(p, q); var b = Vector3.Max(p, q);
            if (b.x - a.x < 1e-4f || b.y - a.y < 1e-4f || b.z - a.z < 1e-4f) return;
            Hexa(m, new[] {
                new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z),
                new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z) }, mf);
        }

        static void Hexa(MB m, Vector3[] v, Func<Vector3, Vector3, Material> mf)
        {
            var c = Vector3.zero; foreach (var x in v) c += x; c /= 8f;
            Quad(m, v[0], v[1], v[2], v[3], c, mf); Quad(m, v[4], v[5], v[6], v[7], c, mf);
            Quad(m, v[0], v[1], v[5], v[4], c, mf); Quad(m, v[1], v[2], v[6], v[5], c, mf);
            Quad(m, v[2], v[3], v[7], v[6], c, mf); Quad(m, v[3], v[0], v[4], v[7], c, mf);
        }

        static void Quad(MB m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center, Func<Vector3, Vector3, Material> mf)
        {
            var q = (a + b + c + d) / 4f; var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, q - center) < 0) { var t = b; b = d; d = t; n = -n; }
            int i = m.P.Count; m.P.Add(a); m.P.Add(b); m.P.Add(c); m.P.Add(d);
            m.F.Add(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); m.FM.Add(mf(n.normalized, q));
        }

        static void Tri(MB m, Vector3 a, Vector3 b, Vector3 c, Vector3 center, Func<Vector3, Vector3, Material> mf)
        {
            var q = (a + b + c) / 3f; var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, q - center) < 0) { var t = b; b = c; c = t; n = -n; }
            int i = m.P.Count; m.P.Add(a); m.P.Add(b); m.P.Add(c);
            m.F.Add(new[] { i, i + 1, i + 2 }); m.FM.Add(mf(n.normalized, q));
        }

        static void Prism(MB m, Vector3 a, Vector3 b, Vector3 c, Vector3 off, Func<Vector3, Vector3, Material> mf)
        {
            var ctr = (a + b + c) / 3f + off / 2f;
            Tri(m, a, b, c, ctr, mf); Tri(m, a + off, b + off, c + off, ctr, mf);
            Quad(m, a, b, b + off, a + off, ctr, mf); Quad(m, b, c, c + off, b + off, ctr, mf); Quad(m, c, a, a + off, c + off, ctr, mf);
        }

        /// <summary>Barre rectangulaire entre deux points (arête supérieure A-B).</summary>
        static void Bar(MB m, Vector3 A, Vector3 B, float w, float h, Material mat)
        {
            var lat = Vector3.Cross(Vector3.up, B - A).normalized * (w / 2); var up = Vector3.up * h;
            Hexa(m, new[] { A - lat - up, A + lat - up, B + lat - up, B - lat - up, A - lat, A + lat, B + lat, B - lat }, (n, q) => mat);
        }

        /// <summary>Garde-corps droit (main courante 0.95 m, lisse basse, balustres tous les ~0.4 m).</summary>
        static void RailLine(MB m, char o, float c, float s, float e, float y)
        {
            var mf = One("Boiserie");
            BoxL(m, o, s, e, y + 0.89f, y + 0.95f, c - 0.04f, c + 0.04f, mf);
            BoxL(m, o, s, e, y + 0.08f, y + 0.13f, c - 0.03f, c + 0.03f, mf);
            int nb = Mathf.Max(1, Mathf.RoundToInt((e - s) / 0.4f));
            for (int i = 0; i <= nb; i++)
            {
                float p = s + (e - s) * i / nb, w = (i == 0 || i == nb) ? 0.05f : 0.02f;
                BoxL(m, o, Mathf.Max(s, p - w), Mathf.Min(e, p + w), y, y + 0.89f, c - w, c + w, mf);
            }
        }

        static void ColBox(Transform parent, Vector3 p, Vector3 q)
        {
            var go = new GameObject("Collider"); go.transform.SetParent(parent, false);
            go.transform.localPosition = (p + q) / 2;
            go.AddComponent<BoxCollider>().size = Vector3.Max(q - p, p - q);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static int Finalize()
        {
            int count = 0; long verts = 0;
            foreach (var m in mbs.Values)
            {
                if (m.F.Count == 0) continue;
                var pb = ProBuilderMesh.Create(m.P, m.F.Select(f => new Face(f)));
                var distinct = m.FM.Distinct().ToList();
                var faces = pb.faces;
                for (int i = 0; i < faces.Count; i++) faces[i].submeshIndex = distinct.IndexOf(m.FM[i]);
                pb.GetComponent<MeshRenderer>().sharedMaterials = distinct.ToArray();
                pb.ToMesh(); pb.Refresh();
                var go = pb.gameObject; go.name = m.name; go.transform.SetParent(m.parent, false);
                if (m.collide) go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (m.occluder) flags |= StaticEditorFlags.OccluderStatic;
                if (m.floor) flags |= (StaticEditorFlags)8; // Navigation Static
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                count++; verts += m.P.Count;
            }
            log.AppendLine($"Sommets ProBuilder : {verts}");
            return count;
        }

        static void EnsureMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Village/Manoir")) AssetDatabase.CreateFolder("Assets/Village", "Manoir");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Village/Manoir", "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mats = new Dictionary<string, Material>();
            void Def(string n, Color c, float smooth, float metal = 0f)
            {
                string p = $"{MatDir}/{n}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, p); }
                m.shader = shader; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
                m.enableInstancing = true; EditorUtility.SetDirty(m); mats[n] = m;
            }
            if (!details) { Def("Blockout", new Color(0.62f, 0.62f, 0.6f), 0.05f); return; }
            Def("Parquet_Sombre", new Color(0.17f, 0.11f, 0.07f), 0.25f);
            Def("Boiserie", new Color(0.22f, 0.14f, 0.09f), 0.3f);
            Def("Papier_Peint", new Color(0.31f, 0.30f, 0.23f), 0.05f);
            Def("Pierre", new Color(0.32f, 0.31f, 0.29f), 0.05f);
            Def("Poutres", new Color(0.26f, 0.19f, 0.13f), 0.1f);
            Def("Plafond", new Color(0.52f, 0.50f, 0.45f), 0.05f);
            Def("Facade", new Color(0.30f, 0.27f, 0.25f), 0.05f);
            Def("Toiture", new Color(0.12f, 0.13f, 0.15f), 0.2f);
            Def("Carrelage", new Color(0.42f, 0.41f, 0.37f), 0.35f);
            Def("Fer", new Color(0.16f, 0.14f, 0.13f), 0.35f, 0.6f);
        }

        // ------------------------------------------------------------------ verification
        [MenuItem("Last Light/Manoir/Vérifier")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var man = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Manoir");
            var sb = new StringBuilder();
            if (man == null) { sb.AppendLine("Manoir introuvable"); }
            else
            {
                var mfs = man.GetComponentsInChildren<MeshFilter>(true);
                var pbs = man.GetComponentsInChildren<ProBuilderMesh>(true);
                var mcs = man.GetComponentsInChildren<MeshCollider>(true);
                var mats = man.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Distinct().ToList();
                sb.AppendLine($"MeshFilter {mfs.Length} (mesh null : {mfs.Count(f => f.sharedMesh == null)}), ProBuilderMesh {pbs.Length}, autres MeshFilter sans ProBuilder : {mfs.Count(f => f.GetComponent<ProBuilderMesh>() == null)}");
                sb.AppendLine($"MeshCollider {mcs.Length} (mesh null : {mcs.Count(c => c.sharedMesh == null)}), BoxCollider {man.GetComponentsInChildren<BoxCollider>(true).Length}");
                sb.AppendLine($"Triangles : {mfs.Where(f => f.sharedMesh != null).Sum(f => (long)f.sharedMesh.triangles.Length / 3)}");
                sb.AppendLine($"Matériaux ({mats.Count}) : {string.Join(", ", mats.Select(m => m == null ? "NULL" : m.name))}");
                sb.AppendLine($"Non statiques : {man.GetComponentsInChildren<MeshRenderer>(true).Count(r => !r.gameObject.isStatic)}");
                sb.AppendLine($"LightSpots : {man.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("LightSpot_"))}, Lights : {man.GetComponentsInChildren<Light>(true).Length}");
                foreach (Transform lv in man) sb.AppendLine($"  {lv.name} : {lv.childCount} enfants");
                var b = man.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                sb.AppendLine($"Bounds monde : min {b.min:F1} max {b.max:F1}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/manoir_verif.txt", sb.ToString());
            Debug.Log("[Manoir] Vérification : Logs/manoir_verif.txt");
        }
    }
}
