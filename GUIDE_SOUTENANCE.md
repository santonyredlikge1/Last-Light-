# Last Light : guide de soutenance (comment on a réalisé le projet)

> Document de révision pour l'oral. Il explique **étape par étape** comment le projet a été fait, avec les réglages
> (Unity, XR, Android), Git/GitHub/LFS, Claude Code + MCP, et l'architecture C#. Tout ce qui est écrit ici vient du
> dépôt (fichiers, `git log`, réglages) au 8 décembre 2026. En fin de document : **questions probables du prof** et
> **points faibles à connaître**.

---

## 0. Le pitch en 30 secondes

*Last Light* est un jeu d'horreur en VR pour **Meta Quest**, fait avec **Unity 6.3 LTS**, **URP** et
**XR Interaction Toolkit 3.7** sur **OpenXR**. Le joueur arrive de nuit dans un **village abandonné**
(`VillageAbandonne`). En entrant dans le manoir, il passe une **séquence d'entrée** (noir total, porte qui claque, un
**démon** apparaît et le menace). Il arrive dans l'**intérieur du manoir** (`ManoirInterieur`), récupère une
**lampe torche** dont la batterie se vide, et doit **trouver toutes les reliques** (score) avant que la lampe ne
meure. Si la batterie arrive à 0 → **Game Over** (séquence de mort). S'il a toutes les reliques, la **porte EXIT**
se déverrouille → écran de victoire.

Équipe de 4, chacun propriétaire de ses dossiers :

| Personne | Rôle | Dossiers |
|---|---|---|
| A — Ilaina (`Rneib`) | Intégration, scènes, build, casque | scènes principales, `ProjectSettings/`, `Packages/`, assets importés |
| B — Ben | Gameplay | `Scripts/Core/`, `Scripts/Interaction/`, `Prefabs/Interactables/`, `GameConfig.asset` |
| C — Sadok | UI, modèle 3D, rapport | `Scripts/UI/`, `Prefabs/UI/`, `Models/`, `Docs/` |
| D — Thomas | Ambiance, audio, horreur | `Scripts/Audio/`, `Prefabs/Audio/`, `Audio/`, `Materials/` |

---

## 1. Chronologie réelle (d'après `git log`)

91 commits, 13 pull requests, du 1er au 8 décembre 2026.

| Date | Étape | Commits / PR clés |
|---|---|---|
| **1 déc.** | Dépôt GitHub créé, premiers scripts (`GameState`, `GameConfig`), `.gitignore`, `.gitattributes`, `SETUP.md`. Le Mac crée le projet Unity 6.3 + URP + XRI + OpenXR Quest, corrige la validation XR et importe TMP Essentials. | `c55d7bd`, `051acec`, `166f159`, `59f404f`, `1f67c6f` |
| **1–2 déc.** | Répartition des tâches et propriété des fichiers dans `CLAUDE.md` / `TQM_TACHES.md`. | `35c7eb6`, `b32f7c2` |
| **2 déc.** | Blockout `01_Entrance` + `02_Basement` avec XR Origin, téléportation, bouton poke, `LevelExit`. Import du **village abandonné**. Prefabs intro du démon + écran Game Over (C). Lampe attrapable + Game Over batterie vide. | `1df9936`, `58ee4b7`, `7c0d73b`, `10d4248` |
| **2–3 déc.** | Essai d'un manoir victorien en **ProBuilder** → **annulé par `git revert`** (pas assez beau / trop lourd), remplacé par l'import de **FpsHorrorKit** converti en URP et allégé. Villa habillée (108 objets, 11 pièces). Joueur clavier/souris pour tester sans casque. | `b1a066b`, `926add3`, `9338ab4`, `638213c`, `2018ccf`, `b09ea21`, `8acbdaa` |
| **3–4 déc.** | Démon : vrai modèle (Grefuntor, CC-BY 3.0), squelette 19 os, animation procédurale, sons, screamer, séquence de mort. | `9f8b655` → `b5d8797` |
| **7 déc.** | **Manoir intérieur** généré par script (portes animées, objets attrapables). Merge `feature/manoir` dans `main`. Séquence d'entrée du manoir, fondu entre scènes, armes + munitions + démon immortel (scène de test), polish (5 reliques, clé cachée, chemin guidé), restructuration des dossiers, confort VR (lampe collée à la main, +15 cm caméra, pas de demi-tour). | `cb30184`, `8a086bb`, `00676db`, PR #3 → #11 |
| **8 déc.** | Lampe qui se fixe dans la main, HUD + mini-map, porte finale verrouillée, UI de la lampe, monstres de test. | PR #12, #13, `fb7f800`, `32161cd` |

**Évolution du concept (à savoir expliquer)** : le plan initial (`CLAUDE.md`) était *hall d'entrée → sous-sol*.
On a pivoté vers *village → manoir* parce qu'on avait trouvé des assets de village/manoir beaucoup plus
immersifs que notre blockout. Les mécaniques sont restées les mêmes (lampe, reliques, porte de sortie conditionnelle).

