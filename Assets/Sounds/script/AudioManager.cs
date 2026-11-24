using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// NOTE: only ADD new ids at the END of this enum, otherwise values already
// saved in the AudioManager prefab shift to the wrong sound.
public enum SoundId
{
    // Gameplay
    GlassPickUp, GlassPutDown, GlassWobble, GlassBreak, Spill, Slip, Footstep, Drink,
    Money, Score,
    // Customers
    DoorSwing, DoorBell, SitDown, AngryScream, CustomerHappy, CustomerUnhappy, CustomerKicked, OrderReady,
    // Gun
    GunShot, GunSpin, GunReload, GunEmpty,
    // Flow
    DayStart, TimeWarning, DayEnd, Win, GameOver, PlayerDead,
    // UI
    UiButton, UiBack, UiConfirm, UiError,
    // Music / ambience
    MusicMenu, MusicDay, AmbSaloon, AmbWind,
    // Added later - always keep new ids at the END
    Jump,
    PickUpWood, PickUpCeramic, BreakWood, BreakCeramic, ClinkWood, ClinkCeramic,
    PlayerHurt, NpcStun, CardFlip, CardSelect, Pour,
    BreakOdd,
    PauseOpen, PauseClose, Stamp,
    MusicGame,
    Win2,
    NpcHit,         // added later: customer hit by bullet / bottle (separate from CustomerKicked)
    TextBlip,       // added later: typewriter tick while dialogue text is revealed
    SaveGame,       // added later: save icon / save confirmation
    LoseSweat,      // added later: lose cutscene bartender sweat/dejected emoji
    LoseTruckDrive, // added later: lose cutscene pickup truck driving loop
    LoseRopeSnap,   // added later: lose cutscene tow rope snapping taut
    LoseHouseTow,   // added later: lose cutscene saloon being towed loop
    LoseBarsIn      // added later: lose cutscene letterbox bars slide in
}

public enum AudioBus { Sfx, Ui, Music, Ambience }

