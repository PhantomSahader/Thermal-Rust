using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(SpriteRenderer), typeof(Rigidbody2D))]
public class PlayerHealth2D : MonoBehaviour
{
    [Header("Integridad Térmica de Vesper")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float invulnerabilityDuration = 0.65f;
    [SerializeField] private float dashDodgeSpeedThreshold = 13.5f;

    private float currentHealth;
    private float invulnTimer;
    private Vector3 respawnPoint;
    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Color originalColor;
    private Image hudFillBar;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        originalColor = spriteRenderer.color;
        currentHealth = maxHealth;
        respawnPoint = transform.position;

        CreateProceduralHUD();
    }

    private void Update()
    {
        if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
    }

    public void TakeDamage(float amount)
    {
        if (Mathf.Abs(rb.linearVelocity.x) >= dashDodgeSpeedThreshold || invulnTimer > 0f)
        {
            return;
        }

        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        invulnTimer = invulnerabilityDuration;

        if (hudFillBar != null)
        {
            hudFillBar.fillAmount = currentHealth / maxHealth;
        }

        StopCoroutine(nameof(DamageFlashRoutine));
        StartCoroutine(nameof(DamageFlashRoutine));

        if (currentHealth <= 0f)
        {
            StartCoroutine(RespawnRoutine());
        }
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    private IEnumerator DamageFlashRoutine()
    {
        spriteRenderer.color = new Color(1f, 0.3f, 0.25f, 1f);
        yield return new WaitForSeconds(0.12f);
        spriteRenderer.color = originalColor;
    }

    private IEnumerator RespawnRoutine()
    {
        rb.linearVelocity = Vector2.zero;
        transform.position = respawnPoint;
        currentHealth = maxHealth;
        invulnTimer = 1.2f;

        if (hudFillBar != null)
        {
            hudFillBar.fillAmount = 1f;
        }
        yield return null;
    }

    private void CreateProceduralHUD()
    {
        GameObject canvasObj = new GameObject("Vesper_CombatHUD");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        GameObject frameObj = new GameObject("HP_Frame");
        frameObj.transform.SetParent(canvasObj.transform, false);
        RectTransform frameRect = frameObj.AddComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0f, 1f);
        frameRect.anchorMax = new Vector2(0f, 1f);
        frameRect.pivot = new Vector2(0f, 1f);
        frameRect.anchoredPosition = new Vector2(36f, -32f);
        frameRect.sizeDelta = new Vector2(340f, 26f);
        Image frameImg = frameObj.AddComponent<Image>();
        frameImg.color = new Color(0.08f, 0.09f, 0.12f, 0.9f);

        GameObject fillObj = new GameObject("HP_Fill");
        fillObj.transform.SetParent(frameObj.transform, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(4f, 4f);
        fillRect.offsetMax = new Vector2(-4f, -4f);

        hudFillBar = fillObj.AddComponent<Image>();
        hudFillBar.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        hudFillBar.type = Image.Type.Filled;
        hudFillBar.fillMethod = Image.FillMethod.Horizontal;
        hudFillBar.color = new Color(1f, 0.45f, 0.08f, 1f);
    }
}