---

## 2. Étape 1 : installation des postes

Détaillé dans [`Docs/SETUP.md`](Docs/SETUP.md). En résumé :

1. **Git for Windows** (avec **Git LFS**, branche par défaut `main`) puis `git lfs install`.
2. **GitHub Desktop** pour cloner `santonyredlikge1/Last-Light-` dans `Documents\GitHub\Last-Light-`.
3. **Unity Hub** → **Unity 6.3 LTS** + module **Android Build Support** (OpenJDK, Android SDK & NDK).
   Version figée dans `ProjectSettings/ProjectVersion.txt` : **`6000.3.18f1`**.
4. **Visual Studio Community** + workload *Game development with Unity* (déclaré dans `.vsconfig` :
   `Microsoft.VisualStudio.Workload.ManagedGame`). Sur Mac : VS Code + extension Unity.
5. **Python 3.11+** et **`uv`** (`winget install astral-sh.uv`) : nécessaires pour le serveur MCP for Unity.
6. **Claude desktop app**, onglet *Code*, mode *Local*, dossier du projet.

**Ordre important** : *personne n'ouvre Unity avant que le Mac ait créé le projet et poussé* `Packages/`,
`ProjectSettings/` et les `.meta`. Sinon chaque poste génère des **GUID** différents dans les `.meta` et les
références entre assets cassent au merge.

---

## 3. Étape 2 : réglages du projet Unity (ce que le prof peut demander)

