using System.Collections;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class FlyingCoin : MonoBehaviour
{
    private Transform targetPlayer;
    private SpriteRenderer sr;
    private AudioClip collectSfx;
    private float customPitch = 1f;

    // Movement Physics
    private Vector2 velocity;
    private bool isHoming = false;
    private float homingSpeed = 8f;
    private float acceleration = 35f;

    public void Initialize(Transform target, Vector2 burstVelocity, float burstDuration, AudioClip sfx, float pitch)
    {
        targetPlayer = target;
        velocity = burstVelocity;
        collectSfx = sfx;
        customPitch = pitch;
        sr = GetComponent<SpriteRenderer>();

        StartCoroutine(CoinRoutine(burstDuration));
    }

    private IEnumerator CoinRoutine(float burstDuration)
    {
        float timer = 0f;

        // เฟส 1: กระเด็นกระจายออกแบบแรงระเบิด (Burst / Arc)
        while (timer < burstDuration)
        {
            timer += Time.deltaTime;
            velocity = Vector2.Lerp(velocity, Vector2.zero, timer / burstDuration);
            transform.position += (Vector3)velocity * Time.deltaTime;
            yield return null;
        }

        // เฟส 2: เริ่มล็อกเป้าหมายแล้วเร่งความเร็วพุ่งเข้าหาผู้เล่น (Magnet Phase)
        isHoming = true;
    }

    private void Update()
    {
        if (!isHoming) return;

        if (targetPlayer == null)
        {
            Destroy(gameObject);
            return;
        }

        // ตำแหน่งเป้าหมาย (ระดับเอว/อกของผู้เล่น)
        Vector3 targetPos = targetPlayer.position + Vector3.up * 0.4f;
        Vector3 dir = (targetPos - transform.position).normalized;

        homingSpeed += acceleration * Time.deltaTime;
        transform.position += dir * homingSpeed * Time.deltaTime;

        // ตรวจสอบระยะดูดเข้ากระเป๋า
        if (Vector3.Distance(transform.position, targetPos) < 0.35f)
        {
            CollectCoin();
        }
    }

    private void CollectCoin()
    {
        // เล่นเสียงเหรียญแบบไต่คีย์โน้ต
        if (collectSfx != null)
        {
            PlayClipWithPitch(collectSfx, transform.position, customPitch);
        }

        Destroy(gameObject);
    }

    private void PlayClipWithPitch(AudioClip clip, Vector3 position, float pitch)
    {
        GameObject audioObj = new GameObject("CoinAudio");
        audioObj.transform.position = position;
        AudioSource source = audioObj.AddComponent<AudioSource>();
        source.clip = clip;
        source.pitch = pitch;
        source.volume = 0.75f;
        source.Play();
        Destroy(audioObj, clip.length / Mathf.Max(0.1f, pitch));
    }
}