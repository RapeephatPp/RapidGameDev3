#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public static class AudioIntegrationAutomation
{
    private const string ReportDir = "docs";
    private const string AudioManagerPrefabPath = "Assets/Sounds/AudioManager.prefab";
    private const string MainMixPath = "Assets/Sounds/MainMix.mixer";

    [MenuItem("Tools/Audio/Run Task 1 Baseline")]
    public static void RunTask1Baseline()
    {
        var amPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioManagerPrefabPath);
        if (amPrefab == null)
        {
            Debug.LogError("[AudioIntegration] Missing " + AudioManagerPrefabPath);
            return;
        }

        var am = amPrefab.GetComponent<AudioManager>();
        var aat = amPrefab.GetComponent<AudioAutoTriggers>();
        var tbw = amPrefab.GetComponent<TextBlipWatcher>();

        var sb = new StringBuilder();
        sb.AppendLine("=== AUDIO BASELINE REPORT ===");
        sb.AppendLine($"AudioManager.prefab found: {am != null}, AudioAutoTriggers: {aat != null}, TextBlipWatcher: {tbw != null}");
        sb.AppendLine($"Mixer: {(am.mixer != null ? am.mixer.name : "NULL")}");
        sb.AppendLine($"Groups -> SFX: {(am.sfxGroup != null ? am.sfxGroup.name : "NULL")}, UI: {(am.uiGroup != null ? am.uiGroup.name : "NULL")}, Music: {(am.musicGroup != null ? am.musicGroup.name : "NULL")}, Ambience: {(am.ambienceGroup != null ? am.ambienceGroup.name : "NULL")}");

        var serializedAm = new SerializedObject(am);
        var entriesProp = serializedAm.FindProperty("entries");

        sb.AppendLine("\n--- AudioManager Entries ---");
        var seenIds = new HashSet<SoundId>();
        for (int i = 0; i < entriesProp.arraySize; i++)
        {
            var entryProp = entriesProp.GetArrayElementAtIndex(i);
            var id = (SoundId)entryProp.FindPropertyRelative("id").enumValueIndex;
            seenIds.Add(id);
            var clipsProp = entryProp.FindPropertyRelative("clips");
            int count = clipsProp.arraySize;
            var clipInfos = new List<string>();
            bool hasMissing = false;
            for (int c = 0; c < count; c++)
            {
                var elem = clipsProp.GetArrayElementAtIndex(c);
                var objRef = elem.objectReferenceValue;
                if (objRef == null)
                {
                    if (elem.objectReferenceEntityIdValue != default)
                    {
                        clipInfos.Add("MISSING(EntityId=" + elem.objectReferenceEntityIdValue + ")");
                        hasMissing = true;
                    }
                    else
                    {
                        clipInfos.Add("None");
                    }
                }
                else
                {
                    clipInfos.Add(objRef.name);
                }
            }
            string status = count == 0 ? "EMPTY" : (hasMissing ? "HAS_MISSING" : "OK");
            sb.AppendLine($"[{i}] {id} ({status}): [{string.Join(", ", clipInfos)}]");
        }

        sb.AppendLine("\n--- SoundIds NOT in AudioManager.entries ---");
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            if (!seenIds.Contains(id))
                sb.AppendLine($"- {id}");
        }

        Directory.CreateDirectory(ReportDir);
        File.WriteAllText(Path.Combine(ReportDir, "baseline_audit.txt"), sb.ToString());
        Debug.Log("[AudioIntegration] Baseline audit written to docs/baseline_audit.txt");
    }

    [MenuItem("Tools/Audio/Auto-fill Sounds")]
    public static void AutoFillSoundsMenu()
    {
        var prefabRoot = PrefabUtility.LoadPrefabContents(AudioManagerPrefabPath);
        try
        {
            var am = prefabRoot.GetComponent<AudioManager>();
            FillSoundSlots(am);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, AudioManagerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Audio/Apply Full Integration (Tasks 2-8 & 10)")]
    public static void ApplyFullIntegration()
    {
        // Task 3: Import settings first
        var changedClips = AudioImportSettings.ApplyAll();

        // Tasks 2, 4, 5, 6, 7, 10 on AudioManager.prefab
        var prefabRoot = PrefabUtility.LoadPrefabContents(AudioManagerPrefabPath);
        try
        {
            var am = prefabRoot.GetComponent<AudioManager>();
            var aat = prefabRoot.GetComponent<AudioAutoTriggers>();
            var tbw = prefabRoot.GetComponent<TextBlipWatcher>();
            if (tbw == null)
            {
                tbw = prefabRoot.AddComponent<TextBlipWatcher>();
            }
            var loseHelper = prefabRoot.GetComponent<LoseSceneAudioHelper>();
            if (loseHelper == null)
            {
                loseHelper = prefabRoot.AddComponent<LoseSceneAudioHelper>();
            }

            // Task 2: Fill sound slots
            FillSoundSlots(am);

            // Task 4: Mixer & groups
            AssignMixerAndGroups(am);

            // Task 5 & 6 & 10: AudioAutoTriggers rules
            ConfigureAutoTriggers(aat);

            // Task 7: TextBlipWatcher
            tbw.watchNameContains = "MainText|SubText|DialogueText|FloatingTutorialText|BartenderFloatingTutorialText|Text (TMP)";
            tbw.lettersPerBlip = 2;
            tbw.idleTime = 0.4f;
            tbw.logTexts = false;

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, AudioManagerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        // Task 8: Customer prefabs
        UpdateCustomerPrefabs();

        // Sync scenes (GameScene cleanup + MainMenu sync)
        SyncScenes();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        WriteSnapshotReport(changedClips);
        Debug.Log("[AudioIntegration] Full integration completed! Check docs/integration_snapshot.txt");
    }

    private static AudioClip LoadClip(string path)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static void FillSoundSlots(AudioManager am)
    {
        if (am.entries == null) am.entries = new List<AudioManager.Entry>();

        // Ensure every SoundId has an entry
        foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
        {
            var entry = am.entries.FirstOrDefault(e => e != null && e.id == id);
            if (entry == null)
            {
                entry = new AudioManager.Entry { id = id };
                am.entries.Add(entry);
            }
            entry.name = id.ToString();
        }

        // Clean any null/Missing clip references inside existing entries
        foreach (var entry in am.entries)
        {
            if (entry.clips != null)
            {
                entry.clips = entry.clips.Where(c => c != null).ToArray();
            }
        }

        // Specific fixes & keyword mappings
        SetIfEmpty(am, SoundId.Stamp, AudioBus.Sfx, 1.0f, 0.03f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/stamp_ZpF15Ekt.mp3"));

        SetExact(am, SoundId.TextBlip, AudioBus.Ui, 0.25f, 0.05f, 0.03f,
            LoadClip("Assets/Sounds/sfx/tup.wav"));

        SetExact(am, SoundId.MusicMenu, AudioBus.Music, 0.6f, 0f, 0f,
            LoadClip("Assets/Sounds/music/main music.mp3"));

        SetExact(am, SoundId.MusicGame, AudioBus.Music, 0.6f, 0f, 0f,
            LoadClip("Assets/Sounds/music/musicgame.mp3"));

        SetExact(am, SoundId.MusicDay, AudioBus.Music, 0.6f, 0f, 0f,
            LoadClip("Assets/Sounds/music/western chiptune loop.mp3"));

        SetIfEmpty(am, SoundId.SaveGame, AudioBus.Ui, 0.75f, 0f, 0.2f,
            LoadClip("Assets/Sounds/sfx/ui-confirm.wav"));

        SetIfEmpty(am, SoundId.DoorSwing, AudioBus.Sfx, 0.9f, 0.05f, 0.1f,
            LoadClip("Assets/Sounds/sfx/door.mp3"));

        SetIfEmpty(am, SoundId.NpcHit, AudioBus.Sfx, 0.9f, 0.05f, 0.05f,
            LoadClip("Assets/Sounds/sfx/hit.mp3"));

        SetIfEmpty(am, SoundId.CardSelect, AudioBus.Ui, 0.8f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/shop open.mp3"));

        SetIfEmpty(am, SoundId.Win2, AudioBus.Sfx, 0.9f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/Win2.mp3"));

        // GameOver: use game over (3).mp3 specifically
        SetExact(am, SoundId.GameOver, AudioBus.Sfx, 0.9f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/game over (3).mp3"));

        SetIfEmpty(am, SoundId.PlayerDead, AudioBus.Sfx, 0.9f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/dead.mp3"));

        // LoseScene cutscene sounds (all files in Assets/Sounds/sfx/sfx new/, swappable in Inspector)
        SetIfEmpty(am, SoundId.LoseSweat, AudioBus.Sfx, 0.85f, 0.04f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/lose_sweat.wav"));
        SetIfEmpty(am, SoundId.LoseTruckDrive, AudioBus.Sfx, 0.65f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/lose_truck_drive.wav"));
        SetIfEmpty(am, SoundId.LoseRopeSnap, AudioBus.Sfx, 0.95f, 0.03f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/lose_rope_snap.wav"));
        SetIfEmpty(am, SoundId.LoseHouseTow, AudioBus.Sfx, 0.75f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/lose_house_tow.wav"));
        SetIfEmpty(am, SoundId.LoseBarsIn, AudioBus.Ui, 0.6f, 0f, 0f,
            LoadClip("Assets/Sounds/sfx/sfx new/lose_bars_in.wav"));
    }

    private static void SetIfEmpty(AudioManager am, SoundId id, AudioBus bus, float vol, float pitchVar, float minInterval, params AudioClip[] clips)
    {
        var entry = am.entries.First(e => e.id == id);
        if (entry.clips != null && entry.clips.Length > 0) return;
        var valid = clips.Where(c => c != null).ToArray();
        if (valid.Length == 0) return;
        entry.bus = bus;
        entry.clips = valid;
        entry.volume = vol;
        entry.pitchVariance = pitchVar;
        entry.minInterval = minInterval;
    }

    private static void SetExact(AudioManager am, SoundId id, AudioBus bus, float vol, float pitchVar, float minInterval, params AudioClip[] clips)
    {
        var entry = am.entries.First(e => e.id == id);
        var valid = clips.Where(c => c != null).ToArray();
        if (valid.Length == 0) return;
        entry.bus = bus;
        entry.clips = valid;
        entry.volume = vol;
        entry.pitchVariance = pitchVar;
        entry.minInterval = minInterval;
    }

    private static void AssignMixerAndGroups(AudioManager am)
    {
        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MainMixPath);
        if (mixer == null)
        {
            Debug.LogError("[AudioIntegration] MainMix.mixer not found at " + MainMixPath);
            return;
        }
        am.mixer = mixer;
        am.sfxGroup = mixer.FindMatchingGroups("Sfx").FirstOrDefault();
        am.uiGroup = mixer.FindMatchingGroups("Ui").FirstOrDefault();
        am.musicGroup = mixer.FindMatchingGroups("Music").FirstOrDefault();
        am.ambienceGroup = mixer.FindMatchingGroups("Ambience").FirstOrDefault();
    }

    private static void ConfigureAutoTriggers(AudioAutoTriggers aat)
    {
        if (aat == null) return;
        if (aat.rules == null) aat.rules = new List<AudioAutoTriggers.Rule>();

        // Task 5: Mute any existing GameOver rule so there is only 1 GameOver per loss
        // Also mute Customer -> DoorSwing (CustomerSpawner plays doorChimeSound)
        // Also mute DaySummaryPanel -> Win (DaySummaryUI plays Win2)
        // Also fix SaloonShopPanel -> ShopPanel & MusicDay -> MusicGame
        foreach (var r in aat.rules)
        {
            if (r == null || string.IsNullOrEmpty(r.nameContains)) continue;
            if (r.nameContains.IndexOf("GameOver", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                r.muted = true;
            }
            if (r.nameContains.Equals("Customer", StringComparison.OrdinalIgnoreCase) && r.sound == SoundId.DoorSwing)
            {
                r.muted = true;
            }
            if (r.nameContains.Equals("DaySummaryPanel", StringComparison.OrdinalIgnoreCase) && r.sound == SoundId.Win)
            {
                r.muted = true;
            }
            if (r.nameContains.Equals("LoseScenePanel", StringComparison.OrdinalIgnoreCase) &&
                r.action == AudioAutoTriggers.TriggerAction.Play && r.sound == SoundId.GameOver)
            {
                // Handled once by LoseSceneAudioHelper (plays on Fail summary OR LoseScenePanel)
                r.muted = true;
            }
            if (r.nameContains.Equals("SaloonShopPanel", StringComparison.OrdinalIgnoreCase))
            {
                r.nameContains = "ShopPanel";
                if (r.action == AudioAutoTriggers.TriggerAction.RestartMusic)
                {
                    r.sound = SoundId.MusicGame;
                }
            }
        }

        if (aat.keyRules != null)
        {
            foreach (var kr in aat.keyRules)
            {
                if (kr != null && !string.IsNullOrEmpty(kr.onlyWhileActive) && kr.onlyWhileActive.Contains("SaloonShopPanel"))
                {
                    kr.onlyWhileActive = kr.onlyWhileActive.Replace("SaloonShopPanel", "ShopPanel");
                }
            }
        }

        aat.startMusic = SoundId.MusicGame;
        aat.menuMusic = SoundId.MusicMenu;

        // Add LoseScenePanel StopMusic
        if (!aat.rules.Any(r => r != null && r.nameContains == "LoseScenePanel" &&
                                r.trigger == AudioAutoTriggers.Trigger.Activated &&
                                r.action == AudioAutoTriggers.TriggerAction.StopMusic))
        {
            aat.rules.Add(new AudioAutoTriggers.Rule
            {
                nameContains = "LoseScenePanel",
                trigger = AudioAutoTriggers.Trigger.Activated,
                action = AudioAutoTriggers.TriggerAction.StopMusic,
                sound = SoundId.MusicGame,
                cooldown = 0.5f,
                delay = 0f,
                muted = false
            });
        }

        // Add LoseScenePanel Play GameOver
        if (!aat.rules.Any(r => r != null && r.nameContains == "LoseScenePanel" &&
                                r.trigger == AudioAutoTriggers.Trigger.Activated &&
                                r.action == AudioAutoTriggers.TriggerAction.Play &&
                                r.sound == SoundId.GameOver))
        {
            aat.rules.Add(new AudioAutoTriggers.Rule
            {
                nameContains = "LoseScenePanel",
                trigger = AudioAutoTriggers.Trigger.Activated,
                action = AudioAutoTriggers.TriggerAction.Play,
                sound = SoundId.GameOver,
                cooldown = 0.5f,
                delay = 0f,
                muted = true
            });
        }

        // Task 6: Add SaveGameIcon Activated -> Play SaveGame
        if (!aat.rules.Any(r => r != null && r.nameContains == "SaveGameIcon" &&
                                r.trigger == AudioAutoTriggers.Trigger.Activated &&
                                r.action == AudioAutoTriggers.TriggerAction.Play &&
                                r.sound == SoundId.SaveGame))
        {
            aat.rules.Add(new AudioAutoTriggers.Rule
            {
                nameContains = "SaveGameIcon",
                trigger = AudioAutoTriggers.Trigger.Activated,
                action = AudioAutoTriggers.TriggerAction.Play,
                sound = SoundId.SaveGame,
                cooldown = 0.3f,
                delay = 0f,
                muted = false
            });
        }

        // Task 10: Turn off debug logging
        aat.logChanges = false;
        aat.debugJump = false;
        // PlayerMovement already plays Jump directly
        aat.jumpSound = false;
    }

    private static void UpdateCustomerPrefabs()
    {
        string[] paths =
        {
            "Assets/Prefabs/NPCs/CustomerNPC.prefab",
            "Assets/Prefabs/NPCs/CustomerNPC_DineAndDash.prefab",
            "Assets/Prefabs/NPCs/CustomerNPC_Hothead.prefab",
            "Assets/Prefabs/NPCs/CustomerNPC_Thug.prefab"
        };

        foreach (string path in paths)
        {
            if (!File.Exists(path)) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var helper = root.GetComponent<NPCAudioHelper>();
                if (helper != null)
                {
                    helper.shotSound = SoundId.NpcHit;
                    helper.deadSound = SoundId.CustomerKicked;
                    helper.stunAfterDefeatedDelay = 0f;
                    helper.playAngrySound = false;
                    helper.playSitSound = false;
                    helper.debugStates = false;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void SyncScenes()
    {
        string activeScenePath = SceneManager.GetActiveScene().path;

        // 1. GameScene: remove AudioTester and revert AudioManager entry overrides so prefab values apply
        if (File.Exists("Assets/Scenes/GameScene.unity"))
        {
            var gameScene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
            var sceneAm = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            if (sceneAm != null)
            {
                var tester = sceneAm.GetComponent<AudioTester>();
                if (tester != null)
                {
                    UnityEngine.Object.DestroyImmediate(tester);
                }
                if (PrefabUtility.IsPartOfPrefabInstance(sceneAm.gameObject))
                {
                    PrefabUtility.RevertObjectOverride(sceneAm, InteractionMode.AutomatedAction);
                }
                EditorSceneManager.MarkSceneDirty(gameScene);
                EditorSceneManager.SaveScene(gameScene);
            }
        }

        // 2. MainMenu: sync AudioManager/AudioAutoTriggers/TextBlipWatcher from AudioManager.prefab
        if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            var menuScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(AudioManagerPrefabPath);
            var menuAm = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            if (menuAm != null && prefabAsset != null)
            {
                var srcAm = prefabAsset.GetComponent<AudioManager>();
                var srcAat = prefabAsset.GetComponent<AudioAutoTriggers>();
                var srcTbw = prefabAsset.GetComponent<TextBlipWatcher>();
                var srcLose = prefabAsset.GetComponent<LoseSceneAudioHelper>();

                EditorUtility.CopySerialized(srcAm, menuAm);
                var menuAat = menuAm.GetComponent<AudioAutoTriggers>();
                if (menuAat != null && srcAat != null) EditorUtility.CopySerialized(srcAat, menuAat);
                var menuTbw = menuAm.GetComponent<TextBlipWatcher>();
                if (menuTbw == null && srcTbw != null) menuTbw = menuAm.gameObject.AddComponent<TextBlipWatcher>();
                if (menuTbw != null && srcTbw != null) EditorUtility.CopySerialized(srcTbw, menuTbw);
                var menuLose = menuAm.GetComponent<LoseSceneAudioHelper>();
                if (menuLose == null && srcLose != null) menuLose = menuAm.gameObject.AddComponent<LoseSceneAudioHelper>();
                if (menuLose != null && srcLose != null) EditorUtility.CopySerialized(srcLose, menuLose);

                EditorSceneManager.MarkSceneDirty(menuScene);
                EditorSceneManager.SaveScene(menuScene);
            }
        }

        if (!string.IsNullOrEmpty(activeScenePath) && File.Exists(activeScenePath))
        {
            EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);
        }
    }

    private static void WriteSnapshotReport(List<string> changedClips)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioManagerPrefabPath);
        var am = prefab.GetComponent<AudioManager>();
        var aat = prefab.GetComponent<AudioAutoTriggers>();
        var tbw = prefab.GetComponent<TextBlipWatcher>();

        var sb = new StringBuilder();
        sb.AppendLine("=== POST-INTEGRATION SNAPSHOT ===");
        sb.AppendLine($"Mixer: {(am.mixer != null ? am.mixer.name : "NULL")}");
        sb.AppendLine($"Groups: SFX={(am.sfxGroup != null ? am.sfxGroup.name : "NULL")}, UI={(am.uiGroup != null ? am.uiGroup.name : "NULL")}, Music={(am.musicGroup != null ? am.musicGroup.name : "NULL")}, Ambience={(am.ambienceGroup != null ? am.ambienceGroup.name : "NULL")}");
        sb.AppendLine($"TextBlipWatcher: present={tbw != null}, watchNameContains=\"{(tbw != null ? tbw.watchNameContains : "")}\"");
        sb.AppendLine($"AudioAutoTriggers: logChanges={aat.logChanges}, jumpSound={aat.jumpSound}, rules={aat.rules.Count}");
        sb.AppendLine("\n--- Entries ---");
        foreach (var e in am.entries)
        {
            string clips = (e.clips != null && e.clips.Length > 0)
                ? string.Join(", ", e.clips.Where(c => c != null).Select(c => c.name))
                : "(EMPTY)";
            sb.AppendLine($"{e.id} | bus={e.bus} | vol={e.volume} | pitch={e.pitchVariance} | minInt={e.minInterval} | clips={clips}");
        }
        sb.AppendLine($"\n--- Import Settings Changed ({changedClips.Count}) ---");
        foreach (var c in changedClips) sb.AppendLine(c);

        Directory.CreateDirectory(ReportDir);
        File.WriteAllText(Path.Combine(ReportDir, "integration_snapshot.txt"), sb.ToString());
    }
}
#endif
