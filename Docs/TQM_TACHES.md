# Gestion de projet — Total Quality Management

## Principes TQM appliqués au projet
1. **Orientation client** : le « client » = le joueur + les enseignants (grille d'exigences). Chaque fonctionnalité est reliée à une exigence (voir tableau dans `CLAUDE.md`).
2. **Implication de toute l'équipe** : chacun est responsable d'un domaine mais relit le travail des autres (pull requests).
3. **Amélioration continue — cycle PDCA** à chaque sprint :
   - **Plan** : choisir les tâches du sprint, définir le critère « terminé ».
   - **Do** : développer sur une branche.
   - **Check** : test dans le XR Device Simulator puis dans le casque ; checklist qualité ci-dessous.
   - **Act** : corriger, noter la leçon apprise dans `JOURNAL.md`.
4. **Décisions fondées sur des faits** : tests utilisateurs, FPS mesurés, retours de testeurs (consignés).
5. **Approche processus** : même flux pour toutes les tâches (issue → branche → PR → test → merge).

## Outil
Tableau **GitHub Projects** (colonnes : Backlog / À faire / En cours / À tester / Terminé). Une issue par tâche ci-dessous.

## Checklist qualité (Definition of Done)
- [ ] Compile sans erreur ni warning bloquant
- [ ] Testé dans le XR Device Simulator
- [ ] Testé dans le casque (pour les interactions et le confort)
- [ ] ≥ 72 FPS sur Quest dans la scène concernée
- [ ] Relu par une autre personne (PR)
- [ ] Tableau d'exigences de `CLAUDE.md` mis à jour

## Répartition par personne (4 personnes, ~50 h)
Règle d'or : **chacun ne modifie que ses dossiers** (voir « Répartition et propriété des fichiers » dans `CLAUDE.md`). B, C et D livrent des **prefabs** ; A est seul à éditer les scènes 01/02, les ProjectSettings et les imports d'assets. Une branche par tâche (`feat/<tâche>`), PR vers `main`, relue par une autre personne. **Tout ce qui demande Unity doit être fini avant la Norvège** (là-bas seul le Mac a Unity).

### A — Ilaina : intégration, scènes, build (Mac principal)
| # | Tâche | Exigence | Estim. | Dépend de | Statut |
|---|---|---|---|---|---|
| A1 | Setup Unity 6.3 + URP + XRI 3.7 + OpenXR Quest | — | 2 h | — | ✅ `59f404f`, `1f67c6f` |
| A2 | MCP for Unity + Claude Code sur le Mac | — | 1 h | A1 | |
| A3 | Test chaîne build .apk → Quest | .apk | 1 h | A1 | |
| A4 | XR Origin + locomotion (continu, téléport, snap turn) + tag Player | Locomotion | 2 h | A1 | ✅ `1df9936` (dans les scènes) — reste : en faire le prefab `Prefabs/Player/XR Origin` pour les Sandbox |
| A5 | Scènes 01_Entrance + 02_Basement (blockout, bouton poke, LevelExit) | 2 scènes | 6 h | A4 | ✅ `1df9936` (blockout) |
| A6 | Importer l'asset Marketplace/FAB choisi par D (dans `Assets/<NomAsset>/`) | Marketplace | 1 h | D2 | |
| A7 | Éclairage sombre définitif + intégration des prefabs B, C, D dans les scènes | toutes | 4 h | B*, C*, D* | |
| A8 | Optimisation (≥ 72 FPS) + build final .apk + captures/vidéo | .apk | 3 h | A7 | |

### B — Ben : gameplay
| # | Tâche | Exigence | Estim. | Dépend de | Statut |
|---|---|---|---|---|---|
| B1 | Scène `Scenes/Sandbox/B_Gameplay.unity` (XR Origin + XR Device Simulator) | — | 0,5 h | A4 | |
| B2 | Prefab `GameManager` (GameState + ScoreManager + SceneLoader) relié à `GameConfig.asset` | Score | 1 h | B1 | `GameConfig.asset` créé par A |
| B3 | Prefab `Flashlight` (grab, gâchette, batterie, clignotement) | Grab, if/else | 2 h | B1 | |
| B4 | Prefab `Relic` (grab + score, variante maudite) — mesh provisoire puis modèle de C | Grab, Score | 2 h | B2 | |
| B5 | Prefabs poke : `LightSwitch` (toggle) + digicode / `DoorButton` + `Door` animée | Poke, if/else | 3 h | B1 | |
| B6 | Prefab `LevelExit` (normal + sortie finale → Win) + fondu `SceneLoader` | 2 scènes, if/else | 2 h | B2 | |
| B7 | (Option) clé grab qui déverrouille la porte | Grab | 1,5 h | B5 | |
| B8 | Tests gameplay dans le Simulator + note d'intégration pour A7 | DoD | 1 h | B3–B6 | |

### C — Sadok : UI, modèle 3D, rapport
| # | Tâche | Exigence | Estim. | Dépend de | Statut |
|---|---|---|---|---|---|
| C1 | Tableau GitHub Projects + une issue par tâche de ce fichier | TQM | 1 h | — | |
| C2 | Scène `Scenes/Sandbox/C_UI.unity` | — | 0,5 h | A4 | |
| C3 | Prefabs UI world-space : `ScoreUI` (poignet), `MessageUI` (devant la caméra) | UI, Score | 2 h | C2 | |
| C4 | Prefabs UI : menu de départ (→ `GameState.StartGame`), menu pause, écran de fin (`onWin` / `onGameOver`) | UI | 3 h | C3 | |
| C5 | Modèle 3D maison dans Blender (relique) → `Models/Relic.fbx`, remis à B pour B4 | Self-made | 4 h | — | |
| C6 | Coordination du rapport (plan, figures, références) | Rapport | continu | — | |

### D — Thomas : ambiance & horreur
| # | Tâche | Exigence | Estim. | Dépend de | Statut |
|---|---|---|---|---|---|
| D1 | Installer l'environnement (voir `Docs/SETUP.md`) + scène `Scenes/Sandbox/D_Ambience.unity` | — | 1 h | A4 | |
| D2 | Choisir l'asset Marketplace/FAB gratuit (décor abandonné / monstre), vérifier URP + poids pour Quest, le transmettre à A | Marketplace | 1,5 h | — | |
| D3 | Sons libres de droits (ambiance, pas, porte, jumpscares) dans `Audio/` + licences notées | Audio | 1,5 h | — | |
| D4 | Prefabs `Prefabs/Audio/` : ambiance en boucle par scène + 3–4 `SpatialAudioTrigger` (jumpscares, apparition furtive) | Audio spatial | 3 h | D3 | |
| D5 | Prefabs `Prefabs/Environment/` : props d'ambiance (meubles, débris) à partir de l'asset de D2 + matériaux dans `Materials/` | Marketplace | 3 h | A6 | |
| D6 | Questionnaire de playtest + protocole (peur, présence, cybersickness — cf. `RAPPORT_PLAN.md` §2) | Rapport | 1,5 h | — | |

### Tous
| # | Tâche | Estim. | Resp. | Statut |
|---|---|---|---|---|
| T1 | Playtests (≥ 3 testeurs) + mesures → `JOURNAL.md` | 3 h | A (casque) + D (questionnaire) + B, C | |
| T2 | Rapport (anglais) : A → setup XR & build ; B → gameplay & if/else ; C → intro, UI, modèle, coordination ; D → audio spatial, protocole & résultats | 8 h | C coord. | |
| T3 | Revue croisée des PR | continu | tous | |

## Calendrier conseillé
- **Sprint 1** : A2–A3, prefab XR Origin · B1–B3 · C1–C3 · D1–D3. → XR Origin partagé, lampe testable, asset choisi.
- **Sprint 2** : A6 · B4–B6 · C4–C5 · D4–D5. → tous les prefabs prêts.
- **Sprint 3 (avant la Norvège)** : A7 · B7–B8 · D6 → **première .apk complète**, premiers playtests T1.
- **Sprint 4 (Norvège)** : corrections PDCA sur le Mac, A8, rapport T2 (les autres via GitHub depuis le téléphone).

## Points de contact entre personnes
- **A4 → tous** : le prefab XR Origin sert de base à toutes les scènes Sandbox.
- **D2 → A6 → D5** : D choisit l'asset, A l'importe, D en fait des prefabs de décor.
- **C5 → B4** : C livre `Models/Relic.fbx`, B remplace le mesh provisoire.
- **C3/C4 ↔ B** : `LevelExit` / `PokeButton` attendent une référence `MessageUI` ; les menus de C appellent `GameState` (B). Prévenir l'autre en cas de changement d'API.
- **B, C, D → A7** : chaque prefab est livré avec une note dans la PR (« à placer où, quoi câbler »).