### 3.1 Packages (`Packages/manifest.json`)
| Package | Version | Pourquoi |
|---|---|---|
| `com.unity.render-pipelines.universal` (URP) | 17.3.0 | Pipeline de rendu léger, adapté au GPU mobile du Quest |
| `com.unity.xr.interaction.toolkit` (XRI) | 3.7.0 | Grab, poke, rayons, locomotion, XR Origin |
| `com.unity.xr.openxr` | 1.19.0 | Standard ouvert de Khronos, backend XR vers le Quest |
| `com.unity.xr.hands` | 1.8.1 | Suivi des mains (ajouté récemment, en local) |
| `com.unity.inputsystem` | 1.20.0 | Nouveau système d'entrées (actions XRI, clavier de test) |
| `com.unity.ugui` + TextMeshPro | 2.0.0 | UI world-space |
| `com.unity.probuilder` | 6.1.2 | Modélisation rapide dans Unity (blockout) |
| `com.unity.ai.navigation` | 2.0.15 | NavMesh (IA des monstres de test) |
| `com.unity.cinemachine` | 3.1.8 | Caméras (import d'un asset tiers) |
| `com.coplaydev.unity-mcp` | git `#main` | **MCP for Unity** : permet à Claude Code de piloter l'éditeur |

Samples XRI importés : **Starter Assets** (XR Origin préconfiguré, actions d'entrée, poke button), **XR Device
Simulator** / Interaction Simulator (tester la VR au clavier/souris sans casque).

### 3.2 XR (`Assets/XR/`)
- *Project Settings > XR Plug-in Management* : **OpenXR** coché pour **Android**.
- *OpenXR > Feature Groups* : **Meta Quest Support** activé.
- *Interaction profiles* : **Meta Quest Touch Plus** et **Touch Pro Controller** (manettes Quest 3 / Pro).
- *Project Validation* (le petit triangle) : on a appliqué tous les correctifs → commit `1f67c6f` « Fix XR validation ».

### 3.3 Player / Android (`ProjectSettings/ProjectSettings.asset`)
| Réglage | Valeur | Justification |
|---|---|---|
| Plateforme | **Android** | Le Quest tourne sous Android |
| Scripting backend | **IL2CPP** (`scriptingBackend: Android: 1`) | Obligatoire pour ARM64 ; compile le C# en C++ natif, plus rapide que Mono |
| Architecture | **ARM64** (`AndroidTargetArchitectures: 2`) | Exigé par Meta Quest Store |
| Min API | **32** (Android 12L) | Recommandation Meta pour Quest |
| Color space | **Linear** (`m_ActiveColorSpace: 1`) | Éclairage physiquement correct, recommandé en URP/VR |
| Company / Product | `LastLightTeam` / `Last Light` | |

### 3.4 Rendu (`Assets/_Project/Settings/`)
- Deux assets URP : `Mobile_RPAsset` (Quest) et `PC_RPAsset` (éditeur/PC), chacun avec son Renderer.
- `Village_PostFX.asset` : volume de post-process pour l'ambiance du village.
- Les assets importés faits pour **HDRP** ou Built-in apparaissaient **violets** (shader manquant) → outil maison
  `Editor/HdrpToUrpMaterials.cs` qui relit les textures du `.mat` et recrée des matériaux URP/Lit.
- Textures trop lourdes pour le Quest et pour LFS → `Editor/ShrinkKitTextures.cs` les réduit à 1024 px en gardant
  le `.meta` (même GUID = aucune référence cassée).

### 3.5 Build List (*File > Build Profiles > Scene List*)
1. `VillageAbandonne` (scène de départ)
2. `ManoirInterieur`

### 3.6 Tags / layers
- Tag **`Player`** sur le XR Origin (utilisé par `LevelExit`, `SpatialAudioTrigger`).
- Couche **Teleport** sur les sols (TeleportationArea).
- Couche **UI (5)** utilisée par l'écran de victoire (la caméra n'affiche plus que cette couche).

---

## 4. Étape 3 : Git, GitHub et Git LFS

### 4.1 Le dépôt
- GitHub, dépôt **privé** `santonyredlikge1/Last-Light-`, branche principale `main`.
- **Git** = versionnement local ; **GitHub** = hébergement + pull requests + revue ; **GitHub Desktop** = interface
  graphique (mais il faut quand même Git for Windows pour Unity et Claude).

### 4.2 `.gitignore` : ce qu'on ne versionne PAS
`Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Builds/` (cache régénéré par Unity, des Go, propre à chaque
machine), fichiers d'IDE (`*.csproj`, `*.sln`, `.vs/`), builds (`*.apk`, `*.aab`).
**Exception volontaire** : `!/Assets/**/*.meta` → les `.meta` sont **toujours** versionnés.

> **Pourquoi les `.meta` ?** Chaque asset a un `.meta` qui contient son **GUID**. Les scènes et prefabs référencent
> les assets par GUID, pas par chemin. Sans le `.meta`, un autre poste regénère un GUID différent et toutes les
> références deviennent « Missing ».

### 4.3 `.gitattributes` : fins de ligne, merge et LFS
- `* text=auto` ; les fichiers YAML Unity (`.unity`, `.prefab`, `.asset`, `.mat`, `.meta`…) en **`eol=lf`** :
  Mac et Windows produisent exactement les mêmes diffs (sinon chaque fichier « change » à cause de CRLF/LF).
- `merge=unityyamlmerge` : déclare l'outil **Smart Merge** de Unity pour fusionner les scènes/prefabs.
- `*.cs text diff=csharp` : diffs lisibles pour le C#.
- **Git LFS** (`filter=lfs diff=lfs merge=lfs -text`) pour tous les binaires : `fbx, obj, blend, glb, png, jpg,
  tga, psd, exr, hdr, wav, mp3, ogg, mp4, ttf, dll, pdf, zip…` → **978 fichiers** en LFS.

> **Pourquoi LFS ?** Git garde toutes les versions de tous les fichiers. Des textures/sons de plusieurs Mo
> feraient exploser la taille du dépôt. LFS stocke le binaire sur un serveur à part et ne met dans Git qu'un
> petit fichier pointeur (hash + taille).

### 4.4 Workflow (TQM / PDCA)
1. `git pull` sur `main` avant de commencer.
2. Une **branche par tâche** : `feat/demon-intro-gameover`, `feature/manoir`, `feat/guns-score`, `fix/doors-lamp`,
   `fix/lamp-grab`, `feat/player-comfort`, `chore/improve-file-structure`, `fix/sound-exit-bugs`, `feat/manor-floors`…
   Préfixes : `feat/` (fonctionnalité), `fix/` (correction), `chore/` (rangement), `docs/`, `build/`.
3. Commits petits avec message explicite (« Lampe attrapable + Game Over batterie vide »).
4. `git push` → **Pull Request** vers `main` → relue → **mergée par A (Ilaina)** sur le Mac d'intégration, qui
   teste dans le casque. 13 PR mergées.
5. Règle anti-conflit : **une scène = une personne à la fois** (Unity fusionne mal les `.unity`). Les autres
   livrent des **prefabs** testés dans leur scène Sandbox.

### 4.5 Commandes Git utilisées (à savoir expliquer)
| Commande | Usage dans le projet |
|---|---|
| `git clone` | récupérer le dépôt |
| `git checkout -b feat/x` | créer la branche d'une tâche |
| `git add` / `git commit -m` | enregistrer (toujours le `.meta` avec le fichier) |
| `git push` / `git pull` | synchroniser avec GitHub |
| `git merge` | ex. `00676db` « Merge feature/manoir into main » |
| `git revert` | annuler proprement le manoir ProBuilder (`9338ab4`, `638213c`) sans réécrire l'historique |
| `git stash` | mettre de côté des modifs locales avant de changer de branche (`05908d7` « On feature/manoir… ») |
| `git lfs install` / `git lfs ls-files` | activer LFS / lister les fichiers suivis |

---

## 5. Étape 4 : Claude Code (IA) et MCP for Unity

### 5.1 Qu'est-ce que c'est
**Claude Code** est l'agent de programmation d'Anthropic (dans l'app desktop Claude, onglet *Code*, ou en CLI).
Il lit et modifie les fichiers du projet, lance des commandes (git, etc.) et, grâce au **MCP**, pilote l'éditeur Unity.
Chaque membre avait son propre Claude Code.

### 5.2 `CLAUDE.md` : la « mémoire de projet »
Fichier à la racine, **lu automatiquement** par Claude à chaque session. Il contient :
- le concept du jeu et le **tableau exigences du cours → implémentation → statut** ;
- la **stack figée** (Unity 6.3, URP, XRI 3.x, OpenXR Meta Quest, uGUI/TMP world-space) ;
- l'arborescence et les **conventions de code** (namespace `LastLight`, `[SerializeField] private`, pas de
  `FindObjectOfType` dans `Update`, réglages dans `GameConfig`, état dans `GameState`) ;
- les **règles de collaboration** (une scène = une personne, une branche par tâche, LFS, `.meta`) ;
- ce que Claude **ne doit pas faire** : créer le modèle 3D « fait maison », inventer des résultats pour le rapport ;
- la **propriété des fichiers** : au début de chaque session Claude demande « Tu es A, B, C ou D ? » et ne modifie
  que les fichiers de cette personne. Pour les autres : il rédige une demande (ex. `Docs/DEMANDES_DEMON_INTRO.md`).

C'est une façon de **contrôler l'IA** et d'éviter qu'elle casse le travail des autres : c'est notre réponse à
« comment avez-vous encadré l'usage de l'IA ? ».

En plus, Claude garde une **mémoire utilisateur** locale (`~/.claude/projects/.../memory/`), par ex. « l'utilisateur
est B (Ben) ».

### 5.3 MCP for Unity
- **MCP** (*Model Context Protocol*) = protocole standard qui permet à une IA d'appeler des **outils** externes.
- **MCP for Unity** (CoplayDev, gratuit, open source) se compose de :
  1. un **package Unity** (`com.coplaydev.unity-mcp`, ajouté dans `manifest.json` via son URL Git) qui ouvre un
     pont dans l'éditeur ;
  2. un **serveur Python** lancé avec `uv`, qui expose les outils sur `http://127.0.0.1:8080/mcp`.
- **`.mcp.json`** (racine du projet) déclare ce serveur à Claude Code :
  ```json
  { "mcpServers": { "unityMCP": { "type": "http", "url": "http://127.0.0.1:8080/mcp" } } }
  ```
- Outils disponibles pour Claude : `manage_scene`, `manage_gameobject`, `manage_components`, `manage_prefabs`,
  `manage_script`, `manage_material`, `read_console` (lire les erreurs de compilation), `manage_editor` (Play/Stop),
  `manage_build`, `run_tests`…
- Boucle de travail typique : Claude écrit un script → `read_console` pour vérifier la compilation → crée/configure
  les GameObjects → lance le Play → relit la console → corrige.

### 5.4 Scripts d'éditeur générés (`Assets/_Project/Editor/`)
Pour les grosses opérations, plutôt que cliquer 500 fois, on a fait écrire des **outils d'éditeur** (menu
**Last Light/…**, attribut `[MenuItem]`) : reproductibles, relançables, et versionnés.
| Outil | Rôle |
|---|---|
| `ManoirInterieurBuilder` | génère la scène `ManoirInterieur` (pièces, portes animées `Door`, meubles, objets XR grab) |
| `VillaDeco` / `VillaDecoPlace` | analyse + habillage de la villa avec FpsHorrorKit |
| `ManoirMeubles` | retire les meubles des maisons du village |
| `ManoirSons` | génère par code des sons provisoires (grincement, claquement, clé) |
| `HdrpToUrpMaterials` | convertit les matériaux HDRP/Built-in en URP |
| `ShrinkKitTextures` | réduit les textures à 1024 px |
| `VillagePlayerSetup` | place le XR Origin du Starter Assets dans le village |

