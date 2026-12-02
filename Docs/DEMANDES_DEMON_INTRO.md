# Demon intro + Game Over — requests to the other owners

Branch: `feat/demon-intro-gameover` (Sadok / C). This branch only touches C's files.
The parts below belong to Ben (B) and Ilaina (A): please do them on your own branch.

## New concept (to validate by the team)
1. When the player enters the **manor**, a **demon** appears and says it will kill the player
   unless they find the **pieces of the pistol** hidden in the manor.
2. After the intro, the player gets the **flashlight**.
3. If the flashlight battery runs out → **Game Over** screen.

→ The "Concept" section of `CLAUDE.md` must be updated (relics → pistol pieces) once the team agrees.

## What C delivers (this branch)
- `Scripts/Audio/DemonIntro.cs`: trigger zone → demon appears, 3D voice + subtitles, then disappears
  and activates the objects in `activateOnFinish` (the flashlight). Events `onIntroStarted` / `onIntroFinished`.
- `Scripts/UI/GameOverUI.cs`: world-space screen, hidden at start, shown automatically when
  `GameState` switches to `GameOver`. Buttons → `Restart()` / `BackToMenu()`.

## For Ben (B)
- **Empty battery → Game Over: DONE without touching `Flashlight.cs`.** A separate component
  `Scripts/UI/FlashlightGameOver.cs` watches `Flashlight.Battery01` and calls `GameState.Lose()`.
- **Flashlight prefab: created by Sadok/Claude** in `Prefabs/Interactables/Flashlight.prefab`
  (your folder — asked by Sadok so the intro could be tested). It has `XRGrabInteractable`, `Rigidbody`,
  a Spot Light, `Flashlight` and `FlashlightGameOver`. **Please review it / take it over**, and
  tell us if you already had your own version so we keep only one.

Also for Ben: **pistol pieces** = collectibles (`Collectible`, points = 1 each), and
`GameConfig.requiredScore` = number of pieces. Optionally a `PistolPiece` variant later.

## For Ilaina (A) — scenes
- At the **manor entrance**: place a trigger with `DemonIntro`, the demon model (FAB asset)
  with an `AudioSource`, and a subtitle canvas (world-space, child of the camera, ~1.5 m).
- Put the flashlight in `DemonIntro > Activate On Finish` (it is hidden until the end of the intro).
- Add the `GameOverUI` prefab in the scene. The canvas needs a **Tracked Device Graphic Raycaster**
  so the XR rays can click the buttons.
- The scene must have a `GameState` (Playing) and the player tag `Player`.

## PC test mode (everyone)
`Scripts/Tools/DesktopTestPlayer.cs`: FPS-style test player for Sandbox scenes (editor only, never in the .apk).
Mouse = look, ZQSD = move, click = grab/drop/press, F = use (flashlight), Esc = free the cursor.
It disables the XR rig + simulator while it runs. Example: `Scenes/Sandbox/C_DemonIntro`.

## Demon model
`DemonIntro > Demon > Model` = **"Demon" by Grefuntor** (skull-headed flayed demon), OBJ, ~1.9k faces.
Source: https://opengameart.org/content/demon — **License CC-BY 3.0: credit required** in the report / credits:
*"Demon" by Grefuntor (http://atmostatic.blogspot.com), CC-BY 3.0.* Files + `CREDITS.txt` in `Assets/_Project/Models/Demon/`.
- The OBJ has **no skeleton/animation** (static T-pose). The `.blend` on the same page has a rig: someone with
  Blender can pose/animate it and export an FBX to replace `demon.obj`.
- Not from the Asset Store/FAB: it does **not** count for the "≥ 1 Marketplace/FAB asset" requirement.

## Still needed (C — Sadok)
- Demon voice clips (record + distort in Audacity, or free sounds) → `Assets/_Project/Audio/Demon/`.
- Game Over sound → `Assets/_Project/Audio/`.
