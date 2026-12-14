using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D))]
public class ThermalCheckpoint2D : MonoBehaviour
{
    [Header("Baliza de Control")]
    [SerializeField] private string checkpointName = "BALIZA TÉRMICA SINCRONIZADA";
    [SerializeField] private string nextObjectiveText = "";
    [SerializeField] private Light2D beaconLight;
    [SerializeField] private SpriteRenderer beaconCoreRenderer;
    [SerializeField] private Color inactiveColor = new Color(1f, 0.45f, 0.1f, 1f);
    [SerializeField] private Color activeColor = new Color(0.22f, 0.95f, 1f, 1f);

    private bool activated;

    private void Awake()
    {
        BoxCollider2D col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;

        if (beaconCoreRenderer == null)
        {
            BuildProceduralPylonVisual();
        }
        ApplyVisualState();
    }

    private void Update()
    {
        if (beaconLight != null)
        {
            float baseInt = activated ? 2.1f : 1.15f;
            beaconLight.intensity = baseInt + Mathf.Sin(Time.time * (activated ? 4f : 2f)) * 0.25f;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (activated) return;

        PlayerStats2D stats = other.GetComponentInParent<PlayerStats2D>();
        PlayerMovement2D pm = other.GetComponentInParent<PlayerMovement2D>();
        if (stats == null && pm == null && !other.CompareTag("Player")) return;

        activated = true;
        ApplyVisualState();

        if (stats != null)
        {
            stats.SetCheckpoint(transform.position + Vector3.up * 2.8f, checkpointName);
            if (!string.IsNullOrWhiteSpace(nextObjectiveText))
            {
                stats.SetObjective(nextObjectiveText);
            }
        }
        else
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Checkpoint, 0.85f, 0.02f);
            ScreenFeedback2D.SpawnFloatingText(transform.position + Vector3.up * 4.8f, checkpointName, activeColor, 1.05f);
        }

        ScreenFeedback2D.SpawnSparkBurst(transform.position + Vector3.up * 3f, activeColor, 16, 14f);
    }

    public void ConfigureCheckpoint(string title, string objectiveOnReach)
    {
        checkpointName = title;
        nextObjectiveText = objectiveOnReach;
    }

    private void ApplyVisualState()
    {
        Color c = activated ? activeColor : inactiveColor;
        if (beaconCoreRenderer != null) beaconCoreRenderer.color = c;
        if (beaconLight != null) beaconLight.color = c;
    }

    private void BuildProceduralPylonVisual()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] cols = new Color[16];
        for (int i = 0; i < 16; i++) cols[i] = Color.white;
        tex.SetPixels(cols);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        GameObject post = new GameObject("PylonPost");
        post.transform.SetParent(transform, false);
        post.transform.localPosition = new Vector3(0f, 2.2f, 0f);
        post.transform.localScale = new Vector3(0.95f, 4.4f, 1f);
        SpriteRenderer postSr = post.AddComponent<SpriteRenderer>();
        postSr.sprite = sq;
        postSr.color = new Color(0.16f, 0.18f, 0.22f, 1f);
        postSr.sortingOrder = -2;

        GameObject core = new GameObject("BeaconCrystal");
        core.transform.SetParent(transform, false);
        core.transform.localPosition = new Vector3(0f, 4.8f, 0f);
        core.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        core.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
        beaconCoreRenderer = core.AddComponent<SpriteRenderer>();
        beaconCoreRenderer.sprite = sq;
        beaconCoreRenderer.sortingOrder = -1;

        if (beaconLight == null)
        {
            GameObject lightObj = new GameObject("BeaconLight2D");
            lightObj.transform.SetParent(core.transform, false);
            beaconLight = lightObj.AddComponent<Light2D>();
            beaconLight.lightType = Light2D.LightType.Point;
            beaconLight.pointLightOuterRadius = 8.5f;
        }
    }
}
