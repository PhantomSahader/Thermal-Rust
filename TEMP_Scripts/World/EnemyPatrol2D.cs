using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(SpriteRenderer), typeof(Rigidbody2D))]
public class EnemyPatrol2D : MonoBehaviour
{
    public enum EnemyArchetype
    {
        CiberSecTrooper,
        AerialDrone,
        CoreSentinelBoss
    }

    [Header("Identidad y Arquetipo")]
    [SerializeField] private EnemyArchetype archetype = EnemyArchetype.CiberSecTrooper;
    [SerializeField] private string displayName = "UNIDAD CIBER-SEC";
    [SerializeField] private float maxHealth = 65f;
    [Range(0f, 0.95f)]
    [SerializeField] private float knockbackResistance = 0.2f;

    [Header("Patrulla y Sensores")]
    [SerializeField] private float patrolSpeed = 5.2f;
    [SerializeField] private float chaseSpeed = 8.4f;
    [SerializeField] private float patrolDistanceLeft = 10f;
    [SerializeField] private float patrolDistanceRight = 10f;
    [SerializeField] private Transform[] patrolWaypoints;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private bool checkLedges = true;

    [Header("Detección y Combate")]
    [SerializeField] private float detectionRange = 22f;
    [SerializeField] private float loseAggroRange = 32f;
    [SerializeField] private float meleeRange = 5.6f;
    [SerializeField] private float rangedRange = 19f;
    [SerializeField] private float contactDamage = 14f;
    [SerializeField] private float meleeDamage = 20f;
    [SerializeField] private float projectileDamage = 15f;
    [SerializeField] private float projectileSpeed = 23f;
    [SerializeField] private float attackCooldown = 1.65f;

    [Header("Visor táctico Spot Light 2D")]
    [SerializeField] private bool createVisorSpotLight = true;
    [SerializeField] private Light2D visorLight;
    [SerializeField] private Color patrolLightColor = new Color(0.25f, 0.88f, 1f, 1f);
    [SerializeField] private Color alertLightColor = new Color(1f, 0.16f, 0.14f, 1f);

    [Header("Recompensas y Eventos")]
    [SerializeField] private bool dropHealCellOnDeath = true;
    [Range(0f, 1f)]
    [SerializeField] private float dropChance = 0.45f;
    [SerializeField] private UnityEvent onEnemyAlerted;
    [SerializeField] private UnityEvent onEnemyDefeated;

    public string DisplayName => displayName;
    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public bool IsBossUnit => archetype == EnemyArchetype.CoreSentinelBoss;
    public bool IsDead => isDead;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Collider2D mainCollider;
    private Transform playerTransform;
    private PlayerStats2D playerStats;

    private Vector3 spawnOrigin;
    private Vector3 baseScale;
    private float minPatrolX;
    private float maxPatrolX;
    private int currentWaypointIndex;
    private int patrolDir = 1;
    private float pauseUntilTime;
    private float nextAttackTime;
    private float hitStunUntil;

    private bool isAlerted;
    private bool isPerformingAttack;
    private bool isDead;
    private bool bossEnraged;
    private int bossAttackCycle;

    private Transform healthBarRoot;
    private Transform healthBarFill;
    private TextMesh alertGlyph;
    private Sprite unitPixelSprite;
    private Sprite orbSprite;
    private Color baseSpriteColor = Color.white;
    private Coroutine flashRoutine;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        mainCollider = GetComponent<Collider2D>();

        rb.freezeRotation = true;
        spawnOrigin = transform.position;
        baseScale = transform.localScale;
        baseSpriteColor = spriteRenderer.color;

        if (groundLayer.value == 0)
        {
            int mask = LayerMask.GetMask("Ground");
            groundLayer = mask != 0 ? mask : (LayerMask)(1 << 6);
        }

        if (archetype == EnemyArchetype.AerialDrone)
        {
            rb.gravityScale = 0f;
            PixelFrameAnimator2D droneAnim = GetComponent<PixelFrameAnimator2D>();
            if (droneAnim == null) droneAnim = gameObject.AddComponent<PixelFrameAnimator2D>();
            droneAnim.Initialize(PixelArtSpriteFactory2D.GetAnimatedDroneFrames(), 12f, shouldLoop: true);
        }
        else
        {
            if (rb.gravityScale <= 0.01f) rb.gravityScale = 3.2f;
            if (spriteRenderer.sprite == null)
            {
                spriteRenderer.sprite = BuildProceduralEnforcerSprite(IsBossUnit);
            }
        }

        if (IsBossUnit && maxHealth < 200f)
        {
            maxHealth = 320f;
            knockbackResistance = Mathf.Max(knockbackResistance, 0.85f);
        }