### 5.5 Réglages et sécurité
- **Modes de permission** de Claude Code : il demande l'accord avant les actions sensibles (commandes, écritures)
  selon le mode choisi.
- Les commits faits par Claude sont signés « Claude » ou portent `Co-Authored-By: Claude` → **traçabilité** de ce
  qui vient de l'IA. Certaines sessions Claude Code tournaient dans le cloud (branche `claude/trusting-heisenberg-…`).
- Le serveur MCP n'écoute qu'en local (`127.0.0.1`).
- **Partage du travail IA / humain** : Claude écrit du code, configure, monte des scènes ; **l'équipe** décide du
  concept, choisit les assets, teste dans le casque, fait le modèle Blender et rédige les résultats à partir de vrais
  tests.

---

## 6. Étape 5 : architecture du code C#

Tout notre code est dans `Assets/_Project/Scripts/`, namespace **`LastLight`**, ~5 300 lignes de jeu + ~1 650 lignes
d'outils d'éditeur.

### 6.1 Vue d'ensemble
```
                 GameConfig (ScriptableObject : réglages)
                       │ lu par
   ┌───────────────────┼─────────────────────┬──────────────┐
GameState          ScoreManager           Flashlight      LevelExit
(machine à états)  (score statique)       (batterie)      (sortie conditionnelle)
   ▲   ▲               ▲   │ ScoreChanged      │ Battery01
   │   │   AddPoints   │   ▼                   ▼
   │   │  Collectible / GunPickup        FlashlightGameOver ──► GameState.Lose()
   │   │                ManorGoal ── Unlock ──► Door (EXIT) ── onOpened ──► Win()
   │   └── GameOverUI / GameHUD (s'abonnent aux événements)
SceneLoader ──► ScreenFader (fondu noir, survit au changement de scène)
```

