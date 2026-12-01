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

## Backlog initial (~50 h)
| # | Tâche | Exigence | Resp. | Estim. | Statut |
|---|---|---|---|---|---|
| 1 | Setup projet Unity 6.3 + URP + XRI + OpenXR Meta Quest | — | A | 2 h | |
| 2 | Installer MCP for Unity + Claude Code sur le PC principal | — | A | 1 h | |
| 3 | Test chaîne build .apk → Quest (scène vide) | .apk | A | 1 h | |
| 4 | Dépôt GitHub + LFS + tableau Projects | TQM | C | 1 h | |
| 5 | XR Origin + locomotion (continu, téléport, snap turn) + tag Player | Locomotion | A | 2 h | |
| 6 | Scène 01_Entrance (blockout + éclairage sombre) | 2 scènes | A | 4 h | |
| 7 | Scène 02_Basement (blockout + éclairage) | 2 scènes | A | 4 h | |
| 8 | Import asset Marketplace/FAB (décor) | Marketplace | B | 1 h | |
| 9 | Modèle 3D maison dans Blender (relique) + import | Self-made | C | 3 h | |
| 10 | Lampe torche (grab + gâchette + batterie) | Grab, if/else | B | 2 h | |
| 11 | Reliques collectibles + ScoreManager + ScoreUI | Grab, Score, UI | B | 3 h | |
| 12 | Boutons poke : interrupteur + bouton porte | Poke, if/else | B | 3 h | |
| 13 | Sortie de niveau (LevelExit) + transitions avec fondu | 2 scènes, if/else | B | 2 h | |
| 14 | Audio : ambiance + jumpscares spatialisés | Audio spatial | C | 4 h | |
| 15 | UI : menu départ, messages, écran de fin | UI | C | 3 h | |
| 16 | Playtests (≥ 3 testeurs) + mesures | Rapport | Tous | 3 h | |
| 17 | Optimisation + build final .apk | .apk | A | 2 h | |
| 18 | Rapport (rédaction + figures) | Rapport | Tous (C coord.) | 8 h | |
| 19 | Vidéo / captures pour le rapport | Rapport | A | 1 h | |
