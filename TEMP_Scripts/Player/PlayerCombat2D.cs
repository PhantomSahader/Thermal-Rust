using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SpriteRenderer))]
public class PlayerCombat2D : MonoBehaviour
{
    [Header("Sprites de Armas")]
    [SerializeField] private Sprite meleeWeaponSprite;
    [SerializeField] private Sprite rangedWeaponSprite;
    [SerializeField] private float attackPoseDuration = 0.22f;

    [Header("Cuchilla Térmica (Clic Izquierdo / J)")]
    [SerializeField] private float meleeDamage = 25f;
    [SerializeField] private float meleeRange = 2.4f;
    [SerializeField] private float meleeForwardOffset = 3.4f;
    [SerializeField] private float meleeHeightOffset = 0.8f;
    [SerializeField] private float meleeLungeForce = 8f;
    [SerializeField] private float meleeCooldown = 0.35f;

    [Header("Pulso Térmico (Clic Derecho / L)")]
    [SerializeField] private float shotDamage = 15f;
    [SerializeField] private float shotSpeed = 34f;
    [SerializeField] private float shotLifetime = 1.4f;
    [SerializeField] private float recoilKickback = 3.5f;
    [SerializeField] private float shotCooldown = 0.5f;

    [Header("Capas de Impacto")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private LayerMask obstacleLayer;

    [Header("Combo Térmico y Sobrecarga")]
    [SerializeField] private float comboResetWindow = 0.95f;
    [SerializeField] private float overchargedShotEnergyCost = 20f;
    [SerializeField] private float overchargedDamageMultiplier = 1.5f;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private PlayerStats2D playerStats;
    private ThermalIgnitionSkill2D ignitionSkill;
    private Sprite slashArcSprite;
    private Sprite boltSprite;
    private Coroutine poseCoroutine;

    private float nextMeleeTime;
    private float nextShotTime;
    private int meleeComboStep;
    private float lastMeleeAttackTime;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        playerStats = GetComponent<PlayerStats2D>();
        ignitionSkill = GetComponent<ThermalIgnitionSkill2D>();

        if (obstacleLayer.value == 0)
        {
            int groundMask = LayerMask.GetMask("Ground");
            if (groundMask != 0) obstacleLayer = groundMask;
        }

        CreateProceduralWeaponSprites();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        var gamepad = Gamepad.current;

        if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen)
        {
            return;
        }

        bool meleePressed = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                            (keyboard != null && keyboard.jKey.wasPressedThisFrame) ||
                            (gamepad != null && gamepad.buttonWest.wasPressedThisFrame);

        bool rangedPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                             (keyboard != null && keyboard.lKey.wasPressedThisFrame) ||
                             (gamepad != null && (gamepad.leftTrigger.wasPressedThisFrame || gamepad.leftShoulder.wasPressedThisFrame));

        if (meleePressed && Time.time >= nextMeleeTime)
        {
            nextMeleeTime = Time.time + meleeCooldown;
            PerformThermalSlash();
        }