        CurrentHealth = maxHealth;
        minPatrolX = spawnOrigin.x - Mathf.Abs(patrolDistanceLeft);
        maxPatrolX = spawnOrigin.x + Mathf.Abs(patrolDistanceRight);

        BuildSharedSprites();
        if (!IsBossUnit) BuildFloatingHealthBar();
        BuildAlertIndicator();
        if (createVisorSpotLight && visorLight == null) BuildVisorSpotLight();
    }

    private void Start()
    {
        LocatePlayer();
    }

    private void OnDestroy()
    {
        if (IsBossUnit && ThermalHUD2D.Instance != null)
        {
            ThermalHUD2D.Instance.ClearActiveBoss(this);
        }
    }

    public void ConfigureRuntimeStats(
        EnemyArchetype unitArchetype,
        string unitName,
        float health,
        float leftDist,
        float rightDist,
        Sprite overrideSprite = null)
    {
        archetype = unitArchetype;
        displayName = unitName;
        maxHealth = health;
        CurrentHealth = health;
        patrolDistanceLeft = leftDist;
        patrolDistanceRight = rightDist;
        spawnOrigin = transform.position;
        minPatrolX = spawnOrigin.x - Mathf.Abs(leftDist);
        maxPatrolX = spawnOrigin.x + Mathf.Abs(rightDist);

        if (overrideSprite != null && spriteRenderer != null)
        {
            spriteRenderer.sprite = overrideSprite;
        }

        if (archetype == EnemyArchetype.AerialDrone)
        {
            if (rb != null) rb.gravityScale = 0f;
            if (healthBarRoot != null) healthBarRoot.localPosition = new Vector3(0f, 2.4f, 0f);
            if (alertGlyph != null) alertGlyph.transform.localPosition = new Vector3(0f, 3.1f, 0f);
            PixelFrameAnimator2D droneAnim = GetComponent<PixelFrameAnimator2D>();
            if (droneAnim == null) droneAnim = gameObject.AddComponent<PixelFrameAnimator2D>();
            droneAnim.Initialize(PixelArtSpriteFactory2D.GetAnimatedDroneFrames(), 12f, shouldLoop: true);
        }
        else
        {
            if (healthBarRoot != null) healthBarRoot.localPosition = new Vector3(0f, 5.6f, 0f);
            if (alertGlyph != null) alertGlyph.transform.localPosition = new Vector3(0f, 6.4f, 0f);
        }

        if (IsBossUnit)
        {
            knockbackResistance = 0.88f;
            detectionRange = 30f;
            meleeRange = 6.8f;
            rangedRange = 26f;
            attackCooldown = 1.45f;
            dropHealCellOnDeath = true;
            dropChance = 1f;
            if (visorLight != null) visorLight.pointLightOuterRadius = 21f;
            if (healthBarRoot != null) Destroy(healthBarRoot.gameObject);
        }
    }

    private void Update()
    {
        if (isDead) return;

        if (playerTransform == null)
        {
            LocatePlayer();
        }

        if (IsNarrativePaused())
        {
            rb.linearVelocity = new Vector2(0f, archetype == EnemyArchetype.AerialDrone ? 0f : rb.linearVelocity.y);
            return;
        }

        AnimateProceduralBody();
        UpdateVisorOrientation();
        EvaluateAggroState();

        if (!isPerformingAttack && isAlerted && Time.time >= nextAttackTime && Time.time >= hitStunUntil && playerTransform != null)
        {
            TryStartAttack();
        }
    }

    private void FixedUpdate()
    {
        if (isDead || IsNarrativePaused()) return;

        if (Time.time < hitStunUntil || isPerformingAttack)
        {
            if (archetype == EnemyArchetype.AerialDrone && Time.time >= hitStunUntil)
            {
                rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, Time.fixedDeltaTime * 8f);
            }
            return;
        }

        if (archetype == EnemyArchetype.AerialDrone)
        {
            UpdateDroneMovement();
        }
        else
        {
            UpdateGroundMovement();
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (isDead || contactDamage <= 0f) return;

        PlayerStats2D stats = collision.collider.GetComponentInParent<PlayerStats2D>();
        if (stats != null)
        {
            stats.ApplyDamageFromSource(contactDamage, transform.position);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isDead || contactDamage <= 0f) return;

        PlayerStats2D stats = other.GetComponentInParent<PlayerStats2D>();
        if (stats != null)
        {
            stats.ApplyDamageFromSource(contactDamage, transform.position);
        }
    }

    public void TakeDamage(float amount)
    {
        Vector3 source = playerTransform != null ? playerTransform.position : (transform.position - Vector3.right * patrolDir);
        ApplyPlayerAttack(amount, source, heavyImpact: false);
    }

    public bool ApplyPlayerAttack(float damage, Vector3 attackerPos, bool heavyImpact)
    {
        if (isDead || damage <= 0f) return false;

        if (!isAlerted)
        {
            SetAlerted(true);
        }

        CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
        UpdateFloatingHealthBar();

        if (IsBossUnit && !bossEnraged && CurrentHealth <= maxHealth * 0.5f)
        {
            bossEnraged = true;
            baseSpriteColor = new Color(1f, 0.62f, 0.52f, 1f);
            attackCooldown *= 0.75f;
            chaseSpeed *= 1.22f;
            ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 6f, "¡SOBRECARGA DEL CENTINELA!", new Color(1f, 0.25f, 0.18f, 1f), 1.25f);
            ScreenFeedback2D.Shake(0.45f);
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyHit, heavyImpact ? 0.95f : 0.78f, 0.08f);
        ScreenFeedback2D.SpawnSparkBurst(
            transform.position + Vector3.up * 0.8f,
            heavyImpact ? new Color(0.3f, 0.95f, 1f, 1f) : new Color(1f, 0.55f, 0.12f, 1f),
            heavyImpact ? 14 : 8,
            heavyImpact ? 16f : 11f);

        Color numColor = heavyImpact ? new Color(1f, 0.86f, 0.22f, 1f) : Color.white;
        string label = heavyImpact ? $"{Mathf.RoundToInt(damage)}!" : $"{Mathf.RoundToInt(damage)}";
        ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 4.2f, label, numColor, heavyImpact ? 1.22f : 1f);

        if (heavyImpact)
        {
            ScreenFeedback2D.Shake(0.28f);
            ScreenFeedback2D.Hitstop(0.038f, 0.1f);
        }

        if (rb != null && knockbackResistance < 0.99f)
        {
            float knockScale = 1f - knockbackResistance;
            float dir = transform.position.x >= attackerPos.x ? 1f : -1f;
            float forceX = (heavyImpact ? 14f : 8.5f) * knockScale;
            float forceY = archetype == EnemyArchetype.AerialDrone ? 2f * knockScale : (heavyImpact ? 6.5f : 3.5f) * knockScale;
            rb.linearVelocity = new Vector2(dir * forceX, forceY);
            if (!isPerformingAttack)
            {
                hitStunUntil = Time.time + 0.18f * knockScale;
            }
        }

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());

        if (CurrentHealth <= 0.01f)
        {
            Die();
            return true;
        }

        return false;
    }

    private void EvaluateAggroState()
    {
        if (playerTransform == null) return;

        float dist = Vector2.Distance(transform.position, playerTransform.position);
        if (!isAlerted && dist <= detectionRange)
        {
            SetAlerted(true);
        }
        else if (isAlerted && !IsBossUnit && dist > loseAggroRange)
        {
            SetAlerted(false);
        }
    }

    private void SetAlerted(bool state)
    {
        if (isAlerted == state) return;
        isAlerted = state;

        if (visorLight != null)
        {
            visorLight.color = isAlerted ? alertLightColor : patrolLightColor;
            visorLight.intensity = isAlerted ? 2.1f : 1.35f;
        }

        if (isAlerted)
        {
            onEnemyAlerted?.Invoke();
            StartCoroutine(ShowAlertGlyphRoutine());
            if (IsBossUnit && ThermalHUD2D.Instance != null)
            {
                ThermalHUD2D.Instance.RegisterActiveBoss(this);
            }
        }
    }

    private void UpdateGroundMovement()
    {
        if (Time.time < pauseUntilTime)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float targetVelX;
        if (isAlerted && playerTransform != null)
        {
            float dx = playerTransform.position.x - transform.position.x;
            patrolDir = dx >= 0f ? 1 : -1;
            float absDx = Mathf.Abs(dx);

            float stopDist = IsBossUnit ? meleeRange * 0.85f : meleeRange * 0.78f;
            if (absDx > stopDist)
            {
                if (checkLedges && !HasGroundAhead(patrolDir))
                {
                    targetVelX = 0f;
                }
                else
                {
                    targetVelX = patrolDir * chaseSpeed;
                }
            }
            else
            {
                targetVelX = 0f;
            }
        }
        else
        {
            if (patrolWaypoints != null && patrolWaypoints.Length >= 2)
            {
                Transform wp = patrolWaypoints[currentWaypointIndex];
                if (wp != null)
                {
                    float dx = wp.position.x - transform.position.x;
                    if (Mathf.Abs(dx) < 0.75f)
                    {
                        currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
                        pauseUntilTime = Time.time + 0.45f;
                        targetVelX = 0f;
                    }
                    else
                    {
                        patrolDir = dx >= 0f ? 1 : -1;
                        targetVelX = patrolDir * patrolSpeed;
                    }
                }
                else
                {
                    targetVelX = 0f;
                }
            }
            else
            {
                if ((patrolDir > 0 && transform.position.x >= maxPatrolX) ||
                    (patrolDir < 0 && transform.position.x <= minPatrolX) ||
                    (checkLedges && !HasGroundAhead(patrolDir)) ||
                    HasWallAhead(patrolDir))
                {
                    patrolDir = -patrolDir;
                    pauseUntilTime = Time.time + 0.4f;
                    targetVelX = 0f;
                }
                else
                {
                    targetVelX = patrolDir * patrolSpeed;
                }
            }
        }

        rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, targetVelX, 50f * Time.fixedDeltaTime), rb.linearVelocity.y);
    }

    private void UpdateDroneMovement()
    {
        if (isAlerted && playerTransform != null)
        {
            Vector2 toPlayer = playerTransform.position - transform.position;
            patrolDir = toPlayer.x >= 0f ? 1 : -1;

            float desiredX = playerTransform.position.x - patrolDir * 11.5f;
            float desiredY = playerTransform.position.y + 5.8f + Mathf.Sin(Time.time * 2.6f) * 1.4f;
            Vector2 desiredPos = new Vector2(desiredX, desiredY);
            Vector2 delta = desiredPos - (Vector2)transform.position;

            Vector2 targetVel = Vector2.ClampMagnitude(delta * 2.4f, chaseSpeed);
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, targetVel, Time.fixedDeltaTime * 5f);
        }
        else
        {
            if ((patrolDir > 0 && transform.position.x >= maxPatrolX) ||
                (patrolDir < 0 && transform.position.x <= minPatrolX))
            {
                patrolDir = -patrolDir;
            }

            float targetY = spawnOrigin.y + Mathf.Sin(Time.time * 2.2f + spawnOrigin.x) * 1.25f;
            float velY = (targetY - transform.position.y) * 4f;
            rb.linearVelocity = new Vector2(patrolDir * patrolSpeed, velY);
        }
    }

    private void TryStartAttack()
    {
        if (playerTransform == null) return;
        float dist = Vector2.Distance(transform.position, playerTransform.position);

        if (IsBossUnit)
        {
            if (dist <= rangedRange + 6f)
            {
                StartCoroutine(ExecuteBossAttackRoutine());
            }
            return;
        }

        if (archetype == EnemyArchetype.AerialDrone)
        {
            if (dist <= rangedRange + 4f)
            {
                StartCoroutine(ExecuteRangedBurstRoutine(2, 0.18f));
            }
            return;
        }

        // CiberSecTrooper
        if (dist <= meleeRange)
        {
            StartCoroutine(ExecuteMeleeLungeRoutine());
        }
        else if (dist <= rangedRange)
        {
            StartCoroutine(ExecuteRangedBurstRoutine(1, 0f));
        }
    }

    private IEnumerator ExecuteMeleeLungeRoutine()
    {
        isPerformingAttack = true;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (playerTransform != null)
        {
            patrolDir = playerTransform.position.x >= transform.position.x ? 1 : -1;
        }

        // Telegrafía naranja-roja para permitir salto o Evasión Térmica
        ShowTelegraphWarning("!");
        float telegraphTime = 0.34f;
        float t = 0f;
        while (t < telegraphTime)
        {
            t += Time.deltaTime;
            spriteRenderer.color = Color.Lerp(baseSpriteColor, new Color(1f, 0.25f, 0.2f, 1f), Mathf.PingPong(t * 14f, 1f));
            yield return null;
        }
        spriteRenderer.color = baseSpriteColor;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.MeleeSlash, 0.65f, 0.1f);
        rb.linearVelocity = new Vector2(patrolDir * (chaseSpeed * 1.95f), 2.5f);

        Vector3 strikeCenter = transform.position + new Vector3(patrolDir * 2.8f, 0.4f, 0f);
        ScreenFeedback2D.SpawnSparkBurst(strikeCenter, alertLightColor, 7, 10f);

        yield return new WaitForSeconds(0.12f);

        if (!isDead && playerStats != null)
        {
            float hitDist = Vector2.Distance(transform.position + new Vector3(patrolDir * 2.4f, 0f, 0f), playerStats.transform.position);
            if (hitDist <= 4.6f)
            {
                playerStats.ApplyDamageFromSource(meleeDamage, transform.position);
            }
        }

        yield return new WaitForSeconds(0.22f);
        nextAttackTime = Time.time + attackCooldown;
        isPerformingAttack = false;
    }

    private IEnumerator ExecuteRangedBurstRoutine(int shotCount, float interval)
    {
        isPerformingAttack = true;

        if (playerTransform != null)
        {
            patrolDir = playerTransform.position.x >= transform.position.x ? 1 : -1;
        }

        ShowTelegraphWarning("!");
        yield return new WaitForSeconds(0.30f);

        for (int i = 0; i < shotCount; i++)
        {
            if (isDead) break;
            if (playerTransform != null)
            {
                Vector2 aimDir = (playerTransform.position - transform.position).normalized;
                if (aimDir.sqrMagnitude < 0.01f) aimDir = new Vector2(patrolDir, 0f);
                SpawnEnemyProjectile(transform.position + new Vector3(patrolDir * 2.1f, 0.7f, 0f), aimDir, projectileSpeed, projectileDamage);
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.62f, 0.12f);
            }

            if (i < shotCount - 1 && interval > 0f)
            {
                yield return new WaitForSeconds(interval);
            }
        }

        yield return new WaitForSeconds(0.18f);
        nextAttackTime = Time.time + attackCooldown;
        isPerformingAttack = false;
    }

    private IEnumerator ExecuteBossAttackRoutine()
    {
        isPerformingAttack = true;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (playerTransform != null)
        {
            patrolDir = playerTransform.position.x >= transform.position.x ? 1 : -1;
        }

        int move = bossAttackCycle % 3;
        bossAttackCycle++;

        if (move == 0)
        {
            // Ataque 1: Carga Pesada de Ariete
            ShowTelegraphWarning("¡¡CARGA!!");
            yield return new WaitForSeconds(bossEnraged ? 0.36f : 0.48f);

            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.HeavyFinisher, 0.9f, 0.05f);
            float chargeDuration = 0.46f;
            float elapsed = 0f;
            float speed = bossEnraged ? 27f : 22f;

            while (elapsed < chargeDuration && !isDead)
            {
                elapsed += Time.deltaTime;
                rb.linearVelocity = new Vector2(patrolDir * speed, rb.linearVelocity.y);
                if (HasWallAhead(patrolDir)) break;
                yield return null;
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            ScreenFeedback2D.Shake(0.35f);
        }
        else if (move == 1)
        {
            // Ataque 2: Abanico de Plasma Térmico
            ShowTelegraphWarning("¡DESCARGA!");
            yield return new WaitForSeconds(bossEnraged ? 0.32f : 0.44f);

            int count = bossEnraged ? 5 : 3;
            Vector2 baseDir = playerTransform != null
                ? ((Vector2)(playerTransform.position - transform.position)).normalized
                : new Vector2(patrolDir, 0f);
            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;

            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.92f, 0.04f);
            for (int i = 0; i < count; i++)
            {
                float spread = (i - (count - 1) * 0.5f) * 14f;
                float rad = (baseAngle + spread) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                SpawnEnemyProjectile(transform.position + new Vector3(patrolDir * 2.5f, 1.0f, 0f), dir, projectileSpeed * 1.08f, projectileDamage);
            }
        }
        else
        {
            // Ataque 3: Salto Sísmico con Ondas de Choque
            ShowTelegraphWarning("¡IMPACTO!");
            yield return new WaitForSeconds(0.32f);

            rb.linearVelocity = new Vector2(patrolDir * 8f, 22f);
            yield return new WaitForSeconds(0.45f);
            rb.linearVelocity = new Vector2(0f, -34f);
            yield return new WaitForSeconds(0.28f);

            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.HeavyFinisher, 1f, 0.03f);
            ScreenFeedback2D.Shake(0.62f);
            Vector3 floorOrigin = transform.position + Vector3.down * 3.8f;
            ScreenFeedback2D.SpawnSparkBurst(floorOrigin, alertLightColor, 18, 17f);

            SpawnEnemyProjectile(floorOrigin, Vector2.left, projectileSpeed * 0.95f, projectileDamage);
            SpawnEnemyProjectile(floorOrigin, Vector2.right, projectileSpeed * 0.95f, projectileDamage);
        }

        yield return new WaitForSeconds(bossEnraged ? 0.32f : 0.48f);
        nextAttackTime = Time.time + attackCooldown;
        isPerformingAttack = false;
    }

    private void SpawnEnemyProjectile(Vector3 spawnPos, Vector2 direction, float speed, float damage)
    {
        GameObject proj = new GameObject("CiberSecPlasmaOrb");
        proj.transform.position = spawnPos;
        proj.transform.localScale = Vector3.one * (IsBossUnit ? 1.15f : 0.85f);

        SpriteRenderer sr = proj.AddComponent<SpriteRenderer>();
        sr.sprite = orbSprite;
        sr.sortingOrder = 18;
        sr.color = new Color(1f, 0.18f, 0.22f, 1f);

        EnemyProjectileMover mover = proj.AddComponent<EnemyProjectileMover>();
        mover.Initialize(direction.normalized, speed, damage, groundLayer);
    }

    private bool HasGroundAhead(int dir)
    {
        float halfHeight = mainCollider != null ? mainCollider.bounds.extents.y : 4.5f;
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * 2.2f, -halfHeight + 0.6f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 2.6f, groundLayer);
        return hit.collider != null;
    }

    private bool HasWallAhead(int dir)
    {
        float halfWidth = mainCollider != null ? mainCollider.bounds.extents.x : 2.0f;
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * (halfWidth + 0.15f), 0.4f);
        RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(dir, 0f), 0.9f, groundLayer);
        return hit.collider != null;
    }

    private void AnimateProceduralBody()
    {
        spriteRenderer.flipX = patrolDir < 0;

        float speedAbs = Mathf.Abs(rb.linearVelocity.x);
        float bob = speedAbs > 0.4f
            ? Mathf.Abs(Mathf.Sin(Time.time * 13f)) * 0.045f
            : Mathf.Sin(Time.time * 3.4f) * 0.025f;

        float tilt = archetype == EnemyArchetype.AerialDrone
            ? -rb.linearVelocity.x * 1.4f
            : -Mathf.Clamp(rb.linearVelocity.x, -10f, 10f) * 0.45f;

        transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + bob), baseScale.z);
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, tilt), Time.deltaTime * 12f);
    }

    private void UpdateVisorOrientation()
    {
        if (visorLight == null) return;

        float offsetX = patrolDir * 1.2f;
        float offsetY = archetype == EnemyArchetype.AerialDrone ? -0.1f : 1.8f;
        visorLight.transform.localPosition = new Vector3(offsetX, offsetY, 0f);
        // En URP 2D Point/Spot Light, el ángulo 0 apunta hacia arriba (eje Y local positivo).
        float targetZAngle = patrolDir > 0 ? -95f : 95f;
        visorLight.transform.localRotation = Quaternion.Euler(0f, 0f, targetZAngle);
    }

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = Color.white * 1.5f;
        yield return new WaitForSeconds(0.08f);
        if (spriteRenderer != null)
        {
            spriteRenderer.color = baseSpriteColor;
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyDestroyed, IsBossUnit ? 1f : 0.85f, 0.06f);
        ScreenFeedback2D.Shake(IsBossUnit ? 0.78f : 0.32f);
        PixelArtSpriteFactory2D.SpawnPixelExplosion(transform.position, IsBossUnit ? 3.2f : 1.85f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.42f, 0.1f, 1f), IsBossUnit ? 32 : 16, IsBossUnit ? 22f : 15f);

        if (IsBossUnit && ThermalHUD2D.Instance != null)
        {
            ThermalHUD2D.Instance.ClearActiveBoss(this);
        }

        int scrapDrops = IsBossUnit ? 8 : 2;
        for (int i = 0; i < scrapDrops; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(0.4f, 2.2f), 0f);
            ThermalPickup2D.SpawnRuntimePickup(transform.position + offset, ThermalPickup2D.PickupKind.ScrapGear, 1f);
        }

        if (dropHealCellOnDeath && Random.value <= dropChance)
        {
            ThermalPickup2D.SpawnRuntimePickup(transform.position + Vector3.up * 0.8f, ThermalPickup2D.PickupKind.CoolantHeal);
        }

        onEnemyDefeated?.Invoke();
        Destroy(gameObject);
    }

    private void LocatePlayer()
    {
        PlayerMovement2D pm = FindFirstObjectByType<PlayerMovement2D>();
        if (pm != null)
        {
            playerTransform = pm.transform;
            playerStats = pm.GetComponent<PlayerStats2D>();
        }
    }

    private static bool IsNarrativePaused()
    {
        return (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
               (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen);
    }

    private void BuildFloatingHealthBar()
    {
        GameObject root = new GameObject("EnemyHPBar");
        root.transform.SetParent(transform, false);
        float topY = archetype == EnemyArchetype.AerialDrone ? 2.4f : 5.6f;
        root.transform.localPosition = new Vector3(0f, topY, 0f);
        healthBarRoot = root.transform;

        GameObject bg = new GameObject("Bg");
        bg.transform.SetParent(healthBarRoot, false);
        bg.transform.localScale = new Vector3(3.4f, 0.34f, 1f);
        SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = unitPixelSprite;
        bgSr.color = new Color(0.06f, 0.07f, 0.09f, 0.88f);
        bgSr.sortingOrder = 30;

        GameObject fillPivot = new GameObject("FillPivot");
        fillPivot.transform.SetParent(healthBarRoot, false);
        fillPivot.transform.localPosition = new Vector3(-1.65f, 0f, 0f);
        healthBarFill = fillPivot.transform;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(healthBarFill, false);
        fill.transform.localPosition = new Vector3(1.65f, 0f, 0f);
        fill.transform.localScale = new Vector3(3.3f, 0.24f, 1f);
        SpriteRenderer fillSr = fill.AddComponent<SpriteRenderer>();
        fillSr.sprite = unitPixelSprite;
        fillSr.color = new Color(1f, 0.22f, 0.16f, 1f);
        fillSr.sortingOrder = 31;

        healthBarRoot.gameObject.SetActive(false);
    }

    private void UpdateFloatingHealthBar()
    {
        if (healthBarRoot == null || healthBarFill == null) return;
        healthBarRoot.gameObject.SetActive(CurrentHealth < maxHealth && CurrentHealth > 0f);
        float ratio = Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
        healthBarFill.localScale = new Vector3(ratio, 1f, 1f);
    }

    private void BuildAlertIndicator()
    {
        GameObject alertObj = new GameObject("AlertGlyph");
        alertObj.transform.SetParent(transform, false);
        float topY = archetype == EnemyArchetype.AerialDrone ? 3.1f : 6.4f;
        alertObj.transform.localPosition = new Vector3(0f, topY, 0f);

        alertGlyph = alertObj.AddComponent<TextMesh>();
        alertGlyph.text = "!";
        alertGlyph.fontSize = 48;
        alertGlyph.characterSize = 0.16f;
        alertGlyph.fontStyle = FontStyle.Bold;
        alertGlyph.anchor = TextAnchor.MiddleCenter;
        alertGlyph.color = alertLightColor;

        MeshRenderer mr = alertObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 40;

        alertObj.SetActive(false);
    }

    private void ShowTelegraphWarning(string symbol)
    {
        if (alertGlyph == null) return;
        StopCoroutine(nameof(HideGlyphDelayedRoutine));
        alertGlyph.text = symbol;
        alertGlyph.gameObject.SetActive(true);
        StartCoroutine(nameof(HideGlyphDelayedRoutine));
    }

    private IEnumerator ShowAlertGlyphRoutine()
    {
        ShowTelegraphWarning("!");
        yield return null;
    }

    private IEnumerator HideGlyphDelayedRoutine()
    {
        yield return new WaitForSeconds(0.55f);
        if (alertGlyph != null) alertGlyph.gameObject.SetActive(false);
    }

    private void BuildVisorSpotLight()
    {
        GameObject lightObj = new GameObject("VisorSpotLight2D");
        lightObj.transform.SetParent(transform, false);

        visorLight = lightObj.AddComponent<Light2D>();
        visorLight.lightType = Light2D.LightType.Point;
        visorLight.pointLightInnerAngle = 22f;
        visorLight.pointLightOuterAngle = 62f;
        visorLight.pointLightInnerRadius = 1.5f;
        visorLight.pointLightOuterRadius = IsBossUnit ? 20f : 14.5f;
        visorLight.intensity = 1.35f;
        visorLight.color = patrolLightColor;
    }

    private void BuildSharedSprites()
    {
        Texture2D px = new Texture2D(2, 2);
        px.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        px.Apply();
        unitPixelSprite = Sprite.Create(px, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);

        const int s = 24;
        Texture2D orbTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        Vector2 c = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c) / (s * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                float core = d < 0.42f ? 1f : 0.4f;
                orbTex.SetPixel(x, y, new Color(1f, core, core, a * a));
            }
        }
        orbTex.Apply();
        orbSprite = Sprite.Create(orbTex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 24f);
    }

    public static Sprite BuildProceduralDroneSprite()
    {
        const int w = 64;
        const int h = 48;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        Color chassis = new Color(0.16f, 0.19f, 0.24f, 1f);
        Color armor = new Color(0.28f, 0.32f, 0.38f, 1f);
        Color eye = new Color(1f, 0.22f, 0.18f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x - w * 0.5f) / (w * 0.44f);
                float ny = (y - h * 0.5f) / (h * 0.36f);
                float dist = nx * nx + ny * ny;

                if (dist <= 1f)
                {
                    Color col = ny > 0.15f ? armor : chassis;
                    if (nx > 0.25f && nx < 0.78f && Mathf.Abs(ny) < 0.22f)
                    {
                        col = eye;
                    }
                    tex.SetPixel(x, y, col);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
    }

    public static Sprite BuildProceduralEnforcerSprite(bool bossVariant)
    {
        const int w = 64;
        const int h = 96;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        Color dark = new Color(0.13f, 0.15f, 0.19f, 1f);
        Color plate = bossVariant ? new Color(0.32f, 0.16f, 0.18f, 1f) : new Color(0.24f, 0.28f, 0.35f, 1f);
        Color visor = new Color(1f, 0.2f, 0.16f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool inTorso = x >= 16 && x <= 48 && y >= 28 && y <= 72;
                bool inHead = x >= 22 && x <= 42 && y >= 73 && y <= 90;
                bool inLeftLeg = x >= 18 && x <= 28 && y >= 4 && y < 28;
                bool inRightLeg = x >= 36 && x <= 46 && y >= 4 && y < 28;

                if (inHead)
                {
                    bool isVisor = x >= 28 && x <= 41 && y >= 79 && y <= 84;
                    tex.SetPixel(x, y, isVisor ? visor : plate);
                }
                else if (inTorso)
                {
                    bool core = Mathf.Abs(x - 32) <= 5 && Mathf.Abs(y - 54) <= 5;
                    tex.SetPixel(x, y, core ? visor : ((y % 10 < 2) ? dark : plate));
                }
                else if (inLeftLeg || inRightLeg)
                {
                    tex.SetPixel(x, y, dark);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 10f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? spawnOrigin : transform.position;
        Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.7f);
        Gizmos.DrawLine(origin + Vector3.left * patrolDistanceLeft, origin + Vector3.right * patrolDistanceRight);
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}

public class EnemyProjectileMover : MonoBehaviour
{
    public bool IsDeflected { get; private set; }

    private Vector2 moveDir;
    private float moveSpeed;
    private float hitDamage;
    private LayerMask obstacleMask;
    private float lifeRemaining = 2.6f;

    public void Initialize(Vector2 direction, float speed, float damage, LayerMask groundMask)
    {
        moveDir = direction;
        moveSpeed = speed;
        hitDamage = damage;
        obstacleMask = groundMask;
    }

    public bool TryDeflect(Vector3 playerPos, float fallbackFacingDir)
    {
        if (IsDeflected) return false;
        IsDeflected = true;

        // Buscar al enemigo activo más cercano para devolverle el disparo con precisión cinematográfica
        EnemyPatrol2D[] enemies = FindObjectsByType<EnemyPatrol2D>(FindObjectsSortMode.None);
        EnemyPatrol2D bestTarget = null;
        float bestDist = 30f;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyPatrol2D e = enemies[i];
            if (e == null || e.IsDead || !e.gameObject.activeInHierarchy) continue;
            float d = Vector2.Distance(transform.position, e.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                bestTarget = e;
            }
        }

        if (bestTarget != null)
        {
            moveDir = ((Vector2)(bestTarget.transform.position - transform.position)).normalized;
        }
        else
        {
            moveDir = moveDir.sqrMagnitude > 0.01f ? -moveDir : new Vector2(fallbackFacingDir, 0f);
        }

        moveSpeed *= 1.8f;
        hitDamage *= 2.4f;
        lifeRemaining = 2.6f;
        transform.localScale *= 1.32f;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = new Color(0.24f, 0.96f, 1f, 1f);
        }

        return true;
    }

    private void Update()
    {
        if ((CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen))
        {
            return;
        }

        transform.position += (Vector3)(moveDir * (moveSpeed * Time.deltaTime));
        transform.Rotate(0f, 0f, 360f * Time.deltaTime);

        lifeRemaining -= Time.deltaTime;
        if (lifeRemaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, IsDeflected ? 0.85f : 0.55f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null) continue;

            if (IsDeflected)
            {
                EnemyPatrol2D enemy = col.GetComponentInParent<EnemyPatrol2D>();
                if (enemy != null)
                {
                    bool killed = enemy.ApplyPlayerAttack(hitDamage, transform.position, heavyImpact: true);
                    if (PlayerStats2D.Instance != null)
                    {
                        PlayerStats2D.Instance.RegisterCombatHit(hitDamage, isMelee: false, killedTarget: killed);
                    }
                    Destroy(gameObject);
                    return;
                }

                IThermalReactiveTarget2D reactive = col.GetComponentInParent<IThermalReactiveTarget2D>();
                if (reactive != null)
                {
                    reactive.OnThermalWeaponHit(hitDamage, transform.position, isMelee: false);
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                PlayerStats2D stats = col.GetComponentInParent<PlayerStats2D>();
                if (stats != null)
                {
                    stats.ApplyDamageFromSource(hitDamage, transform.position);
                    Destroy(gameObject);
                    return;
                }
            }

            if (!col.isTrigger && ((1 << col.gameObject.layer) & obstacleMask.value) != 0)
            {
                ScreenFeedback2D.SpawnSparkBurst(
                    transform.position,
                    IsDeflected ? new Color(0.24f, 0.96f, 1f, 1f) : new Color(1f, 0.22f, 0.18f, 1f),
                    5,
                    8f);
                Destroy(gameObject);
                return;
            }
        }
    }
}
