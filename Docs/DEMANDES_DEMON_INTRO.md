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

## For Ben (B) — `Scripts/Interaction/Flashlight.cs`
Empty battery must trigger the Game Over. Suggested change (≈ 6 lines):

```csharp
using UnityEngine.Events;   // add at the top

[Tooltip("Game Over when the battery is empty.")]
[SerializeField] private bool gameOverWhenEmpty = true;
public UnityEvent onBatteryDepleted;

// in Update(), inside "if (_battery <= 0f)", after deadSound:
onBatteryDepleted?.Invoke();
if (gameOverWhenEmpty) GameState.Instance?.Lose();
```

Also for Ben: **pistol pieces** = collectibles (`Collectible`, points = 1 each), and
`GameConfig.requiredScore` = number of pieces. Optionally a `PistolPiece` variant later.

## For Ilaina (A) — scenes
- At the **manor entrance**: place a trigger with `DemonIntro`, the demon model (FAB asset)
  with an `AudioSource`, and a subtitle canvas (world-space, child of the camera, ~1.5 m).
- Put the flashlight in `DemonIntro > Activate On Finish` (it is hidden until the end of the intro).
- Add the `GameOverUI` prefab in the scene. The canvas needs a **Tracked Device Graphic Raycaster**
  so the XR rays can click the buttons.
- The scene must have a `GameState` (Playing) and the player tag `Player`.

## Still needed (C — Sadok)
- Demon voice clips (record + distort in Audacity, or free sounds) → `Assets/_Project/Audio/Demon/`.
- Game Over sound → `Assets/_Project/Audio/`.
