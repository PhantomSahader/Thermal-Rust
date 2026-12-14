using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(CircleCollider2D))]
public class ThermalConduitSwitch2D : MonoBehaviour, IThermalReactiveTarget2D
{
    [Header("Válvula Reguladora Disparable")]
    [SerializeField] private ThermalHazard2D[] linkedHazardsToSuppress;
    [SerializeField] private float suppressDuration = 7.5f;
    [SerializeField] private bool dropBonusCellOnFirstHit = true;

    private SpriteRenderer coreRenderer;
    private Light2D nodeLight;
    private float cooledUntilTime;
    private bool firstHitRewardGiven;

    private readonly Color hotOrange = new Color(1f, 0.42f, 0.08f, 1f);
    private readonly Color cooledCyan = new Color(0.22f, 0.95f, 1f, 1f);

    private void Awake()
    {
        if (gameObject.layer == 0)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        }

        CircleCollider2D col = GetComponent<CircleCollider2D>();
        col.radius = 1.35f;
        BuildNodeVisual();
    }

    private void Update()
    {
        bool isCooled = Time.time < cooledUntilTime;
        Color targetCol = isCooled ? cooledCyan : hotOrange;

        if (coreRenderer != null)
        {
            coreRenderer.color = targetCol;
            coreRenderer.transform.Rotate(0f, 0f, (isCooled ? 35f : 120f) * Time.deltaTime);
        }

        if (nodeLight != null)
        {
            nodeLight.color = targetCol;
            nodeLight.intensity = isCooled ? 1.9f : (1.3f + Mathf.Sin(Time.time * 6f) * 0.35f);
        }
    }

    public void ConfigureLinkedHazards(ThermalHazard2D[] hazards, float durationSeconds = 7.5f)
    {
        linkedHazardsToSuppress = hazards;
        suppressDuration = durationSeconds;
    }

    public void TakeDamage(float amount)
    {
        OnThermalWeaponHit(amount, transform.position, isMelee: true);
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    public void OnThermalWeaponHit(float damage, Vector3 hitOrigin, bool isMelee)
    {
        cooledUntilTime = Time.time + suppressDuration;

        if (linkedHazardsToSuppress != null)
        {
            for (int i = 0; i < linkedHazardsToSuppress.Length; i++)
            {
                if (linkedHazardsToSuppress[i] != null)
                {
                    linkedHazardsToSuppress[i].SuppressTemporarily(suppressDuration);
                }
            }
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.85f, 0.05f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, cooledCyan, 14, 14f);
        ScreenFeedback2D.SpawnFloatingText(
            transform.position + Vector3.up * 2.1f,
            $"❄ VAPOR PURGADO ({suppressDuration:0}s)",
            cooledCyan,
            1.08f);

        if (dropBonusCellOnFirstHit && !firstHitRewardGiven)
        {
            firstHitRewardGiven = true;
            ThermalPickup2D.SpawnRuntimePickup(transform.position + Vector3.down * 1.2f, ThermalPickup2D.PickupKind.ThermalOvercharge, 35f);
        }
    }

    private void BuildNodeVisual()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        GameObject housing = new GameObject("ValveHousing");
        housing.transform.SetParent(transform, false);
        housing.transform.localScale = new Vector3(2.2f, 2.2f, 1f);
        SpriteRenderer hSr = housing.AddComponent<SpriteRenderer>();
        hSr.sprite = sq;
        hSr.color = new Color(0.15f, 0.18f, 0.23f, 1f);
        hSr.sortingOrder = 2;

        GameObject core = new GameObject("SpinningRegulatorCore");
        core.transform.SetParent(transform, false);
        core.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        core.transform.localScale = new Vector3(1.25f, 1.25f, 1f);
        coreRenderer = core.AddComponent<SpriteRenderer>();
        coreRenderer.sprite = sq;
        coreRenderer.color = hotOrange;
        coreRenderer.sortingOrder = 3;

        GameObject lObj = new GameObject("ValveNodeLight2D");
        lObj.transform.SetParent(transform, false);
        nodeLight = lObj.AddComponent<Light2D>();
        nodeLight.lightType = Light2D.LightType.Point;
        nodeLight.pointLightOuterRadius = 6.5f;
        nodeLight.color = hotOrange;
        nodeLight.intensity = 1.4f;
    }
}
