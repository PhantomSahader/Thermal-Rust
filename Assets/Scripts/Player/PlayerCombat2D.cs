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

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Sprite slashArcSprite;
    private Sprite boltSprite;
    private Coroutine poseCoroutine;

    private float nextMeleeTime;
    private float nextShotTime;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        CreateProceduralWeaponSprites();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        bool meleePressed = (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
                            (keyboard != null && keyboard.jKey.wasPressedThisFrame);

        bool rangedPressed = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                             (keyboard != null && keyboard.lKey.wasPressedThisFrame);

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
        float dir = spriteRenderer.flipX ? -1f : 1f;
        Vector3 hitCenter = transform.position + new Vector3(dir * meleeForwardOffset, meleeHeightOffset, 0f);

        TriggerAttackPose(meleeWeaponSprite);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(dir * meleeLungeForce, rb.linearVelocity.y);
        }

        StartCoroutine(AnimateSlashWave(hitCenter, dir));

        Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, meleeRange, enemyLayer);
        foreach (Collider2D hit in hits)
        {
            hit.SendMessage("TakeDamage", meleeDamage, SendMessageOptions.DontRequireReceiver);
        }
    }

    private void PerformThermalShot()
    {
        float dir = spriteRenderer.flipX ? -1f : 1f;
        Vector3 muzzlePos = transform.position + new Vector3(dir * meleeForwardOffset, meleeHeightOffset + 0.3f, 0f);

        TriggerAttackPose(rangedWeaponSprite);

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(-dir * recoilKickback, rb.linearVelocity.y);
        }

        StartCoroutine(SpawnMuzzleFlash(muzzlePos, dir));

        GameObject bolt = new GameObject("ThermalBolt");
        bolt.transform.position = muzzlePos;
        bolt.transform.localScale = new Vector3(dir * 2.2f, 0.35f, 1f);

        SpriteRenderer sr = bolt.AddComponent<SpriteRenderer>();
        sr.sprite = boltSprite;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 2;
        sr.color = new Color(1f, 0.55f, 0.1f, 1f);

        StartCoroutine(MoveProjectile(bolt, dir));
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

    private IEnumerator AnimateSlashWave(Vector3 origin, float dir)
    {
        GameObject slash = new GameObject("ThermalSlashArc");
        slash.transform.position = origin;
        slash.transform.localScale = new Vector3(dir * 2.6f, 2.6f, 1f);

        SpriteRenderer sr = slash.AddComponent<SpriteRenderer>();
        sr.sprite = slashArcSprite;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder + 2;
        sr.color = new Color(1f, 0.48f, 0.08f, 0.95f);

        float duration = 0.18f;
        float t = 0f;
        float startAngle = dir > 0 ? 35f : -35f;
        float endAngle = dir > 0 ? -40f : 40f;

        while (t < duration && slash != null)
        {
            t += Time.deltaTime;
            float progress = t / duration;

            float angle = Mathf.Lerp(startAngle, endAngle, progress);
            slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            slash.transform.position += new Vector3(dir * 6f * Time.deltaTime, 0f, 0f);

            float scaleBoost = Mathf.Lerp(0.85f, 1.3f, progress);
            slash.transform.localScale = new Vector3(dir * 2.6f * scaleBoost, 2.6f * scaleBoost, 1f);

            sr.color = new Color(1f, Mathf.Lerp(0.65f, 0.3f, progress), 0.08f, 1f - progress);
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

    private IEnumerator MoveProjectile(GameObject bolt, float dir)
    {
        float elapsed = 0f;
        while (elapsed < shotLifetime && bolt != null)
        {
            bolt.transform.position += new Vector3(dir * shotSpeed * Time.deltaTime, 0f, 0f);
            elapsed += Time.deltaTime;

            Collider2D enemyHit = Physics2D.OverlapCircle(bolt.transform.position, 0.5f, enemyLayer);
            if (enemyHit != null)
            {
                enemyHit.SendMessage("TakeDamage", shotDamage, SendMessageOptions.DontRequireReceiver);
                Destroy(bolt);
                yield break;
            }

            if (Physics2D.OverlapCircle(bolt.transform.position, 0.25f, obstacleLayer) != null)
            {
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