/// <summary>
/// Usage from any script (safe even if no AudioManager exists in the scene):
///   AudioManager.Play(SoundId.GlassBreak);
///   AudioManager.PlayMusic(SoundId.MusicDay);
///   AudioManager.PlayLoop(SoundId.AmbSaloon);
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public class Entry
    {
        [Tooltip("Label only (filled automatically) - makes the list show names instead of Element 0, 1, 2")]
        public string name;
        public SoundId id;
        public AudioBus bus = AudioBus.Sfx;
        public AudioClip[] clips;                 // several clips = random pick
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.5f)] public float pitchVariance = 0f;
        public float minInterval = 0f;            // anti-spam, seconds
    }

    [Header("Mixer (optional - leave empty to play without mixer)")]
    public AudioMixer mixer;
    public AudioMixerGroup sfxGroup;
    public AudioMixerGroup uiGroup;
    public AudioMixerGroup musicGroup;
    public AudioMixerGroup ambienceGroup;

    [Header("Sounds (use 'Auto-fill' button below)")]
    public List<Entry> entries = new List<Entry>();

    [SerializeField] private int sfxVoices = 12;
    [SerializeField] private float musicFade = 0.6f;

    private readonly Dictionary<SoundId, Entry> lookup = new Dictionary<SoundId, Entry>();
    private readonly Dictionary<SoundId, float> lastPlayed = new Dictionary<SoundId, float>();
    private readonly Dictionary<SoundId, int> lastIndex = new Dictionary<SoundId, int>();
    private readonly Dictionary<SoundId, AudioSource> loops = new Dictionary<SoundId, AudioSource>();

    private AudioSource[] voices;
    private SoundId[] voiceSoundIds;
    private int nextVoice;
    private AudioSource musicSource;
    private SoundId currentMusic;
    private bool hasMusic;
    private Coroutine musicRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);

        foreach (var e in entries)
            if (e != null && !lookup.ContainsKey(e.id)) lookup.Add(e.id, e);

        voices = new AudioSource[Mathf.Max(1, sfxVoices)];
        voiceSoundIds = new SoundId[voices.Length];
        for (int i = 0; i < voices.Length; i++) voices[i] = CreateSource("Voice" + i);

        musicSource = CreateSource("Music");
        musicSource.loop = true;
        musicSource.outputAudioMixerGroup = musicGroup;

        if (mixer != null)
        {
            float savedVol = PlayerPrefs.GetFloat("GameVolume", 1f);
            float db = Mathf.Log10(Mathf.Max(savedVol, 0.0001f)) * 20f;
            mixer.SetFloat("MasterVolume", db);
        }
    }

    private void OnValidate()
    {
        if (entries == null) return;
        foreach (var e in entries)
            if (e != null) e.name = e.id.ToString();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateSource(string childName)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;   // 2D game
        return src;
    }

    private AudioMixerGroup GroupFor(AudioBus bus)
    {
        switch (bus)
        {
            case AudioBus.Ui: return uiGroup;
            case AudioBus.Music: return musicGroup;
            case AudioBus.Ambience: return ambienceGroup;
            default: return sfxGroup;
        }
    }

    // ---------- Public static API (null-safe) ----------

    public static void Play(SoundId id)
    {
        if (Instance != null) Instance.PlayInternal(id);
    }

    public static void PlayMusic(SoundId id)
    {
        if (Instance != null) Instance.PlayMusicInternal(id, false);
    }

    /// <summary>Like PlayMusic, but starts the track from the beginning even if it is already playing.</summary>
    public static void RestartMusic(SoundId id)
    {
        if (Instance != null) Instance.PlayMusicInternal(id, true);
    }

    public static void StopMusic()
    {
        if (Instance != null) Instance.StopMusicInternal();
    }

    public static void PlayLoop(SoundId id)
    {
        if (Instance != null) Instance.PlayLoopInternal(id);
    }

    public static void StopLoop(SoundId id)
    {
        if (Instance != null) Instance.StopLoopInternal(id);
    }

    public static void StopAllLoops()
    {
        if (Instance == null) return;
        foreach (var kv in Instance.loops) kv.Value.Stop();
    }

    /// <summary>Stops any active one-shot voice currently playing the given SoundId.</summary>
    public static void StopSound(SoundId id)
    {
        if (Instance != null) Instance.StopSoundInternal(id);
    }

    /// <summary>Volume 0..1 for an exposed mixer parameter, e.g. "MusicVol".</summary>
    public static void SetVolume(string exposedParam, float linear01)
    {
        if (Instance == null || Instance.mixer == null) return;
        float db = linear01 <= 0.0001f ? -80f : Mathf.Log10(linear01) * 20f;
        Instance.mixer.SetFloat(exposedParam, db);
    }

    // ---------- Internals ----------

    private bool TryGet(SoundId id, out Entry e, out AudioClip clip)
    {
        clip = null;
        if (!lookup.TryGetValue(id, out e) || e.clips == null || e.clips.Length == 0) return false;

        int n = e.clips.Length;
        int idx = UnityEngine.Random.Range(0, n);
        if (n > 1 && lastIndex.TryGetValue(id, out int prev) && idx == prev) idx = (idx + 1) % n;
        lastIndex[id] = idx;
        clip = e.clips[idx];
        return clip != null;
    }

    // Until a dedicated clip exists, wood / ceramic variants reuse the glass sound.
    private static readonly Dictionary<SoundId, SoundId> Fallbacks = new Dictionary<SoundId, SoundId>
    {
        { SoundId.PickUpWood,    SoundId.GlassPickUp },
        { SoundId.PickUpCeramic, SoundId.GlassPickUp },
        { SoundId.BreakWood,     SoundId.GlassBreak },
        { SoundId.BreakCeramic,  SoundId.GlassBreak },
        { SoundId.ClinkWood,     SoundId.GlassWobble },
        { SoundId.ClinkCeramic,  SoundId.GlassWobble },
        { SoundId.BreakOdd,      SoundId.BreakCeramic },
        { SoundId.PauseOpen,     SoundId.UiConfirm },
        { SoundId.PauseClose,    SoundId.UiBack },
    };

    private void PlayInternal(SoundId id)
    {
        if (!TryGet(id, out Entry e, out AudioClip clip))
        {
            if (Fallbacks.TryGetValue(id, out SoundId fb)) PlayInternal(fb);
            return;
        }

        if (e.minInterval > 0f && lastPlayed.TryGetValue(id, out float t) &&
            Time.unscaledTime - t < e.minInterval) return;
        lastPlayed[id] = Time.unscaledTime;

        var src = voices[nextVoice];
        voiceSoundIds[nextVoice] = id;
        nextVoice = (nextVoice + 1) % voices.Length;
        src.outputAudioMixerGroup = GroupFor(e.bus);
        src.clip = clip;
        src.volume = e.volume;
        src.pitch = 1f + UnityEngine.Random.Range(-e.pitchVariance, e.pitchVariance);
        src.loop = false;
        src.Play();
    }

    private void StopSoundInternal(SoundId id)
    {
        if (voices == null || voiceSoundIds == null) return;
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] != null && voices[i].isPlaying && voiceSoundIds[i] == id)
            {
                voices[i].Stop();
            }
        }
    }

    private void PlayMusicInternal(SoundId id, bool restart)
    {
        if (!restart && hasMusic && currentMusic == id && musicSource.isPlaying) return;
        if (!TryGet(id, out Entry e, out AudioClip clip)) return;
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        musicRoutine = StartCoroutine(SwitchMusic(id, e, clip));
    }

    private void StopMusicInternal()
    {
        if (!musicSource.isPlaying) return;
        if (musicRoutine != null) StopCoroutine(musicRoutine);
        hasMusic = false;
        musicRoutine = StartCoroutine(FadeOutAndStop());
    }

    private IEnumerator SwitchMusic(SoundId id, Entry e, AudioClip clip)
    {
        if (musicSource.isPlaying)
        {
            float from = musicSource.volume;
            for (float t = 0f; t < musicFade; t += Time.unscaledDeltaTime)
            {
                musicSource.volume = Mathf.Lerp(from, 0f, t / musicFade);
                yield return null;
            }
        }

        musicSource.clip = clip;
        musicSource.volume = 0f;
        musicSource.loop = true;
        musicSource.Play();
        currentMusic = id;
        hasMusic = true;

        for (float t = 0f; t < musicFade; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(0f, e.volume, t / musicFade);
            yield return null;
        }
        musicSource.volume = e.volume;
        musicRoutine = null;
    }

    private IEnumerator FadeOutAndStop()
    {
        float from = musicSource.volume;
        for (float t = 0f; t < musicFade; t += Time.unscaledDeltaTime)
        {
            musicSource.volume = Mathf.Lerp(from, 0f, t / musicFade);
            yield return null;
        }
        musicSource.Stop();
        musicRoutine = null;
    }

    private void PlayLoopInternal(SoundId id)
    {
        if (loops.TryGetValue(id, out AudioSource existing) && existing.isPlaying) return;
        if (!TryGet(id, out Entry e, out AudioClip clip)) return;

        if (existing == null)
        {
            existing = CreateSource("Loop_" + id);
            loops[id] = existing;
        }
        existing.outputAudioMixerGroup = GroupFor(e.bus);
        existing.clip = clip;
        existing.volume = e.volume;
        existing.loop = true;
        existing.Play();
    }

    private void StopLoopInternal(SoundId id)
    {
        if (loops.TryGetValue(id, out AudioSource src)) src.Stop();
    }
}