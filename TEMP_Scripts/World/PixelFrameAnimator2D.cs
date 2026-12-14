using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class PixelFrameAnimator2D : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 10f;
    [SerializeField] private bool loop = true;
    [SerializeField] private bool destroyOnFinish = false;
    [SerializeField] private bool randomStartFrame = false;

    private SpriteRenderer spriteRenderer;
    private int currentFrame;
    private float frameTimer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (randomStartFrame && frames != null && frames.Length > 0)
        {
            currentFrame = Random.Range(0, frames.Length);
        }
    }

    public void Initialize(Sprite[] animationFrames, float fps = 10f, bool shouldLoop = true, bool destroyWhenDone = false, bool randomizeStart = false)
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        frames = animationFrames;
        framesPerSecond = Mathf.Max(0.5f, fps);
        loop = shouldLoop;
        destroyOnFinish = destroyWhenDone;
        currentFrame = (randomizeStart && frames != null && frames.Length > 0) ? Random.Range(0, frames.Length) : 0;
        frameTimer = 0f;

        if (frames != null && frames.Length > 0 && spriteRenderer != null)
        {
            spriteRenderer.sprite = frames[currentFrame];
        }
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0 || spriteRenderer == null) return;

        frameTimer += Time.deltaTime;
        float interval = 1f / Mathf.Max(0.5f, framesPerSecond);

        while (frameTimer >= interval)
        {
            frameTimer -= interval;
            currentFrame++;

            if (currentFrame >= frames.Length)
            {
                if (loop)
                {
                    currentFrame = 0;
                }
                else
                {
                    if (destroyOnFinish)
                    {
                        Destroy(gameObject);
                    }
                    currentFrame = frames.Length - 1;
                    enabled = false;
                    return;
                }
            }

            spriteRenderer.sprite = frames[currentFrame];
        }
    }
}
