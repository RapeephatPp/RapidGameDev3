using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class FlyingDisguiseProp : MonoBehaviour
{
    private static readonly List<FlyingDisguiseProp> activeProps = new List<FlyingDisguiseProp>();

    [SerializeField] private SpriteRenderer spriteRenderer;
    private Vector2 velocity;
    private float spinSpeed;
    private float gravity = -14f;
    private float groundY;
    private int bouncesRemaining = 2;
    private bool isLanded = false;
    private bool isMustache = false;
    private float restTimer = 0f;
    private const float RestDurationBeforeFade = 2.5f;
    private const float FadeDuration = 1.0f;
    private float fadeTimer = 0f;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        }
        activeProps.Add(this);
    }

    private void OnDestroy()
    {
        activeProps.Remove(this);
    }

    public static void ClearAllProps()
    {
        for (int i = activeProps.Count - 1; i >= 0; i--)
        {
            if (activeProps[i] != null && activeProps[i].gameObject != null)
            {
                Destroy(activeProps[i].gameObject);
            }
        }
        activeProps.Clear();
    }

    public void Launch(Sprite sprite, Vector2 startPos, Vector2 initialVelocity, float targetGroundY, int sortingOrder = 5, float spin = 360f, bool isFauxMustache = false)
    {
        transform.position = startPos;
        velocity = initialVelocity;
        groundY = targetGroundY;
        spinSpeed = spin;
        isMustache = isFauxMustache;
        gravity = isMustache ? -8f : -15f;
        bouncesRemaining = isMustache ? 0 : 2; // Mustache flutters down without bouncing
        isLanded = false;
        restTimer = 0f;
        fadeTimer = 0f;

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        }

        spriteRenderer.sprite = sprite;
        spriteRenderer.sortingOrder = sortingOrder;
        spriteRenderer.color = Color.white;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (!isLanded)
        {
            velocity.y += gravity * dt;

            Vector3 movement = (Vector3)(velocity * dt);
            if (isMustache)
            {
                // Gentle sinusoidal sway for faux mustache fluttering down
                movement.x += Mathf.Sin(Time.time * 8f) * 0.9f * dt;
            }

            transform.position += movement;
            transform.Rotate(0f, 0f, spinSpeed * dt);

            // Ground landing check
            if (transform.position.y <= groundY && velocity.y < 0f)
            {
                transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                bouncesRemaining--;

                if (bouncesRemaining > 0 && !isMustache)
                {
                    velocity.y = -velocity.y * 0.35f;
                    velocity.x *= 0.5f;
                    spinSpeed *= 0.4f;
                }
                else
                {
                    // Come to a complete rest on the floor
                    isLanded = true;
                    velocity = Vector2.zero;
                    spinSpeed = 0f;
                    transform.rotation = Quaternion.identity;
                }
            }
        }
        else
        {
            // Rest flat on the floor for 2.5s, then smoothly dissolve away over 1.0s
            restTimer += dt;
            if (restTimer >= RestDurationBeforeFade)
            {
                fadeTimer += dt;
                float alpha = Mathf.Clamp01(1f - (fadeTimer / FadeDuration));
                if (spriteRenderer != null)
                {
                    Color c = spriteRenderer.color;
                    c.a = alpha;
                    spriteRenderer.color = c;
                }

                if (fadeTimer >= FadeDuration)
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
