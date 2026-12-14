using System.Collections;
using UnityEngine;

public class ScreenFeedback2D : MonoBehaviour
{
    public static ScreenFeedback2D Instance { get; private set; }

    [Header("Ajustes de Impacto")]
    [SerializeField] private float maxShakeAmplitude = 1.1f;
    [SerializeField] private float shakeDecaySpeed = 5.5f;

    private Camera targetCamera;
    private float currentShakeTrauma;
    private float userShakeScale = 1f;
    private Vector3 appliedShakeOffset;
    private Coroutine hitstopRoutine;
    private Sprite pixelSprite;
    private Texture2D pixelTexture;
    private static bool applicationQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        applicationQuitting = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject.GetComponents<Component>().Length <= 2 ? (Object)gameObject : this);
            return;
        }
        applicationQuitting = false;
        Instance = this;
        BuildPixelSprite();
    }

    private void OnApplicationQuit()
    {
        applicationQuitting = true;
    }

    private void OnDisable()
    {
        if (Time.timeScale > 0f && Time.timeScale < 0.99f)
        {
            Time.timeScale = 1f;
        }
    }

    private void Update()
    {
        if (targetCamera != null && appliedShakeOffset != Vector3.zero)
        {
            targetCamera.transform.position -= appliedShakeOffset;
            appliedShakeOffset = Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null) return;
        }

        if (currentShakeTrauma > 0.001f)
        {
            float shake = currentShakeTrauma * currentShakeTrauma * maxShakeAmplitude * userShakeScale;
            float offsetX = (Mathf.PerlinNoise(Time.unscaledTime * 38f, 1.3f) * 2f - 1f) * shake;
            float offsetY = (Mathf.PerlinNoise(4.7f, Time.unscaledTime * 38f) * 2f - 1f) * shake;

            appliedShakeOffset = new Vector3(offsetX, offsetY, 0f);
            targetCamera.transform.position += appliedShakeOffset;

            currentShakeTrauma = Mathf.MoveTowards(currentShakeTrauma, 0f, shakeDecaySpeed * Time.unscaledDeltaTime);
        }
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        if (Time.timeScale > 0f && Time.timeScale < 0.99f)
        {
            Time.timeScale = 1f;
        }
        if (pixelTexture != null)
        {
            Destroy(pixelTexture);
            pixelTexture = null;
        }
        pixelSprite = null;
        targetCamera = null;
        if (Instance == this) Instance = null;
    }

    public static void EnsureInstance()
    {
        if (applicationQuitting || !Application.isPlaying) return;
        if (Instance != null) return;

        Instance = FindFirstObjectByType<ScreenFeedback2D>();
        if (Instance == null)
        {
            GameObject obj = new GameObject("ScreenFeedback_Manager");
            Instance = obj.AddComponent<ScreenFeedback2D>();
        }
    }

    public static void SetShakeScale(float scale)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.userShakeScale = Mathf.Clamp01(scale);
        }
    }

    public static void Shake(float traumaAmount)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.currentShakeTrauma = Mathf.Clamp01(Instance.currentShakeTrauma + traumaAmount);
        }
        ThermalPostProcess2D.PulseChromatic(traumaAmount * 0.9f);
    }

    public static void Hitstop(float durationSeconds, float slowTimeScale = 0.06f)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.TriggerHitstopInternal(durationSeconds, slowTimeScale);
        }
    }

    public static void SpawnFloatingText(Vector3 worldPosition, string content, Color color, float scale = 1f)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.StartCoroutine(Instance.AnimateFloatingTextRoutine(worldPosition, content, color, scale));
        }
    }

    public static void SpawnSparkBurst(Vector3 worldPosition, Color color, int count = 10, float speed = 12f)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.SpawnParticlesInternal(worldPosition, color, count, speed);
        }
    }

    private void TriggerHitstopInternal(float duration, float slowScale)
    {
        if (duration <= 0f) return;
        if (hitstopRoutine != null) StopCoroutine(hitstopRoutine);
        hitstopRoutine = StartCoroutine(HitstopRoutine(duration, slowScale));
    }

    private IEnumerator HitstopRoutine(float duration, float slowScale)
    {
        Time.timeScale = Mathf.Clamp(slowScale, 0.01f, 1f);
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
        hitstopRoutine = null;
    }

    private IEnumerator AnimateFloatingTextRoutine(Vector3 startPos, string content, Color color, float scale)
    {
        GameObject textObj = new GameObject("FloatingCombatText");
        textObj.transform.position = startPos + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0.2f, 0.7f), 0f);
        textObj.transform.localScale = Vector3.one * scale;

        TextMesh tm = textObj.AddComponent<TextMesh>();
        tm.text = content;
        tm.fontSize = 46;
        tm.characterSize = 0.14f;
        tm.fontStyle = FontStyle.Bold;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;

        MeshRenderer mr = textObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sortingOrder = 50;
        }

        float duration = 0.72f;
        float elapsed = 0f;
        Vector3 drift = new Vector3(Random.Range(-0.8f, 0.8f), 3.4f, 0f);

        while (elapsed < duration && textObj != null)
        {
            elapsed += Time.deltaTime;
            float p = elapsed / duration;
            textObj.transform.position += drift * (1f - p * 0.55f) * Time.deltaTime;

            float pop = p < 0.18f ? Mathf.Lerp(0.6f, 1.22f, p / 0.18f) : Mathf.Lerp(1.22f, 0.92f, (p - 0.18f) / 0.82f);
            textObj.transform.localScale = Vector3.one * (scale * pop);

            float alpha = p < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (p - 0.6f) / 0.4f);
            tm.color = new Color(color.r, color.g, color.b, alpha);
            yield return null;
        }

        if (textObj != null) Destroy(textObj);
    }

    private void SpawnParticlesInternal(Vector3 origin, Color color, int count, float maxSpeed)
    {
        if (pixelSprite == null) BuildPixelSprite();

        for (int i = 0; i < count; i++)
        {
            GameObject spark = new GameObject("ThermalSpark");
            spark.transform.position = origin;
            float size = Random.Range(0.22f, 0.52f);
            spark.transform.localScale = new Vector3(size * 1.8f, size * 0.7f, 1f);

            SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
            sr.sprite = pixelSprite;
            sr.sortingOrder = 25;
            sr.color = Color.Lerp(color, Color.white, Random.Range(0f, 0.35f));

            float angle = Random.Range(0f, Mathf.PI * 2f);
            Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(maxSpeed * 0.35f, maxSpeed);
            spark.transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);

            StartCoroutine(AnimateSparkRoutine(sr, vel, Random.Range(0.22f, 0.45f)));
        }
    }

    private IEnumerator AnimateSparkRoutine(SpriteRenderer sr, Vector2 velocity, float lifetime)
    {
        float t = 0f;
        Color baseColor = sr.color;
        while (t < lifetime && sr != null)
        {
            t += Time.deltaTime;
            velocity.y -= 18f * Time.deltaTime;
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            float alpha = 1f - (t / lifetime);
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            yield return null;
        }

        if (sr != null) Destroy(sr.gameObject);
    }

    private void BuildPixelSprite()
    {
        pixelTexture = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        pixelTexture.SetPixels(cols);
        pixelTexture.Apply();
        pixelSprite = Sprite.Create(pixelTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }
}
