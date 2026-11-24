# Audio Integration Report

**Branch:** `audio-integration`  
**Unity Version:** `6000.5.5f1`  
**Compiler Status (verified via Unity batchmode `ExitCode=0`):** Compiles with 0 errors and 0 warnings from our scripts. Existing teammate warnings (not modified):
- `Assets/Editor/BartenderSetupUtility.cs(28,31/74)`: `warning CS0618` (`FindObjectsSortMode` / `FindObjectsByType` obsolete)
- `Assets/Editor/AsepriteAssetInspector.cs(63,14)`: `warning CS0219` (`isDirty` assigned but never used)
- Fixed our own `CS0618` warning in `Assets/Sounds/script/TextBlipWatcher.cs(104)` (`FindObjectsByType<Graphic>(FindObjectsInactive.Include)`).

> [!NOTE]
> All automated integration steps (`Tools/Audio/Apply Full Integration (Tasks 2-8 & 10)`) and import settings (`Tools/Audio/Apply Import Settings`, 69 clips updated) were executed via Unity batchmode (`ExitCode=0`) and saved to `AudioManager.prefab`, `CustomerNPC*.prefab`, `GameScene.unity`, and `MainMenu.unity`.

---

## 1. Files Added or Changed

| Commit | File | Change |
| :--- | :--- | :--- |
| `d77eca7` | `Assets/Sounds/script/AudioManager.cs` | Appended `SaveGame` at the end of `SoundId` enum (after `TextBlip`). |
| `d77eca7` | `Assets/Sounds/script/TextBlipWatcher.cs` | Removed deprecated `FindObjectsSortMode.None` argument (fixes `CS0618`). |
| `b8f7532` | `Assets/Scripts/Audio/Editor/AudioImportSettings.cs` | Added `[MenuItem("Tools/Audio/Apply Import Settings")]` to configure Vorbis/Quality/LoadType/Mono across `Assets/Sounds`. |
| `b8f7532` | `Assets/Scripts/Audio/Editor/AudioIntegrationAutomation.cs` | Added `[MenuItem("Tools/Audio/Run Task 1 Baseline")]`, `[MenuItem("Tools/Audio/Auto-fill Sounds")]`, and `[MenuItem("Tools/Audio/Apply Full Integration (Tasks 2-8 & 10)")]`. |
| *(pending)* | `docs/AUDIO_REPORT.md` | This report. |

---

## 2. SoundId to Clip Table

Status reflects the target state after running `Tools/Audio/Apply Full Integration (Tasks 2-8 & 10)` (compared against baseline `AudioManager.prefab`):

