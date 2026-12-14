using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class BreakableSupplyCrate2D : MonoBehaviour, IThermalReactiveTarget2D
{
    [Header("Caja de Suministros Pixel-Art")]
    [SerializeField] private int scrapGearCount = 3;
    [Range(0f, 1f)]
    [SerializeField] private float healDropChance = 0.35f;

    private bool broken;

    private void Awake()
    {
        if (gameObject.layer == 0)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) gameObject.layer = enemyLayer;
        }

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr.sprite == null)
        {
            sr.sprite = PixelArtSpriteFactory2D.GetSupplyCrateSprite();
        }
        sr.sortingOrder = 1;

        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.size = new Vector2(2.9f, 2.9f);
    }

    public void TakeDamage(float amount)
    {
        OnThermalWeaponHit(amount, transform.position, isMelee: true);
    }

    public void TakeDamage(int amount) => TakeDamage((float)amount);

    public void OnThermalWeaponHit(float damage, Vector3 hitOrigin, bool isMelee)
    {
        if (broken) return;
        broken = true;

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.EnemyHit, 0.8f, 0.1f);
        ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.65f, 0.22f, 1f), 12, 13f);

        for (int i = 0; i < scrapGearCount; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-1.3f, 1.3f), Random.Range(0.3f, 1.6f), 0f);
            ThermalPickup2D.SpawnRuntimePickup(transform.position + offset, ThermalPickup2D.PickupKind.ScrapGear, 1f);
        }

        if (Random.value <= healDropChance)
        {
            ThermalPickup2D.SpawnRuntimePickup(transform.position + Vector3.up * 0.8f, ThermalPickup2D.PickupKind.CoolantHeal, 25f);
        }

        Destroy(gameObject);
    }
}