### 6.2 Concepts C# / Unity utilisés (questions fréquentes)
| Concept | Où | Explication |
|---|---|---|
| **MonoBehaviour** + cycle de vie | partout | `Awake` (init interne) → `OnEnable` (abonnements) → `Start` (après que tout le monde a fait `Awake`) → `Update` (chaque frame) → `OnDisable`/`OnDestroy` (désabonnements) |
| **`[SerializeField] private`** | partout | champ privé (encapsulation) mais réglable dans l'inspecteur |
| **`[RequireComponent]`** | `Flashlight`, `PokeButton`, `Collectible`… | Unity ajoute automatiquement le composant requis (ex. `XRGrabInteractable`) |
| **Singleton** | `GameState.Instance`, `ScoreManager.Instance`, `ScreenFader.Instance` | un seul exemplaire accessible partout, sans `FindObjectOfType` coûteux |
| **ScriptableObject** | `GameConfig` | un asset de données (menu *Create > Last Light > Game Config*) qui centralise les réglages : score requis (5), batterie (120 s), seuil batterie faible (15 %), volume, vitesse (1,5 m/s) |
| **Machine à états** (`enum` + `switch`) | `GameState` | Menu / Playing / Paused / GameOver / Win ; on ne change d'état que par `StartGame/Pause/Resume/Lose/Win` |
| **Événements C#** (`event Action<…>`) | `ScoreChanged`, `StateChanged` | pattern **Observer** : l'UI s'abonne, le gameplay n'a pas besoin de connaître l'UI |
| **UnityEvent** | `onSuccess`, `onWin`, `onOpened`… | événements branchables dans l'inspecteur sans code |
| **Coroutines** (`IEnumerator`, `yield return`) | `Door.RotateTo`, `SceneLoader`, `Flashlight.Flicker` | actions étalées dans le temps sans bloquer le jeu |
| **Triggers physiques** | `LevelExit`, `SpatialAudioTrigger`, `SceneTrigger` | `Collider` en *Is Trigger* + `OnTriggerEnter` + `CompareTag("Player")` |
| **`static`** | `ScoreManager.s_score` | le score survit au changement de scène |
| **`DontDestroyOnLoad`** | `ScreenFader` | l'écran noir persiste pendant le chargement de la scène suivante |
| **`Time.timeScale`** | `GameState` | 0 = pause, 1 = jeu normal |
| **Quaternions** | `Door` | `Quaternion.Slerp` + `AnimationCurve` pour une rotation fluide de la porte |
| **Propriétés** (`=>`, `{ get; private set; }`) | `Battery01`, `IsOpen`, `HasEnough` | lecture publique, écriture contrôlée |
| **Opérateur `?.`** | `ScoreManager.Instance?.AddPoints(...)` | n'appelle que si l'objet existe |

### 6.3 Les scripts gameplay (B) un par un, avec les if-then-else exigés