        if (rangedPressed && Time.time >= nextShotTime)
        {
            nextShotTime = Time.time + shotCooldown;
            PerformThermalShot();
        }
    }

    private void PerformThermalSlash()
    {
        if (playerStats == null) playerStats = GetComponent<PlayerStats2D>();
        if (ignitionSkill == null) ignitionSkill = GetComponent<ThermalIgnitionSkill2D>();

        if (Time.time - lastMeleeAttackTime > comboResetWindow)
        {
            meleeComboStep = 0;
        }
        meleeComboStep = (meleeComboStep % 3) + 1;
        lastMeleeAttackTime = Time.time;

        bool isFinisher = meleeComboStep == 3;
        float fusionBonus = ignitionSkill != null ? ignitionSkill.MeleeMultiplier : 1f;
        float forgeBonus = playerStats != null ? playerStats.MeleeUpgradeMultiplier : 1f;
        float damageMultiplier = (meleeComboStep == 1 ? 1f : (meleeComboStep == 2 ? 1.18f : 1.6f)) * fusionBonus * forgeBonus;
        float actualRange = isFinisher ? meleeRange * 1.32f : meleeRange;
        float actualDamage = Mathf.Round(meleeDamage * damageMultiplier);

        float dir = spriteRenderer.flipX ? -1f : 1f;
        Vector3 hitCenter = transform.position + new Vector3(dir * meleeForwardOffset, meleeHeightOffset, 0f);

        TriggerAttackPose(meleeWeaponSprite);

        if (rb != null)
        {
            float lunge = isFinisher ? meleeLungeForce * 1.45f : meleeLungeForce;
            rb.linearVelocity = new Vector2(dir * lunge, rb.linearVelocity.y);
        }

        ThermalAudioSFX2D.Play(
            isFinisher ? ThermalAudioSFX2D.SfxType.HeavyFinisher : ThermalAudioSFX2D.SfxType.MeleeSlash,
            isFinisher ? 0.95f : 0.8f,
            0.07f);

        StartCoroutine(AnimateSlashWave(hitCenter, dir, meleeComboStep));

        // Desvío (Parry) de proyectiles enemigos dentro del arco de la hoja térmica
        TryDeflectProjectilesInArc(hitCenter, actualRange + 1.25f, dir);

        int effectiveMask = enemyLayer.value != 0 ? enemyLayer.value : Physics2D.AllLayers;
        Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, actualRange, effectiveMask);
        var damagedTargets = new System.Collections.Generic.HashSet<GameObject>();

        foreach (Collider2D hit in hits)
        {
            if (hit == null || hit.transform.root == transform.root) continue;

            EnemyPatrol2D enemy = hit.GetComponentInParent<EnemyPatrol2D>();
            if (enemy != null)
            {
                if (!damagedTargets.Add(enemy.gameObject)) continue;
                bool killed = enemy.ApplyPlayerAttack(actualDamage, transform.position, isFinisher);
                if (playerStats != null) playerStats.RegisterCombatHit(actualDamage, isMelee: true, killedTarget: killed);
                continue;
            }

            IThermalReactiveTarget2D reactive = hit.GetComponentInParent<IThermalReactiveTarget2D>();
            if (reactive != null)
            {
                GameObject keyObj = hit.attachedRigidbody != null ? hit.attachedRigidbody.gameObject : hit.gameObject;
                if (!damagedTargets.Add(keyObj)) continue;
                reactive.OnThermalWeaponHit(actualDamage, transform.position, isMelee: true);
                continue;
            }

            if (enemyLayer.value != 0)
            {
                if (!damagedTargets.Add(hit.gameObject)) continue;
                hit.SendMessage("TakeDamage", actualDamage, SendMessageOptions.DontRequireReceiver);
            }
        }
    }

    private void TryDeflectProjectilesInArc(Vector3 arcCenter, float parryRadius, float facingDir)
    {
        EnemyProjectileMover[] activeProjectiles = FindObjectsByType<EnemyProjectileMover>(FindObjectsSortMode.None);
        bool anyDeflected = false;

        for (int i = 0; i < activeProjectiles.Length; i++)
        {
            EnemyProjectileMover proj = activeProjectiles[i];
            if (proj == null || proj.IsDeflected) continue;

            if (Vector2.Distance(arcCenter, proj.transform.position) <= parryRadius)
            {
                if (proj.TryDeflect(transform.position, facingDir))
                {
                    anyDeflected = true;
                }
            }
        }

        if (anyDeflected)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalDodge, 1f, 0.02f);
            ScreenFeedback2D.Hitstop(0.055f, 0.08f);
            ScreenFeedback2D.Shake(0.32f);
            ScreenFeedback2D.SpawnFloatingText(arcCenter + Vector3.up * 2.2f, "⚔ ¡DESVÍO TÉRMICO!", new Color(0.24f, 0.96f, 1f, 1f), 1.2f);
            ScreenFeedback2D.SpawnSparkBurst(arcCenter, new Color(0.24f, 0.96f, 1f, 1f), 14, 18f);

            if (playerStats != null)
            {
                playerStats.AddThermalEnergy(25f);
                playerStats.RegisterCombatHit(0f, isMelee: true, killedTarget: false);
            }

            TacticalToastManager2D.UnlockFeat("thermal_parry", "REFLEJOS DE TITANIO", "Desviaste un proyectil de CIBER-SEC con tu hoja térmica");
        }
    }

    private void PerformThermalShot()
    {
        if (playerStats == null) playerStats = GetComponent<PlayerStats2D>();
        if (ignitionSkill == null) ignitionSkill = GetComponent<ThermalIgnitionSkill2D>();

        bool freeFusionOvercharge = ignitionSkill != null && ignitionSkill.IsFusionActive;
        bool overcharged = freeFusionOvercharge || (playerStats != null && playerStats.TryConsumeThermalEnergy(overchargedShotEnergyCost));
        float actualDamage = overcharged ? Mathf.Round(shotDamage * overchargedDamageMultiplier) : shotDamage;

        float dir = spriteRenderer.flipX ? -1f : 1f;
        Vector3 muzzlePos = transform.position + new Vector3(dir * meleeForwardOffset, meleeHeightOffset + 0.3f, 0f);

        TriggerAttackPose(rangedWeaponSprite);

        if (rb != null)
        {
            float kick = overcharged ? recoilKickback * 1.25f : recoilKickback;
            rb.linearVelocity = new Vector2(-dir * kick, rb.linearVelocity.y);
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalShot, overcharged ? 0.95f : 0.78f, 0.05f);
        StartCoroutine(SpawnMuzzleFlash(muzzlePos, dir));

        GameObject bolt = new GameObject(overcharged ? "OverchargedThermalBolt" : "ThermalBolt");
        bolt.transform.position = muzzlePos;
        bolt.transform.localScale = overcharged
            ? new Vector3(dir * 3.1f, 0.56f, 1f)
            : new Vector3(dir * 2.2f, 0.35f, 1f);

        SpriteRenderer sr = bolt.AddComponent<SpriteRenderer>();
        sr.sprite = boltSprite;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 2;
        sr.color = overcharged ? new Color(0.35f, 0.95f, 1f, 1f) : new Color(1f, 0.55f, 0.1f, 1f);

        StartCoroutine(MoveProjectile(bolt, dir, actualDamage, overcharged));
    }

    private void TriggerAttackPose(Sprite weaponPose)
    {
        if (weaponPose == null) return;
        if (poseCoroutine != null) StopCoroutine(poseCoroutine);
        poseCoroutine = StartCoroutine(HoldAttackPose(weaponPose));
    }

    private IEnumerator HoldAttackPose(Sprite weaponPose)
    {
        float elapsed = 0f;
        while (elapsed < attackPoseDuration)
        {
            spriteRenderer.sprite = weaponPose;
            elapsed += Time.deltaTime;
            yield return null;
        }
        poseCoroutine = null;
    }

    private IEnumerator AnimateSlashWave(Vector3 origin, float dir, int comboStep)
    {
        bool isFinisher = comboStep == 3;
        bool reverseArc = comboStep == 2;
        float baseScale = isFinisher ? 3.45f : 2.6f;

        GameObject slash = new GameObject("ThermalSlashArc");
        slash.transform.position = origin;
        slash.transform.localScale = new Vector3(dir * baseScale, (reverseArc ? -1f : 1f) * baseScale, 1f);

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sprite = slashArcSprite;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 2;
        Color tint = isFinisher ? new Color(1f, 0.82f, 0.25f, 0.98f) : new Color(1f, 0.48f, 0.08f, 0.95f);
        sr.color = tint;

        float duration = isFinisher ? 0.24f : 0.18f;
        float t = 0f;
        float startAngle = dir > 0 ? 35f : -35f;
        float endAngle = dir > 0 ? -40f : 40f;
        if (reverseArc)
        {
            float tmp = startAngle;
            startAngle = endAngle;
            endAngle = tmp;
        }

        while (t < duration && slash != null)
        {
            t += Time.deltaTime;
            float progress = t / duration;

            float angle = Mathf.Lerp(startAngle, endAngle, progress);
            slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            slash.transform.position += new Vector3(dir * (isFinisher ? 9f : 6f) * Time.deltaTime, 0f, 0f);

            float scaleBoost = Mathf.Lerp(0.85f, isFinisher ? 1.45f : 1.3f, progress);
            slash.transform.localScale = new Vector3(
                dir * baseScale * scaleBoost,
                (reverseArc ? -1f : 1f) * baseScale * scaleBoost,
                1f);

            sr.color = new Color(tint.r, Mathf.Lerp(tint.g, 0.28f, progress), tint.b, 1f - progress);
            yield return null;
        }

        if (slash != null) Destroy(slash);
    }

    private IEnumerator SpawnMuzzleFlash(Vector3 pos, float dir)
    {
        GameObject flash = new GameObject("MuzzleFlash");
        flash.transform.position = pos;
        flash.transform.localScale = new Vector3(dir * 1.1f, 1.1f, 1f);

        SpriteRenderer sr = flash.AddComponent<SpriteRenderer>();
        sr.sprite = slashArcSprite;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 3;
        sr.color = new Color(1f, 0.85f, 0.35f, 0.95f);

        yield return new WaitForSeconds(0.06f);
        if (flash != null) Destroy(flash);
    }

    private IEnumerator MoveProjectile(GameObject bolt, float dir, float damage, bool overcharged)
    {
        float elapsed = 0f;
        float actualSpeed = overcharged ? shotSpeed * 1.18f : shotSpeed;
        int effectiveEnemyMask = enemyLayer.value != 0 ? enemyLayer.value : Physics2D.AllLayers;

        while (elapsed < shotLifetime && bolt != null)
        {
            bolt.transform.position += new Vector3(dir * actualSpeed * Time.deltaTime, 0f, 0f);
            elapsed += Time.deltaTime;

            Collider2D[] candidateHits = Physics2D.OverlapCircleAll(bolt.transform.position, overcharged ? 0.72f : 0.5f, effectiveEnemyMask);
            for (int i = 0; i < candidateHits.Length; i++)
            {
                Collider2D candidate = candidateHits[i];
                if (candidate == null || candidate.transform.root == transform.root) continue;

                EnemyPatrol2D enemy = candidate.GetComponentInParent<EnemyPatrol2D>();
                if (enemy != null)
                {
                    bool killed = enemy.ApplyPlayerAttack(damage, bolt.transform.position, overcharged);
                    if (playerStats != null) playerStats.RegisterCombatHit(damage, isMelee: false, killedTarget: killed);
                    Destroy(bolt);
                    yield break;
                }

                IThermalReactiveTarget2D reactive = candidate.GetComponentInParent<IThermalReactiveTarget2D>();
                if (reactive != null)
                {
                    reactive.OnThermalWeaponHit(damage, bolt.transform.position, isMelee: false);
                    Destroy(bolt);
                    yield break;
                }

                if (enemyLayer.value != 0 && !candidate.isTrigger)
                {
                    candidate.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                    Destroy(bolt);
                    yield break;
                }
            }

            if (obstacleLayer.value != 0 && Physics2D.OverlapCircle(bolt.transform.position, 0.25f, obstacleLayer) != null)
            {
                ScreenFeedback2D.SpawnSparkBurst(bolt.transform.position, overcharged ? new Color(0.35f, 0.95f, 1f, 1f) : new Color(1f, 0.55f, 0.1f, 1f), 5, 8f);
                Destroy(bolt);
                yield break;
            }

            yield return null;
        }

        if (bolt != null) Destroy(bolt);
    }

    private void CreateProceduralWeaponSprites()
    {
        int size = 32;
        Texture2D arcTex = new Texture2D(size, size);
        arcTex.filterMode = FilterMode.Bilinear;
        Vector2 outerCenter = new Vector2(11f, 16f);
        Vector2 innerCenter = new Vector2(6f, 16f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float dOuter = Vector2.Distance(p, outerCenter);
                float dInner = Vector2.Distance(p, innerCenter);

                if (x >= 11 && dOuter <= 15f && dInner >= 11.5f)
                {
                    float edgeFade = 1f - Mathf.Clamp01((dOuter - 12f) / 3f);
                    arcTex.SetPixel(x, y, new Color(1f, 1f, 1f, edgeFade));
                }
                else
                {
                    arcTex.SetPixel(x, y, Color.clear);
                }
            }
        }
        arcTex.Apply();
        slashArcSprite = Sprite.Create(arcTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);

        Texture2D boltTex = new Texture2D(16, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                float distY = Mathf.Abs(y - 3.5f) / 3.5f;
                float distX = Mathf.Abs(x - 7.5f) / 7.5f;
                float alpha = Mathf.Clamp01(1f - (distY * distY + distX * 0.4f));
                boltTex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        boltTex.Apply();
        boltSprite = Sprite.Create(boltTex, new Rect(0, 0, 16, 8), new Vector2(0.5f, 0.5f), 16f);
    }

    private void OnDrawGizmosSelected()
    {
        float dir = (spriteRenderer != null && spriteRenderer.flipX) ? -1f : 1f;
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + new Vector3(dir * meleeForwardOffset, meleeHeightOffset, 0f), meleeRange);
    }
}