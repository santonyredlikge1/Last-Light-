# CLAUDE.md — Projet 2 VR : jeu d'horreur

Ce fichier donne le contexte du projet à Claude (Claude Code, web ou mobile). Lis-le en entier avant toute action.

## Le projet
- Cours blended VR/AR (5 ECTS), **Projet 2** (~50 h), évaluation portfolio 100 % : **logiciel + rapport scientifique**, notés ensemble.
- Livrables : projet Unity complet + **.apk** (Meta Quest) + rapport écrit (en anglais).
- Équipe : 4 personnes (voir « Répartition ») : un **Mac principal** + des PC Windows. Installation et ordre de mise en place : voir **[`Docs/SETUP.md`](Docs/SETUP.md)**. Gestion du projet selon **Total Quality Management** (voir `Docs/TQM_TACHES.md`).
- Thème : **jeu d'horreur en VR**. Titre provisoire : *Last Light*.

## Concept de jeu (à affiner par l'équipe)
Le joueur se réveille dans un bâtiment abandonné, de nuit.
- **Scène 1 `01_Entrance`** : hall d'entrée = tutoriel + menu. Le joueur attrape une lampe torche, apprend à se déplacer, appuie (poke) sur un interrupteur / digicode pour ouvrir la porte vers le sous-sol.
- **Scène 2 `02_Basement`** : sous-sol sombre. Le joueur doit **collecter des reliques** (score) en évitant/subissant des jumpscares audio spatialisés. Quand le score requis est atteint, la sortie s'ouvre → écran de fin / retour scène 1.

## Exigences du cours → où elles sont couvertes
| Exigence | Implémentation prévue | Statut |
|---|---|---|
| ≥ 2 scènes navigables | `01_Entrance` ↔ `02_Basement` via `SceneLoader` / `LevelExit` | fait (blockout) : bouton poke → sous-sol, sortie du sous-sol → entrée si score atteint |
| ≥ 1 asset Marketplace/FAB | ex. décor de bâtiment abandonné / modèle de monstre (Asset Store ou FAB, gratuit) | à faire |
| ≥ 1 modèle 3D « fait maison » | **fait par l'équipe dans Blender** (ex. relique, poupée, clé) → `Assets/_Project/Models/` | à faire (humain) |
| ≥ 2 objets grab | `Flashlight`, `Collectible` (reliques), clé | scripts prêts |
| ≥ 2 objets poke | `PokeButton` (interrupteur lumière, digicode / bouton porte) | scripts prêts |
| ≥ 2 if-then-else dans un script lié à une interaction | `PokeButton` (porte verrouillée ou non), `Flashlight` (batterie vide ou non), `LevelExit` (score suffisant ou non), `Collectible` | scripts prêts |
| Système de score | `ScoreManager` + `Collectible` + `ScoreUI` | scripts prêts |
| Locomotion | XRI : déplacement continu + téléportation + snap turn (XR Origin du Starter Assets) | fait : XR Origin dans les 2 scènes, sols en TeleportationArea (couche Teleport) |
| Audio spatial | `SpatialAudioTrigger` (spatialBlend = 1, 3D rolloff) + ambiance | scripts prêts |
| UI | `ScoreUI`, menu de départ, message « porte verrouillée », écran de fin | scripts prêts |

Garder ce tableau à jour quand une exigence est terminée.

