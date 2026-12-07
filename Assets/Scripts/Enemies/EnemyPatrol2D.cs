using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(SpriteRenderer))]
public class EnemyPatrol2D : MonoBehaviour
{
    [Header("Estadísticas CIBER-SEC")]
    [SerializeField] private float maxHealth = 90f;
    [SerializeField] private float patrolSpeed = 2.4f;
    [SerializeField] private float chaseSpeed = 4.2f;
    [SerializeField] private float patrolDistance = 4.5f;
    [SerializeField] private bool spriteFacesRight = false;

    [Header("Diálogo Táctico Pre-Combate")]
    [SerializeField] private bool speakBeforeFight = true;
    [SerializeField] private string unitTitle = "Unidad CIBER-SEC // Patrulla 04";
    [TextArea(2, 3)]
    [SerializeField]
    private string[] alertDialogueLines = new string[]
    {
        "¡Alto ahí! Acceso restringido al sector de Calderas por orden de CIBER-SEC.",
        "Firma térmica no autorizada detectada. Iniciando protocolo de neutralización."
    };

    [Header("Combate a Distancia (Disparo + Láser)")]
    [SerializeField] private float detectionRange = 11.5f;
    [SerializeField] private float preferredShootRange = 6.8f;
    [SerializeField] private float shootCooldown = 1.9f;
    [SerializeField] private float projectileSpeed = 13f;
    [SerializeField] private float projectileDamage = 12f;

    [Header("Combate Cuerpo a Cuerpo (1 vs 1)")]
    [SerializeField] private float meleeRange = 2.3f;
    [SerializeField] private float meleeCooldown = 1.4f;
    [SerializeField] private float meleeDamage = 16f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Transform playerTransform;
    private Vector2 spawnPosition;
    private Vector3 baseScale;
    private float currentHealth;
    private int patrolDirection = -1;
    private float facingSign = -1f;

    private float shootTimer;
    private float meleeTimer;
    private float stunTimer;
    private int consecutiveHitsTaken;
    private bool hasSpoken;
    private bool isBusyAttacking;
    private bool isAiming;
    private bool isRecoilActive;
    private bool isLunging;
    private bool isDead;

    private GameObject healthBarRoot;
    private Transform healthBarFill;
    private LineRenderer aimLaser;
    private Color originalColor;

    private static Sprite cachedWhiteSprite;

    private static Sprite GetWhiteSprite()
    {
        if (cachedWhiteSprite == null)
        {
            cachedWhiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        return cachedWhiteSprite;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb.freezeRotation = true;
        spawnPosition = transform.position;
        baseScale = transform.localScale;
        currentHealth = maxHealth;
        originalColor = spriteRenderer.color;

        CreateProceduralHealthBar();
        CreateAimLaser();
    }

    private void Start()
    {
        FindPlayerTarget();
    }

    private void FindPlayerTarget()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null)
        {
            PlayerCombat2D combat = FindFirstObjectByType<PlayerCombat2D>();
            if (combat != null) playerObj = combat.gameObject;
        }
        if (playerObj == null)
        {
            playerObj = GameObject.Find("Player");
        }

        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void Update()
    {
        if (isDead) return;

        if (playerTransform == null)
        {
            FindPlayerTarget();
        }

        if (shootTimer > 0f) shootTimer -= Time.deltaTime;
        if (meleeTimer > 0f) meleeTimer -= Time.deltaTime;
        if (stunTimer > 0f) stunTimer -= Time.deltaTime;

        UpdateProceduralAnimation();
        UpdateHealthBarPosition();
    }