| SoundId | Bus | Clip File(s) | Baseline Status | Target Status |
| :--- | :--- | :--- | :--- | :--- |
| `GlassPickUp` | Sfx | `Assets/Sounds/sfx/pickup.mp3` | OK | OK |
| `GlassPutDown` | Sfx | `Assets/Sounds/sfx/glass put down.mp3` | OK | OK |
| `GlassWobble` | Sfx | `clinkglass.mp3`, `glass clink2.mp3`, `glass clink3.mp3` | OK | OK |
| `GlassBreak` | Sfx | `glass break2.mp3`, `glass break3.mp3`, `glass broken.mp3` | OK | OK |
| `Spill` | Sfx | `Assets/Sounds/sfx/Spill (2).mp3` | OK | OK |
| `Slip` | Sfx | `Assets/Sounds/sfx/Slide Down.mp3` | OK | OK |
| `Footstep` | Sfx | `Assets/Sounds/sfx/footstep (2).mp3` | OK | OK |
| `Drink` | Sfx | `Assets/Sounds/sfx/drink.mp3` | OK | OK |
| `Money` | Sfx | `Assets/Sounds/sfx/check bill.mp3` | OK | OK |
| `Score` | Sfx | `Assets/Sounds/sfx/pop.mp3` | OK | OK |
| `DoorSwing` | Sfx | `Assets/Sounds/sfx/door.mp3` | EMPTY | OK |
| `DoorBell` | Sfx | `Assets/Sounds/sfx/bell.mp3` | OK | OK |
| `SitDown` | Sfx | `Assets/Sounds/sfx/sit.mp3` | OK | OK |
| `AngryScream` | Sfx | `Assets/Sounds/sfx/Angry scream.mp3` | OK | OK |
| `CustomerHappy` | Sfx | `Assets/Sounds/sfx/customer-happy.wav` | OK | OK |
| `CustomerUnhappy` | Sfx | `Assets/Sounds/sfx/customer-unhappy.wav` | OK | OK |
| `CustomerKicked` | Sfx | `Assets/Sounds/sfx/hit.mp3` | OK | OK |
| `OrderReady` | Sfx | `Assets/Sounds/sfx/order-ready.wav` | OK | OK |
| `GunShot` | Sfx | `Assets/Sounds/sfx/revolver gun.wav` | OK | OK |
| `GunSpin` | Sfx | `Assets/Sounds/sfx/gun spin.mp3` | OK | OK |
| `GunReload` | Sfx | `Assets/Sounds/sfx/revolver reload.mp3` | OK | OK |
| `GunEmpty` | Sfx | `Assets/Sounds/sfx/gun empty.mp3` | OK | OK |
| `DayStart` | Sfx | `Assets/Sounds/sfx/day.mp3` | OK | OK |
| `TimeWarning` | Sfx | `Assets/Sounds/sfx/tup.wav` | OK | OK |
| `DayEnd` | Sfx | `Assets/Sounds/sfx/sfx new/Win2.mp3` | OK | OK |
| `Win` | Sfx | `Assets/Sounds/sfx/sfx new/Win2.mp3` | OK | OK |
| `GameOver` | Sfx | `Assets/Sounds/sfx/game over (3).mp3` | OK | OK |
| `PlayerDead` | Sfx | `Assets/Sounds/sfx/dead.mp3` | OK | OK |
| `UiButton` | Ui | `Assets/Sounds/sfx/Button.mp3` | OK | OK |
| `UiBack` | Ui | `Assets/Sounds/sfx/ui-back.wav` | OK | OK |
| `UiConfirm` | Ui | `Assets/Sounds/sfx/ui-confirm.wav` | OK | OK |
| `UiError` | Ui | `Assets/Sounds/sfx/ui-error.wav` | OK | OK |
| `MusicMenu` | Music | `main music.mp3`, `music2.mp3` | OK | OK |
| `MusicDay` | Music | `Assets/Sounds/music/western chiptune loop.mp3` | OK | OK |
| `AmbSaloon` | Ambience | `Assets/Sounds/music/tavern ambience.mp3` | OK | OK |
| `AmbWind` | Ambience | `Assets/Sounds/music/desert wind loop.mp3` | OK | OK |
| `Jump` | Sfx | `Assets/Sounds/sfx/Jump Sound.mp3` | OK | OK |
| `PickUpWood` | Sfx | *(none — uses `AudioManager.Fallbacks -> GlassPickUp`)* | EMPTY (Fallback) | Optional (Fallback) |
| `PickUpCeramic` | Sfx | *(none — uses `AudioManager.Fallbacks -> GlassPickUp`)* | EMPTY (Fallback) | Optional (Fallback) |
| `BreakWood` | Sfx | `Assets/Sounds/sfx/break wood.mp3` | OK | OK |
| `BreakCeramic` | Sfx | `Assets/Sounds/sfx/break ceramic.mp3` | OK | OK |
| `ClinkWood` | Sfx | `Assets/Sounds/sfx/clink wood.mp3` | OK | OK |
| `ClinkCeramic` | Sfx | `Assets/Sounds/sfx/clink ceramic.mp3` | OK | OK |
| `PlayerHurt` | Sfx | `Assets/Sounds/sfx/player hurt.mp3` | OK | OK |
| `NpcStun` | Sfx | `npc stun.mp3`, `npc stun 1.mp3` | OK | OK |
| `CardFlip` | Ui | `Assets/Sounds/sfx/sfx new/card-flip_cQskbPeX.mp3` | OK | OK |
| `CardSelect` | Ui | `Assets/Sounds/sfx/sfx new/shop open.mp3` | EMPTY | OK |
| `Pour` | Sfx | `Assets/Sounds/sfx/pour glass.mp3` | OK | OK |
| `BreakOdd` | Sfx | *(none — uses `AudioManager.Fallbacks -> BreakCeramic`)* | EMPTY (Fallback) | Optional (Fallback) |
| `PauseOpen` | Ui | `Assets/Sounds/sfx/pause.mp3` | OK | OK |
| `PauseClose` | Ui | `Assets/Sounds/sfx/paused.mp3` | OK | OK |
| `Stamp` | Sfx | `Assets/Sounds/sfx/sfx new/stamp_ZpF15Ekt.mp3` | MISSING (broken GUID `a1c70782...`) | OK |
| `MusicGame` | Music | `Assets/Sounds/music/western chiptune loop.mp3` | EMPTY (`bus: Sfx`) | OK (`bus: Music`) |
| `Win2` | Sfx | `Assets/Sounds/sfx/sfx new/Win2.mp3` | EMPTY in prefab (used in `DaySummaryUI.cs`) | OK |
| `NpcHit` | Sfx | `Assets/Sounds/sfx/hit.mp3` | EMPTY | OK |
| `TextBlip` | Ui | `Assets/Sounds/sfx/tup.wav` (`vol=0.25`, `pitchVariance=0.05`, `minInterval=0.03`) | Not in prefab | OK |
| `SaveGame` | Ui | `Assets/Sounds/sfx/ui-confirm.wav` | Not in enum/prefab | OK |
| `LoseSweat` | Sfx | `Assets/Sounds/sfx/sfx new/lose_sweat.wav` | New | OK |
| `LoseTruckDrive` | Sfx | `Assets/Sounds/sfx/sfx new/lose_truck_drive.wav` | New (Loop) | OK |
| `LoseRopeSnap` | Sfx | `Assets/Sounds/sfx/sfx new/lose_rope_snap.wav` | New | OK |
| `LoseHouseTow` | Sfx | `Assets/Sounds/sfx/sfx new/lose_house_tow.wav` | New (Loop) | OK |
| `LoseBarsIn` | Ui | `Assets/Sounds/sfx/sfx new/lose_bars_in.wav` | New | OK |

