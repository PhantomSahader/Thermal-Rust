using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class CompanionDroneChispa2D : MonoBehaviour
{
    [Header("Dron Compañero CHISPA-02")]
    [SerializeField] private Vector2 shoulderOffset = new Vector2(-2.3f, 3.8f);
    [SerializeField] private float followSmoothSpeed = 8.5f;
    [SerializeField] private float supportBoltDamage = 18f;
    [SerializeField] private float emergencyHealAmount = 25f;
    [SerializeField] private float emergencyHealCooldown = 35f;

    private Transform playerTransform;
    private PlayerMovement2D playerMovement;
    private PlayerStats2D playerStats;
    private SpriteRenderer spriteRenderer;
    private Light2D tacticalFlashlight;
    private Sprite boltPixelSprite;

    private int lastAssistedComboMilestone;
    private float nextEmergencyHealTime;

    private void Awake()
    {
        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = 10;

        PixelFrameAnimator2D anim = gameObject.AddComponent<PixelFrameAnimator2D>();
        anim.Initialize(PixelArtSpriteFactory2D.GetChispaCompanionFrames(), fps: 10f, shouldLoop: true);

        BuildFlashlight();
        BuildBoltSprite();
    }

    private void Start()
    {
        BindToPlayer();
        if (playerTransform != null)
        {
            transform.position = playerTransform.position + new Vector3(shoulderOffset.x, shoulderOffset.y, 0f);
        }
    }

    private void Update()
    {
        if (playerTransform == null)
        {
            BindToPlayer();
            if (playerTransform == null) return;
        }

        float facing = (playerMovement != null && !playerMovement.FacingRight) ? -1f : 1f;
        spriteRenderer.flipX = facing < 0f;

        float hoverY = Mathf.Sin(Time.time * 4.2f) * 0.35f;
        Vector3 desiredPos = playerTransform.position + new Vector3(shoulderOffset.x * facing, shoulderOffset.y + hoverY, 0f);
        transform.position = Vector3.Lerp(transform.position, desiredPos, Time.deltaTime * followSmoothSpeed);

        EnemyPatrol2D nearestEnemy = FindClosestVisibleEnemy(22f);
        AimTacticalFlashlight(nearestEnemy, facing);
        CheckComboSupportFire(nearestEnemy);
        CheckEmergencyCoolant();
    }

    private void BindToPlayer()
    {
        playerMovement = FindFirstObjectByType<PlayerMovement2D>();
        if (playerMovement != null)
        {
            playerTransform = playerMovement.transform;
            playerStats = playerMovement.GetComponent<PlayerStats2D>();
        }
    }

    private void AimTacticalFlashlight(EnemyPatrol2D targetEnemy, float playerFacing)
    {
        if (tacticalFlashlight == null) return;

        Vector2 aimDir = targetEnemy != null
            ? ((Vector2)(targetEnemy.transform.position - transform.position)).normalized
            : new Vector2(playerFacing, -0.18f).normalized;

        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg - 90f;
        Quaternion targetRot = Quaternion.Euler(0f, 0f, angle);
        tacticalFlashlight.transform.rotation = Quaternion.Lerp(tacticalFlashlight.transform.rotation, targetRot, Time.deltaTime * 10f);
    }

    private void CheckComboSupportFire(EnemyPatrol2D targetEnemy)
    {
        if (playerStats == null) return;

        int combo = playerStats.CurrentCombo;
        if (combo < 4)
        {
            lastAssistedComboMilestone = 0;
            return;
        }

        int milestone = (combo / 4) * 4;
        if (milestone > lastAssistedComboMilestone && targetEnemy != null)
        {
            lastAssistedComboMilestone = milestone;
            StartCoroutine(FireHomingMicroBoltRoutine(targetEnemy));
        }
    }

    private void CheckEmergencyCoolant()
    {
        if (playerStats == null || Time.time < nextEmergencyHealTime) return;
        if (playerStats.CurrentHealth <= 0.1f) return;

        float ratio = playerStats.CurrentHealth / Mathf.Max(1f, playerStats.MaxHealth);
        if (ratio <= 0.28f)
        {
            nextEmergencyHealTime = Time.time + emergencyHealCooldown;
            playerStats.Heal(emergencyHealAmount);
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Pickup, 0.85f, 0.04f);
            ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 1.8f, "CHISPA: ¡REFRIGERANDO!", new Color(0.24f, 1f, 0.65f, 1f), 0.95f);
            ScreenFeedback2D.SpawnSparkBurst(playerTransform.position, new Color(0.24f, 1f, 0.65f, 1f), 12, 12f);
        }
    }

    private IEnumerator FireHomingMicroBoltRoutine(EnemyPatrol2D target)
    {
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.55f, 0.15f);
        ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 1.6f, "★ CHISPA!", new Color(0.26f, 0.96f, 1f, 1f), 0.85f);

        GameObject bolt = new GameObject("ChispaSupportBolt");
        bolt.transform.position = transform.position;
        bolt.transform.localScale = new Vector3(0.95f, 0.45f, 1f);

        SpriteRenderer sr = bolt.AddComponent<SpriteRenderer>();
        sr.sprite = boltPixelSprite;
        sr.sortingOrder = 22;
        sr.color = new Color(0.26f, 0.96f, 1f, 1f);

        float elapsed = 0f;
        const float maxLife = 1.2f;
        Vector3 lastKnownPos = target != null ? target.transform.position : transform.position + Vector3.right * 8f;

        while (elapsed < maxLife && bolt != null)
        {
            elapsed += Time.deltaTime;
            if (target != null && !target.IsDead)
            {
                lastKnownPos = target.transform.position;
            }

            Vector3 dir = (lastKnownPos - bolt.transform.position).normalized;
            bolt.transform.position += dir * (34f * Time.deltaTime);
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            bolt.transform.rotation = Quaternion.Euler(0f, 0f, ang);

            if (Vector2.Distance(bolt.transform.position, lastKnownPos) <= 1.2f)
            {
                if (target != null && !target.IsDead)
                {
                    bool killed = target.ApplyPlayerAttack(supportBoltDamage, bolt.transform.position, heavyImpact: false);
                    if (playerStats != null) playerStats.RegisterCombatHit(supportBoltDamage, isMelee: false, killedTarget: killed);
                }
                ScreenFeedback2D.SpawnSparkBurst(bolt.transform.position, new Color(0.26f, 0.96f, 1f, 1f), 6, 9f);
                Destroy(bolt);
                yield break;
            }

            yield return null;
        }

        if (bolt != null) Destroy(bolt);
    }

    private EnemyPatrol2D FindClosestVisibleEnemy(float maxRange)
    {
        EnemyPatrol2D[] enemies = FindObjectsByType<EnemyPatrol2D>(FindObjectsSortMode.None);
        EnemyPatrol2D best = null;
        float bestDist = maxRange;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyPatrol2D e = enemies[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            float d = Vector2.Distance(transform.position, e.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = e;
            }
        }

        return best;
    }

    private void BuildFlashlight()
    {
        GameObject lightObj = new GameObject("ChispaSpotLight2D");
        lightObj.transform.SetParent(transform, false);

        tacticalFlashlight = lightObj.AddComponent<Light2D>();
        tacticalFlashlight.lightType = Light2D.LightType.Point;
        tacticalFlashlight.pointLightInnerAngle = 24f;
        tacticalFlashlight.pointLightOuterAngle = 58f;
        tacticalFlashlight.pointLightInnerRadius = 1.5f;
        tacticalFlashlight.pointLightOuterRadius = 15f;
        tacticalFlashlight.color = new Color(0.75f, 0.94f, 1f, 1f);
        tacticalFlashlight.intensity = 1.1f;
    }

    private void BuildBoltSprite()
    {
        Texture2D tex = new Texture2D(8, 4, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                tex.SetPixel(x, y, Color.white);
            }
        }
        tex.Apply();
        boltPixelSprite = Sprite.Create(tex, new Rect(0, 0, 8, 4), new Vector2(0.5f, 0.5f), 8f);
    }
}