    private void FixedUpdate()
    {
        if (isDead || stunTimer > 0f || isBusyAttacking) return;

        if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (playerTransform != null)
        {
            Vector2 delta = playerTransform.position - transform.position;
            float dist = delta.magnitude;
            float dirX = Mathf.Sign(delta.x);

            if (dist <= detectionRange && Mathf.Abs(delta.y) <= 4.5f)
            {
                FaceDirection(dirX);

                if (speakBeforeFight && !hasSpoken && DialogueManagerZZZ.Instance != null)
                {
                    hasSpoken = true;
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    shootTimer = 0.5f;
                    DialogueManagerZZZ.Instance.StartDialogue(unitTitle, spriteRenderer.sprite, alertDialogueLines);
                    return;
                }

                if (dist <= meleeRange)
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    if (meleeTimer <= 0f)
                    {
                        StartCoroutine(MeleeComboRoutine(dirX));
                    }
                    return;
                }

                if (dist > preferredShootRange)
                {
                    rb.linearVelocity = new Vector2(dirX * chaseSpeed, rb.linearVelocity.y);
                }
                else
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    if (shootTimer <= 0f)
                    {
                        StartCoroutine(ShootRoutine(dirX));
                    }
                }
                return;
            }
        }

        float offsetFromSpawn = transform.position.x - spawnPosition.x;
        if (offsetFromSpawn >= patrolDistance) patrolDirection = -1;
        else if (offsetFromSpawn <= -patrolDistance) patrolDirection = 1;

        FaceDirection(patrolDirection);
        rb.linearVelocity = new Vector2(patrolDirection * patrolSpeed, rb.linearVelocity.y);
    }

    private void UpdateProceduralAnimation()
    {
        float speedX = Mathf.Abs(rb.linearVelocity.x);

        if (isRecoilActive)
        {
            transform.localScale = new Vector3(baseScale.x * 0.90f, baseScale.y * 1.08f, baseScale.z);
            transform.rotation = Quaternion.Euler(0f, 0f, facingSign * 11f);
            return;
        }

        if (isAiming)
        {
            transform.localScale = new Vector3(baseScale.x * 1.04f, baseScale.y * 0.96f, baseScale.z);
            transform.rotation = Quaternion.Euler(0f, 0f, -facingSign * 3.5f);
            return;
        }

        if (isLunging)
        {
            transform.localScale = new Vector3(baseScale.x * 1.15f, baseScale.y * 0.89f, baseScale.z);
            transform.rotation = Quaternion.Euler(0f, 0f, -facingSign * 9.5f);
            return;
        }

        if (speedX > 0.2f)
        {
            bool isChasing = speedX > patrolSpeed + 0.3f;
            float stepFreq = isChasing ? 15f : 9f;
            float bounce = Mathf.Abs(Mathf.Sin(Time.time * stepFreq)) * (isChasing ? 0.06f : 0.035f);
            float leanAngle = isChasing ? -facingSign * 6.5f : -facingSign * 3f;

            transform.localScale = new Vector3(
                baseScale.x * (1f + bounce * 0.4f),
                baseScale.y * (1f - bounce),
                baseScale.z
            );
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0f, 0f, leanAngle), Time.deltaTime * 12f);
        }
        else
        {
            float breathe = Mathf.Sin(Time.time * 3.4f) * 0.03f;
            transform.localScale = new Vector3(
                baseScale.x * (1f - breathe * 0.35f),
                baseScale.y * (1f + breathe),
                baseScale.z
            );
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.identity, Time.deltaTime * 10f);
        }
    }

    private void FaceDirection(float dirX)
    {
        if (Mathf.Approximately(dirX, 0f)) return;
        facingSign = Mathf.Sign(dirX);
        bool movingRight = dirX > 0f;
        spriteRenderer.flipX = spriteFacesRight ? !movingRight : movingRight;
    }

    private IEnumerator ShootRoutine(float dirX)
    {
        isBusyAttacking = true;
        isAiming = true;
        shootTimer = shootCooldown;

        Vector3 muzzleOffset = new Vector3(dirX * 0.95f, 0.22f, 0f);
        aimLaser.enabled = true;

        float aimDuration = 0.30f;
        float elapsed = 0f;
        while (elapsed < aimDuration)
        {
            if (isDead)
            {
                aimLaser.enabled = false;
                yield break;
            }

            elapsed += Time.deltaTime;
            Vector3 muzzleWorld = transform.position + muzzleOffset;
            Vector3 targetEnd = muzzleWorld + new Vector3(dirX * 11f, 0f, 0f);

            aimLaser.SetPosition(0, muzzleWorld);
            aimLaser.SetPosition(1, targetEnd);

            bool flashBright = (elapsed / aimDuration) > 0.7f;
            aimLaser.startColor = flashBright ? new Color(1f, 0.35f, 0.1f, 0.95f) : new Color(0.15f, 0.9f, 1f, 0.65f);
            aimLaser.endColor = new Color(0.15f, 0.9f, 1f, 0f);
            spriteRenderer.color = flashBright ? new Color(0.55f, 0.95f, 1f, 1f) : originalColor;

            yield return null;
        }

        aimLaser.enabled = false;
        isAiming = false;

        if (!isDead)
        {
            spriteRenderer.color = originalColor;
            isRecoilActive = true;
            rb.linearVelocity = new Vector2(-dirX * 3.8f, rb.linearVelocity.y);

            Vector3 muzzlePos = transform.position + muzzleOffset;
            SpawnMuzzleFlash(muzzlePos);
            SpawnEnergyBolt(muzzlePos, dirX);

            yield return new WaitForSeconds(0.14f);
            isRecoilActive = false;
        }

        yield return new WaitForSeconds(0.12f);
        isBusyAttacking = false;
    }

    private void SpawnMuzzleFlash(Vector3 pos)
    {
        GameObject flash = new GameObject("CiberSec_MuzzleFlash");
        flash.transform.position = pos;
        flash.transform.localScale = new Vector3(0.95f, 0.65f, 1f);

        SpriteRenderer sr = flash.AddComponent<SpriteRenderer>();
        sr.sprite = GetWhiteSprite();
        sr.color = new Color(0.75f, 0.98f, 1f, 1f);
        sr.material = new Material(Shader.Find("Sprites/Default"));
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 4;

        Destroy(flash, 0.07f);
    }

    private void SpawnEnergyBolt(Vector3 muzzlePos, float dirX)
    {
        GameObject bolt = new GameObject("CiberSec_Bolt");
        bolt.transform.position = muzzlePos;
        bolt.transform.localScale = new Vector3(1.1f, 0.24f, 1f);

        SpriteRenderer sr = bolt.AddComponent<SpriteRenderer>();
        sr.sprite = GetWhiteSprite();
        sr.color = new Color(0.15f, 0.92f, 1f, 1f);
        sr.material = new Material(Shader.Find("Sprites/Default"));
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 3;

        GameObject core = new GameObject("Core");
        core.transform.SetParent(bolt.transform, false);
        core.transform.localScale = new Vector3(0.75f, 0.45f, 1f);
        SpriteRenderer coreSr = core.AddComponent<SpriteRenderer>();
        coreSr.sprite = GetWhiteSprite();
        coreSr.color = Color.white;
        coreSr.material = sr.material;
        coreSr.sortingLayerID = spriteRenderer.sortingLayerID;
        coreSr.sortingOrder = spriteRenderer.sortingOrder + 4;

        Rigidbody2D boltRb = bolt.AddComponent<Rigidbody2D>();
        boltRb.gravityScale = 0f;
        boltRb.linearVelocity = new Vector2(dirX * projectileSpeed, 0f);

        BoxCollider2D col = bolt.AddComponent<BoxCollider2D>();
        col.isTrigger = true;

        EnemyProjectile2D proj = bolt.AddComponent<EnemyProjectile2D>();
        proj.Setup(projectileDamage, 2.8f, spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder + 3);
    }

    private IEnumerator MeleeComboRoutine(float dirX)
    {
        isBusyAttacking = true;
        meleeTimer = meleeCooldown;

        spriteRenderer.color = new Color(1f, 0.55f, 0.15f, 1f);
        yield return new WaitForSeconds(0.2f);
        if (isDead) yield break;

        spriteRenderer.color = originalColor;
        isLunging = true;
        ExecuteMeleeStrike(dirX, meleeDamage, 6f);
        yield return new WaitForSeconds(0.14f);
        isLunging = false;

        yield return new WaitForSeconds(0.14f);
        if (isDead) yield break;

        if (playerTransform != null && Vector2.Distance(transform.position, playerTransform.position) <= meleeRange + 0.6f)
        {
            float updatedDir = Mathf.Sign(playerTransform.position.x - transform.position.x);
            FaceDirection(updatedDir);
            isLunging = true;
            ExecuteMeleeStrike(updatedDir, meleeDamage * 0.85f, 8.5f);
            yield return new WaitForSeconds(0.15f);
            isLunging = false;
        }

        isBusyAttacking = false;
    }

    private void ExecuteMeleeStrike(float dirX, float dmg, float knockbackForce)
    {
        rb.linearVelocity = new Vector2(dirX * 6.5f, rb.linearVelocity.y);
        Vector2 hitCenter = (Vector2)transform.position + new Vector2(dirX * 1.2f, 0.1f);

        StartCoroutine(SpawnMeleeArcVisual(hitCenter, dirX));

        Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, 1.15f);
        foreach (Collider2D hit in hits)
        {
            if (hit.CompareTag("Player") || hit.GetComponent<PlayerCombat2D>() != null)
            {
                hit.SendMessage("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
                Rigidbody2D playerRb = hit.GetComponent<Rigidbody2D>();
                if (playerRb != null)
                {
                    playerRb.linearVelocity = new Vector2(dirX * knockbackForce, 4.2f);
                }
                break;
            }
        }
    }

    private IEnumerator SpawnMeleeArcVisual(Vector2 pos, float dirX)
    {
        GameObject slash = new GameObject("CiberSec_Slash");
        slash.transform.position = pos;
        slash.transform.rotation = Quaternion.Euler(0f, 0f, dirX > 0 ? -25f : 205f);
        slash.transform.localScale = new Vector3(1.5f, 0.35f, 1f);

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sprite = GetWhiteSprite();
        sr.color = new Color(0.2f, 0.9f, 1f, 0.95f);
        sr.material = new Material(Shader.Find("Sprites/Default"));
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 3;

        float t = 0f;
        while (t < 0.14f)
        {
            t += Time.deltaTime;
            sr.color = new Color(0.2f, 0.9f, 1f, 1f - (t / 0.14f));
            yield return null;
        }
        Destroy(slash);
    }

    public void TakeDamage(float amount)
    {
        if (isDead) return;

        hasSpoken = true;
        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        consecutiveHitsTaken++;
        stunTimer = 0.14f;
        isLunging = false;
        isAiming = false;
        isRecoilActive = false;
        if (aimLaser != null) aimLaser.enabled = false;

        if (healthBarRoot != null)
        {
            healthBarRoot.SetActive(true);
            healthBarFill.localScale = new Vector3(currentHealth / maxHealth, 1f, 1f);
        }

        float awayDir = playerTransform != null ? Mathf.Sign(transform.position.x - playerTransform.position.x) : -facingSign;

        if (currentHealth <= 0f)
        {
            StartCoroutine(DieRoutine(awayDir));
            return;
        }

        if (consecutiveHitsTaken >= 3)
        {
            consecutiveHitsTaken = 0;
            isBusyAttacking = false;
            shootTimer = 0.35f;
            rb.linearVelocity = new Vector2(awayDir * 8.5f, 5.2f);
        }
        else
        {
            rb.linearVelocity = new Vector2(awayDir * 4.5f, 2.2f);
        }

        StopCoroutine(nameof(HitFlashRoutine));
        StartCoroutine(nameof(HitFlashRoutine));
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    private IEnumerator HitFlashRoutine()
    {
        spriteRenderer.color = new Color(1f, 0.25f, 0.25f, 1f);
        yield return new WaitForSeconds(0.1f);
        if (!isDead) spriteRenderer.color = originalColor;
    }

    private IEnumerator DieRoutine(float knockDir)
    {
        isDead = true;
        isBusyAttacking = false;
        if (aimLaser != null) aimLaser.enabled = false;
        if (healthBarRoot != null) healthBarRoot.SetActive(false);

        GetComponent<Collider2D>().enabled = false;
        rb.gravityScale = 1.5f;
        rb.linearVelocity = new Vector2(knockDir * 5.5f, 4.2f);

        float overloadTime = 0.24f;
        float t = 0f;

        while (t < overloadTime)
        {
            t += Time.deltaTime;
            bool strobe = Mathf.FloorToInt(t * 45f) % 2 == 0;
            spriteRenderer.color = strobe ? Color.white : new Color(1f, 0.42f, 0.08f, 1f);
            transform.rotation = Quaternion.Euler(0f, 0f, knockDir * Mathf.Lerp(0f, -22f, t / overloadTime));
            transform.position += new Vector3(Random.Range(-0.06f, 0.06f), Random.Range(-0.04f, 0.04f), 0f);
            yield return null;
        }

        SpawnDisintegrationShards(transform.position);

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        float fadeTime = 0.18f;
        float ft = 0f;
        Vector3 startScale = transform.localScale;
        while (ft < fadeTime)
        {
            ft += Time.deltaTime;
            float p = ft / fadeTime;
            spriteRenderer.color = new Color(1f, 0.55f, 0.15f, 1f - p);
            transform.localScale = Vector3.Lerp(startScale, new Vector3(startScale.x * 1.35f, startScale.y * 0.15f, 1f), p);
            yield return null;
        }

        Destroy(gameObject);
    }

    private void SpawnDisintegrationShards(Vector3 origin)
    {
        Material shardMat = new Material(Shader.Find("Sprites/Default"));
        int shardCount = 16;

        for (int i = 0; i < shardCount; i++)
        {
            GameObject shard = new GameObject("ThermalShard");
            shard.transform.position = origin + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.6f, 0.7f), 0f);
            float size = Random.Range(0.14f, 0.32f);
            shard.transform.localScale = new Vector3(size, size, 1f);

            SpriteRenderer sr = shard.AddComponent<SpriteRenderer>();
            sr.sprite = GetWhiteSprite();
            sr.material = shardMat;
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder + 4;

            sr.color = (i % 3 == 0)
                ? new Color(0.2f, 0.92f, 1f, 1f)
                : new Color(1f, Random.Range(0.32f, 0.65f), 0.08f, 1f);

            EnemyShard2D shardBehaviour = shard.AddComponent<EnemyShard2D>();
            Vector2 velocity = new Vector2(Random.Range(-6.5f, 6.5f), Random.Range(2.5f, 8.5f));
            shardBehaviour.Launch(velocity, Random.Range(-420f, 420f), Random.Range(0.45f, 0.75f));
        }
    }

    private void CreateAimLaser()
    {
        GameObject laserObj = new GameObject("CiberSec_AimLaser");
        laserObj.transform.SetParent(transform);
        aimLaser = laserObj.AddComponent<LineRenderer>();
        aimLaser.positionCount = 2;
        aimLaser.startWidth = 0.055f;
        aimLaser.endWidth = 0.015f;
        aimLaser.material = new Material(Shader.Find("Sprites/Default"));
        aimLaser.sortingLayerID = spriteRenderer.sortingLayerID;
        aimLaser.sortingOrder = spriteRenderer.sortingOrder + 2;
        aimLaser.enabled = false;
    }

    private void CreateProceduralHealthBar()
    {
        Sprite barSprite = GetWhiteSprite();

        healthBarRoot = new GameObject("EnemyHPBar");
        healthBarRoot.transform.SetParent(transform);

        GameObject bgObj = new GameObject("BG");
        bgObj.transform.SetParent(healthBarRoot.transform, false);
        bgObj.transform.localPosition = new Vector3(-0.9f, 0f, 0f);
        bgObj.transform.localScale = new Vector3(1.8f, 0.18f, 1f);
        SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = barSprite;
        bgSr.color = new Color(0.08f, 0.09f, 0.11f, 0.9f);
        bgSr.sortingLayerID = spriteRenderer.sortingLayerID;
        bgSr.sortingOrder = spriteRenderer.sortingOrder + 5;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(healthBarRoot.transform, false);
        fillObj.transform.localPosition = new Vector3(-0.86f, 0f, 0f);
        fillObj.transform.localScale = new Vector3(1.72f, 0.11f, 1f);
        SpriteRenderer fillSr = fillObj.AddComponent<SpriteRenderer>();
        fillSr.sprite = barSprite;
        fillSr.color = new Color(1f, 0.32f, 0.12f, 1f);
        fillSr.sortingLayerID = spriteRenderer.sortingLayerID;
        fillSr.sortingOrder = spriteRenderer.sortingOrder + 6;

        healthBarFill = fillObj.transform;
        healthBarRoot.SetActive(false);
    }

    private void UpdateHealthBarPosition()
    {
        if (healthBarRoot != null && healthBarRoot.activeSelf)
        {
            float topY = spriteRenderer.bounds.max.y + 0.35f;
            healthBarRoot.transform.position = new Vector3(transform.position.x, topY, transform.position.z);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? (Vector3)spawnPosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origin + Vector3.left * patrolDistance, origin + Vector3.right * patrolDistance);

        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, preferredShootRange);

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, meleeRange);
    }
}

