using UnityEngine;
using UnityEngine.InputSystem;

public class ThermalCombatEnhancer2D : MonoBehaviour
{
    [Header("Mejora No Invasiva de SFX y Parry para Vesper")]
    [SerializeField] private float parryArcOffset = 3.2f;
    [SerializeField] private float parryArcRadius = 3.8f;
    [SerializeField] private float deflectedLegacyBoltDamage = 35f;

    private SpriteRenderer spriteRenderer;
    private PlayerMovement2D playerMovement;
    private PlayerCombat2D playerCombat;
    private PlayerStats2D playerStats;
    private float nextParryCheckCooldown;
    private float nextShotSfxCooldown;
    private bool wasDashing;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        playerMovement = GetComponent<PlayerMovement2D>();
        playerCombat = GetComponent<PlayerCombat2D>();
        playerStats = GetComponent<PlayerStats2D>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;
        if (playerCombat != null && !playerCombat.enabled) return;
        if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) return;

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;

        if (kb != null && kb.spaceKey.wasPressedThisFrame)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Jump, 0.6f, 0.08f);
            CharacterVoiceSystem2D.PlayVesperJump();
        }

        if (playerMovement != null)
        {
            if (playerMovement.IsInvulnerable && !wasDashing)
            {
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Dash, 0.8f, 0.05f);
                CharacterVoiceSystem2D.PlayVesperDash();
            }
            wasDashing = playerMovement.IsInvulnerable;
        }

        bool meleePressed =
            (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
            (kb != null && kb.jKey.wasPressedThisFrame) ||
            (pad != null && pad.buttonWest.wasPressedThisFrame);

        bool rangedPressed =
            (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
            (kb != null && kb.lKey.wasPressedThisFrame) ||
            (pad != null && (pad.leftTrigger.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame));

        if (meleePressed && Time.time >= nextParryCheckCooldown)
        {
            nextParryCheckCooldown = Time.time + 0.30f;
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.MeleeSlash, 0.8f, 0.07f);
            CharacterVoiceSystem2D.PlayVesperAttack();

            float dir = (spriteRenderer != null && spriteRenderer.flipX) ? -1f : 1f;
            Vector3 arcCenter = transform.position + new Vector3(dir * parryArcOffset, 0.8f, 0f);
            if (DeflectEnemyProjectilesNear(arcCenter, parryArcRadius, dir, deflectedLegacyBoltDamage))
            {
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalDodge, 1f, 0.02f);
                CharacterVoiceSystem2D.PlayVesperParry();
                ScreenFeedback2D.Hitstop(0.04f, 0.08f);
                ScreenFeedback2D.Shake(0.32f);
                ScreenFeedback2D.SpawnFloatingText(arcCenter + Vector3.up * 2.2f, "⚔ ¡DESVÍO TÉRMICO!", new Color(0.24f, 0.96f, 1f, 1f), 1.2f);
                ScreenFeedback2D.SpawnSparkBurst(arcCenter, new Color(0.24f, 0.96f, 1f, 1f), 14, 18f);

                if (playerStats == null) playerStats = GetComponent<PlayerStats2D>();
                if (playerStats != null)
                {
                    playerStats.AddThermalEnergy(25f);
                    playerStats.RegisterCombatHit(0f, isMelee: true, killedTarget: false);
                }

                TacticalToastManager2D.UnlockFeat("thermal_parry", "REFLEJOS DE TITANIO", "Desviaste un proyectil de CIBER-SEC con tu hoja térmica");
            }
        }

        if (rangedPressed && Time.time >= nextShotSfxCooldown)
        {
            nextShotSfxCooldown = Time.time + 0.45f;
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, 0.78f, 0.05f);
        }
    }

    public static bool DeflectEnemyProjectilesNear(Vector3 center, float radius, float fallbackFacingDir, float legacyBoltDamage = 35f)
    {
        bool any = false;

        // 1. Proyectiles del sistema nuevo ThermalEnemyProjectileMover
        ThermalEnemyProjectileMover[] modern = FindObjectsByType<ThermalEnemyProjectileMover>(FindObjectsSortMode.None);
        for (int i = 0; i < modern.Length; i++)
        {
            ThermalEnemyProjectileMover proj = modern[i];
            if (proj != null && !proj.IsDeflected && Vector2.Distance(center, proj.transform.position) <= radius)
            {
                if (proj.TryDeflect(center, fallbackFacingDir)) any = true;
            }
        }

        // 2. Proyectiles originales EnemyProjectile2D de EnemyPatrol2D
        EnemyProjectile2D[] legacy = FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None);
        for (int i = 0; i < legacy.Length; i++)
        {
            EnemyProjectile2D proj = legacy[i];
            if (proj == null || Vector2.Distance(center, proj.transform.position) > radius) continue;

            GameObject boltObj = proj.gameObject;
            Destroy(proj);

            Transform targetEnemy = ThermalEnemyProjectileMover.FindClosestActiveEnemyTarget(boltObj.transform.position, 28f);
            Vector2 newDir;
            Rigidbody2D rb = boltObj.GetComponent<Rigidbody2D>();

            if (targetEnemy != null)
            {
                newDir = ((Vector2)(targetEnemy.position - boltObj.transform.position)).normalized;
            }
            else if (rb != null && rb.linearVelocity.sqrMagnitude > 0.1f)
            {
                newDir = -rb.linearVelocity.normalized;
            }
            else
            {
                newDir = new Vector2(fallbackFacingDir, 0f);
            }

            if (rb != null)
            {
                rb.linearVelocity = newDir * 24f;
            }

            SpriteRenderer sr = boltObj.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = new Color(0.24f, 0.96f, 1f, 1f);

            DeflectedLegacyBolt2D friendly = boltObj.AddComponent<DeflectedLegacyBolt2D>();
            friendly.Setup(legacyBoltDamage);
            any = true;
        }

        return any;
    }
}

public class DeflectedLegacyBolt2D : MonoBehaviour
{
    private float hitDamage = 35f;

    public void Setup(float dmg)
    {
        hitDamage = dmg;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other == null) return;

        EnemyPatrol2D patrol = other.GetComponentInParent<EnemyPatrol2D>();
        if (patrol != null)
        {
            patrol.TakeDamage(hitDamage);
            if (PlayerStats2D.Instance != null)
            {
                PlayerStats2D.Instance.RegisterCombatHit(hitDamage, isMelee: false, killedTarget: false);
            }
            ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(0.24f, 0.96f, 1f, 1f), 10, 14f);
            Destroy(gameObject);
            return;
        }

        ThermalEnemyUnit2D unit = other.GetComponentInParent<ThermalEnemyUnit2D>();
        if (unit != null)
        {
            bool killed = unit.ApplyPlayerAttack(hitDamage, transform.position, heavyImpact: true);
            if (PlayerStats2D.Instance != null)
            {
                PlayerStats2D.Instance.RegisterCombatHit(hitDamage, isMelee: false, killedTarget: killed);
            }
            Destroy(gameObject);
            return;
        }

        if (LayerMask.LayerToName(other.gameObject.layer) == "Ground")
        {
            Destroy(gameObject);
        }
    }
}
