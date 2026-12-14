using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(SpriteRenderer), typeof(CircleCollider2D))]
public class ThermalPickup2D : MonoBehaviour
{
    public enum PickupKind
    {
        CoolantHeal,
        ThermalOvercharge,
        DataCore,
        ScrapGear
    }

    [Header("Tipo de Ítem")]
    [SerializeField] private PickupKind kind = PickupKind.CoolantHeal;
    [SerializeField] private float amount = 30f;
    [SerializeField] private float magnetRadius = 5.8f;
    [SerializeField] private float magnetSpeed = 19f;

    public bool IsDataCore => kind == PickupKind.DataCore;

    private SpriteRenderer spriteRenderer;
    private Light2D glowLight;
    private Transform playerTransform;
    private Vector3 anchorPos;
    private float spawnTime;
    private bool magnetized;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.isTrigger = true;
        if (col.radius < 0.8f) col.radius = 1.25f;

        anchorPos = transform.position;
        spawnTime = Time.time;

        ApplyVisualTheme();
    }

    private void Start()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null) playerTransform = pm.transform;
    }

    private void Update()
    {
        if (playerTransform == null)
        {
            PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
            if (pm != null) playerTransform = pm.transform;
        }

        if (playerTransform != null)
        {
            float dist = Vector2.Distance(transform.position, playerTransform.position);
            if (dist <= magnetRadius)
            {
                magnetized = true;
            }
        }

        if (magnetized && playerTransform != null)
        {
            transform.position = Vector3.MoveTowards(transform.position, playerTransform.position, magnetSpeed * Time.deltaTime);
        }
        else
        {
            float bob = Mathf.Sin((Time.time - spawnTime) * 3.6f) * 0.42f;
            transform.position = anchorPos + new Vector3(0f, bob, 0f);
        }

        if (kind == PickupKind.DataCore)
        {
            transform.Rotate(0f, 0f, 55f * Time.deltaTime);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerStats2D stats = other.GetComponentInParent<PlayerStats2D>();
        PlayerMovement2D pm = other.GetComponentInParent<PlayerMovement2D>();
        if (stats == null && pm == null && !other.CompareTag("Player")) return;

        switch (kind)
        {
            case PickupKind.CoolantHeal:
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.8f, 0.05f);
                if (stats != null) stats.Heal(amount);
                ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(0.25f, 1f, 0.58f, 1f), 10, 12f);
                break;

            case PickupKind.ThermalOvercharge:
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.85f, 0.05f);
                if (stats != null) stats.AddThermalEnergy(amount);
                ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 2f, $"+{Mathf.RoundToInt(amount)} ENERGÍA", new Color(1f, 0.62f, 0.16f, 1f), 1.05f);
                ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.55f, 0.12f, 1f), 10, 12f);
                break;

            case PickupKind.DataCore:
                if (stats != null) stats.CollectDataCore();
                else
                {
                    ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.95f, 0.03f);
                    ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 2f, "NÚCLEO DE DATOS EXTRAÍDO", new Color(0.2f, 0.92f, 1f, 1f), 1.1f);
                }
                break;

            case PickupKind.ScrapGear:
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.55f, 0.12f);
                if (stats != null) stats.AddScrap(Mathf.Max(1, Mathf.RoundToInt(amount)));
                break;
        }

        Destroy(gameObject);
    }

    public void ConfigureKind(PickupKind newKind, float valueAmount = 30f)
    {
        kind = newKind;
        amount = valueAmount;
        anchorPos = transform.position;
        ApplyVisualTheme();
    }

    public static ThermalPickup2D SpawnRuntimePickup(Vector3 worldPosition, PickupKind pickupKind, float valueAmount = 30f)
    {
        GameObject obj = new GameObject($"Pickup_{pickupKind}");
        obj.transform.position = worldPosition;
        obj.AddComponent<SpriteRenderer>();
        obj.AddComponent<CircleCollider2D>();

        ThermalPickup2D pickup = obj.AddComponent<ThermalPickup2D>();
        pickup.ConfigureKind(pickupKind, valueAmount);
        return pickup;
    }

    private void ApplyVisualTheme()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        Color themeColor;
        switch (kind)
        {
            case PickupKind.DataCore:
                themeColor = new Color(0.22f, 0.94f, 1f, 1f);
                transform.localScale = Vector3.one * 1.45f;
                break;
            case PickupKind.ThermalOvercharge:
                themeColor = new Color(1f, 0.56f, 0.14f, 1f);
                transform.localScale = Vector3.one * 1.15f;
                break;
            case PickupKind.ScrapGear:
                themeColor = Color.white;
                transform.localScale = Vector3.one * 1.05f;
                PixelFrameAnimator2D gearAnim = GetComponent<PixelFrameAnimator2D>();
                if (gearAnim == null) gearAnim = gameObject.AddComponent<PixelFrameAnimator2D>();
                gearAnim.Initialize(PixelArtSpriteFactory2D.GetSpinningScrapGearFrames(), 11f, shouldLoop: true, destroyWhenDone: false, randomizeStart: true);
                break;
            default:
                themeColor = new Color(0.24f, 1f, 0.56f, 1f);
                transform.localScale = Vector3.one * 1.15f;
                break;
        }

        if (spriteRenderer.sprite == null)
        {
            spriteRenderer.sprite = BuildDiamondSprite();
        }
        spriteRenderer.color = themeColor;
        spriteRenderer.sortingOrder = 14;

        if (glowLight == null)
        {
            glowLight = GetComponentInChildren<Light2D>();
            if (glowLight == null)
            {
                GameObject lObj = new GameObject("PickupGlowLight2D");
                lObj.transform.SetParent(transform, false);
                glowLight = lObj.AddComponent<Light2D>();
                glowLight.lightType = Light2D.LightType.Point;
            }
        }

        glowLight.color = themeColor;
        glowLight.pointLightOuterRadius = kind == PickupKind.DataCore ? 6.2f : 4.2f;
        glowLight.intensity = kind == PickupKind.DataCore ? 1.85f : 1.3f;
    }

    private static Sprite BuildDiamondSprite()
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float manhattan = (Mathf.Abs(x - half) + Mathf.Abs(y - half)) / half;
                if (manhattan <= 0.95f)
                {
                    float core = manhattan < 0.42f ? 1f : 0.78f;
                    float alpha = Mathf.Clamp01((1f - manhattan) * 3f);
                    tex.SetPixel(x, y, new Color(core, 1f, 1f, alpha));
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 20f);
    }
}
