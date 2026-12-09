using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LastLight.Village.EditorTools
{
    /// <summary>Plans des niveaux du manoir (hors rez-de-chaussée). Coordonnées : x vers l'est, z vers le nord, en mètres.</summary>
    public static partial class ManorFloors
    {
        static readonly string[] StairKeys = { "marche", "bois", "rampe", "soffite", "cloisonP", "cloisonL", "noir" };

        static void DefineRoomBuffers()
        {
            Def("rose", "Habillage_PapierRose", matPapierRose, 1f / 1.2f, false);
            Def("bleu", "Habillage_PapierBleu", matPapierBleu, 1f / 1.2f, false);
            Def("vert", "Habillage_PapierVert", matPapierVert, 1f / 1.2f, false);
            Def("carrelage", "Habillage_Faience", matCarrelage, 1f / 1.6f, false);
            Def("carrelageSol", "Sol_Carrelage", matCarrelageSol, 1f / 2.4f, false);
            Def("brique", "Murs_Brique", matBrique, 1f / 0.9f, true);
            Def("beton", "Sol_Beton", matBeton, 1f / 3f, true);
            Def("planches", "Sol_Planches", matPlanches, 1f / 1.2f, true);
            Def("plafondCave", "Plafond_Planches", matPlafondCave, 1f / 1.2f, true);
            Def("poutre", "Charpente", matPoutre, 1f / 1.5f, true);
            Def("toit", "Toit_Planches", matPlanches, 1f / 1.2f, true);
            Def("murGrenier", "Murs_Planches", matPlanches, 1f / 1.2f, true);
        }

        static void FlushAll()
        {
            FlushTo(grpEscalier, StairKeys);
            FlushTo(root);
        }

        // ------------------------------------------------------------------ habillage d'une pièce (papier peint / faïence)
        /// <summary>
        /// Habille l'intérieur d'une pièce (lignes de murs x0..x1, z0..z1) : bande haute « up » (au-dessus du lambris),
        /// ou faïence pleine hauteur si full. Les portes de la pièce sont données par côté : ('E', 14) = porte du mur est à z 14.
        /// </summary>
        static void Room(string up, bool full, float x0, float x1, float z0, float z1, params (char side, float at)[] doors)
        {
            foreach (var side in new[] { 'N', 'S', 'E', 'W' })
            {
                var ats = new System.Collections.Generic.List<float>();
                foreach (var d in doors) if (d.side == side) ats.Add(d.at);
                ats.Sort();
                float off = full ? Face + 0.006f : T / 2 + 0.006f, y0 = full ? 0f : Lambris;
                bool alongX = side == 'N' || side == 'S';
                float s = (alongX ? x0 : z0) + off, e = (alongX ? x1 : z1) - off;
                float line = side == 'N' ? z1 - off - 0.004f : side == 'S' ? z0 + off + 0.004f : side == 'E' ? x1 - off - 0.004f : x0 + off + 0.004f;
                void Panel(float a, float b, float ya, float yb)
                {
                    if (b - a < 0.01f || yb - ya < 0.01f) return;
                    if (alongX) MinMax(up, a, ya, line - 0.004f, b, yb, line + 0.004f);
                    else MinMax(up, line - 0.004f, ya, a, line + 0.004f, yb, b);
                }
                float cur = s;
                foreach (var at in ats) { Panel(cur, at - openW / 2, y0, Mathf.Min(H, openH)); cur = at + openW / 2; }
                Panel(cur, e, y0, Mathf.Min(H, openH));
                Panel(s, e, Mathf.Max(y0, openH), H);
            }
        }

        static void TileFloor(float x0, float x1, float z0, float z1) => MinMax("carrelageSol", x0 + Face, 0.001f, z0 + Face, x1 - Face, 0.006f, z1 - Face);

        static void Carpet(float x, float z, float yaw)
        {
            var go = Spawn("K:Furnitures/Carpet_2x2", grpMeubles, yaw); if (go == null) return;
            SetBottomCenter(go, new Vector3(x, 0.001f, z));
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) SetStatic(t.gameObject);
        }

        static void Chandelier(string key, float x, float z, float ceiling)
        {
            var go = Spawn(key, grpLumieres, 0); if (go == null) return;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var b = BoundsOf(go);
            if (b.size.y > 0.55f) go.transform.localScale *= 0.55f / b.size.y;
            b = BoundsOf(go);
            go.transform.position += new Vector3(x, ceiling - 0.01f, z) - new Vector3(b.center.x, b.max.y, b.center.z);
        }

        /// <summary>Ampoule nue au bout d'un fil + lumière ponctuelle sans ombre.</summary>
        static void Bulb(string name, float x, float z, float top, float bottom, Color col, float intensity, float range)
        {
            var g = new GameObject("Ampoule_" + name); g.transform.SetParent(grpLumieres, false);
            cur = g;
            P(PrimitiveType.Cylinder, new Vector3(x, (top + bottom) / 2 + 0.04f, z), new Vector3(0.008f, (top - bottom) / 2, 0.008f), matMetal);
            P(PrimitiveType.Sphere, new Vector3(x, bottom + 0.035f, z), new Vector3(0.07f, 0.09f, 0.07f), matAmpoule);
            foreach (var t in g.GetComponentsInChildren<Transform>()) SetStatic(t.gameObject);
            cur = null;
            PointLight(name, new Vector3(x, bottom - 0.05f, z), col, intensity, range);
        }

        static void Pipe(Vector3 a, Vector3 b, float r, Material m)
        {
            var grp = Group("Tuyaux");
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = "Tuyau";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(grp, false);
            g.transform.position = (a + b) / 2;
            g.transform.up = (b - a).normalized;
            g.transform.localScale = new Vector3(r * 2, (b - a).magnitude / 2, r * 2);
            g.GetComponent<Renderer>().sharedMaterial = m;
            SetStatic(g);
        }

        static void Stack(string key, float x, float z, float yaw, int n)
        {
            var b = Center(key, x, z, yaw);
            for (int i = 1; i < n && b != null; i++) b = On(key, b, 0.02f * i, -0.02f * i, false, 8f * i);
        }

        // ================================================================== 1er étage : 2 chambres d'enfant, salle de bain, lingerie, salle de jeux
        public static void BuildFirst()
        {
            Begin("FirstFloor");
            var scene = NewLevel(First, new Vector3(0.5f, 0, 15.2f), 0);
            DefineShellBuffers(); DefineRoomBuffers();

            FloorWithHole(-10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "parquet");
            CeilingWithHole(H, -10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "plafond");
            WallX(0, -10, 10); WallX(18, -10, 10); WallZ(-10, 0, 18); WallZ(10, 0, 18);
            WallZ(-1.25f, 0, 18, 3f, 8f, 14f);
            WallZ(1.25f, 0, 18, 5f, 16.9f);
            WallX(6, -10, -1.25f); WallX(10, -10, -1.25f); WallX(9, 1.25f, 10);
            StairsUp(H);
            StairsDown(-Story, StoryRisers, SZ0);

            Room("carrelage", true, -10, -1.25f, 0, 6, ('E', 3f)); TileFloor(-10, -1.25f, 0, 6);
            Room("rose", false, -10, -1.25f, 10, 18, ('E', 14f));
            Room("bleu", false, 1.25f, 10, 0, 9, ('W', 5f));
            Room("vert", false, 1.25f, 10, 9, 18, ('W', 16.9f));
            FlushAll();

            SpawnDoor("Porte_SalleDeBain", new Vector3(-1.25f, 0, 3f), 90);
            SpawnDoor("Porte_Lingerie", new Vector3(-1.25f, 0, 8f), 90);
            SpawnDoor("Porte_ChambreFille", new Vector3(-1.25f, 0, 14f), 90);
            SpawnDoor("Porte_ChambreGarcon", new Vector3(1.25f, 0, 5f), 90);
            SpawnDoor("Porte_SalleDeJeux", new Vector3(1.25f, 0, 16.9f), 90);

            const float tile = Face + 0.02f; // meubles devant la faïence
            rep.AppendLine("## Salle de bain");
            AgainstWall("M:Baignoire", 'W', -10, 1.6f, off: tile);
            AgainstWall("M:Lavabo", 'N', 6, -5.5f, off: tile);
            AgainstWall("M:WC", 'N', 6, -8.6f, off: tile);
            var sdb = AgainstWall("Z:drawer_1", 'S', 0, -5.0f, off: tile);
            On("K:Props/brass_vase_c", sdb, 0.3f, 0, true);
            Center("A:Broken wooden chair", -7.6f, 3.6f, 200);
            PointLight("SalleDeBain", new Vector3(-5.6f, H - 0.45f, 3f), new Color(0.85f, 0.92f, 0.85f), 1.3f, 6f);

            rep.AppendLine("## Lingerie");
            AgainstWall("K:Furnitures/GothicCabinet", 'W', -10, 8.1f);
            AgainstWall("Z:drawer_2", 'N', 10, -6.3f);
            AgainstWall("F:Closet3", 'S', 6, -8.3f);
            Stack("K:Props/cardboard_box", -5.6f, 6.5f, 10, 2);
            Center("K:Props/cardboard_box", -4.9f, 6.5f, -15);
            Center("A:Wheelchair", -4.0f, 8.9f, 200);
            PointLight("Lingerie", new Vector3(-5.6f, H - 0.45f, 8f), Warm, 0.9f, 5f);

            rep.AppendLine("## Chambre de fille (rose)");
            AgainstWall("M:Lit_Enfant_Rose", 'W', -10, 15.2f);
            Center("M:Coffre_Jouets", -7.3f, 15.2f, 90);
            AgainstWall("F:MirrorComode2", 'N', 18, -5.0f);
            var cf = AgainstWall("Z:drawer_3", 'S', 10, -8.6f);
            On("K:Props/brass_candleholder_a", cf, 0.3f, 0, true);
            Center("K:Furnitures/Rockingchair", -3.6f, 11.6f, 210);
            Carpet(-5.6f, 13.6f, 0);
            Center("M:Table_Enfant", -5.6f, 13.6f, 0);
            Center("M:Chaise_Enfant", -5.6f, 13.0f, 0);
            Center("M:Chaise_Enfant", -5.6f, 14.2f, 180);
            Hang("K:Furnitures/Curtain_2x3", 'W', -10, 12.0f, 1.32f, 0.85f);
            Hang("K:Props/fancy_picture_frame_a", 'S', 10, -5.6f, 1.6f);
            PointLight("ChambreFille", new Vector3(-5.6f, H - 0.45f, 14f), new Color(1f, 0.62f, 0.62f), 1.2f, 6.5f);

            rep.AppendLine("## Chambre de garçon (bleue)");
            AgainstWall("M:Lit_Enfant_Bleu", 'E', 10, 2.0f);
            Center("M:Coffre_Jouets", 7.3f, 2.0f, 270);
            AgainstWall("Z:bookshelf_3", 'N', 9, 7.4f);
            AgainstWall("Z:drawer_4", 'S', 0, 4.6f);
            Stack("K:Props/cardboard_box", 2.1f, 0.7f, 0, 2);
            Center("A:Wood chair", 3.4f, 2.2f, 30);
            Center("M:Table_Enfant", 4.4f, 7.6f, 0);
            Center("M:Chaise_Enfant", 4.4f, 7.0f, 0);
            Carpet(5.6f, 4.4f, 0);
            var ball = Spawn("K:Props/american_football", grpObjets, 40); if (ball != null) { SetBottomCenter(ball, new Vector3(6.2f, 0.01f, 5.2f)); MakeGrabbable(ball); }
            Hang("K:Furnitures/Curtain_2x3", 'E', 10, 6.0f, 1.32f, 0.85f);
            PointLight("ChambreGarcon", new Vector3(5.6f, H - 0.45f, 4.5f), new Color(0.65f, 0.75f, 1f), 1.2f, 6.5f);

            rep.AppendLine("## Salle de jeux");
            AgainstWall("K:Furnitures/chinese_screen_panels", 'N', 18, 8.4f);
            AgainstWall("Z:small_sofa_2", 'E', 10, 13f);
            Center("K:Furnitures/Rockingchair", 6.4f, 15.4f, 140);
            Carpet(4.6f, 12.0f, 0);
            Center("M:Table_Enfant", 4.6f, 12.0f, 0);
            Center("M:Chaise_Enfant", 4.6f, 11.4f, 0);
            Center("M:Chaise_Enfant", 4.6f, 12.6f, 180);
            Center("M:Chaise_Enfant", 3.95f, 12.0f, 90);
            AgainstWall("M:Coffre_Jouets", 'S', 9, 8.0f);
            Center("Z:tea_table_2", 7.6f, 11.0f, 0);
            Hang("K:Props/fancy_picture_frame_b", 'S', 9, 4.0f, 1.6f);
            PointLight("SalleDeJeux", new Vector3(5.6f, H - 0.45f, 13.5f), new Color(0.9f, 0.95f, 0.7f), 1.0f, 6.5f);

            rep.AppendLine("## Couloir");
            var cons = AgainstWall("K:Furnitures/ClassicConsole", 'N', 18, -0.45f);
            On("K:Props/brass_candleholder_b", cons, 0, 0, true);
            AgainstWall("K:Props/potted_plant", 'S', 0, 0f);
            Hang("K:Props/fancy_picture_frame_a", 'W', -1.25f, 5.5f, 1.6f);
            Hang("K:Props/hanging_picture_frame_c", 'W', -1.25f, 11.0f, 1.6f);
            Hang("K:Props/fancy_picture_frame_a", 'E', 1.25f, 2.4f, 1.6f);
            Hang("K:Props/hanging_picture_frame_c", 'E', 1.25f, 8.0f, 1.6f);
            Carpet(0, 2.4f, 0); Carpet(0, 7.6f, 0);
            PointLight("Couloir_Sud", new Vector3(-0.6f, H - 0.45f, 4f), Warm, 0.9f, 6f);
            PointLight("Couloir_Nord", new Vector3(-0.6f, H - 0.45f, 13f), Warm, 0.9f, 6f);

            Spawns(true, true);
            SaveLevel(scene);
        }

        // ================================================================== 2e étage : grande chambre parentale, salle de bain, dressing, boudoir, débarras
        public static void BuildSecond()
        {
            Begin("SecondFloor");
            var scene = NewLevel(Second, new Vector3(0.5f, 0, 15.2f), 0);
            DefineShellBuffers(); DefineRoomBuffers();

            FloorWithHole(-10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "parquet");
            CeilingWithHole(H, -10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "plafond");
            WallX(0, -10, 10); WallX(18, -10, 10); WallZ(-10, 0, 18); WallZ(10, 0, 18);
            WallX(9, -10, 10, 0f);
            WallZ(-1.25f, 9, 18, 13.5f);
            WallZ(1.25f, 9, 18, 16.9f);
            WallZ(4, 0, 9, 2.5f, 7f);
            WallX(5, 4, 10);
            StairsUp(H);
            StairsDown(-Story, StoryRisers, SZ0);

            Room("carrelage", true, 4, 10, 0, 5, ('W', 2.5f)); TileFloor(4, 10, 0, 5);
            Room("vert", false, -10, -1.25f, 9, 18, ('E', 13.5f));
            FlushAll();

            SpawnDoor("Porte_ChambreParentale", new Vector3(0, 0, 9f), 0);
            SpawnDoor("Porte_SalleDeBain", new Vector3(4f, 0, 2.5f), 90);
            SpawnDoor("Porte_Dressing", new Vector3(4f, 0, 7f), 90);
            SpawnDoor("Porte_Boudoir", new Vector3(-1.25f, 0, 13.5f), 90);
            SpawnDoor("Porte_Debarras", new Vector3(1.25f, 0, 16.9f), 90);

            rep.AppendLine("## Chambre parentale");
            AgainstWall("K:Furnitures/GothicBed", 'W', -10, 4.5f);
            var t1 = AgainstWall("Z:tea_table_1", 'W', -10, 2.75f);
            AgainstWall("Z:tea_table_1", 'W', -10, 6.25f);
            On("K:Props/brass_candleholder_b", t1, 0, 0, true);
            Carpet(-6.2f, 4.5f, 90);
            AgainstWall("K:Furnitures/GothicCabinet", 'N', 9, -7.4f);
            AgainstWall("K:Furnitures/Vintage_Grantfather_Clock", 'N', 9, -4.6f);
            AgainstWall("F:MirrorComode", 'S', 0, -7.0f);
            AgainstWall("K:Furnitures/sofa_03_2k", 'S', 0, -2.6f);
            Center("F:Fotel3", -2.8f, 4.6f, 270);
            AgainstWall("Z:bookshelf_1", 'E', 4, 4.75f);
            AgainstWall("K:Furnitures/chinese_screen_panels", 'N', 9, 2.4f);
            Chandelier("K:Furnitures/Lights/Chandelier", -5.0f, 4.5f, H);
            Hang("K:Furnitures/Curtain_2x3", 'S', 0, -4.6f, 1.32f, 0.85f);
            Hang("K:Props/fancy_picture_frame_b", 'W', -10, 8.0f, 1.65f);
            PointLight("ChambreParentale", new Vector3(-5f, H - 0.45f, 4.5f), Warm, 1.6f, 7f);
            PointLight("ChambreParentale_Est", new Vector3(1.5f, H - 0.45f, 4.5f), Warm, 0.9f, 5f);

            const float tile = Face + 0.02f;
            rep.AppendLine("## Salle de bain");
            AgainstWall("M:Baignoire", 'E', 10, 2.5f, off: tile);
            AgainstWall("M:Lavabo", 'N', 5, 6.6f, off: tile);
            AgainstWall("M:WC", 'S', 0, 6.4f, off: tile);
            PointLight("SalleDeBain", new Vector3(7f, H - 0.45f, 2.5f), new Color(0.85f, 0.92f, 0.85f), 1.2f, 5.5f);

            rep.AppendLine("## Dressing");
            AgainstWall("K:Furnitures/GothicCabinet", 'E', 10, 7f);
            AgainstWall("F:MirrorComode2", 'N', 9, 6.6f);
            AgainstWall("F:SmallCloset", 'S', 5, 6.6f);
            Center("A:Iron chair", 7.6f, 6.3f, 30);
            PointLight("Dressing", new Vector3(7f, H - 0.45f, 7f), Warm, 0.8f, 5f);

            rep.AppendLine("## Boudoir (vert)");
            var desk = AgainstWall("K:Furnitures/Desk", 'N', 18, -6.0f);
            if (desk != null) Center("K:Furnitures/GreenChair", -6.0f, BoundsOf(desk).min.z - 0.65f, 0);
            On("K:Props/brass_candleholder_a", desk, -0.7f, 0, true);
            AgainstWall("Z:bookshelf_4", 'W', -10, 12.0f);
            AgainstWall("Z:bookshelf_4", 'W', -10, 14.0f);
            Center("K:Furnitures/ArmChair", -3.9f, 10.9f, 300);
            Center("K:Furnitures/WoodenTable", -5.6f, 11.4f, 0);
            Center("F:Fotel4", -7.5f, 10.4f, 60);
            Hang("K:Props/fancy_picture_frame_b", 'S', 9, -5.0f, 1.65f);
            PointLight("Boudoir", new Vector3(-5.6f, H - 0.45f, 13.5f), Warm, 1.1f, 6.5f);

            rep.AppendLine("## Débarras");
            AgainstWall("M:Drape_Armoire", 'E', 10, 12f);
            Center("M:Drape_Fauteuil", 6.0f, 15.0f, 200);
            Center("M:Drape_Table", 5.0f, 11.6f, 10);
            Stack("K:Props/cardboard_box", 8.9f, 16.8f, 10, 3);
            Stack("K:Props/cardboard_box", 8.4f, 16.9f, -20, 2);
            Center("A:Wheelchair", 3.4f, 12.6f, 120);
            AgainstWall("Z:drawer_4", 'S', 9, 7.4f);
            AgainstWall("F:SmallCloset", 'N', 18, 6.4f);
            AgainstWall("M:Malle", 'N', 18, 4.4f);
            PointLight("Debarras", new Vector3(5.6f, H - 0.45f, 13.5f), Warm, 0.7f, 6f);

            rep.AppendLine("## Palier");
            var cons = AgainstWall("K:Furnitures/ClassicConsole", 'N', 18, -0.45f);
            On("K:Props/brass_vase_a", cons, -0.2f, 0, true);
            Hang("K:Props/fancy_picture_frame_a", 'W', -1.25f, 10.9f, 1.6f);
            Hang("K:Props/hanging_picture_frame_c", 'W', -1.25f, 16.2f, 1.6f);
            PointLight("Palier", new Vector3(-0.6f, H - 0.45f, 13f), Warm, 0.9f, 6f);

            Spawns(true, true);
            SaveLevel(scene);
        }

        // ================================================================== grenier : grande pièce encombrée sous charpente apparente
        const float Ridge = 4.6f, Knee = 0.7f;
        static float RoofY(float x) => Ridge - (Ridge - Knee) / 10f * Mathf.Abs(x);

        public static void BuildAttic()
        {
            Begin("Attic");
            var scene = NewLevel(Attic, new Vector3(0.5f, 0, 15.2f), 0);
            DefineShellBuffers(); DefineRoomBuffers();

            FloorWithHole(-10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, SZ0, SZ1, "planches");
            // murs bas (jambettes) et pignons : dépassent dans le toit, invisibles de l'intérieur
            MinMax("murGrenier", -10.3f, 0, -0.2f, -10.0f, 1.3f, 18.2f);
            MinMax("murGrenier", 10.0f, 0, -0.2f, 10.3f, 1.3f, 18.2f);
            MinMax("murGrenier", -10.3f, 0, -0.3f, 10.3f, Ridge + 0.4f, 0.0f);
            MinMax("murGrenier", -10.3f, 0, 18.0f, 10.3f, Ridge + 0.4f, 18.3f);

            // toit : deux pans de planches (avec collider) sur les chevrons
            float slope = (Ridge - Knee) / 10f, ang = Mathf.Atan(slope) * Mathf.Rad2Deg, cos = Mathf.Cos(ang * Mathf.Deg2Rad);
            float halfLen = 10.5f / cos;
            foreach (var sgn in new[] { -1f, 1f })
            {
                float cx = sgn * 5.25f;
                RBox("toit", new Vector3(cx, RoofY(cx) + 0.025f / cos, 9f), new Vector3(halfLen, 0.05f, 18.8f), Quaternion.Euler(0, 0, -sgn * ang));
                // chevrons tous les 0,9 m
                for (float z = 0.45f; z < 18f; z += 0.9f)
                    RBox("poutre", new Vector3(sgn * 5.05f, RoofY(5.05f) - 0.08f / cos, z), new Vector3(10.1f / cos, 0.16f, 0.08f), Quaternion.Euler(0, 0, -sgn * ang));
                // pannes et poteaux
                float yp = RoofY(5f) - 0.16f / cos;
                MinMax("poutre", sgn * 5f - 0.08f, yp - 0.18f, 0f, sgn * 5f + 0.08f, yp, 18f);
                foreach (var z in new[] { 2f, 6.5f, 11f, 15.5f })
                    MinMax("poutre", sgn * 5f - 0.07f, 0, z - 0.07f, sgn * 5f + 0.07f, yp - 0.18f, z + 0.07f);
            }
            MinMax("poutre", -0.1f, Ridge - 0.28f, 0f, 0.1f, Ridge - 0.04f, 18f); // faîtière
            for (float z = 0.45f; z < 18f; z += 1.8f)                               // entraits retroussés (bas à 2,9 m)
            {
                float xt = (Ridge - 0.17f - 3.05f) / slope;
                MinMax("poutre", -xt, 2.9f, z - 0.05f, xt, 3.05f, z + 0.05f);
            }

            // garde-corps autour de la trémie (ouest, sud, est), ouverte au nord
            Railing(-0.165f, SZ0 - 0.035f, -0.165f, SZ1, true);
            Railing(-0.165f, SZ0 - 0.035f, SX1 + 0.045f, SZ0 - 0.035f, false);
            Railing(SX1 + 0.045f, SZ0 - 0.035f, SX1 + 0.045f, SZ1, true);
            Invisible("Garde_Tremie_Ouest", -0.2f, 0, SZ0 - 0.07f, -0.13f, 1.3f, SZ1);
            Invisible("Garde_Tremie_Sud", -0.2f, 0, SZ0 - 0.07f, SX1 + 0.08f, 1.3f, SZ0);
            Invisible("Garde_Tremie_Est", SX1, 0, SZ0 - 0.07f, SX1 + 0.08f, 1.3f, SZ1);
            StairsDown(-Story, StoryRisers, SZ0);

            // lucarne ronde du pignon nord (lueur de lune)
            var lune = Lit("M_Etage_Lune", null, new Color(0.05f, 0.07f, 0.1f), 0.9f);
            lune.EnableKeyword("_EMISSION"); lune.SetColor("_EmissionColor", new Color(0.12f, 0.17f, 0.28f)); EditorUtility.SetDirty(lune);
            var win = new GameObject("Oeil_de_boeuf"); win.transform.SetParent(root, false); cur = win;
            P(PrimitiveType.Cylinder, new Vector3(-3f, 2.6f, 17.97f), new Vector3(0.8f, 0.02f, 0.8f), lune, new Vector3(90, 0, 0));
            P(PrimitiveType.Cylinder, new Vector3(-3f, 2.6f, 17.95f), new Vector3(0.05f, 0.03f, 0.8f), matPoutre, new Vector3(90, 0, 0));
            P(PrimitiveType.Cylinder, new Vector3(-3f, 2.6f, 17.95f), new Vector3(0.8f, 0.03f, 0.05f), matPoutre, new Vector3(90, 0, 0));
            cur = null;
            PointLight("Lune", new Vector3(-3f, 2.4f, 17.2f), new Color(0.55f, 0.65f, 1f), 0.8f, 6f);
            FlushAll();

            rep.AppendLine("## Bric-à-brac (sud)");
            Center("M:Drape_Armoire", -5.4f, 2.2f, 30);
            Center("M:Drape_Fauteuil", -3.0f, 3.2f, 160);
            Center("M:Drape_Table", 3.0f, 2.6f, 10);
            Center("M:Malle", 6.6f, 1.6f, 0);
            Center("M:Malle", 7.0f, 4.2f, 80);
            Stack("K:Props/cardboard_box", -7.4f, 4.4f, 15, 2);
            Center("K:Props/cardboard_box", -7.6f, 5.2f, -10);
            Center("A:Wheelchair", 2.0f, 5.2f, 220);
            Center("K:Furnitures/Rockingchair", -1.4f, 1.6f, 30);
            AgainstWall("K:Furnitures/Vintage_Grantfather_Clock", 'S', 0, 4.4f, off: 0.02f);

            rep.AppendLine("## Bric-à-brac (milieu)");
            Center("A:Broken bed", -5.0f, 8.6f, 0);
            Center("Z:big_sofa_2", 4.4f, 8.0f, 180);
            Center("F:Closet3", 7.4f, 9.6f, 270);
            var malle = Center("M:Malle", -8.0f, 10.4f, 90);
            On("K:InteractablePrefabs/Lantern", malle, 0, 0.15f, true);
            Center("A:Iron chair", 2.0f, 9.8f, 45);
            Center("A:Broken iron chair", 3.2f, 10.8f, 200);
            var tab = Center("K:Props/fancy_picture_frame_b", -2.0f, 7.0f, 20);
            if (tab != null) { tab.transform.rotation = Quaternion.Euler(-14f, 20f, 0); SetBottomCenter(tab, new Vector3(-2.0f, 0.002f, 7.0f)); }

            rep.AppendLine("## Bric-à-brac (nord)");
            Center("Z:bookshelf_2", -3.6f, 13.5f, 90);
            Center("F:MirrorComode2", 3.6f, 16.6f, 200);
            Center("M:Drape_Armoire", 5.0f, 13.0f, 260);
            Stack("K:Props/cardboard_box", -6.4f, 15.4f, 5, 3);
            Center("K:Props/cardboard_box", -6.9f, 16.2f, 30);
            Center("K:Props/cardboard_box", -5.8f, 16.6f, -25);
            Center("M:Malle", 7.4f, 16.0f, 270);
            Center("K:Furnitures/chinese_screen_panels", -2.0f, 16.9f, 160);
            Center("A:Wood chair", 2.6f, 12.0f, 120);
            Center("A:Broken wooden chair", -2.0f, 11.0f, 70);
            var pot = Spawn("K:Props/brass_pot_a", grpObjets, 0); if (pot != null) { SetBottomCenter(pot, new Vector3(6.0f, 0.01f, 11.0f)); MakeGrabbable(pot); }

            Bulb("Grenier_Sud", 0.0f, 4.5f, Ridge - 0.28f, 3.25f, Warm, 1.3f, 7.5f);
            Bulb("Grenier_Milieu", -2.5f, 9.6f, RoofY(2.5f) - 0.2f, 3.0f, Warm, 1.0f, 6.5f);

            Spawns(true, false);
            SaveLevel(scene);
        }

        /// <summary>Garde-corps droit (balustres tous les 12 cm, main courante à 0,95 m).</summary>
        static void Railing(float xa, float za, float xb, float zb, bool alongZ)
        {
            float len = alongZ ? zb - za : xb - xa;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.12f));
            for (int i = 0; i <= n; i++)
            {
                float f = (float)i / n, x = Mathf.Lerp(xa, xb, f), z = Mathf.Lerp(za, zb, f);
                bool post = i == 0 || i == n;
                float s = post ? 0.045f : 0.018f;
                MinMax("rampe", x - s, 0, z - s, x + s, post ? 1.05f : 0.92f, z + s);
            }
            if (alongZ) { MinMax("rampe", xa - 0.03f, 0.92f, za, xa + 0.03f, 0.98f, zb); MinMax("rampe", xa - 0.025f, 0.08f, za, xa + 0.025f, 0.12f, zb); }
            else { MinMax("rampe", xa, 0.92f, za - 0.03f, xb, 0.98f, za + 0.03f); MinMax("rampe", xa, 0.08f, za - 0.025f, xb, 0.12f, za + 0.025f); }
        }

        // ================================================================== sous-sol : grande cave encombrée, plafond bas à poutres et tuyaux
        public static void BuildBasement()
        {
            Begin("Basement");
            var scene = NewLevel(Basement, new Vector3(0.5f, 0, 11.2f), 180);
            DefineShellBuffers(); DefineRoomBuffers();

            MinMax("beton", -10.2f, -0.1f, -0.2f, 10.2f, 0, 18.2f);
            SlabWithHole("plafondCave", HCave, -10.2f, 10.2f, -0.2f, 18.2f, SX0, SX1, CaveZ0, SZ1);
            wallUp = "brique"; wallLow = null; wallH = HCave;
            WallX(0, -10, 10); WallX(18, -10, 10); WallZ(-10, 0, 18); WallZ(10, 0, 18);
            // cage d'escalier maçonnée (ouverte au sud)
            float ez0 = CaveZ0 - Tread;
            MinMax("brique", SX0 - 0.2f, 0, ez0, SX0, HCave, SZ1 + 0.2f);
            MinMax("brique", SX1, 0, ez0, SX1 + 0.2f, HCave, SZ1 + 0.2f);
            MinMax("brique", SX0 - 0.2f, 0, SZ1, SX1 + 0.2f, HCave, SZ1 + 0.2f);
            wallUp = "papier"; wallLow = "lambris"; wallH = H;

            // piliers, poutres maîtresses (bas à 2,02 m), solives (bas à 2,08 m)
            foreach (var x in new[] { -5f, 5f }) foreach (var z in new[] { 4.5f, 9f, 13.5f })
                    MinMax("brique", x - 0.2f, 0, z - 0.2f, x + 0.2f, 2.02f, z + 0.2f);
            foreach (var z in new[] { 4.5f, 9f, 13.5f })
            {
                if (z > ez0 && z < SZ1 + 0.2f) { MinMax("poutre", -9.9f, 2.02f, z - 0.12f, SX0 - 0.2f, HCave, z + 0.12f); MinMax("poutre", SX1 + 0.2f, 2.02f, z - 0.12f, 9.9f, HCave, z + 0.12f); }
                else MinMax("poutre", -9.9f, 2.02f, z - 0.12f, 9.9f, HCave, z + 0.12f);
            }
            for (float x = -9.6f; x <= 9.61f; x += 0.6f)
            {
                if (x > SX0 - 0.25f && x < SX1 + 0.25f) { MinMax("poutre", x - 0.04f, 2.08f, -0.1f, x + 0.04f, HCave, ez0); MinMax("poutre", x - 0.04f, 2.08f, SZ1 + 0.2f, x + 0.04f, HCave, 18.1f); }
                else MinMax("poutre", x - 0.04f, 2.08f, -0.1f, x + 0.04f, HCave, 18.1f);
            }

            // volée montante dans la cage maçonnée, se perd dans le noir au-dessus du plafond
            Flight("Montee", CaveZ0, 0, CaveRisers, (HCave + 0.1f) / CaveRisers, true, false, true, true);
            // plafond bas (2,20) : rampe abaissée de 30 cm, sinon la tête du joueur (capsule 1,80 m) bute
            // contre le bord de la trémie en redescendant (testé en Play : bloqué à z 12,18 sans ce décalage)
            var rampe = grpInvisibles.Find("Montee_Rampe_Invisible");
            if (rampe != null) rampe.position += Vector3.down * 0.3f;
            float y1 = HCave + 3.4f;
            MinMax("noir", SX0 - 0.05f, HCave, CaveZ0, SX0, y1, SZ1);
            MinMax("noir", SX1, HCave, CaveZ0, SX1 + 0.05f, y1, SZ1);
            MinMax("noir", SX0 - 0.05f, HCave, CaveZ0 - 0.05f, SX1 + 0.05f, y1, CaveZ0);
            MinMax("noir", SX0 - 0.05f, HCave, SZ1, SX1 + 0.05f, y1, SZ1 + 0.05f);
            MinMax("noir", SX0 - 0.05f, y1, CaveZ0 - 0.05f, SX1 + 0.05f, y1 + 0.05f, SZ1 + 0.05f);
            Invisible("Fin_Montee", SX0, 1.0f, 13.85f, SX1, y1, 13.95f);
            // réserve à claire-voie (coin sud-est), porte ouverte côté ouest
            Def("claire", "Reserve_ClaireVoie", matPlanches, 1f / 1.2f, true);
            for (float z = 9.6f; z <= 13.2f; z += 0.16f)
                if (z < 11.0f || z > 12.0f) MinMax("claire", 5.97f, 0, z - 0.04f, 5.99f, 2.0f, z + 0.04f);
            for (float x = 6.0f; x <= 9.9f; x += 0.16f) MinMax("claire", x - 0.04f, 0, 9.57f, x + 0.04f, 2.0f, 9.59f);
            foreach (var y in new[] { 0.2f, 1.8f })
            {
                MinMax("claire", 5.99f, y, 9.6f, 6.03f, y + 0.08f, 11.0f);
                MinMax("claire", 5.99f, y, 12.0f, 6.03f, y + 0.08f, 13.2f);
                MinMax("claire", 6.0f, y, 9.59f, 9.9f, y + 0.08f, 9.63f);
            }
            MinMax("claire", 5.95f, 0, 10.96f, 6.05f, 2.02f, 11.04f); MinMax("claire", 5.95f, 0, 11.96f, 6.05f, 2.02f, 12.04f); // montants de porte
            FlushAll();

            // tuyaux (cuivre) le long du mur ouest et du mur nord, bas >= 2,0 m
            Pipe(new Vector3(-9.6f, 2.07f, 0.3f), new Vector3(-9.6f, 2.07f, 17.6f), 0.05f, matCuivre);
            Pipe(new Vector3(-9.6f, 2.12f, 17.55f), new Vector3(9.6f, 2.12f, 17.55f), 0.045f, matCuivre);
            Pipe(new Vector3(-8.5f, 2.05f, 16.0f), new Vector3(-8.5f, 2.05f, 17.55f), 0.06f, matMetal);
            Pipe(new Vector3(-8.5f, 1.9f, 16.0f), new Vector3(-8.5f, 2.1f, 16.0f), 0.06f, matMetal);
            Pipe(new Vector3(9.6f, 2.07f, 17.55f), new Vector3(9.6f, 2.07f, 2.0f), 0.04f, matMetal);

            const float off = T / 2 + 0.02f; // murs de brique sans lambris
            rep.AppendLine("## Cave");
            Center("M:Chaudiere", -8.5f, 16.0f, 0);
            PointLight("Chaudiere", new Vector3(-8.5f, 0.5f, 16.7f), new Color(1f, 0.45f, 0.15f), 1.3f, 4f);
            AgainstWall("M:Casier_Vin", 'E', 10, 14.0f, off: off);
            AgainstWall("M:Casier_Vin", 'E', 10, 15.4f, off: off);
            AgainstWall("M:Casier_Vin", 'E', 10, 16.8f, off: off);
            var e1 = AgainstWall("M:Etagere_Cave", 'S', 0, -7.0f, off: off);
            AgainstWall("M:Etagere_Cave", 'S', 0, -4.6f, off: off);
            AgainstWall("M:Etagere_Cave", 'W', -10, 6.4f, off: off);
            On("K:Props/brass_pot_b", e1, 0.3f, 0, true);
            AgainstWall("A:Wooden table", 'W', -10, 10.6f, off: off);
            Center("A:Iron chair", -7.7f, 10.6f, 270);
            Center("A:Broken wheelchair with blood", 3.4f, 3.0f, 140);
            Center("A:Broken bed", 7.0f, 2.0f, 0);
            var mt = Center("F:MetalTable", 3.2f, 15.6f, 0);
            On("K:InteractablePrefabs/Lantern", mt, -0.4f, 0, true);
            On("K:Props/wine_bottles_01_burgundy", mt, 0.2f, 0.1f, true);
            On("K:Props/wine_bottles_01_champagne", mt, 0.35f, -0.1f, true);
            AgainstWall("Z:drawer_1", 'N', 18, -4.4f, off: off);
            AgainstWall("F:SmallCloset", 'N', 18, 5.6f, off: off);
            Stack("K:Props/cardboard_box", -2.6f, 0.7f, 5, 3);
            Center("K:Props/cardboard_box", -2.0f, 0.8f, 30);
            Stack("K:Props/cardboard_box", 8.6f, 6.2f, -10, 2);
            Center("K:Props/cardboard_box", 8.7f, 6.9f, 20);
            Stack("K:Props/cardboard_box", -6.2f, 13.6f, 40, 2);
            Center("K:Furnitures/Rockingchair", -2.8f, 6.2f, 60);
            // bric-à-brac supplémentaire
            AgainstWall("M:Etagere_Cave", 'E', 10, 5.0f, off: off);
            AgainstWall("M:Etagere_Cave", 'E', 10, 7.0f, off: off);
            AgainstWall("K:Furnitures/GothicCommode", 'W', -10, 3.2f, off: off);
            AgainstWall("Z:drawer_2", 'N', 18, 1.6f, off: off);
            Center("M:Drape_Table", -4.5f, 3.2f, 15);
            Center("M:Drape_Fauteuil", -6.6f, 3.0f, 200);
            var c1 = Center("M:Caisse", -7.5f, 8.0f, 10); On("M:Caisse", c1, 0.05f, 0, false, 20);
            Center("M:Caisse", -6.35f, 8.3f, -15);
            Center("M:Caisse", 2.5f, 8.0f, 35);
            Center("M:Malle", -1.6f, 16.9f, 0);
            Center("A:Wooden table", 5.8f, 6.0f, 0);
            Center("A:Broken iron chair", 5.6f, 7.2f, 170);
            Stack("K:Props/cardboard_box", 2.2f, 1.0f, -20, 3);
            Stack("K:Props/cardboard_box", -9.0f, 13.8f, 10, 2);
            Stack("K:Props/cardboard_box", 7.6f, 17.0f, 0, 2);
            // dans la réserve
            AgainstWall("M:Drape_Armoire", 'E', 10, 10.6f, off: off);
            Center("M:Caisse", 7.0f, 10.3f, 5);
            Center("M:Caisse", 6.9f, 12.7f, -10);
            Center("M:Malle", 8.4f, 12.7f, 0);

            Bulb("Cave_1", -5f, 2.4f, HCave, 2.05f, new Color(1f, 0.8f, 0.5f), 1.1f, 6.5f);
            Bulb("Cave_2", 5f, 6.8f, HCave, 2.05f, new Color(1f, 0.8f, 0.5f), 1.0f, 6.5f);
            Bulb("Cave_3", -5f, 11.2f, HCave, 2.05f, new Color(1f, 0.8f, 0.5f), 0.9f, 6.5f);
            Bulb("Cave_4", 5f, 16.0f, HCave, 2.05f, new Color(1f, 0.8f, 0.5f), 0.9f, 6.5f);

            var g = Group("Spawns");
            var s = new GameObject("Spawn_FromAbove").transform; s.SetParent(g, false); s.SetPositionAndRotation(new Vector3(0.5f, 0, 11.2f), Quaternion.Euler(0, 180, 0));
            rep.AppendLine("Repère : Spawn_FromAbove (0,5 ; 0 ; 11,2) regard sud (pas de Spawn_FromBelow au sous-sol).");
            SaveLevel(scene);
        }
    }
}
