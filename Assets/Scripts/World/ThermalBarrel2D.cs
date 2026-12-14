using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D))]
public class ThermalBarrel2D : MonoBehaviour, IThermalReactiveTarget2D
{
    [Header("Barril de Condensado Volátil")]
    [SerializeField] private float explosionRadius = 9.8f;
    [SerializeField] private float enemyExplosionDamage = 80f;
    [SerializeField] private float fuseDelay = 0.24f;
    [SerializeField] private float heroicPlayerBoostForce = 11f;

    private SpriteRenderer bodyRenderer;
    private SpriteRenderer coreStripeRenderer;
    private Light2D barrelLight;
    private bool triggered;
    private Vector3 baseScale;

    private void Awake()
    {
        if (gameObject.layer == 0)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        }

        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.size = new Vector2(2.1f, 3.1f);
        col.offset = new Vector2(0f, 1.55f);

        BuildVisuals();
        baseScale = transform.localScale;
    }

    private void Update()
    {
        if (triggered || barrelLight == null) return;
        barrelLight.intensity = 1.15f + Mathf.Sin(Time.time * 4.5f + transform.position.x) * 0.28f;
    }

    public void TakeDamage(float amount)
    {
        OnThermalWeaponHit(amount, transform.position, isMelee: false);
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    public void OnThermalWeaponHit(float damage, Vector3 hitOrigin, bool isMelee)
    {
        if (triggered) return;
        triggered = true;
        StartCoroutine(PrimeAndExplodeRoutine());
    }

    private IEnumerator PrimeAndExplodeRoutine()
    {
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyHit, 0.8f, 0.08f);

        float t = 0f;
        while (t < fuseDelay)
        {
            t += Time.deltaTime;
            float p = t / Mathf.Max(0.01f, fuseDelay);
            float swell = 1f + p * 0.22f;
            transform.localScale = new Vector3(baseScale.x * swell, baseScale.y * (1f + p * 0.12f), 1f);

            Color flash = Color.Lerp(new Color(1f, 0.45f, 0.08f, 1f), Color.white, Mathf.PingPong(t * 28f, 1f));
            if (coreStripeRenderer != null) coreStripeRenderer.color = flash;
            if (bodyRenderer != null) bodyRenderer.color = Color.Lerp(new Color(0.26f, 0.16f, 0.14f, 1f), flash, p * 0.7f);
            if (barrelLight != null)
            {
                barrelLight.intensity = Mathf.Lerp(1.5f, 4.2f, p);
                barrelLight.pointLightOuterRadius = Mathf.Lerp(5.5f, 11f, p);
            }
            yield return null;
        }

        ExplodeNow();
    }

    private void ExplodeNow()
    {
        Vector3 center = transform.position + Vector3.up * 1.5f;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyDestroyed, 1f, 0.04f);
        ScreenFeedback2D.Shake(0.62f);
        ScreenFeedback2D.Hitstop(0.045f, 0.1f);
        PixelArtSpriteFactory2D.SpawnPixelExplosion(center, 2.8f);
        ScreenFeedback2D.SpawnSparkBurst(center, new Color(1f, 0.52f, 0.10f, 1f), 28, 22f);
        ScreenFeedback2D.SpawnFloatingText(center + Vector3.up * 2.2f, "💥 ¡IGNICIÓN VOLÁTIL!", new Color(1f, 0.62f, 0.14f, 1f), 1.2f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(center, explosionRadius);
        HashSet<GameObject> processed = new HashSet<GameObject>();
        int enemiesHitCount = 0;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null || hit.gameObject == gameObject) continue;

            ThermalEnemyUnit2D unit = hit.GetComponentInParent<ThermalEnemyUnit2D>();
            if (unit != null && processed.Add(unit.gameObject))
            {
                enemiesHitCount++;
                bool killed = unit.ApplyPlayerAttack(enemyExplosionDamage, center, heavyImpact: true);
                if (PlayerStats2D.Instance != null)
                {
                    PlayerStats2D.Instance.RegisterCombatHit(enemyExplosionDamage, isMelee: false, killedTarget: killed);
                }
                continue;
            }

            EnemyPatrol2D patrol = hit.GetComponentInParent<EnemyPatrol2D>();
            if (patrol != null && processed.Add(patrol.gameObject))
            {
                enemiesHitCount++;
                patrol.TakeDamage(enemyExplosionDamage);
                if (PlayerStats2D.Instance != null)
                {
                    PlayerStats2D.Instance.RegisterCombatHit(enemyExplosionDamage, isMelee: false, killedTarget: false);
                }
                continue;
            }

            ThermalBarrel2D otherBarrel = hit.GetComponentInParent<ThermalBarrel2D>();
            if (otherBarrel != null && otherBarrel != this && !otherBarrel.triggered)
            {
                otherBarrel.OnThermalWeaponHit(enemyExplosionDamage, center, isMelee: false);
                continue;
            }

            PlayerMovement2D player = hit.GetComponentInParent<PlayerMovement2D>();
            if (player != null && processed.Add(player.gameObject))
            {
                Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();
                if (playerRb != null && Vector2.Distance(center, player.transform.position) < 5.2f)
                {
                    Vector2 pushDir = ((Vector2)(player.transform.position - center)).normalized;
                    playerRb.linearVelocity = new Vector2(pushDir.x * heroicPlayerBoostForce, Mathf.Max(playerRb.linearVelocity.y, 9f));
                }
            }
        }

        if (enemiesHitCount > 0)
        {
            TacticalToastManager2D.UnlockFeat("barrel_blast", "REACCIÓN EN CADENA", "Detonaste un barril de condensado contra CIBER-SEC");
        }

        SpawnTemporaryExplosionFlash(center);
        Destroy(gameObject);
    }

    private static void SpawnTemporaryExplosionFlash(Vector3 pos)
    {
        GameObject flashObj = new GameObject("BarrelBlastLight");
        flashObj.transform.position = pos;
        Light2D l = flashObj.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = new Color(1f, 0.58f, 0.18f, 1f);
        l.pointLightOuterRadius = 15f;
        l.intensity = 4.2f;
        Destroy(flashObj, 0.16f);
    }

    private void BuildVisuals()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        GameObject body = new GameObject("DrumBody");
        body.transform.SetParent(transform, false);
        body.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        body.transform.localScale = new Vector3(2.0f, 3.0f, 1f);
        bodyRenderer = body.AddComponent<SpriteRenderer>();
        bodyRenderer.sprite = sq;
        bodyRenderer.color = new Color(0.32f, 0.15f, 0.13f, 1f);
        bodyRenderer.sortingOrder = 2;

        GameObject stripe = new GameObject("VolatileCoreBand");
        stripe.transform.SetParent(transform, false);
        stripe.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        stripe.transform.localScale = new Vector3(2.12f, 0.72f, 1f);
        coreStripeRenderer = stripe.AddComponent<SpriteRenderer>();
        coreStripeRenderer.sprite = sq;
        coreStripeRenderer.color = new Color(1f, 0.46f, 0.08f, 1f);
        coreStripeRenderer.sortingOrder = 3;

        GameObject lightObj = new GameObject("BarrelGlow2D");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        barrelLight = lightObj.AddComponent<Light2D>();
        barrelLight.lightType = Light2D.LightType.Point;
        barrelLight.pointLightOuterRadius = 5.5f;
        barrelLight.color = new Color(1f, 0.44f, 0.08f, 1f);
        barrelLight.intensity = 1.2f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 1.5f, explosionRadius);
    }
}
