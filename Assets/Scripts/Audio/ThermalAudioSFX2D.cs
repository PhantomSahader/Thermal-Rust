using System.Collections.Generic;
using UnityEngine;

public class ThermalAudioSFX2D : MonoBehaviour
{
    public static ThermalAudioSFX2D Instance { get; private set; }

    public enum SfxType
    {
        MeleeSlash,
        HeavyFinisher,
        ThermalShot,
        EnemyHit,
        EnemyDestroyed,
        PlayerHurt,
        ThermalDodge,
        Jump,
        Dash,
        AlertSiren,
        GateSlide,
        SteamVent,
        Pickup,
        Checkpoint,
        TerminalInteract,
        CoreOverload
    }

    [Header("Volumen Maestro")]
    [Range(0f, 1f)]
    [SerializeField] private float masterSfxVolume = 0.72f;
    [Range(0.1f, 1f)]
    [SerializeField] private float musicDuckMultiplier = 0.55f;

    [Header("Clips Personalizados Opcionales (Si están vacíos se sintetizan)")]
    [SerializeField] private AudioClip customSlashClip;
    [SerializeField] private AudioClip customShotClip;
    [SerializeField] private AudioClip customHitClip;
    [SerializeField] private AudioClip customAlertClip;
    [SerializeField] private AudioClip customPickupClip;

    private readonly Dictionary<SfxType, AudioClip> generatedClips = new Dictionary<SfxType, AudioClip>();
    private AudioSource oneShotSource;
    private AudioSource musicSource;
    private float baseMusicVolume = 0.55f;
    private float targetMusicScale = 1f;
    private static bool applicationQuitting;

