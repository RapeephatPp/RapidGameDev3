using System.Collections;
using UnityEngine;

/// <summary>
/// Plays all LoseScene cutscene sound effects in sync with LoseSceneController.IsPlaying,
/// without modifying LoseSceneController.cs. Attach to AudioManager.prefab.
/// Swap any clip in AudioManager.entries (or reassign SoundIds here) to customize.
/// </summary>
public class LoseSceneAudioHelper : MonoBehaviour
{
    [Header("Sound IDs (swap clips in AudioManager.entries)")]
    public SoundId footstepSound = SoundId.Footstep;
    public SoundId sweatSound = SoundId.LoseSweat;
    public SoundId barsSound = SoundId.LoseBarsIn;
    public SoundId truckDriveLoop = SoundId.LoseTruckDrive;
    public SoundId ropeSnapSound = SoundId.LoseRopeSnap;
    public SoundId houseTowLoop = SoundId.LoseHouseTow;

    [Header("Cutscene Timings (match LoseSceneController defaults)")]
    public float saloonSoloDuration = 1.4f;
    public float charactersEnterDuration = 0.85f;
    public float idleBackDuration = 2.5f;
    public float sweatEmojiDelayInLookRight = 0.25f;
    public float sadieLookRightDuration = 1.35f;
    public float sadieReturnBackDuration = 0.75f;
    public float blackBarsEnterDuration = 0.65f;
    public float truckApproachDuration = 2.6f;
    public float towJoltDuration = 0.35f;
    public float towExitDuration = 4.2f;
    public float postTowHoldTotal = 1.1f;

    private Coroutine routine;
    private bool wasPlaying;

    private void Update()
    {
        if (AudioManager.Instance == null || AudioManager.Instance.gameObject != gameObject) return;

        bool isPlaying = LoseSceneController.Instance != null && LoseSceneController.Instance.IsPlaying;
        if (isPlaying && !wasPlaying)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(CutsceneAudioRoutine());
        }
        else if (!isPlaying && wasPlaying)
        {
            StopCutsceneAudio();
        }
        wasPlaying = isPlaying;
    }

    private void OnDisable()
    {
        StopCutsceneAudio();
    }

    private void StopCutsceneAudio()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        AudioManager.StopLoop(truckDriveLoop);
        AudioManager.StopLoop(houseTowLoop);
    }

    private IEnumerator CutsceneAudioRoutine()
    {
        // Outside desert establishing shot: stop indoor saloon chatter loop, keep desert wind
        AudioManager.StopLoop(SoundId.AmbSaloon);

        // 1. Establishing shot
        yield return new WaitForSecondsRealtime(saloonSoloDuration);

        // 2. Sadie & Bartender walk into frame
        AudioManager.Play(footstepSound);
        yield return new WaitForSecondsRealtime(charactersEnterDuration * 0.4f);
        AudioManager.Play(footstepSound);
        yield return new WaitForSecondsRealtime(charactersEnterDuration * 0.6f);

        // 3. IdleBack + Sadie glances at Bartender -> Bartender sweat emoji pops
        yield return new WaitForSecondsRealtime(idleBackDuration + sweatEmojiDelayInLookRight);
        AudioManager.Play(sweatSound);

        float lookRemaining = Mathf.Max(0f, sadieLookRightDuration - sweatEmojiDelayInLookRight);
        yield return new WaitForSecondsRealtime(lookRemaining + sadieReturnBackDuration);

        // 4. Black letterbox bars slide in
        AudioManager.Play(barsSound);
        yield return new WaitForSecondsRealtime(blackBarsEnterDuration);

        // 5. Pickup truck approaches
        AudioManager.PlayLoop(truckDriveLoop);
        yield return new WaitForSecondsRealtime(truckApproachDuration);

        // 6. Rope snaps taut with micro shake
        AudioManager.Play(ropeSnapSound);
        yield return new WaitForSecondsRealtime(towJoltDuration);

        // 7. Truck tows saloon out of frame
        AudioManager.PlayLoop(houseTowLoop);
        yield return new WaitForSecondsRealtime(towExitDuration);

        // 8. Saloon exited frame -> stop truck & tow loops
        AudioManager.StopLoop(truckDriveLoop);
        AudioManager.StopLoop(houseTowLoop);

        // 9. Black bars close
        yield return new WaitForSecondsRealtime(postTowHoldTotal);
        AudioManager.Play(barsSound);
        routine = null;
    }
}
