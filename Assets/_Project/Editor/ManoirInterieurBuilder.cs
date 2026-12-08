using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace LastLight.Village.EditorTools
{
    /// <summary>
    /// Génère la scène « ManoirInterieur » : intérieur du manoir, plafond bas (2,60 m), 8 pièces sur un niveau,
    /// portes FpsHorrorKit animées (script Door), meubles du kit, objets attrapables en VR (XRGrabInteractable),
    /// joueur VR (XR Origin) + joueur clavier/souris (DesktopPlayer). La porte d'entrée ramène au village.
    ///
    /// Plan (x vers l'est, z vers le nord, en mètres) :
    ///   z 13..18 : Bibliothèque (x -10..-1.25) | Couloir | Bureau (x 1.25..10)
    ///   z  8..13 : Salle à manger              | Couloir | Chambre
    ///   z  0..8  : Salon (x -10..-3) | Hall (x -3..3) | Cuisine (x 3..10)   — porte d'entrée au sud du hall
    /// </summary>
    public static class ManoirInterieurBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Manor_GroundFloor.unity";
        public const string SceneName = "Manor_GroundFloor";
        const string Dir = "Assets/_Project/Materials/Manoir";
        const string Kit = "Assets/ThirdParty/FpsHorrorKit/Prefabs/";
        const string DoorPrefab = Kit + "Doors/GothicDoor.prefab";
        const string RigPath = "Assets/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";

        const float H = 2.6f;        // hauteur sous plafond
        const float T = 0.2f;        // épaisseur des murs
        const float Lambris = 0.9f;  // hauteur du soubassement en bois
        const float Face = T / 2 + 0.03f; // distance ligne de mur -> face intérieure (lambris compris)

        static Transform root, grpMeubles, grpObjets, grpPortes, grpLumieres;
        static Material matPapier, matLambris, matParquet, matPlafond;
        static float doorScale, doorYaw, openW, openH;
        static SceneLoader loader;
        static MessageUI messageUI;
        static Door porteBureau;
        static readonly StringBuilder rep = new StringBuilder();

        // ------------------------------------------------------------------ point d'entrée
        [MenuItem("Last Light/Manoir intérieur/Construire la scène")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            rep.Clear();
            Directory.CreateDirectory(Dir + "/Generated");
            MakeMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("Manoir").transform;
            grpMeubles = Group("Meubles"); grpObjets = Group("Objets_Attrapables"); grpPortes = Group("Portes"); grpLumieres = Group("Lumieres");

            loader = new GameObject("SceneLoader").AddComponent<SceneLoader>();
            new GameObject("XR Interaction Manager", typeof(XRInteractionManager));

            Messages();
            MeasureDoor();
            BuildShell();
            Furnish();
            Lights();
            Players(new Vector3(0, 0, 1.6f));

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath);
            AddToBuild(ManoirAnalyse.ScenePath);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/manoir_interieur.txt", rep.ToString());
            Debug.Log("[Manoir] Scène construite : " + ScenePath + " (rapport : Logs/manoir_interieur.txt)");
        }

        static Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

        // ------------------------------------------------------------------ murs, sol, plafond
        struct Op { public float at, w, h; public Op(float a, float ww, float hh) { at = a; w = ww; h = hh; } }

        static readonly List<(Vector3 c, Vector3 s)> boxPapier = new List<(Vector3, Vector3)>(), boxLambris = new List<(Vector3, Vector3)>();

        static void BuildShell()
        {
            boxPapier.Clear(); boxLambris.Clear();
            var o = new Op[0];
            // murs extérieurs
            WallX(0, -10, 10, DoorOp(0));                // sud : porte d'entrée
            WallX(18, -10, 10, o);                     // nord
            WallZ(-10, 0, 18, o);                      // ouest
            WallZ(10, 0, 18, o);                       // est
            // cloisons
            WallZ(-3, 0, 8, DoorOp(4));                  // hall | salon
            WallZ(3, 0, 8, DoorOp(4));                   // hall | cuisine
            WallX(8, -10, 10, DoorOp(0));                // hall | couloir (et salon/salle, cuisine/chambre)
            WallZ(-1.25f, 8, 18, DoorOp(10.5f), DoorOp(15.5f));
            WallZ(1.25f, 8, 18, DoorOp(10.5f), DoorOp(15.5f));
            WallX(13, -10, -1.25f, o);
            WallX(13, 1.25f, 10, o);

            MeshObject("Murs_PapierPeint", boxPapier, matPapier, 1f / 1.2f);
            MeshObject("Murs_Lambris", boxLambris, matLambris, 1f / 1.0f);
            MeshObject("Sol_Parquet", new List<(Vector3, Vector3)> { (new Vector3(0, -0.05f, 9), new Vector3(20.4f, 0.1f, 18.4f)) }, matParquet, 1f / 2f);
            MeshObject("Plafond", new List<(Vector3, Vector3)> { (new Vector3(0, H + 0.05f, 9), new Vector3(20.4f, 0.1f, 18.4f)) }, matPlafond, 1f / 2.5f);

            // portes (mêmes positions que les ouvertures)
            SpawnDoor("Porte_Entree", new Vector3(0, 0, 0), 0, Path.GetFileNameWithoutExtension(ManoirAnalyse.ScenePath));
            SpawnDoor("Porte_Salon", new Vector3(-3, 0, 4), 90, null);
            SpawnDoor("Porte_Cuisine", new Vector3(3, 0, 4), 90, null);
            SpawnDoor("Porte_Couloir", new Vector3(0, 0, 8), 0, null);
            SpawnDoor("Porte_SalleAManger", new Vector3(-1.25f, 0, 10.5f), 90, null);
            SpawnDoor("Porte_Bibliotheque", new Vector3(-1.25f, 0, 15.5f), 90, null);
            SpawnDoor("Porte_Chambre", new Vector3(1.25f, 0, 10.5f), 90, null);
            porteBureau = SpawnDoor("Porte_Bureau", new Vector3(1.25f, 0, 15.5f), 90, null, locked: true);
        }

        static Op DoorOp(float at) => new Op(at, openW, openH);

        // mur le long de X (z constant)
        static void WallX(float z, float x0, float x1, params Op[] ops) =>
            Segments(x0, x1, ops, (a, b, y0, y1, th) => new Vector3((a + b) / 2, (y0 + y1) / 2, z), (a, b, y0, y1, th) => new Vector3(b - a, y1 - y0, th));

        // mur le long de Z (x constant)
        static void WallZ(float x, float z0, float z1, params Op[] ops) =>
            Segments(z0, z1, ops, (a, b, y0, y1, th) => new Vector3(x, (y0 + y1) / 2, (a + b) / 2), (a, b, y0, y1, th) => new Vector3(th, y1 - y0, b - a));

        delegate Vector3 Fn(float a, float b, float y0, float y1, float th);

        static void Segments(float s, float e, Op[] ops, Fn center, Fn size)
        {
            float cur = s - T / 2; // les murs se chevauchent aux angles
            foreach (var op in ops.OrderBy(q => q.at))
            {
                float a = op.at - op.w / 2, b = op.at + op.w / 2;
                Solid(cur, a, center, size);
                boxPapier.Add((center(a, b, op.h, H, T), size(a, b, op.h, H, T))); // linteau
                cur = b;
            }
            Solid(cur, e + T / 2, center, size);
        }

        static void Solid(float a, float b, Fn center, Fn size)
        {
            if (b - a < 0.01f) return;
            boxLambris.Add((center(a, b, 0, Lambris, T + 0.06f), size(a, b, 0, Lambris, T + 0.06f)));
            boxPapier.Add((center(a, b, Lambris, H, T), size(a, b, Lambris, H, T)));
        }

        /// <summary>Un seul mesh par matériau, UV en mètres (projection boîte) pour que les textures se répètent sans s'étirer.</summary>
        static void MeshObject(string name, List<(Vector3 c, Vector3 s)> boxes, Material mat, float tile)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var (c, s) in boxes)
                foreach (var d in dirs)
                {
                    Vector3 t1 = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 t2 = Vector3.Cross(d, t1);
                    Vector3 h = s / 2, fc = c + Vector3.Scale(d, h);
                    float e1 = Mathf.Abs(Vector3.Dot(t1, h)), e2 = Mathf.Abs(Vector3.Dot(t2, h));
                    int i0 = v.Count;
                    foreach (var (k1, k2) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                    {
                        var p = fc + t1 * (k1 * e1) + t2 * (k2 * e2);
                        v.Add(p); n.Add(d);
                        uv.Add(Mathf.Abs(d.x) > 0.5f ? new Vector2(p.z, p.y) * tile : Mathf.Abs(d.z) > 0.5f ? new Vector2(p.x, p.y) * tile : new Vector2(p.x, p.z) * tile);
                    }
                    AddTri(tri, v, d, i0, i0 + 1, i0 + 2); AddTri(tri, v, d, i0, i0 + 2, i0 + 3);
                }
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            string path = $"{Dir}/Generated/{name}.asset";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
        }

        static void AddTri(List<int> tri, List<Vector3> v, Vector3 n, int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n) >= 0) { tri.Add(a); tri.Add(b); tri.Add(c); }
            else { tri.Add(a); tri.Add(c); tri.Add(b); }
        }

        // ------------------------------------------------------------------ portes
        static void MeasureDoor()
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefab));
            var frame = inst.transform.Find("Door_Frame");
            var fb = BoundsOf(frame != null ? frame.gameObject : inst);
            doorYaw = fb.size.z > fb.size.x ? 90f : 0f;          // on veut le battant dans le plan XY
            float fw = Mathf.Max(fb.size.x, fb.size.z), fh = fb.size.y;
            doorScale = 2.25f / fh;                                 // cadre ramené à 2,25 m (plafond à 2,60 m)
            openW = fw * doorScale - 0.1f;                          // le cadre recouvre un peu le mur
            openH = Mathf.Min(fh * doorScale - 0.05f, H - 0.25f);
            rep.AppendLine($"Porte {DoorPrefab} : cadre {fw:F2} x {fh:F2} m (rot {doorYaw}) -> échelle {doorScale:F2}, ouverture {openW:F2} x {openH:F2} m");
            Object.DestroyImmediate(inst);
        }

        static Door SpawnDoor(string name, Vector3 pos, float yaw, string sceneToLoad, bool locked = false)
        {
            var go = new GameObject(name); go.transform.SetParent(grpPortes, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DoorPrefab), go.transform);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Strip(inst);
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            inst.transform.localRotation = Quaternion.Euler(0, doorYaw, 0);
            inst.transform.localScale = Vector3.one * doorScale;

            var leaf = inst.transform.Find("Door"); var frame = inst.transform.Find("Door_Frame");
            if (leaf == null) { rep.AppendLine($"  ÉCHEC {name} : pas d'enfant « Door » dans le prefab"); return null; }
            var fb = BoundsOf(frame != null ? frame.gameObject : inst);
            inst.transform.position += new Vector3(-fb.center.x, -fb.min.y, -fb.center.z); // cadre centré, posé au sol

            // charnière sur le bord gauche du battant, puis le battant devient son enfant
            var lb = BoundsOf(leaf.gameObject);
            var hinge = new GameObject("Charniere").transform; hinge.SetParent(go.transform, false);
            hinge.localPosition = new Vector3(lb.min.x, 0, lb.center.z);
            leaf.SetParent(hinge, true);

            var bc = leaf.gameObject.AddComponent<BoxCollider>();
            bc.center = leaf.InverseTransformPoint(lb.center);
            var sz = leaf.InverseTransformVector(lb.size); bc.size = new Vector3(Mathf.Abs(sz.x), Mathf.Abs(sz.y), Mathf.Abs(sz.z));
            leaf.gameObject.AddComponent<XRSimpleInteractable>(); // grip / gâchette en VR = ouvrir / fermer

            var door = go.AddComponent<Door>();
            var so = new SerializedObject(door);
            so.FindProperty("hinge").objectReferenceValue = hinge;
            so.FindProperty("locked").boolValue = locked;
            so.FindProperty("lockedMessage").stringValue = "It's locked. There must be a key somewhere...";
            so.FindProperty("messageUI").objectReferenceValue = messageUI;
            // sons 3D, posés sur la charnière (ils viennent de la porte)
            so.FindProperty("openSound").objectReferenceValue = DoorAudio(hinge, "Son_Ouverture", ManoirSons.Grincement, 0.9f);
            so.FindProperty("closeSound").objectReferenceValue = DoorAudio(hinge, "Son_Fermeture", ManoirSons.Fermeture, 1f);
            so.FindProperty("lockedSound").objectReferenceValue = DoorAudio(hinge, "Son_Verrouillee", ManoirSons.Verrouillee, 1f);
            if (!string.IsNullOrEmpty(sceneToLoad)) { so.FindProperty("sceneToLoad").stringValue = sceneToLoad; so.FindProperty("sceneLoader").objectReferenceValue = loader; }
            so.ApplyModifiedPropertiesWithoutUndo();

            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            rep.AppendLine($"  {name} @ {pos} yaw {yaw}{(locked ? " (verrouillée)" : "")}{(sceneToLoad != null ? " -> " + sceneToLoad : "")}");
            return door;
        }

        /// <summary>AudioSource spatialisée (3D) sur un enfant de la charnière : ne tourne pas avec le battant.</summary>
        static AudioSource DoorAudio(Transform hinge, string n, AudioClip clip, float volume)
        {
            var t = new GameObject(n).transform; t.SetParent(hinge.parent, false);
            t.localPosition = hinge.localPosition + Vector3.up * 1.1f;
            var a = t.gameObject.AddComponent<AudioSource>();
            a.clip = clip; a.volume = volume; a.playOnAwake = false;
            a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 1f; a.maxDistance = 15f;
            a.pitch = Random.Range(0.92f, 1.08f); // chaque porte grince un peu différemment
            return a;
        }

        // ------------------------------------------------------------------ message à l'écran (porte verrouillée, clé trouvée)
        static void Messages()
        {
            var go = new GameObject("Messages", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 10;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(900, 200); rt.localScale = Vector3.one * 0.001f;
            go.AddComponent<CanvasGroup>().alpha = 0f;
            go.AddComponent<FollowHead>();

            var txtGo = new GameObject("Texte", typeof(RectTransform)); txtGo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)txtGo.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 56; tmp.alignment = TextAlignmentOptions.Center; tmp.color = new Color(0.95f, 0.88f, 0.75f);
            tmp.textWrappingMode = TextWrappingModes.Normal; tmp.text = "";
            // shader « overlay » : le texte reste lisible même si on est collé à un mur
            var font = TMP_Settings.defaultFontAsset;
            var ov = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay");
            if (font != null && ov != null)
            {
                string path = $"{Dir}/M_Manoir_TexteOverlay.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(font.material) { shader = ov }; AssetDatabase.CreateAsset(m, path); }
                tmp.font = font; tmp.fontSharedMaterial = m;
            }

            messageUI = go.AddComponent<MessageUI>();
            var so = new SerializedObject(messageUI);
            so.FindProperty("label").objectReferenceValue = tmp;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ clé du bureau (modèle PROVISOIRE en primitives)
        /// <summary>
        /// Clé ancienne faite de primitives, posée sur un meuble : la ramasser déverrouille la porte du bureau.
        /// Provisoire : à remplacer par le modèle Blender de l'équipe (garder KeyItem + XRGrabInteractable sur la racine).
        /// </summary>
        static void PlaceKey(GameObject support, float dx, float dz)
        {
            if (support == null || porteBureau == null) { rep.AppendLine("  ÉCHEC clé : support ou porte du bureau manquant"); return; }
            string mpath = $"{Dir}/M_Manoir_Cle.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mpath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mpath); }
            mat.SetColor("_BaseColor", new Color(0.78f, 0.6f, 0.25f)); mat.SetFloat("_Metallic", 0.9f); mat.SetFloat("_Smoothness", 0.6f);
            mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(0.35f, 0.24f, 0.06f)); // léger éclat pour la repérer dans le noir
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);

            var key = new GameObject("Cle_Bureau");
            key.transform.SetParent(grpObjets, false);
            void Part(PrimitiveType p, Vector3 pos, Vector3 scale, Vector3 euler)
            {
                var g = GameObject.CreatePrimitive(p); g.name = p.ToString();
                g.transform.SetParent(key.transform, false);
                g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            // anneau (disque aplati), tige, deux dents (couchée à plat : axe X)
            Part(PrimitiveType.Cylinder, new Vector3(-0.055f, 0, 0), new Vector3(0.045f, 0.004f, 0.045f), Vector3.zero);
            Part(PrimitiveType.Cylinder, new Vector3(0.01f, 0, 0), new Vector3(0.008f, 0.05f, 0.008f), new Vector3(0, 0, 90));
            Part(PrimitiveType.Cube, new Vector3(0.05f, 0, -0.012f), new Vector3(0.008f, 0.006f, 0.018f), Vector3.zero);
            Part(PrimitiveType.Cube, new Vector3(0.035f, 0, -0.009f), new Vector3(0.006f, 0.006f, 0.012f), Vector3.zero);

            MakeGrabbable(key);
            var bc = key.GetComponent<BoxCollider>(); bc.size = Vector3.Max(bc.size, new Vector3(0.14f, 0.03f, 0.06f)); // plus facile à attraper
            key.GetComponent<Rigidbody>().mass = 0.1f;

            var ki = key.AddComponent<KeyItem>();
            var so = new SerializedObject(ki);
            so.FindProperty("door").objectReferenceValue = porteBureau;
            so.FindProperty("messageUI").objectReferenceValue = messageUI;
            so.FindProperty("pickupMessage").stringValue = "You found a key. The study door is unlocked.";
            so.FindProperty("pickupSound").objectReferenceValue = ManoirSons.Cle;
            so.ApplyModifiedPropertiesWithoutUndo();

            key.transform.rotation = support.transform.rotation * Quaternion.Euler(0, 25, 0);
            var sb = BoundsOf(support);
            SetBottomCenter(key, new Vector3(sb.center.x, sb.max.y + 0.005f, sb.center.z) + support.transform.right * dx + support.transform.forward * dz);
            rep.AppendLine($"  Cle_Bureau sur {support.name} @ {key.transform.position:F2} -> déverrouille {porteBureau.name}");
        }

        // ------------------------------------------------------------------ meubles et objets
        static void Furnish()
        {
            rep.AppendLine("## Hall");
            AgainstWall("Furnitures/Vintage_Grantfather_Clock", 'W', -3, 1.2f);
            var hc = AgainstWall("Furnitures/GothicCommode", 'E', 3, 1.5f);
            On("Props/brass_candleholder_a", hc, -0.25f, 0, true); On("Props/vintage_pocket_watch", hc, 0.2f, 0.05f, true);
            Center("Furnitures/Carpet_2x2", 0, 4, 0);
            AgainstWall("Props/potted_plant", 'N', 8, -2.3f); AgainstWall("Props/potted_plant", 'N', 8, 2.3f);
            Hang("Props/fancy_picture_frame_b", 'W', -3, 6.6f, 1.6f);
            Chandelier("Furnitures/Lights/Lantern_Chandelier", 0, 4);

            rep.AppendLine("## Salon");
            AgainstWall("Furnitures/sofa_03_2k", 'W', -10, 4);
            Center("Furnitures/Carpet_2x2", -7.6f, 4, 0);
            var st = Center("Furnitures/WoodenTable", -7.7f, 4, 90);
            On("Props/brass_candleholder_c 1", st, 0, 0, true); On("Props/wooden_bowl_a", st, 0.4f, 0.1f, true);
            Center("Furnitures/ArmChair", -5.4f, 5.3f, 250); Center("Furnitures/ArmChair", -5.4f, 2.7f, 290);
            var cs = AgainstWall("Furnitures/ClassicConsole", 'N', 8, -6.5f);
            On("Props/brass_vase_a", cs, -0.3f, 0, true); On("Props/fancy_picture_frame_a", cs, 0.25f, 0, false);
            AgainstWall("Furnitures/Vintage_Grantfather_Clock", 'S', 0, -9.2f);
            Center("Furnitures/Rockingchair", -4.2f, 1.2f, 200);
            Hang("Props/fancy_picture_frame_a", 'W', -10, 4, 1.75f);
            AgainstWall("Props/potted_plant", 'N', 8, -9.4f);

            rep.AppendLine("## Cuisine");
            var kt = Center("Furnitures/WoodenTable", 6.8f, 4, 0);
            On("Props/brass_pot_a", kt, -0.4f, 0, true); On("Props/brass_pot_b", kt, 0.35f, 0.05f, true);
            On("Props/wine_bottles_01_alsace", kt, 0.05f, -0.2f, true);
            Center("Furnitures/GreenChair", 6.8f, 5.0f, 180);
            AgainstWall("Furnitures/VintageCabinet", 'E', 10, 4);
            AgainstWall("Furnitures/GothicCabinet", 'N', 8, 5.2f);
            var b1 = AgainstWall("Props/cardboard_box", 'S', 0, 8.6f); AgainstWall("Props/cardboard_box", 'S', 0, 9.3f);
            On("Props/cardboard_box", b1, 0, 0, true);

            rep.AppendLine("## Couloir");
            var cc = AgainstWall("Furnitures/ClassicConsole", 'N', 18, 0);
            On("Props/brass_candleholder_b", cc, 0, 0, true);
            Hang("Props/fancy_picture_frame_a", 'W', -1.25f, 13, 1.6f);
            Hang("Props/hanging_picture_frame_c", 'E', 1.25f, 13, 1.6f);

            rep.AppendLine("## Salle à manger");
            var dt = Center("Furnitures/DiningTable", -5.8f, 10.5f, 0);
            if (dt != null)
            {
                var b = BoundsOf(dt); var c = b.center;
                foreach (var dx in new[] { -1.1f, 1.1f })
                {
                    Center("Furnitures/GreenChair", c.x + dx, c.z - b.extents.z - 0.4f, 0);
                    Center("Furnitures/GreenChair", c.x + dx, c.z + b.extents.z + 0.4f, 180);
                }
                Center("Furnitures/GreenChair", c.x - b.extents.x - 0.45f, c.z, 90);
                Center("Furnitures/GreenChair", c.x + b.extents.x + 0.45f, c.z, 270);
                On("Props/brass_candleholder_c 1", dt, 0, 0, true);
                On("Props/carved_wooden_plate", dt, -1.1f, -0.4f, true); On("Props/carved_wooden_plate", dt, 1.1f, -0.4f, true);
                On("Props/carved_wooden_plate", dt, -1.1f, 0.4f, true); On("Props/carved_wooden_plate", dt, 1.1f, 0.4f, true);
                On("Props/brass_goblet_a", dt, -0.8f, -0.3f, true); On("Props/brass_goblet_b", dt, 0.8f, 0.35f, true);
                On("Props/wine_bottles_01_bordeaux", dt, 0.45f, 0.05f, true);
            }
            AgainstWall("Furnitures/VintageCabinet", 'W', -10, 10.5f);
            AgainstWall("Furnitures/GothicCabinet", 'S', 8, -8.2f);
            AgainstWall("Furnitures/chinese_screen_panels", 'N', 13, -2.7f);
            Chandelier("Furnitures/Lights/Chandelier", -5.8f, 10.5f);

            rep.AppendLine("## Bibliothèque");
            AgainstWall("Furnitures/VintageCabinet", 'N', 18, -8.6f);
            AgainstWall("Furnitures/VintageCabinet", 'N', 18, -6.3f);
            AgainstWall("Furnitures/GothicCabinet", 'W', -10, 15.5f);
            var bt = Center("Furnitures/WoodenTable", -5.6f, 15.2f, 0);
            On("Props/Carved_Wooden_Elephant", bt, -0.2f, 0, true); On("Props/brass_candleholder_a", bt, 0.3f, 0.05f, true);
            Center("Furnitures/ArmChair", -4.0f, 15.6f, 280);
            AgainstWall("Props/potted_plant", 'S', 13, -2.2f);

            rep.AppendLine("## Chambre");
            AgainstWall("Furnitures/GothicBed", 'E', 10, 10.5f);
            Center("Furnitures/Carpet_2x2", 6.3f, 10.5f, 0);
            var ch = AgainstWall("Furnitures/GothicCommode", 'N', 13, 4.8f);
            On("Props/brass_candleholder_b", ch, 0.25f, 0, true); On("Props/brass_vase_c", ch, -0.2f, 0, true);
            PlaceKey(ch, 0.02f, 0.08f); // la clé du bureau est dans la chambre
            AgainstWall("Furnitures/GothicCabinet", 'S', 8, 6.2f);
            Center("Furnitures/Rockingchair", 3.0f, 9.0f, 150);
            AgainstWall("Furnitures/chinese_screen_panels", 'S', 8, 3.0f);

            rep.AppendLine("## Bureau (porte verrouillée)");
            var desk = AgainstWall("Furnitures/Desk", 'N', 18, 6.0f);
            On("Props/brass_candleholder_b", desk, -0.6f, 0, true); On("Props/vintage_pocket_watch", desk, 0.1f, 0.05f, true);
            On("Props/brass_goblet_c", desk, 0.6f, -0.05f, true);
            if (desk != null) Center("Furnitures/GreenChair", 6.0f, BoundsOf(desk).min.z - 0.45f, 0);
            AgainstWall("Furnitures/GothicCabinet", 'E', 10, 15.5f);
            AgainstWall("Furnitures/VintageCabinet", 'S', 13, 8.5f);
            Hang("Props/hanging_picture_frame_c", 'S', 13, 4.0f, 1.6f);
            AgainstWall("Props/american_football", 'N', 18, 9.3f, grab: true);
        }

        static GameObject Spawn(string rel, Transform parent, float yaw)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + rel + ".prefab");
            if (src == null) { rep.AppendLine("  introuvable : " + rel); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Strip(go);
            return go;
        }

        /// <summary>Retire les scripts FPS du kit (non adaptés à la VR) et les scripts manquants.</summary>
        static void Strip(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("FpsHorrorKit")) Object.DestroyImmediate(mb);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        }

        /// <summary>Meuble statique : collider de mesh s'il n'en a aucun, pas de physique.</summary>
        static void MakeStatic(GameObject go)
        {
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            if (go.GetComponentInChildren<Collider>(true) == null)
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        /// <summary>Objet attrapable en VR : Rigidbody + BoxCollider ajusté + XRGrabInteractable (attache dynamique = on le prend là où la main le touche).</summary>
        static void MakeGrabbable(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb0 in go.GetComponentsInChildren<Rigidbody>(true)) if (rb0.gameObject != go) Object.DestroyImmediate(rb0);
            var keep = go.transform.rotation; go.transform.rotation = Quaternion.identity;
            var b = BoundsOf(go);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = go.transform.InverseTransformPoint(b.center);
            var s = go.transform.lossyScale; bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
            go.transform.rotation = keep;
            var rb = go.GetComponent<Rigidbody>(); if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false; rb.useGravity = true; rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
        }

        static GameObject Center(string rel, float x, float z, float yaw)
        {
            var go = Spawn(rel, grpMeubles, yaw); if (go == null) return null;
            MakeStatic(go);
            SetBottomCenter(go, new Vector3(x, 0.002f, z));
            rep.AppendLine($"  {rel} @ ({x:F1}, {z:F1})");
            return go;
        }

        /// <summary>Contre un mur : side = côté du mur par rapport à l'objet (N : mur au nord, l'objet regarde vers le sud).</summary>
        static GameObject AgainstWall(string rel, char side, float line, float along, bool grab = false)
        {
            float yaw = side == 'N' ? 180 : side == 'S' ? 0 : side == 'E' ? 270 : 90;
            var go = Spawn(rel, grab ? grpObjets : grpMeubles, yaw); if (go == null) return null;
            var b = BoundsOf(go);
            float depth = side == 'N' || side == 'S' ? b.size.z : b.size.x;
            float off = Face + depth / 2 + 0.02f;
            Vector3 p = side == 'N' ? new Vector3(along, 0, line - off) : side == 'S' ? new Vector3(along, 0, line + off)
                      : side == 'E' ? new Vector3(line - off, 0, along) : new Vector3(line + off, 0, along);
            SetBottomCenter(go, p + Vector3.up * 0.002f);
            if (grab) MakeGrabbable(go); else MakeStatic(go);
            rep.AppendLine($"  {rel} mur {side} @ ({p.x:F1}, {p.z:F1})");
            return go;
        }

        static void On(string rel, GameObject support, float dx, float dz, bool grab)
        {
            if (support == null) return;
            var go = Spawn(rel, grab ? grpObjets : grpMeubles, 0); if (go == null) return;
            if (grab) MakeGrabbable(go); else MakeStatic(go);
            go.transform.rotation = support.transform.rotation * Quaternion.Euler(0, grab ? Random.Range(-40f, 40f) : 0, 0);
            var sb = BoundsOf(support);
            var top = new Vector3(sb.center.x, sb.max.y + 0.005f, sb.center.z) + support.transform.right * dx + support.transform.forward * dz;
            SetBottomCenter(go, top);
            rep.AppendLine($"  {rel} sur {support.name}{(grab ? " (attrapable)" : "")}");
        }

        static void Hang(string rel, char side, float line, float along, float height)
        {
            float yaw = side == 'N' ? 180 : side == 'S' ? 0 : side == 'E' ? 270 : 90;
            var go = Spawn(rel, grpMeubles, yaw); if (go == null) return;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            var b = BoundsOf(go);
            float depth = side == 'N' || side == 'S' ? b.size.z : b.size.x;
            float off = T / 2 + depth / 2 + 0.01f; // contre le papier peint (au-dessus du lambris)
            Vector3 p = side == 'N' ? new Vector3(along, height, line - off) : side == 'S' ? new Vector3(along, height, line + off)
                      : side == 'E' ? new Vector3(line - off, height, along) : new Vector3(line + off, height, along);
            go.transform.position += p - b.center;
            rep.AppendLine($"  {rel} accroché {side} @ ({p.x:F1}, {height:F1}, {p.z:F1})");
        }

        static void Chandelier(string rel, float x, float z)
        {
            var go = Spawn(rel, grpLumieres, 0); if (go == null) return;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var b = BoundsOf(go);
            if (b.size.y > 0.55f) go.transform.localScale *= 0.55f / b.size.y; // garder la tête libre (bas du lustre >= 2 m)
            b = BoundsOf(go);
            go.transform.position += new Vector3(x, H - 0.01f, z) - new Vector3(b.center.x, b.max.y, b.center.z);
        }

        static void SetBottomCenter(GameObject go, Vector3 p)
        {
            var b = BoundsOf(go);
            go.transform.position += p - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        // ------------------------------------------------------------------ éclairage
        static void Lights()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.045f, 0.042f, 0.05f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.02f, 0.025f); RenderSettings.fogDensity = 0.06f;
            // pas de reflets du ciel par défaut (bleu) : on est dans une maison fermée
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = null; RenderSettings.reflectionIntensity = 0f;

            // une lumière chaude par pièce, sans ombres (Quest) ; le couloir et l'entrée plus sombres
            foreach (var (n, x, z, i) in new[] {
                ("Hall", 0f, 4f, 1.4f), ("Salon", -6.5f, 4f, 1.6f), ("Cuisine", 6.5f, 4f, 1.1f), ("Couloir", 0f, 13f, 0.7f),
                ("SalleAManger", -5.8f, 10.5f, 1.5f), ("Bibliotheque", -5.6f, 15.5f, 1.0f), ("Chambre", 5.6f, 10.5f, 1.0f), ("Bureau", 5.6f, 15.5f, 0.8f) })
            {
                var go = new GameObject("Lumiere_" + n); go.transform.SetParent(grpLumieres, false);
                go.transform.position = new Vector3(x, H - 0.45f, z);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.42f); l.intensity = i * 1.4f; l.range = 6.5f;
                l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
            }

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Settings/Village_PostFX.asset");
            if (profile != null)
            {
                var vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true; vol.sharedProfile = profile;
            }
        }

        // ------------------------------------------------------------------ joueurs
        static void Players(Vector3 spawn)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
            rig.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true)) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = 0.05f; }

            var joueur = new GameObject("Joueur");
            joueur.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            var cc = joueur.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.3f;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(joueur.transform, false); camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
            var c = camGo.AddComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();
            var dp = joueur.AddComponent<DesktopPlayer>();
            var so = new SerializedObject(dp);
            so.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            so.FindProperty("xrOrigin").objectReferenceValue = rig;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ build settings
        public static void AddToBuild(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ------------------------------------------------------------------ textures procédurales (faites maison, tuilables)
        static void MakeMaterials()
        {
            matPapier = Mat("M_Manoir_PapierPeint", Tex("T_PapierPeint", Wallpaper), 0.12f);
            matLambris = Mat("M_Manoir_Lambris", Tex("T_Lambris", Wainscot), 0.3f);
            matParquet = Mat("M_Manoir_Parquet", Tex("T_Parquet", Planks), 0.35f);
            matPlafond = Mat("M_Manoir_Plafond", Tex("T_Plafond", Plaster), 0.05f);
        }

        delegate Color Pixel(float u, float v);

        static Texture2D Tex(string name, Pixel f, int size = 512)
        {
            string path = $"{Dir}/{name}.png";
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

        static Material Mat(string name, Texture2D tex, float smooth)
        {
            string path = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        // bruit périodique (tuilable) : valeur sur une grille de « period » cases qui reboucle
        static float Hash(int x, int y, int seed) { float h = Mathf.Sin(x * 127.1f + y * 311.7f + seed * 74.7f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wrap(int i) => ((i % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed), c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float u, float v, int period, int seed) { float s = 0, a = 0.5f; for (int o = 0; o < 4; o++) { s += a * Noise(u, v, period << o, seed + o); a *= 0.5f; } return s / 0.9375f; }
        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

        static Color Wallpaper(float u, float v)
        {
            // fond bordeaux passé + motif damassé en losanges + rayures fines + crasse et coulures
            Color fond = new Color(0.30f, 0.11f, 0.10f), motif = new Color(0.46f, 0.32f, 0.17f);
            float cu = u * 4 % 1f - 0.5f, cv = v * 3 % 1f - 0.5f;
            float d = Mathf.Abs(cu) + Mathf.Abs(cv) * 0.75f;
            float ring = Smooth(0.33f, 0.31f, d) - Smooth(0.27f, 0.25f, d);
            float fleur = Smooth(0.10f, 0.07f, Mathf.Sqrt(cu * cu + cv * cv * 0.6f));
            float du = (u * 4 + 0.5f) % 1f - 0.5f, dv = (v * 3 + 0.5f) % 1f - 0.5f;
            float point = Smooth(0.05f, 0.03f, Mathf.Sqrt(du * du + dv * dv));
            float raie = Smooth(0.02f, 0.0f, Mathf.Abs((u * 16 % 1f) - 0.5f) - 0.47f) * 0.15f;
            float m = Mathf.Clamp01(ring + fleur + point) * 0.75f + raie;
            Color c = Color.Lerp(fond, motif, m);
            float sale = Fbm(u, v, 4, 1);
            float coulure = Smooth(0.55f, 0.8f, Noise(u, v * 0.15f, 16, 7)) * (1 - v) * 0.5f;
            return c * (0.7f + 0.45f * sale) * (1 - coulure);
        }

        static Color Wainscot(float u, float v)
        {
            // panneaux de bois sombre : montants verticaux, rainures, veinage vertical
            Color bois = new Color(0.20f, 0.11f, 0.06f);
            float grain = Noise(u * 8f, v * 0.5f, 32, 3) * 0.5f + Fbm(u, v, 8, 4) * 0.5f;
            float panneau = u * 2 % 1f;
            float rainure = Smooth(0.03f, 0.0f, Mathf.Min(panneau, 1 - panneau));
            float cadre = Smooth(0.10f, 0.08f, Mathf.Min(Mathf.Min(panneau, 1 - panneau), Mathf.Min(v, 1 - v) * 0.5f));
            return bois * (0.75f + 0.5f * grain) * (1 - 0.55f * rainure) * (1 + 0.15f * cadre);
        }

        static Color Planks(float u, float v)
        {
            // 10 lames par tuile, joints décalés, teinte variable par lame, veinage le long de la lame
            const int rows = 10;
            int row = Mathf.FloorToInt(v * rows); float rv = v * rows - row;
            float off = Hash(row, 0, 11) * 0.5f; float pu = (u + off) % 1f; int seg = Mathf.FloorToInt(pu * 2); float su = pu * 2 - seg;
            float teinte = 0.75f + 0.5f * Hash(row, seg, 12);
            Color bois = new Color(0.30f, 0.19f, 0.11f) * teinte;
            float grain = Noise(u * 0.6f + row * 0.13f, v * 6f, 64, 13) * 0.6f + Fbm(u, v, 16, 14) * 0.4f;
            float joint = Mathf.Max(Smooth(0.06f, 0.0f, Mathf.Min(rv, 1 - rv)), Smooth(0.012f, 0.0f, Mathf.Min(su, 1 - su)));
            float usure = Fbm(u, v, 4, 15);
            return bois * (0.7f + 0.5f * grain) * (1 - 0.7f * joint) * (0.8f + 0.3f * usure);
        }

        static Color Plaster(float u, float v)
        {
            // plâtre grisâtre, grain fin, taches d'humidité brunes
            Color pl = new Color(0.58f, 0.56f, 0.51f);
            float grain = Fbm(u, v, 32, 21);
            float tache = Smooth(0.58f, 0.72f, Fbm(u, v, 3, 22));
            Color c = pl * (0.85f + 0.2f * grain);
            return Color.Lerp(c, new Color(0.33f, 0.27f, 0.18f), tache * 0.6f);
        }

        // ------------------------------------------------------------------ captures de contrôle
        [MenuItem("Last Light/Manoir intérieur/Captures")]
        public static void Captures()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var plafond = GameObject.Find("Manoir/Plafond");
            var cam = new GameObject("TmpCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;

            // plan vu de dessus, éclairé à plat (plafond masqué)
            var amb = RenderSettings.ambientLight; var fog = RenderSettings.fog;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f); RenderSettings.fog = false;
            var sun = new GameObject("TmpSun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f; sun.transform.rotation = Quaternion.Euler(60, 30, 0);
            if (plafond != null) plafond.SetActive(false);
            cam.orthographic = true; cam.orthographicSize = 10f; cam.nearClipPlane = 0.1f; cam.transform.SetPositionAndRotation(new Vector3(0, 6, 9), Quaternion.Euler(90, 0, 0)); // proche : le brouillard noircit au-delà de ~10 m
            VillaDeco.Shot(cam, "Logs/manoir_plan.png", 1200, 1100);
            if (plafond != null) plafond.SetActive(true);
            Object.DestroyImmediate(sun.gameObject);
            RenderSettings.ambientLight = amb; RenderSettings.fog = fog;

            // vues à hauteur d'yeux, avec l'éclairage réel du jeu
            cam.orthographic = false; cam.fieldOfView = 75; cam.nearClipPlane = 0.05f;
            foreach (var (n, pos, look) in new[] {
                ("entree", new Vector3(0, 1.65f, 1.2f), new Vector3(0, 1.3f, 8)),
                ("salon", new Vector3(-3.6f, 1.65f, 1.0f), new Vector3(-9, 0.8f, 5)),
                ("couloir", new Vector3(0, 1.65f, 8.8f), new Vector3(0, 1.4f, 18)),
                ("salle", new Vector3(-2.0f, 1.65f, 9.0f), new Vector3(-7, 0.8f, 11.5f)),
                ("chambre", new Vector3(2.0f, 1.65f, 12.2f), new Vector3(9, 0.8f, 9.5f)) })
            {
                cam.transform.position = pos; cam.transform.LookAt(look);
                VillaDeco.Shot(cam, $"Logs/manoir_{n}.png", 1280, 800);
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[Manoir] Captures : Logs/manoir_*.png");
        }

        /// <summary>En mode Play : ouvre/ferme toutes les portes (sauf celle qui change de scène) pour vérifier charnières et animation.</summary>
        [MenuItem("Last Light/Manoir intérieur/Test : ouvrir-fermer les portes (Play)")]
        public static void TestDoors()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Manoir] Lance d'abord le mode Play."); return; }
            int n = 0;
            foreach (var d in Object.FindObjectsByType<Door>(FindObjectsSortMode.None))
            {
                if (d.name == "Porte_Entree") continue;
                d.Toggle(d.transform.position + d.transform.forward); // comme un joueur placé devant
                n++;
            }
            Debug.Log($"[Manoir] Test : {n} portes basculées (les verrouillées restent fermées).");
        }

        [MenuItem("Last Light/Manoir intérieur/Test : clé du bureau (Play)")]
        public static void TestKey()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Manoir] Lance d'abord le mode Play."); return; }
            var door = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).FirstOrDefault(d => d.name == "Porte_Bureau");
            var key = Object.FindAnyObjectByType<KeyItem>();
            if (door == null || key == null) { Debug.LogError("[Manoir] Test clé : porte ou clé introuvable."); return; }
            var sons = string.Join(", ", door.GetComponentsInChildren<AudioSource>().Select(a => $"{a.name}={(a.clip != null ? a.clip.name : "VIDE")}"));

            door.Toggle(door.transform.position + door.transform.forward);
            bool avant = door.IsOpen;
            key.PickUp();
            door.Toggle(door.transform.position + door.transform.forward);
            Debug.Log($"[Manoir] Test clé : sans clé ouverte={avant} | clé prise (active={key.gameObject.activeSelf}) | verrouillée={door.IsLocked} ouverte={door.IsOpen} | sons : {sons}");
        }

        // ------------------------------------------------------------------ lien village -> manoir
        [MenuItem("Last Light/Manoir intérieur/Relier le village au manoir")]
        public static void LinkVillage()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ManoirAnalyse.ScenePath, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var villa = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == "Pref_Villa1_B");
            foreach (var old in roots.SelectMany(r => r.GetComponentsInChildren<SceneTrigger>(true)).ToList()) Object.DestroyImmediate(old.gameObject);

            // zone juste derrière la porte d'entrée de la villa (repère local de la villa : façade à z ≈ 16, porte à x ≈ 14)
            var go = new GameObject("Entree_Manoir");
            go.transform.SetParent(villa.parent, true);
            go.transform.SetPositionAndRotation(villa.TransformPoint(14, 2.2f, 15.0f), villa.rotation);
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(2.6f, 3f, 1.4f);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
            var loaderGo = roots.FirstOrDefault(r => r.GetComponent<SceneLoader>() != null);
            var sl = loaderGo != null ? loaderGo.GetComponent<SceneLoader>() : new GameObject("SceneLoader").AddComponent<SceneLoader>();
            var st = go.AddComponent<SceneTrigger>();
            var so = new SerializedObject(st);
            so.FindProperty("sceneToLoad").stringValue = SceneName;
            so.FindProperty("sceneLoader").objectReferenceValue = sl;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuild(ManoirAnalyse.ScenePath);
            AddToBuild(ScenePath);
            Debug.Log($"[Manoir] Village relié : entrer dans la villa charge « {SceneName} » (zone @ {go.transform.position:F1}).");
        }
    }
}