    private const int SampleRate = 44100;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        applicationQuitting = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject.GetComponents<Component>().Length <= 2 ? (Object)gameObject : this);
            return;
        }
        applicationQuitting = false;
        Instance = this;

        oneShotSource = gameObject.GetComponent<AudioSource>();
        if (oneShotSource == null)
        {
            oneShotSource = gameObject.AddComponent<AudioSource>();
        }
        oneShotSource.playOnAwake = false;
        oneShotSource.spatialBlend = 0f;

        SynthesizeDefaultLibrary();
    }

    private void Start()
    {
        LocateSceneMusicSource();
    }

    private void OnApplicationQuit()
    {
        applicationQuitting = true;
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in generatedClips.Values)
        {
            if (clip != null) Destroy(clip);
        }
        generatedClips.Clear();
        oneShotSource = null;
        musicSource = null;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (applicationQuitting || musicSource == null) return;

        bool duck = (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) ||
                    (CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene);

        targetMusicScale = duck ? musicDuckMultiplier : 1f;
        musicSource.volume = Mathf.Lerp(musicSource.volume, baseMusicVolume * targetMusicScale, Time.unscaledDeltaTime * 5f);
    }

    public static void Play(SfxType type, float volumeScale = 1f, float pitchJitter = 0.06f)
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.PlayInternal(type, volumeScale, pitchJitter);
        }
    }

    public static void EnsureInstance()
    {
        if (applicationQuitting || !Application.isPlaying) return;
        if (Instance != null) return;

        Instance = FindFirstObjectByType<ThermalAudioSFX2D>();
        if (Instance == null)
        {
            GameObject host = new GameObject("ThermalAudioSFX_Manager");
            Instance = host.AddComponent<ThermalAudioSFX2D>();
        }
    }

    public void PlayInternal(SfxType type, float volumeScale = 1f, float pitchJitter = 0.06f)
    {
        if (oneShotSource == null) return;

        AudioClip clip = ResolveClip(type);
        if (clip == null) return;

        oneShotSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        oneShotSource.PlayOneShot(clip, Mathf.Clamp01(masterSfxVolume * volumeScale));
    }

    private void LocateSceneMusicSource()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            AudioSource camAudio = cam.GetComponent<AudioSource>();
            if (camAudio != null && camAudio != oneShotSource)
            {
                musicSource = camAudio;
                baseMusicVolume = camAudio.volume;
            }
        }
    }

    private AudioClip ResolveClip(SfxType type)
    {
        switch (type)
        {
            case SfxType.MeleeSlash:
                if (customSlashClip != null) return customSlashClip;
                break;
            case SfxType.ThermalShot:
                if (customShotClip != null) return customShotClip;
                break;
            case SfxType.EnemyHit:
                if (customHitClip != null) return customHitClip;
                break;
            case SfxType.AlertSiren:
                if (customAlertClip != null) return customAlertClip;
                break;
            case SfxType.Pickup:
                if (customPickupClip != null) return customPickupClip;
                break;
        }

        return generatedClips.TryGetValue(type, out AudioClip clip) ? clip : null;
    }

    private void SynthesizeDefaultLibrary()
    {
        generatedClips[SfxType.MeleeSlash] = BuildClip("SFX_Slash", 0.17f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 1.8f);
            float sweep = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(540f, 150f, p) * t);
            float noise = (HashNoise(t * 9500f) * 2f - 1f) * 0.65f;
            return (sweep * 0.55f + noise * 0.45f) * env * 0.7f;
        });

        generatedClips[SfxType.HeavyFinisher] = BuildClip("SFX_Finisher", 0.28f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 1.35f);
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 65f, p) * t);
            float harmonic = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(780f, 190f, p) * t) * 0.4f;
            float noise = (HashNoise(t * 7000f) * 2f - 1f) * 0.5f;
            return (sub * 0.65f + harmonic + noise * 0.35f) * env * 0.85f;
        });

        generatedClips[SfxType.ThermalShot] = BuildClip("SFX_Shot", 0.19f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 2.1f);
            float freq = Mathf.Lerp(1180f, 220f, Mathf.Sqrt(p));
            float wave = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t));
            return wave * env * 0.52f;
        });

        generatedClips[SfxType.EnemyHit] = BuildClip("SFX_Hit", 0.14f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 2.4f);
            float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(210f, 70f, p) * t);
            float crunch = (HashNoise(t * 5400f) * 2f - 1f);
            return (punch * 0.7f + crunch * 0.5f) * env * 0.8f;
        });

        generatedClips[SfxType.EnemyDestroyed] = BuildClip("SFX_EnemyBoom", 0.42f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 1.45f);
            float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(155f, 36f, p) * t);
            float crackle = (HashNoise(t * 3800f) * 2f - 1f) * Mathf.Lerp(0.9f, 0.25f, p);
            return (boom * 0.65f + crackle * 0.55f) * env * 0.85f;
        });

        generatedClips[SfxType.PlayerHurt] = BuildClip("SFX_Hurt", 0.26f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 1.5f);
            float saw = (t * Mathf.Lerp(190f, 82f, p) % 1f) * 2f - 1f;
            float noise = (HashNoise(t * 4200f) * 2f - 1f) * 0.4f;
            return (saw * 0.6f + noise) * env * 0.75f;
        });

        generatedClips[SfxType.ThermalDodge] = BuildClip("SFX_Dodge", 0.24f, (t, p) =>
        {
            float env = Mathf.Sin(p * Mathf.PI);
            float chime = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(480f, 1280f, p) * t);
            float shimmer = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(960f, 1920f, p) * t) * 0.4f;
            return (chime + shimmer) * env * 0.55f;
        });

        generatedClips[SfxType.Jump] = BuildClip("SFX_Jump", 0.13f, (t, p) =>
        {
            float env = 1f - p;
            float freq = Mathf.Lerp(210f, 520f, p * p);
            return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.42f;
        });

        generatedClips[SfxType.Dash] = BuildClip("SFX_Dash", 0.20f, (t, p) =>
        {
            float env = Mathf.Pow(1f - p, 1.4f);
            float jet = (HashNoise(t * 11000f) * 2f - 1f) * 0.55f;
            float whoosh = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(320f, 690f, p) * t) * 0.45f;
            return (jet + whoosh) * env * 0.65f;
        });

        generatedClips[SfxType.AlertSiren] = BuildClip("SFX_Alert", 0.65f, (t, p) =>
        {
            float pulse = p < 0.48f ? 1f : (p > 0.54f ? 1f : 0.1f);
            float localP = (p * 2f) % 1f;
            float freq = Mathf.Lerp(520f, 840f, localP);
            float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)) * 0.35f;
            float sin = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f;
            return (sq + sin) * pulse * (1f - p * 0.25f) * 0.55f;
        });

        generatedClips[SfxType.GateSlide] = BuildClip("SFX_Gate", 0.55f, (t, p) =>
        {
            float clunk = p > 0.85f ? Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.9f : 0f;
            float rumble = Mathf.Sin(2f * Mathf.PI * 68f * t) * 0.45f;
            float hiss = (HashNoise(t * 3000f) * 2f - 1f) * 0.28f;
            float env = p < 0.9f ? 0.85f : (1f - (p - 0.9f) * 10f);
            return (rumble + hiss + clunk) * Mathf.Clamp01(env) * 0.6f;
        });

        generatedClips[SfxType.SteamVent] = BuildClip("SFX_Steam", 0.40f, (t, p) =>
        {
            float env = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
            float hiss = (HashNoise(t * 13000f) * 2f - 1f);
            return hiss * env * 0.38f;
        });

        generatedClips[SfxType.Pickup] = BuildClip("SFX_Pickup", 0.28f, (t, p) =>
        {
            float freq = p < 0.45f ? 660f : 990f;
            float env = 1f - p * 0.85f;
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.65f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.25f) * env * 0.5f;
        });

        generatedClips[SfxType.Checkpoint] = BuildClip("SFX_Checkpoint", 0.45f, (t, p) =>
        {
            float freq = p < 0.33f ? 523.25f : (p < 0.66f ? 659.25f : 783.99f);
            float env = 1f - p * 0.7f;
            return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
        });

        generatedClips[SfxType.TerminalInteract] = BuildClip("SFX_Terminal", 0.34f, (t, p) =>
        {
            float step = Mathf.Floor(p * 5f);
            float freq = 480f + step * 140f;
            float env = 1f - p * 0.5f;
            return Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.48f;
        });

        generatedClips[SfxType.CoreOverload] = BuildClip("SFX_Overload", 1.25f, (t, p) =>
        {
            float freq = Mathf.Lerp(110f, 920f, p * p);
            float hum = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f;
            float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(55f, 180f, p) * t) * 0.4f;
            float crack = (HashNoise(t * 8200f) * 2f - 1f) * p * 0.35f;
            return (hum + sub + crack) * Mathf.Clamp01(p * 1.4f) * 0.65f;
        });
    }

    private static AudioClip BuildClip(string clipName, float durationSeconds, System.Func<float, float, float> generator)
    {
        int sampleCount = Mathf.Max(64, Mathf.RoundToInt(SampleRate * durationSeconds));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / SampleRate;
            float p = (float)i / sampleCount;
            samples[i] = Mathf.Clamp(generator(t, p), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static float HashNoise(float seed)
    {
        return Mathf.Abs(Mathf.Sin(seed * 12.9898f) * 43758.5453f) % 1f;
    }
}