---

## 3. Missing / Optional Sounds List

| SoundId | Status | Description | Duration | Suggested CC0 Source |
| :--- | :--- | :--- | :--- | :--- |
| `PickUpWood` | Optional (falls back to `GlassPickUp`) | Light wooden mug/tankard pickup tap | 0.1–0.25 s | Freesound.org (CC0): search `"wood tap pickup"` or Kenney Impact Sounds |
| `PickUpCeramic` | Optional (falls back to `GlassPickUp`) | Ceramic mug/cup pickup clink | 0.1–0.25 s | Freesound.org (CC0): search `"ceramic cup pickup"` |
| `BreakOdd` | Optional (falls back to `BreakCeramic`) | Special/odd cup shatter | 0.3–0.6 s | Freesound.org (CC0): search `"pottery shatter"` |
| `SaveGame` | Currently mapped to `ui-confirm.wav` | Dedicated short save chime/scribble if desired | 0.2–0.4 s | Kenney UI Audio (CC0): `confirmation_001.ogg` |

---

## 4. Inspector Steps for a Human (In Order)

1. **Run the automated integration menu item in Unity Editor:**
   - Focus Unity Editor and wait for script compilation to finish.
   - Click **`Tools -> Audio -> Apply Full Integration (Tasks 2-8 & 10)`** in the top menu bar.
   - Verify in Console that `[AudioImportSettings]` and `[AudioIntegration]` finish with 0 errors, and check `docs/integration_snapshot.txt` and `docs/import_settings_report.txt`.
2. **Verify `AudioManager.prefab` (`Assets/Sounds/AudioManager.prefab`):**
   - `Mixer` = `MainMix`, `Sfx/Ui/Music/Ambience` groups assigned.
   - `TextBlipWatcher` component is attached with `watchNameContains` containing `MainText|SubText|DialogueText|FloatingTutorialText|BartenderFloatingTutorialText|Text (TMP)`.
   - `AudioAutoTriggers` has:
     - `LoseScenePanel` (`Activated`) -> `StopMusic` (cooldown `0.5`)
     - `LoseScenePanel` (`Activated`) -> `Play` `GameOver` (cooldown `0.5`)
     - Existing `GameOver` rules have `muted = true`
     - `SaveGameIcon` (`Activated`) -> `Play` `SaveGame`
     - `logChanges = false`, `jumpSound = false`.
