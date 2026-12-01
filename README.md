# Last Light — VR Horror (Projet 2)

Kit de démarrage. Le contexte complet du projet est dans **`CLAUDE.md`**.

## Mise en place (PC principal)
1. **Outils** : Unity 6.3 LTS (+ Android Build Support), Visual Studio 2022 (workload Unity), Git, Git LFS (`git lfs install`), Python 3.10+, `uv`, Claude Code (connecté).
2. **Cloner** ce dépôt : `git clone <url>`.
3. **Créer le projet Unity** : Unity Hub → New project → template **Universal 3D (URP)** → *Location* = le dossier parent, *Name* = le nom du dossier cloné. Si Unity refuse un dossier non vide, créez le projet ailleurs, puis copiez `Assets/`, `Packages/` et `ProjectSettings/` dans le dossier cloné (sans écraser `Assets/_Project`).
4. **Ouvrir Claude Code** dans le dossier et écrire :
   > Lis CLAUDE.md. Aide-moi à installer XR Interaction Toolkit (+ Starter Assets et XR Device Simulator), OpenXR avec le feature group Meta Quest, configurer le build Android pour Quest, puis installer MCP for Unity (CoplayDev) et le connecter à Claude Code.
5. **Tester** : scène vide → build .apk → installation sur le Quest (mode développeur activé dans l'app Meta Horizon).
6. **Committer et pousser** les dossiers `Assets/`, `Packages/` et `ProjectSettings/`.

## Autres membres
Cloner le dépôt et ouvrir le projet avec la même version de Unity. Avant d'éditer une scène, prévenez le groupe (voir les règles dans `CLAUDE.md`).

## Docs
- `Docs/TQM_TACHES.md` : méthode TQM, checklist qualité, backlog
- `Docs/RAPPORT_PLAN.md` : plan du rapport
- `Docs/JOURNAL.md` : journal de séances
