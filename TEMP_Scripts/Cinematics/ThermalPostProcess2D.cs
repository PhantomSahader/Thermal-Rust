using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class ThermalPostProcess2D : MonoBehaviour
{
    public static ThermalPostProcess2D Instance { get; private set; }

    [Header("Post-Procesado URP Reactivo")]
    [SerializeField] private float baseBloomIntensity = 1.15f;
    [SerializeField] private float fusionBloomIntensity = 2.05f;
    [SerializeField] private float baseChromaticAberration = 0.04f;

    private Volume globalVolume;
    private Bloom bloomComponent;
    private ChromaticAberration chromaticComponent;
    private ColorAdjustments colorComponent;
    private ThermalIgnitionSkill2D playerFusionSkill;

    private float chromaticPulse;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        SetupCameraAndVolume();
    }

    private void Update()
    {
        if (playerFusionSkill == null && PlayerStats2D.Instance != null)
        {
            playerFusionSkill = PlayerStats2D.Instance.GetComponent<ThermalIgnitionSkill2D>();
        }

        bool fusion = playerFusionSkill != null && playerFusionSkill.IsFusionActive;
        bool outro = CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsOutroPlaying;

        if (bloomComponent != null)
        {
            float targetBloom = outro ? 3.2f : (fusion ? fusionBloomIntensity : baseBloomIntensity);
            bloomComponent.intensity.value = Mathf.Lerp(bloomComponent.intensity.value, targetBloom, Time.unscaledDeltaTime * 5f);
        }

        if (chromaticComponent != null)
        {
            chromaticPulse = Mathf.MoveTowards(chromaticPulse, 0f, Time.unscaledDeltaTime * 2.4f);
            chromaticComponent.intensity.value = Mathf.Clamp01(baseChromaticAberration + chromaticPulse);
        }

        if (colorComponent != null)
        {
            float targetSat = fusion ? 26f : 12f;
            colorComponent.saturation.value = Mathf.Lerp(colorComponent.saturation.value, targetSat, Time.unscaledDeltaTime * 5f);
        }
    }

    public static void PulseChromatic(float amount)
    {
        if (Instance != null)
        {
            Instance.chromaticPulse = Mathf.Clamp01(Mathf.Max(Instance.chromaticPulse, amount));
        }
    }

    private void SetupCameraAndVolume()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
            }
        }

        globalVolume = gameObject.AddComponent<Volume>();
        globalVolume.isGlobal = true;
        globalVolume.priority = 20f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        globalVolume.sharedProfile = profile;

        bloomComponent = profile.Add<Bloom>(true);
        bloomComponent.threshold.Override(0.82f);
        bloomComponent.intensity.Override(baseBloomIntensity);
        bloomComponent.scatter.Override(0.66f);

        chromaticComponent = profile.Add<ChromaticAberration>(true);
        chromaticComponent.intensity.Override(baseChromaticAberration);

        colorComponent = profile.Add<ColorAdjustments>(true);
        colorComponent.contrast.Override(14f);
        colorComponent.saturation.Override(12f);
    }
}
