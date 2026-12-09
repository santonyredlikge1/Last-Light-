using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Place les meubles / objets / lustres de FpsHorrorKit dans la villa d'origine.
    /// Les pièces sont des rectangles en coordonnées locales de Pref_Villa1_B (grille 4 m, RDC sol y=1, étage y=8).
    /// Un meuble "contre un mur" est posé par lancer de rayon depuis le centre de la pièce : si le rayon traverse
    /// une ouverture (porte) ou bute trop tôt (escalier, colonne), on décale le long du mur.
    /// Les scripts FPS du kit sont retirés des instances (non adaptés à la VR). Tout est sous Grande_Maison_Villa1/Meubles.
    /// Relancer l'outil remplace l'habillage précédent.
    /// </summary>
    public static partial class VillaDeco
    {
        const string P = "Assets/ThirdParty/FpsHorrorKit/Prefabs/";
        static Transform villa, root, roomGrp;
        static readonly List<Bounds> placed = new List<Bounds>();
        static StringBuilder rep;
        static int ok, fail;

        struct Rm { public string name; public float y, x0, z0, x1, z1; public Rm(string n, float y, float a, float b, float c, float d) { name = n; this.y = y; x0 = a; z0 = b; x1 = c; z1 = d; } }

        [MenuItem("Last Light/Villa/Habiller avec FpsHorrorKit")]
        public static void Decorate()
        {
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            villa = FindVilla(scene);
            var house = villa.parent;
            var meubles = house.Find("Meubles");
            if (meubles == null) { meubles = new GameObject("Meubles").transform; meubles.SetParent(house, false); }
            var old = meubles.Find("Habillage_FpsHorrorKit"); if (old != null) Object.DestroyImmediate(old.gameObject);
            root = new GameObject("Habillage_FpsHorrorKit").transform; root.SetParent(meubles, true);
            placed.Clear(); rep = new StringBuilder(); ok = fail = 0; Random.InitState(42);
            Physics.SyncTransforms();

            // ------------------------------------------------ RDC (sol y = 1)
            var salon = Room(new Rm("Salon", 1, 0, 8, 12, 16));
            Wall("Furnitures/sofa_03_2k", salon, 'W', 0.5f);
            Center("Furnitures/Carpet_2x2", salon, 0.25f, 0.5f, 0, carpet: true);
            var ct = Center("Furnitures/WoodenTable", salon, 0.27f, 0.5f, 90);
            On("Props/brass_candleholder_c 1", ct, 0, 0); On("Props/wooden_bowl_a", ct, 0.5f, 0.2f);
            Wall("Furnitures/ArmChair", salon, 'N', 0.3f); Wall("Furnitures/ArmChair", salon, 'N', 0.55f);
            Center("Furnitures/Rockingchair", salon, 0.7f, 0.35f, 220);
            var cs = Wall("Furnitures/ClassicConsole", salon, 'E', 0.2f); On("Props/brass_vase_a", cs, -0.3f, 0); On("Props/fancy_picture_frame_a", cs, 0.25f, 0, standing: true);
            Wall("Furnitures/Vintage_Grantfather_Clock", salon, 'W', 0.1f);
            WallAny("Props/potted_plant", salon, ('N', 0.04f), ('N', 0.9f), ('S', 0.6f));
            Hang("Props/fancy_picture_frame_b", salon, 'W', 0.5f, 2.1f);
            Chandelier(salon, 0.4f, 0.5f, true);

            var hall = Room(new Rm("Hall", 1, 12, 8, 16, 16));
            Center("Furnitures/Carpet_2x2", hall, 0.5f, 0.55f, 0, carpet: true);
            Wall("Furnitures/Vintage_Grantfather_Clock", hall, 'W', 0.25f);
            Wall("Props/potted_plant", hall, 'E', 0.85f);
            var hc = Wall("Furnitures/GothicCommode", hall, 'E', 0.6f); On("Props/brass_candleholder_a", hc, -0.3f, 0); On("Props/vintage_pocket_watch", hc, 0.2f, 0);
            Hang("Props/hanging_picture_frame_c", hall, 'W', 0.6f, 1.9f);
            Chandelier(hall, 0.5f, 0.5f, true);

            var sam = Room(new Rm("Salle_A_Manger", 1, 16, 4, 28, 16));
            var dt = Center("Furnitures/DiningTable", sam, 0.5f, 0.55f, 0);
            if (dt != null)
            {
                var c = dt.transform.position; var b = BoundsOf(dt);
                foreach (var dx in new[] { -1.2f, 1.2f })
                {
                    foreach (var sgn in new[] { -1f, 1f })
                        AtWorldAny("Furnitures/GreenChair", sam, sgn < 0 ? 0 : 180, new[] { 0.45f, 0.6f, 0.75f, 0.9f }
                            .SelectMany(g => new[] { dx, dx * 0.8f, dx * 1.2f }.Select(x => c + villa.TransformDirection(new Vector3(x, 0, sgn * (b.extents.z + g))))).ToArray());
                }
                AtWorld("Furnitures/GreenChair", sam, c + villa.TransformDirection(new Vector3(-b.extents.x - 0.5f, 0, 0)), 90);
                AtWorld("Furnitures/GreenChair", sam, c + villa.TransformDirection(new Vector3(b.extents.x + 0.5f, 0, 0)), 270);
                On("Props/brass_candleholder_c 1", dt, 0, 0);
                On("Props/carved_wooden_plate", dt, -1.2f, -0.45f); On("Props/carved_wooden_plate", dt, 1.2f, -0.45f);
                On("Props/carved_wooden_plate", dt, -1.2f, 0.45f); On("Props/carved_wooden_plate", dt, 1.2f, 0.45f);
                On("Props/brass_goblet_a", dt, -0.9f, -0.35f); On("Props/brass_goblet_b", dt, 0.9f, 0.4f); On("Props/brass_goblet_c", dt, 1.5f, -0.3f);
                On("Props/wine_bottles_01_bordeaux", dt, 0.5f, 0.1f); On("Props/wooden_bowl_a", dt, -0.5f, 0.1f);
            }
            Wall("Furnitures/VintageCabinet", sam, 'E', 0.25f);
            WallAny("Furnitures/GothicCabinet", sam, ('S', 0.8f), ('S', 0.3f), ('N', 0.5f));
            Wall("Furnitures/chinese_screen_panels", sam, 'E', 0.85f);
            Hang("Props/fancy_picture_frame_a", sam, 'W', 0.15f, 1.9f); Hang("Props/fancy_picture_frame_b", sam, 'W', 0.85f, 2.0f);
            Chandelier(sam, 0.5f, 0.55f, true);

            var cui = Room(new Rm("Cuisine", 1, 16, -4, 28, 4));
            var kt = Center("Furnitures/WoodenTable", cui, 0.45f, 0.5f, 0);
            On("Props/brass_pot_a", kt, -0.5f, 0); On("Props/brass_pot_b", kt, 0.4f, 0.1f);
            On("Props/wine_bottles_01_alsace", kt, 0.1f, -0.25f); On("Props/wine_bottles_01_burgundy", kt, 0.2f, -0.3f);
            Center("Furnitures/GreenChair", cui, 0.45f, 0.75f, 160);
            Wall("Furnitures/VintageCabinet", cui, 'E', 0.5f);
            for (int i = 0; i < 4; i++) WallAny("Props/cardboard_box", cui, ('S', 0.08f + i * 0.06f), ('W', 0.15f + i * 0.08f));
            Stack("Props/cardboard_box", cui, 2);
            Wall("Props/wine_bottles_01_champagne", cui, 'N', 0.9f);

            var bur = Room(new Rm("Bureau", 1, 8, -4, 16, 0));
            var desk = Wall("Furnitures/Desk", bur, 'S', 0.5f);
            if (desk != null)
            {
                On("Props/brass_candleholder_b", desk, -0.8f, 0); On("Props/Carved_Wooden_Elephant", desk, 0.5f, 0.1f);
                On("Props/vintage_pocket_watch", desk, 0.1f, 0.1f); On("Props/brass_goblet_a", desk, 0.9f, -0.1f);
                AtWorld("Furnitures/GreenChair", bur, desk.transform.position + villa.TransformDirection(new Vector3(0, 0, BoundsOf(desk).extents.z + 0.6f)), 180);
            }
            Wall("Furnitures/GothicCabinet", bur, 'E', 0.5f);
            Hang("Props/hanging_picture_frame_c", bur, 'S', 0.15f, 1.9f);

            var bib = Room(new Rm("Bibliotheque", 1, 0, -4, 8, 0));
            Wall("Furnitures/VintageCabinet", bib, 'S', 0.45f);
            WallAny("Furnitures/GothicCabinet", bib, ('W', 0.5f), ('N', 0.5f), ('S', 0.85f), ('E', 0.5f));
            Center("Furnitures/ArmChair", bib, 0.78f, 0.5f, 200);
            Wall("Props/potted_plant", bib, 'E', 0.15f);

            // ------------------------------------------------ Étage (sol y = 8)
            var ch1 = Room(new Rm("Chambre_1", 8, 0, 8, 12, 16));
            Wall("Furnitures/GothicBed", ch1, 'W', 0.5f);
            Center("Furnitures/Carpet_2x2", ch1, 0.38f, 0.5f, 0, carpet: true);
            var c1 = Wall("Furnitures/GothicCommode", ch1, 'N', 0.25f); On("Props/brass_candleholder_a", c1, 0.3f, 0); On("Props/fancy_picture_frame_a", c1, -0.2f, 0, standing: true);
            WallAny("Furnitures/GothicCabinet", ch1, ('E', 0.3f), ('E', 0.75f), ('S', 0.5f), ('N', 0.7f));
            Center("Furnitures/Rockingchair", ch1, 0.7f, 0.3f, 210);
            Chandelier(ch1, 0.4f, 0.5f, true, "Furnitures/Lights/Lantern_Chandelier");

            var ch2 = Room(new Rm("Chambre_2", 8, 20, 8, 28, 16));
            Wall("Furnitures/GothicBed", ch2, 'E', 0.5f);
            var c2 = WallAny("Furnitures/GothicCommode", ch2, ('S', 0.3f), ('S', 0.7f), ('N', 0.6f), ('W', 0.3f)); On("Props/brass_vase_c", c2, 0, 0);
            Wall("Furnitures/VintageCabinet", ch2, 'W', 0.8f);
            Center("Furnitures/ArmChair", ch2, 0.3f, 0.75f, 140);
            Wall("Props/potted_plant", ch2, 'N', 0.1f);
            Chandelier(ch2, 0.5f, 0.5f, false, "Furnitures/Lights/Lantern_Chandelier");

            var ch3 = Room(new Rm("Chambre_3", 8, 20, -4, 28, 4));
            Wall("Furnitures/GothicBed", ch3, 'E', 0.5f);
            Center("Furnitures/Rockingchair", ch3, 0.35f, 0.3f, 30);
            Wall("Furnitures/GothicCommode", ch3, 'W', 0.75f);
            Wall("Furnitures/chinese_screen_panels", ch3, 'N', 0.8f);
            Center("Furnitures/Carpet_2x2", ch3, 0.6f, 0.5f, 0, carpet: true);
            Chandelier(ch3, 0.5f, 0.5f, false, "Furnitures/Lights/Lantern_Chandelier");

            var deb = Room(new Rm("Debarras", 8, 0, 0, 4, 8));
            for (int i = 0; i < 5; i++) Wall("Props/cardboard_box", deb, 'W', 0.1f + i * 0.08f);
            Stack("Props/cardboard_box", deb, 3);
            WallAny("Props/american_football", deb, ('N', 0.5f), ('E', 0.4f), ('S', 0.5f));
            Wall("Furnitures/GothicCommode", deb, 'E', 0.85f);

            var cou = Room(new Rm("Couloir_Etage", 8, 12, -4, 20, 8));
            var cc = Wall("Furnitures/ClassicConsole", cou, 'E', 0.6f); On("Props/brass_candleholder_b", cc, 0, 0);
            Wall("Furnitures/Vintage_Grantfather_Clock", cou, 'E', 0.15f);
            Hang("Props/fancy_picture_frame_b", cou, 'E', 0.85f, 2.0f);
            Chandelier(cou, 0.5f, 0.6f, true, "Furnitures/Lights/Lantern_Chandelier");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText("Logs/villa_deco.txt", $"placés {ok}, échecs {fail}\n" + rep);
            Debug.Log($"[Villa] Habillage : {ok} objets placés, {fail} échecs (Logs/villa_deco.txt)");
        }

        // ------------------------------------------------------------------ placement helpers
        static Rm Room(Rm r) { roomGrp = new GameObject("Piece_" + r.name).transform; roomGrp.SetParent(root, false); roomGrp.position = villa.position; roomGrp.rotation = villa.rotation; rep.AppendLine("## " + r.name); return r; }

        static Vector3 L(float x, float y, float z) => villa.TransformPoint(x, y, z);
        static Vector3 Dir(char w) => villa.TransformDirection(w == 'N' ? Vector3.forward : w == 'S' ? Vector3.back : w == 'E' ? Vector3.right : Vector3.left);

        static GameObject Spawn(string prefab, float yawLocal)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(P + prefab + ".prefab");
            if (src == null) { rep.AppendLine("  introuvable : " + prefab); fail++; return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, roomGrp);
            go.transform.rotation = villa.rotation * Quaternion.Euler(0, yawLocal, 0);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Namespace == "FpsHorrorKit") Object.DestroyImmediate(mb);
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            return go;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        /// <summary>Pose l'objet pour que le bas-centre de ses bounds soit en "target" ; vérifie murs et autres meubles.</summary>
        static bool Put(GameObject go, Vector3 target, bool carpet = false, bool ignoreFurniture = false)
        {
            go.transform.position = target;
            var b = BoundsOf(go);
            go.transform.position += target - new Vector3(b.center.x, b.min.y, b.center.z);
            b = BoundsOf(go);
            if (carpet) { b.center += Vector3.up * 0.02f; }
            var shrink = new Bounds(b.center + Vector3.up * 0.05f, b.size - new Vector3(0.12f, 0.12f, 0.12f));
            foreach (var c in Physics.OverlapBox(shrink.center, Vector3.Max(shrink.extents, Vector3.one * 0.01f), Quaternion.identity))
            {
                if (c.transform.IsChildOf(go.transform) || c.transform.IsChildOf(root)) continue;
                if (c.bounds.size.y < 0.6f && c.bounds.max.y < b.min.y + 0.15f) continue; // sol
                if (c.bounds.max.y <= shrink.min.y + 0.02f) continue;
                return false;
            }
            if (!carpet && !ignoreFurniture && placed.Any(p => p.Intersects(shrink))) return false;
            return true;
        }

        static void Keep(GameObject go, string what, bool carpet = false)
        {
            if (!carpet) placed.Add(BoundsOf(go));
            ok++; rep.AppendLine($"  {what} @ {villa.InverseTransformPoint(go.transform.position):F1}");
        }

        static GameObject Wall(string prefab, Rm r, char w, float t) => WallAny(prefab, r, (w, t));

        /// <summary>Essaie plusieurs murs / positions dans l'ordre ; un seul échec loggé si aucune ne convient.</summary>
        static GameObject WallAny(string prefab, Rm r, params (char w, float t)[] opts)
        {
            foreach (var (w, t) in opts)
            {
                var go = Spawn(prefab, w == 'N' ? 180 : w == 'S' ? 0 : w == 'E' ? 270 : 90); // face vers l'intérieur de la pièce (+Z du modèle)
                if (go == null) return null;
                var depth = Vector3.Dot(BoundsOf(go).size, new Vector3(Mathf.Abs(Dir(w).x), 0, Mathf.Abs(Dir(w).z)));
                foreach (var dt in new[] { 0f, 0.06f, -0.06f, 0.12f, -0.12f, 0.18f, -0.18f, 0.25f, -0.25f })
                {
                    float tt = t + dt; if (tt < 0.03f || tt > 0.97f) continue;
                    if (!WallHit(r, w, tt, 1.0f, out var hit)) continue;
                    if (Put(go, hit - Dir(w) * (depth / 2 + 0.04f), false)) { SnapFloor(go, r); Keep(go, $"{prefab} mur {w} t={tt:F2}"); return go; }
                }
                Object.DestroyImmediate(go);
            }
            fail++; rep.AppendLine("  ÉCHEC placement : " + prefab); return null;
        }

        static bool WallHit(Rm r, char w, float t, float h, out Vector3 point)
        {
            point = default;
            float cx = (r.x0 + r.x1) / 2, cz = (r.z0 + r.z1) / 2;
            Vector3 o = (w == 'N' || w == 'S') ? L(Mathf.Lerp(r.x0, r.x1, t), r.y + h, cz) : L(cx, r.y + h, Mathf.Lerp(r.z0, r.z1, t));
            float expect = (w == 'N' || w == 'S') ? (r.z1 - r.z0) / 2 : (r.x1 - r.x0) / 2;
            if (!Physics.Raycast(o, Dir(w), out var hit, expect + 1.5f)) return false;        // ouverture
            if (hit.transform.IsChildOf(root)) return false;
            if (hit.distance > expect + 0.6f || hit.distance < expect - 0.8f) return false;   // porte / escalier / colonne
            point = new Vector3(hit.point.x, L(0, r.y, 0).y, hit.point.z);
            return true;
        }

        static void SnapFloor(GameObject go, Rm r)
        {
            var b = BoundsOf(go);
            if (Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.5f, b.center.z), Vector3.down, out var hit, 1.5f) && !hit.transform.IsChildOf(root))
                go.transform.position += Vector3.up * (hit.point.y - b.min.y);
        }

        static GameObject Center(string prefab, Rm r, float fx, float fz, float yaw, bool carpet = false)
        {
            var go = Spawn(prefab, yaw); if (go == null) return null;
            foreach (var d in new[] { Vector2.zero, new Vector2(0.05f, 0), new Vector2(-0.05f, 0), new Vector2(0, 0.05f), new Vector2(0, -0.05f), new Vector2(0.1f, 0.1f), new Vector2(-0.1f, -0.1f) })
            {
                var p = L(Mathf.Lerp(r.x0, r.x1, fx + d.x), r.y + 0.01f, Mathf.Lerp(r.z0, r.z1, fz + d.y));
                if (Put(go, p, carpet)) { SnapFloor(go, r); Keep(go, $"{prefab} centre", carpet); return go; }
            }
            Fail(go, prefab); return null;
        }

        static void AtWorld(string prefab, Rm r, Vector3 p, float yaw) => AtWorldAny(prefab, r, yaw, p);

        static void AtWorldAny(string prefab, Rm r, float yaw, params Vector3[] ps)
        {
            var go = Spawn(prefab, yaw); if (go == null) return;
            foreach (var p in ps)
                if (Put(go, new Vector3(p.x, L(0, r.y + 0.01f, 0).y, p.z))) { SnapFloor(go, r); Keep(go, prefab + " (autour)"); return; }
            Fail(go, prefab);
        }

        static void On(string prefab, GameObject support, float dx, float dz, bool standing = false)
        {
            if (support == null) return;
            var go = Spawn(prefab, support.transform.eulerAngles.y - villa.eulerAngles.y + (standing ? 0 : Random.Range(-40f, 40f)));
            if (go == null) return;
            var b = BoundsOf(support);
            var p = new Vector3(b.center.x, b.max.y, b.center.z) + support.transform.right * dx + support.transform.forward * dz;
            go.transform.position = p;
            var gb = BoundsOf(go); go.transform.position += p - new Vector3(gb.center.x, gb.min.y, gb.center.z);
            ok++; rep.AppendLine($"  {prefab} sur {support.name}");
        }

        static void Hang(string prefab, Rm r, char w, float t, float h)
        {
            var go = Spawn(prefab, w == 'N' ? 180 : w == 'S' ? 0 : w == 'E' ? 270 : 90); if (go == null) return;
            foreach (var dt in new[] { 0f, 0.08f, -0.08f, 0.16f, -0.16f })
            {
                float tt = t + dt;
                if (!WallHit(r, w, tt, h, out var p) || !WallHit(r, w, tt, h - 0.5f, out _) || !WallHit(r, w, tt, h + 0.5f, out _)) continue;
                var b = BoundsOf(go);
                float depth = Vector3.Dot(b.size, new Vector3(Mathf.Abs(Dir(w).x), 0, Mathf.Abs(Dir(w).z)));
                go.transform.position += (p - Dir(w) * (depth / 2 + 0.01f) + Vector3.up * (r.y + h - L(0, r.y, 0).y)) - b.center;
                Keep(go, $"{prefab} accroché {w}"); return;
            }
            Fail(go, prefab);
        }

        static void Stack(string prefab, Rm r, int n)
        {
            var last = roomGrp.Cast<Transform>().LastOrDefault(t => t.name.StartsWith(Path.GetFileName(prefab)));
            for (int i = 0; i < n && last != null; i++)
            {
                var go = Spawn(prefab, Random.Range(-20f, 20f));
                var b = BoundsOf(last.gameObject);
                var p = new Vector3(b.center.x, b.max.y, b.center.z);
                go.transform.position = p; var gb = BoundsOf(go); go.transform.position += p - new Vector3(gb.center.x, gb.min.y, gb.center.z);
                ok++; rep.AppendLine($"  {prefab} empilé"); last = go.transform;
            }
        }

        static void Chandelier(Rm r, float fx, float fz, bool light, string prefab = "Furnitures/Lights/Chandelier")
        {
            var go = Spawn(prefab, 0); if (go == null) return;
            var p = L(Mathf.Lerp(r.x0, r.x1, fx), r.y + 2f, Mathf.Lerp(r.z0, r.z1, fz));
            float ceil = Physics.Raycast(p, Vector3.up, out var hit, 8f) ? hit.point.y : p.y + 4.5f;
            var b = BoundsOf(go);
            go.transform.position += new Vector3(p.x, ceil - 0.05f, p.z) - new Vector3(b.center.x, b.max.y, b.center.z);
            if (light)
            {
                var lg = new GameObject("Lumiere_Lustre"); lg.transform.SetParent(go.transform, false);
                lg.transform.position = BoundsOf(go).center + Vector3.down * 0.3f;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.42f);
                l.intensity = 1.3f; l.range = 7f; l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
            }
            Keep(go, prefab + (light ? " + lumière" : ""));
        }

        static void Fail(GameObject go, string prefab) { fail++; rep.AppendLine("  ÉCHEC placement : " + prefab); Object.DestroyImmediate(go); }

        // ------------------------------------------------------------------ captures de contrôle
        [MenuItem("Last Light/Villa/Captures de l'habillage")]
        public static void CapturesDeco()
        {
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            villa = FindVilla(scene);
            var cam = TmpCam(out var lg);
            var all = villa.parent.GetComponentsInChildren<Renderer>(true);
            foreach (var (cut, name) in new[] { (6.5f, "rdc"), (13.5f, "etage") })
            {
                foreach (var r in all) r.enabled = villa.InverseTransformPoint(r.bounds.center).y < cut && Mathf.Min(villa.InverseTransformPoint(r.bounds.min).y, villa.InverseTransformPoint(r.bounds.max).y) < cut - 1f;
                cam.orthographic = true; cam.orthographicSize = 12f; cam.farClipPlane = 200;
                cam.transform.position = villa.TransformPoint(14, 60, 6); cam.transform.rotation = villa.rotation * Quaternion.Euler(90, 0, 0);
                Shot(cam, $"Logs/villa_deco_{name}.png", 1600, 1200);
            }
            foreach (var r in all) r.enabled = true;
            cam.orthographic = false; cam.fieldOfView = 70; cam.nearClipPlane = 0.05f;
            foreach (var (n, pos, look) in new[] {
                ("salon", new Vector3(10.5f, 2.7f, 9f), new Vector3(2f, 1.5f, 13f)),
                ("salle", new Vector3(17f, 2.8f, 5f), new Vector3(23f, 1.2f, 11f)),
                ("hall", new Vector3(14f, 2.6f, 15.2f), new Vector3(14f, 1.5f, 8f)),
                ("chambre1", new Vector3(11f, 9.7f, 9f), new Vector3(2f, 8.5f, 12f)),
                ("cuisine", new Vector3(27f, 2.6f, 3.5f), new Vector3(19f, 1.2f, -2f)) })
            {
                cam.transform.position = villa.TransformPoint(pos); cam.transform.LookAt(villa.TransformPoint(look));
                Shot(cam, $"Logs/villa_deco_{n}.png", 1280, 800);
            }
            Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(lg);
            Debug.Log("[Villa] Captures habillage écrites");
        }
    }
}