**`Flashlight.cs`** — *objet GRAB* (`XRGrabInteractable`)
- `selectEntered` (on l'attrape) → marquée comme ramassée, le halo lumineux disparaît.
- `activated` (gâchette) → `ToggleLight()`.
- **if/else n°1** : `if (_battery <= 0f)` → son « mort » + clignotement, `else` → allume/éteint.
- **if/else n°2** (dans `Update`) : si pas encore ramassée → pas de décharge ; batterie à 0 → s'éteint ;
  `else if (Battery01 < lowBatteryThreshold)` → **clignotement aléatoire** pour la tension.
- Debug : bouton X (main gauche) ou touche B pour vider la batterie pendant la démo.

**`Collectible.cs`** — *objet GRAB*, les reliques
- Ramassée par `selectEntered` **ou** simple toucher (`hoverEntered` + distance ≤ 0,3 m, pour ne pas compter le rayon).
- **if/else** : `if (isCursed)` → retire des points, `else` → ajoute des points.
- Animation idle (rotation + flottement sinusoïdal) pour attirer l'œil.

**`PokeButton.cs`** — *objet POKE* (`XRSimpleInteractable` + `XRPokeFilter` + `XRPokeFollowAffordance`)
- **if/else** : `if (ConditionMet())` → `onSuccess` (ou `onToggleOff` en mode interrupteur), `else` → son d'échec +
  message (« Relics: 2 / 5 »), affiché par le `MessageUI` branché **sinon** par le HUD.
- Conditions : `None`, `RequiresScore` (assez de reliques, valeur lue dans `GameConfig`), `RequiresUnlocked`.
- `Press()` publique : même effet qu'un poke (tests, UnityEvent).
- Deux prefabs dans `Prefabs/Interactables/`, construits à partir du bouton du sample XRI *Poke Interactions* :
  - **`LightSwitch`** : interrupteur en mode *toggle* ; chaque appui allume / éteint sa lumière (`onSuccess` /
    `onToggleOff` → `SetActive`). A peut rebrancher les événements sur une vraie lampe de la pièce.
  - **`DoorButton`** : `RequiresScore` ; **if** toutes les reliques **then** `onSuccess` (à brancher par A sur
    `Door.Unlock` + `Door.Toggle` de la porte EXIT) **else** son + message « Find all the relics first ».

**`Door.cs`** — porte à charnière animée par code
- **if/else** : `if (locked)` → son + message, pas d'animation ; `else if (IsOpen)` → ferme, `else` → ouvre.
- Ouvre **du côté opposé au joueur** (produit scalaire `Vector3.Dot` entre la direction du joueur et l'avant de la porte).
- Peut charger une scène à l'ouverture.

**`KeyItem.cs`** — clé : la ramasser appelle `door.Unlock()` (if porte assignée / else warning).

**`Openable.cs`** — tiroirs et portes de meubles : `if (IsOpen)` ferme `else` ouvre.

**`StickToHand.cs`** — une fois attrapée, la lampe reste collée à la main (pas besoin de garder le grip) :
**if** c'est une main (`XRBaseInputInteractor`) **then** attacher, **else** (socket, regard) rien.

**`ScoreManager.cs`** — score statique, `AddPoints`, `HasEnough`, événement `ScoreChanged(score, requis)`.

**`GameState.cs`** — machine à états, `ApplyConfig()` applique volume et vitesse de déplacement au
`ContinuousMoveProvider` de XRI.

**`ManorGoal.cs`** — but du manoir : verrouille la porte EXIT au départ ; **if** toutes les reliques **then**
`Unlock()` + message « Escape through the EXIT door! » **else** message « relics found: x / y » ; à l'ouverture →
écran de victoire (caméra noire, seule la couche UI visible) puis retour au village.

**`LevelExit.cs`** — **if** assez de reliques **then** (**if** sortie finale **then** `Win()` **else** charger la
scène) **else** message + son refusé. (Imbriqué : bon exemple d'if-then-else.)

**`SceneLoader.cs` + `ScreenFader.cs`** — changement de scène avec **fondu au noir** (0,6 s puis 3 s de retour) :
réduit l'inconfort (cybersickness) d'une téléportation brutale.

### 6.4 Les scripts des autres (à connaître dans les grandes lignes)
- **Audio (D)** : `SpatialAudioTrigger` (force `spatialBlend = 1` = son 100 % 3D, atténuation logarithmique, délai
  aléatoire), `Footsteps`, `GrabSound`, `DemonIntro` (intro du démon + sous-titres), `DemonAnimator` (animation
  procédurale : le modèle n'avait pas de squelette au départ), `DeathSequence` (screamer + mort).
- **UI (C)** : `GameHUD` (HUD collé à la tête : reliques, chrono batterie, objectif), `BatteryGaugeUI`,
  `BatteryFearFX` (vignette + battements de cœur quand la batterie baisse), `GameOverUI`, `FlashlightGameOver`
  (surveille `Battery01` → `GameState.Lose()`, **sans modifier `Flashlight.cs`** = respect de la propriété),
  `MessageUI`, `PlayerLock` (bloque le joueur pendant les cinématiques).
- **Guns** : `Gun` (gâchette = tir par raycast, laser de visée ; if munitions vides → clic else tir),
  `AmmoPool`, `GunPickup` (+ score), `GunRack`, `DemonEncounter` (démon immortel), `EndingSequence`.
- **Player** : `DesktopPlayer` (joueur ZQSD/souris pour tester sans casque ; se désactive si un casque est actif),
  `PlayerHeightOffset` (+15 cm de caméra), `FollowHead`.

---

## 7. Étape 6 : VR, interactions et locomotion

- **XR Origin** du Starter Assets XRI : caméra + deux manettes avec **Near-Far Interactor** (attraper de près ou au
  rayon), **Poke Interactor** (bout du doigt).
- **Grab** : `XRGrabInteractable` + `Rigidbody` sur l'objet (lampe, reliques, pistolets, clé).
- **Poke** : `XRSimpleInteractable` + `XRPokeFilter` (boutons).
- **Locomotion** : déplacement continu (stick gauche, vitesse dans `GameConfig`), **téléportation** (sols en
  `TeleportationArea`, couche Teleport), **rotation** (smooth turn partout, demi-tour 180° retiré pour le confort,
  commits `98c9bf0`, `6f44b09`).
- **Confort / cybersickness** : fondus au noir entre scènes, joueur bloqué pendant les transitions, pas de rotation
  brutale, lampe fixée à la main.
- **UI** : uniquement world-space ou attachée à la caméra (jamais en screen-space overlay, invisible en VR) ;
  `Tracked Device Graphic Raycaster` pour cliquer avec les rayons.

---

## 8. Étape 7 : assets

| Asset | Source | Usage |
|---|---|---|
| Village abandonné (`Flooded_Grounds`, `ZNS3D`, `Furniture`, « Asset pack for horror game ») | Asset Store (gratuits) | scène `VillageAbandonne` → **exigence Marketplace** |
| **FpsHorrorKit** | Asset Store | meubles, portes, lustres de la villa et du manoir (converti HDRP → URP, textures réduites) |
| Démon « Demon » de **Grefuntor** | OpenGameArt, **CC-BY 3.0** (crédit obligatoire) | intro + rencontre ; ne compte **pas** comme asset Marketplace |
| Sons | libres de droits + générés par code | crédits dans `Audio/SFX/CREDITS.txt` |
| Modèle « fait maison » | **Blender, par l'équipe** | → `Models/` (exigence du cours, **pas** fait par l'IA) |

---

## 9. Étape 8 : tests et build

1. **Sans casque** : XR Device Simulator (simule tête + manettes au clavier/souris) ou `DesktopPlayer` (FPS ZQSD).
2. **Scènes Sandbox** (`Scenes/Sandbox/`) : chacun teste ses prefabs sans toucher aux scènes principales.
3. **Dans le casque** : sur le Mac d'intégration, *Build Profiles > Android > Build And Run* → `.apk` installé sur le
   Quest (mode développeur activé dans l'app Meta Horizon).
4. **Definition of Done** (`Docs/TQM_TACHES.md`) : compile sans erreur, testé au simulateur, testé au casque,
   ≥ 72 FPS sur Quest, relu en PR, tableau d'exigences mis à jour.

---

## 10. Correspondance avec les exigences du cours

| Exigence | Ce qu'on a fait |
|---|---|
| ≥ 2 scènes navigables | `VillageAbandonne` → `ManoirInterieur` (`SceneTrigger`, `ManorEntrance`, `SceneLoader` avec fondu) ; victoire → retour au village |
| ≥ 1 asset Marketplace | village + FpsHorrorKit (Asset Store) |
| ≥ 1 modèle maison | modèle Blender de l'équipe (`Models/`) |
| ≥ 2 grab | lampe torche, reliques, pistolets, clé |
| ≥ 2 poke | prefabs `LightSwitch` (interrupteur) et `DoorButton` (bouton de la porte EXIT) avec `PokeButton` — **à placer dans les scènes par A** |
| ≥ 2 if-then-else liés à une interaction | `Flashlight` (batterie vide ?), `Collectible` (maudite ?), `PokeButton` (condition ?), `Door` (verrouillée ?), `LevelExit`/`ManorGoal` (assez de reliques ?), `Gun` (munitions ?) |
| Score | `ScoreManager` + `Collectible` + HUD « Relics x / 5 » |
| Locomotion | continu + téléportation + rotation (XRI) |
| Audio spatial | `SpatialAudioTrigger`, voix du démon en 3D, pas, porte qui claque derrière le joueur |
| UI | HUD, jauge de batterie, messages, Game Over, écran de victoire, sous-titres |

---

## 11. Questions probables du prof (et réponses courtes)

**Pourquoi Unity et pas Unreal ?** C# plus accessible, excellent support Quest/Android, XRI fournit grab/poke/locomotion
tout faits, gros Asset Store gratuit.

**Pourquoi URP ?** Le Quest est un GPU mobile : URP est léger et optimisé (HDRP n'est pas supporté sur Android).

**Pourquoi OpenXR plutôt que le Oculus SDK ?** Standard ouvert de Khronos, recommandé par Unity et Meta ; le
« feature group Meta Quest » ajoute ce qui est spécifique au Quest.

**Pourquoi IL2CPP et ARM64 ?** Le Quest a un processeur ARM 64 bits ; Mono ne supporte pas ARM64 sur Android ;
IL2CPP compile en natif (plus rapide) et est exigé pour publier.

**Différence grab / poke ?** Grab = on **sélectionne** l'objet (grip) et il suit la main (`XRGrabInteractable`).
Poke = on **appuie** avec le doigt, l'objet ne bouge pas, il réagit au contact (`XRSimpleInteractable` + `XRPokeFilter`).

**Comment marche le score entre deux scènes ?** Variable `static` dans `ScoreManager` (une variable statique
appartient à la classe, pas à l'objet, donc elle survit à la destruction de la scène). `resetOnLoad` remet à 0 pour
une nouvelle partie.

**Pourquoi un ScriptableObject `GameConfig` ?** Un seul endroit pour équilibrer le jeu (batterie, score requis) sans
toucher au code ni chercher dans chaque scène ; partagé par plusieurs scripts.

**Pourquoi des événements plutôt que des appels directs ?** Découplage : `ScoreManager` ne connaît pas l'UI ; l'UI de C
s'abonne à `ScoreChanged`. Chacun travaille dans ses fichiers sans casser l'autre.

**Pourquoi s'abonner dans `OnEnable` et se désabonner dans `OnDisable` ?** Éviter les appels sur un objet détruit
(fuites mémoire / `MissingReferenceException`).

**Comment l'audio est-il spatialisé ?** `AudioSource.spatialBlend = 1` (3D), atténuation logarithmique avec la
distance ; Unity calcule le panoramique selon la position de la tête (l'`AudioListener` est sur la caméra du casque).

**Qu'est-ce que Git LFS et pourquoi ?** Voir §4.3.

**Pourquoi versionner les `.meta` ?** Voir §4.2 (GUID).

**Comment évitez-vous les conflits ?** Propriété des fichiers par personne, une scène = une personne, prefabs,
une branche par tâche, PR relue, merge par l'intégrateur, `eol=lf`, Smart Merge Unity.

**Qu'est-ce que le MCP ? Qu'a fait l'IA exactement ?** Voir §5. L'IA a écrit/corrigé du code et des outils d'éditeur,
configuré des scènes via MCP ; l'équipe a défini le concept, les règles (`CLAUDE.md`), choisi les assets, testé
dans le casque, fait le modèle 3D, et mesure les résultats.

**Comment avez-vous contrôlé l'IA ?** `CLAUDE.md` (règles + propriété des fichiers + interdits), revue de chaque PR
par un humain, tests au simulateur puis au casque, commits tracés « Claude », possibilité de `git revert`.

**Qu'est-ce que TQM / PDCA chez vous ?** Plan (tâches + Definition of Done) → Do (branche) → Check (simulateur,
casque, checklist) → Act (correction, leçon dans `JOURNAL.md`). Ex. : le manoir ProBuilder a été testé, jugé
insuffisant, **annulé** (`git revert`) et remplacé par FpsHorrorKit.

**Comment réduisez-vous la cybersickness ?** Fondus noirs, téléportation disponible, smooth turn sans demi-tour brusque,
pas de mouvement de caméra imposé hors cinématiques, hauteur de caméra corrigée.

**Comment visez-vous 72 FPS ?** URP mobile, textures réduites à 1024 px, peu de lumières temps réel, ombres coupées
sur les lumières secondaires (`LightShadows.None`), modèle de démon léger (~1,9 k faces).

---

## 12. Points faibles à connaître AVANT l'oral (honnêteté)

Le prof peut ouvrir le projet : mieux vaut les connaître (et idéalement les corriger avant).

0. **⚠️ Exigence POKE non couverte actuellement** : `PokeButton.cs` n'est utilisé dans **aucune** scène ni aucun
   prefab (aucun `XRPokeFilter` dans `VillageAbandonne` ni `ManoirInterieur`). Les boutons poke existaient dans le
   blockout 01/02, supprimé depuis. → il faut créer au moins **2 prefabs poke** (ex. interrupteur de lumière +
   bouton qui ouvre la porte EXIT) et les faire placer par A. **Priorité n°1.**
1. ~~`GameConfig` contient les anciens noms de scène~~ → **corrigé** : `entranceScene = VillageAbandonne`,
   `basementScene = Manor_GroundFloor` (les champs gardent leur nom pour ne pas casser la sérialisation).
2. **`CLAUDE.md`** décrit encore le concept « hall + sous-sol » : le tableau d'exigences et le concept sont à
   actualiser (relu en PR).
3. **`Docs/JOURNAL.md` est vide** : il faut y consigner les séances et surtout les **tests réels** (FPS, playtests),
   sinon la partie Results du rapport n'a pas de données.
4. **Version Unity** : `SETUP.md` dit `6000.3.26f1`, le projet est en `6000.3.18f1` → harmoniser.
5. **Modèle Blender maison** : `Models/` ne contient que le démon (tiers) → vérifier que le modèle de l'équipe est
   bien ajouté.
6. **Fichiers non commités** sur cette machine : `Assets/RadioInteractive.cs` (hors `_Project/` et sans namespace
   `LastLight`), plusieurs dossiers d'assets importés (`AK STUDIO ART`, `NextGen Furniture Pack`, `Victorian Study`,
   `CobraGamesAssets`, `VRTemplateAssets`…), `.mcp.json`, et `com.unity.xr.hands` dans `manifest.json`
   (dossier de A : à valider avec Ilaina avant de committer).
7. Le prefab `Flashlight` a été créé par C dans le dossier de B (pour tester l'intro) : c'est documenté et accepté,
   mais à savoir expliquer.