public class EnemyProjectile2D : MonoBehaviour
{
    private float damage;
    private int sortLayer;
    private int sortOrder;

    public void Setup(float dmg, float lifetime, int sortingLayerID, int sortingOrder)
    {
        damage = dmg;
        sortLayer = sortingLayerID;
        sortOrder = sortingOrder;
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") || other.GetComponent<PlayerCombat2D>() != null)
        {
            other.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            SpawnImpactSparks();
            Destroy(gameObject);
            return;
        }

        if (LayerMask.LayerToName(other.gameObject.layer) == "Ground")
        {
            SpawnImpactSparks();
            Destroy(gameObject);
        }
    }

    private void SpawnImpactSparks()
    {
        Sprite sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        Material mat = new Material(Shader.Find("Sprites/Default"));

        for (int i = 0; i < 6; i++)
        {
            GameObject spark = new GameObject("BoltSpark");
            spark.transform.position = transform.position;
            spark.transform.localScale = new Vector3(0.14f, 0.14f, 1f);
            SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.25f, 0.95f, 1f, 1f);
            sr.material = mat;
            sr.sortingLayerID = sortLayer;
            sr.sortingOrder = sortOrder + 1;

            EnemyShard2D mover = spark.AddComponent<EnemyShard2D>();
            mover.Launch(new Vector2(Random.Range(-5f, 5f), Random.Range(1f, 6f)), Random.Range(-300f, 300f), 0.25f);
        }
    }
}

public class EnemyShard2D : MonoBehaviour
{
    private Vector2 vel;
    private float spin;
    private float life;
    private float maxLife;
    private SpriteRenderer sr;
    private Color baseColor;

    public void Launch(Vector2 initialVelocity, float angularSpeed, float lifetime)
    {
        vel = initialVelocity;
        spin = angularSpeed;
        maxLife = lifetime;
        sr = GetComponent<SpriteRenderer>();
        baseColor = sr != null ? sr.color : Color.white;
    }

    private void Update()
    {
        life += Time.deltaTime;
        if (life >= maxLife)
        {
            Destroy(gameObject);
            return;
        }

        vel.y -= 18f * Time.deltaTime;
        transform.position += (Vector3)(vel * Time.deltaTime);
        transform.Rotate(0f, 0f, spin * Time.deltaTime);

        if (sr != null)
        {
            float alpha = 1f - (life / maxLife);
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
        }
    }
}