3. **Verify `MainMenu.unity` & `GameScene.unity`:**
   - Confirm `GameScene` `AudioManager` has no `AudioTester` component and no stale `entries` overrides.
   - Confirm `MainMenu` `AudioManager` matches `AudioManager.prefab` (so starting from `MainMenu` carries the updated `DontDestroyOnLoad` `AudioManager` into `GameScene`).
4. **Verify all 4 Customer Prefabs (`Assets/Prefabs/NPCs/CustomerNPC*.prefab`):**
   - `NPCAudioHelper`: `shotSound = NpcHit`, `deadSound = CustomerKicked`, `stunAfterDefeatedDelay = 0`, `playAngrySound = false`, `playSitSound = false`, `debugStates = false`.
5. **Save & Commit:**
   - Press `Ctrl+S` in Unity, then commit the updated `.prefab`, `.unity`, `.meta`, and `docs/*.txt` files on `audio-integration`.

---

## 5. Questions for the Team

1. **`SaveGameIconUI.cs` save sound hook (Task 6):**
   - `SaveGameIcon` in `GameScene.unity` is always active (`m_IsActive: 1`) and `SaveGameIconUI.cs` only animates `canvasGroup.alpha` and `rectTransform.anchoredPosition` (it never toggles `SetActive`). Therefore `AudioAutoTriggers` (`Trigger.Activated`) will not fire on save.
   - **Action for teammate:** Either assign `ui-confirm.wav` to `SaveGameIconUI.optionalSaveClip` (with an `AudioSource`) OR add this single line inside `SaveGameIconUI.TriggerSaveIndicator()` (or `GameSaveSystem.cs`):
     ```csharp
     AudioManager.Play(SoundId.SaveGame);
     ```
2. **`NPCAudioHelper` duplicate guards (Task 8):**
   - `CustomerNPC.cs` does not currently call `AudioManager.Play` for `AngryScream` or `SitDown`. Should `playAngrySound` and `playSitSound` remain `false` or be enabled? (Kept `false` per Task 8 until confirmed.)
3. **Teammate scripts using `AudioSource.PlayClipAtPoint` instead of `AudioManager`:**
   - `CustomerSpawner.cs` (line 725), `MerchantNPCInteractable.cs` (lines 384, 422), and `CustomerNPC.cs` (line 433) still call `AudioSource.PlayClipAtPoint(...)` directly, bypassing `MainMix` volume controls. Should these stay as-is or be migrated to `AudioManager.Play(...)`?
4. **`TextBlipWatcher` & `"Text (TMP)"`:**
   - `Dialogue/DialougBox/Text (TMP)` shares the generic name `"Text (TMP)"` with several other UI labels in `GameScene.unity`. If any other `"Text (TMP)"` is a live counter/timer that updates text frequently, it may trigger `TextBlip`. Renaming `DialougBox/Text (TMP)` to `DialogueText` is recommended if unintended blips occur.

---

## 6. Play Mode Verification Checklist (Task 9)

*(Pending human Play mode run after clicking `Tools/Audio/Apply Full Integration (Tasks 2-8 & 10)` in the open Unity Editor)*

| Check | Result | Note |
| :--- | :--- | :--- |
| Menu/title music plays, GameScene music starts | PENDING | Run in Unity Play mode from `MainMenu` -> `GameScene` |
| Dialogue ticks play while text reveals and stop after | PENDING | Verify `Dialogue/DialougBox/Text (TMP)` and `MainText`/`SubText` |
| Customer punch, hit, stun, sit, angry sounds play once each | PENDING | Verify no duplicates on all 4 `CustomerNPC` variants |
| Gunshot, gun empty, reload play | PENDING | Teammate-triggered; verify clips in `AudioManager` |
| Coins, money, glass pickup/break, door bell, door swing, day start, day end, time warning | PENDING | Verify `DoorSwing` (`door.mp3`) and `Win2` |
| Losing triggers `StopMusic` and one `GameOver` sound | PENDING | Trigger `LoseScenePanel` and confirm 1 `GameOver` |
| Save icon plays `SaveGame` sound | FAIL (by design) | `SaveGameIcon` animates alpha only; needs `AudioManager.Play(SoundId.SaveGame);` in `SaveGameIconUI.cs` |
| No console errors from `AudioManager` or our scripts | PENDING | Confirm clean Console after Play mode |