## Stack technique (ne pas changer sans accord de l'équipe)
- **Unity 6.3 LTS** (6000.3.x), module **Android Build Support** installé.
- IDE : **Visual Studio Community 2022/2026** + workload « Game development with Unity » (Windows) ; **VS Code** + extension Unity (Mac).
- Rendu : **URP**.
- XR : **XR Interaction Toolkit 3.x** (+ Starter Assets + XR Device Simulator), **OpenXR** avec feature group **Meta Quest**.
- UI : uGUI + TextMeshPro (world-space canvas, pas d'UI en screen-space en VR).
- Cible : **Meta Quest** (Android, ARM64, IL2CPP, min API selon les recommandations Meta).
- Pilotage de l'éditeur par Claude : **MCP for Unity** (CoplayDev, gratuit, nécessite Python + `uv`).
- Versionnement : Git + **Git LFS** sur GitHub (dépôt privé).

## Arborescence
```
Assets/_Project/
  Scripts/Core         ScoreManager, SceneLoader, LevelExit, GameState, GameConfig
  Settings/            GameConfig.asset (Create > Last Light > Game Config)
  Scripts/Interaction  Flashlight, Collectible, PokeButton
  Scripts/Audio        SpatialAudioTrigger
  Scripts/UI           ScoreUI, MessageUI
  Scenes/              01_Entrance.unity, 02_Basement.unity
  Scenes/Sandbox/      scènes de test perso (B_*, C_*, D_*), jamais dans la build
  Prefabs/Player|Interactables|UI|Audio|Environment/
  Models/  Audio/  Materials/
Docs/                  SETUP.md, TQM_TACHES.md, RAPPORT_PLAN.md, JOURNAL.md
```
Tout ce qui est à nous va dans `Assets/_Project/`. Les assets importés (Asset Store/FAB, Samples XRI) restent dans leurs propres dossiers.

## Conventions de code
- C#, namespace `LastLight`. Noms en anglais, commentaires courts (FR ou EN).
- Une responsabilité par script ; références via `[SerializeField] private`.
- Événements XRI : `selectEntered` (grab/poke), `activated` (gâchette sur objet tenu).
- Namespaces XRI 3.x : `UnityEngine.XR.Interaction.Toolkit` et `UnityEngine.XR.Interaction.Toolkit.Interactables`.
- Pas de `FindObjectOfType` dans `Update`. Préférer `ScoreManager.Instance` / `GameState.Instance`.
- **Valeurs de réglage dans `GameConfig`** (ScriptableObject unique) : score requis, batterie de la lampe, seuil batterie faible, volume, vitesse de déplacement, noms des scènes. Un script qui en dépend expose un champ `[SerializeField] private GameConfig config;` optionnel : s'il est assigné, il prime ; sinon le script garde ses valeurs d'inspecteur.
- **État du jeu via `GameState`** (Menu, Playing, Paused, GameOver, Win) : un par scène sur le `GameManager`, à côté de `ScoreManager`. Changer d'état uniquement via `StartGame`/`Pause`/`Resume`/`TogglePause`/`Lose`/`Win` ; l'UI (menu, pause, fin) s'abonne à `StateChanged` ou aux UnityEvents. La pause met `Time.timeScale = 0`.
- `LevelExit` avec **Is Final Exit** coché appelle `GameState.Win()` au lieu de charger une scène.

## Règles de collaboration (IMPORTANT)
- **Une scène = une personne à la fois.** Unity fusionne très mal les `.unity`. Annoncer dans le groupe avant d'éditer une scène, sinon travailler en **prefabs**.
- Une branche par tâche (`feat/flashlight`, `fix/door-sound`), puis pull request vers `main`.
- Ne jamais committer `Library/`, `Temp/`, `Builds/` (cf. `.gitignore`).
- Fichiers binaires (fbx, wav, png…) via Git LFS (cf. `.gitattributes`).
- Toujours committer le `.meta` avec son fichier.
- Le **Mac principal** (celui qui part en Norvège) est le poste d'intégration : c'est lui qui merge, teste dans le casque et build l'.apk.

## Ce que Claude doit faire / ne pas faire
- ✅ Écrire et corriger les scripts, monter les scènes via MCP, configurer XR/build, tenir à jour ce fichier et `Docs/`.
- ✅ Tester d'abord avec le **XR Device Simulator** avant de demander un test dans le casque.
- ❌ Ne pas créer le modèle 3D « fait maison » : c'est l'équipe qui le fait (exigence du cours).
- ❌ Ne pas inventer de résultats pour le rapport : les sections Results/Discussion se basent sur les tests réels de l'équipe (consignés dans `Docs/JOURNAL.md`).
- Demander avant de supprimer des assets ou de modifier une scène que quelqu'un d'autre édite.

## Répartition et propriété des fichiers
Chaque membre a son propre Claude Code. **Au début de chaque session, Claude demande « Tu es A, B, C ou D ? »** (sauf si on le lui a dit) **puis ne modifie que les fichiers de cette personne.** Pour un fichier d'une autre personne : proposer le changement à l'utilisateur (à transmettre à son propriétaire), ne pas l'éditer.

| Personne | Rôle | Possède (seul à modifier) |
|---|---|---|
| A — Ilaina (GitHub `Rneib`), Mac principal | Intégration, scènes, build | `Assets/_Project/Scenes/01_Entrance.unity` et `02_Basement.unity` (éclairage compris), `Prefabs/Player/`, `ProjectSettings/` (tags, layers, Build List), `Packages/`, dossiers des assets tiers importés (`Assets/<NomAsset>/`) |
| B — Ben | Gameplay | `Scripts/Core/`, `Scripts/Interaction/`, `Prefabs/Interactables/`, `Settings/GameConfig.asset`, `Scenes/Sandbox/B_*.unity` |
| C — Sadok | UI, modèle 3D & rapport | `Scripts/UI/`, `Prefabs/UI/`, `Models/` (Blender), `Docs/` (rapport, TQM, journal), `Scenes/Sandbox/C_*.unity` |
| D — Thomas | Ambiance & horreur | `Scripts/Audio/`, `Prefabs/Audio/`, `Prefabs/Environment/` (décor, props), `Audio/`, `Materials/`, `Scenes/Sandbox/D_*.unity` |

- **B, C et D ne touchent jamais aux scènes 01/02** : ils livrent des **prefabs** testés dans leur scène Sandbox (avec le XR Device Simulator), puis A les place et les branche dans les scènes.
- Besoin d'un tag, d'un layer, d'un package, d'un import d'asset ou d'une scène dans la Build List → demander à A.
- `CLAUDE.md` : chacun peut mettre à jour la ligne de **ses** exigences dans le tableau ; le reste du fichier se modifie via PR relue par une autre personne.
- En Norvège, seul le Mac a Unity et Claude : finir les prefabs **avant le départ**.
- Tâches détaillées, ordre et dépendances : `Docs/TQM_TACHES.md`.
