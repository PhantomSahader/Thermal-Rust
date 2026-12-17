using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CharacterVoiceSystem2D : MonoBehaviour
{
    public static CharacterVoiceSystem2D Instance { get; private set; }

    public enum VoiceSpeaker
    {
        Vesper,
        Kael,
        Chispa02
    }

    [Header("Clips Opcionales de Vesper (Assets/Audio/Voice)")]
    [SerializeField] private AudioClip[] vesperJumpClips;
    [SerializeField] private AudioClip[] vesperDashClips;
    [SerializeField] private AudioClip[] vesperAttackClips;
    [SerializeField] private AudioClip[] vesperParryClips;
    [SerializeField] private AudioClip[] vesperFusionClips;
    [SerializeField] private AudioClip[] vesperHurtClips;
    [SerializeField] private AudioClip[] vesperDialogueClips;

    [Header("Clips Opcionales de Kael (Assets/Audio/Voice)")]
    [SerializeField] private AudioClip[] kaelDialogueClips;

    [Header("Clips Opcionales de CHISPA-02")]
    [SerializeField] private AudioClip[] chispaDialogueClips;

    [Header("Ajustes de Voz Procedural")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVoiceVolume = 0.72f;
    [SerializeField] private float dialogueSyllableInterval = 0.055f;
    [SerializeField] private float actionVoiceCooldown = 0.22f;

    private AudioSource voiceSource;
    private DialogueManagerZZZ cachedDialogueManager;
    private Text cachedSpeakerNameText;
    private Text cachedBodyText;

    private int lastBodyLength;
    private float nextDialogueBlipTime;
    private float nextActionVoiceTime;
    private bool wasDialogueOpen;

    private AudioClip[] proceduralVesperSyllables;
    private AudioClip[] proceduralKaelSyllables;
    private AudioClip[] proceduralChispaSyllables;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoAttachInSectorAbierto()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.IsValid() && active.name == "03_Virtropolis_SectorAbierto")
        {
            EnsureInstance();
        }
    }

    public static CharacterVoiceSystem2D EnsureInstance()
    {
        if (Instance != null) return Instance;
        Instance = FindFirstObjectByType<CharacterVoiceSystem2D>();
        if (Instance == null)
        {
            GameObject obj = new GameObject("CharacterVoiceSystem_Manager");
            Instance = obj.AddComponent<CharacterVoiceSystem2D>();
        }
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        voiceSource.spatialBlend = 0f;

        BuildProceduralVoiceBanks();
    }

    private void Update()
    {
        SyncDialogueVoice();
    }

    private void SyncDialogueVoice()
    {
        if (cachedDialogueManager == null)
        {
            cachedDialogueManager = DialogueManagerZZZ.Instance ?? FindFirstObjectByType<DialogueManagerZZZ>();
            if (cachedDialogueManager == null) return;
        }

        bool isOpen = cachedDialogueManager.IsDialogueOpen;
        if (!isOpen)
        {
            wasDialogueOpen = false;
            lastBodyLength = 0;
            return;
        }

        if (!wasDialogueOpen)
        {
            wasDialogueOpen = true;
            lastBodyLength = 0;
            CacheDialogueTextComponents();
        }

        if (cachedBodyText == null)
        {
            CacheDialogueTextComponents();
            if (cachedBodyText == null) return;
        }

        string currentText = cachedBodyText.text ?? string.Empty;
        if (currentText.Length < lastBodyLength)
        {
            lastBodyLength = 0;
        }

        if (currentText.Length > lastBodyLength)
        {
            char latestChar = currentText[currentText.Length - 1];
            lastBodyLength = currentText.Length;

            if (!char.IsWhiteSpace(latestChar) && Time.unscaledTime >= nextDialogueBlipTime)
            {
                nextDialogueBlipTime = Time.unscaledTime + dialogueSyllableInterval;
                VoiceSpeaker speaker = ResolveSpeaker(cachedSpeakerNameText != null ? cachedSpeakerNameText.text : string.Empty);
                PlayDialogueSyllable(speaker, latestChar);
            }
        }
    }

    private void CacheDialogueTextComponents()
    {
        if (cachedDialogueManager == null) return;

        Text[] texts = cachedDialogueManager.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Text t = texts[i];
            if (t == null) continue;
            string n = t.gameObject.name.ToLowerInvariant();
            if (n.Contains("speaker") || n.Contains("name"))
            {
                cachedSpeakerNameText = t;
            }
            else if (n.Contains("body") || n.Contains("dialogue") || n.Contains("text"))
            {
                if (cachedBodyText == null || t.fontSize >= 18)
                {
                    cachedBodyText = t;
                }
            }
        }
    }

    private static VoiceSpeaker ResolveSpeaker(string speakerName)
    {
        if (string.IsNullOrEmpty(speakerName)) return VoiceSpeaker.Vesper;
        string upper = speakerName.ToUpperInvariant();
        if (upper.Contains("KAEL")) return VoiceSpeaker.Kael;
        if (upper.Contains("CHISPA")) return VoiceSpeaker.Chispa02;
        return VoiceSpeaker.Vesper;
    }

    public void PlayDialogueSyllable(VoiceSpeaker speaker, char characterHint = 'a')
    {
        AudioClip[] customClips = speaker == VoiceSpeaker.Kael
            ? kaelDialogueClips
            : (speaker == VoiceSpeaker.Chispa02 ? chispaDialogueClips : vesperDialogueClips);

        if (HasValidClips(customClips))
        {
            PlayClip(customClips, 0.72f, 0.06f);
            return;
        }

        AudioClip[] bank = speaker == VoiceSpeaker.Kael
            ? proceduralKaelSyllables
            : (speaker == VoiceSpeaker.Chispa02 ? proceduralChispaSyllables : proceduralVesperSyllables);

        if (bank != null && bank.Length > 0)
        {
            int idx = Mathf.Abs(characterHint) % bank.Length;
            float pitchJitter = speaker == VoiceSpeaker.Chispa02 ? Random.Range(0.95f, 1.12f) : Random.Range(0.96f, 1.05f);
            voiceSource.pitch = pitchJitter;
            voiceSource.PlayOneShot(bank[idx], masterVoiceVolume * 0.52f);
        }
    }

    public static void PlayVesperJump()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperJumpClips, 0, 0.58f, 1.08f);
    }

    public static void PlayVesperDash()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperDashClips, 1, 0.65f, 1.12f);
    }

    public static void PlayVesperAttack()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperAttackClips, 2, 0.68f, 1.02f);
    }

    public static void PlayVesperParry()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperParryClips, 3, 0.82f, 1.16f);
    }

    public static void PlayVesperFusion()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperFusionClips, 4, 0.90f, 0.96f);
    }

    public static void PlayVesperHurt()
    {
        if (Instance == null) return;
        Instance.PlayActionVoice(Instance.vesperHurtClips, 5, 0.80f, 0.88f);
    }

    private void PlayActionVoice(AudioClip[] customClips, int fallbackIndex, float volumeScale, float basePitch)
    {
        if (Time.unscaledTime < nextActionVoiceTime) return;
        nextActionVoiceTime = Time.unscaledTime + actionVoiceCooldown;

        if (HasValidClips(customClips))
        {
            PlayClip(customClips, volumeScale, 0.05f);
            return;
        }

        if (proceduralVesperSyllables != null && proceduralVesperSyllables.Length > 0)
        {
            int idx = Mathf.Abs(fallbackIndex) % proceduralVesperSyllables.Length;
            voiceSource.pitch = basePitch + Random.Range(-0.04f, 0.04f);
            voiceSource.PlayOneShot(proceduralVesperSyllables[idx], masterVoiceVolume * volumeScale * 0.55f);
        }
    }

    private void PlayClip(AudioClip[] clips, float volumeScale, float pitchVariance)
    {
        AudioClip chosen = clips[Random.Range(0, clips.Length)];
        if (chosen == null) return;
        voiceSource.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
        voiceSource.PlayOneShot(chosen, masterVoiceVolume * volumeScale);
    }

    private static bool HasValidClips(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return false;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) return true;
        }
        return false;
    }

    private void BuildProceduralVoiceBanks()
    {
        proceduralVesperSyllables = new AudioClip[]
        {
            CreateVoiceSyllableClip("Vesper_Syl0", 225f, 255f, 0.065f, 0),
            CreateVoiceSyllableClip("Vesper_Syl1", 240f, 215f, 0.070f, 0),
            CreateVoiceSyllableClip("Vesper_Syl2", 255f, 275f, 0.060f, 0),
            CreateVoiceSyllableClip("Vesper_Syl3", 210f, 235f, 0.075f, 0),
            CreateVoiceSyllableClip("Vesper_Syl4", 265f, 240f, 0.065f, 0),
            CreateVoiceSyllableClip("Vesper_Syl5", 195f, 170f, 0.080f, 0)
        };

        proceduralKaelSyllables = new AudioClip[]
        {
            CreateVoiceSyllableClip("Kael_Syl0", 122f, 112f, 0.075f, 1),
            CreateVoiceSyllableClip("Kael_Syl1", 134f, 125f, 0.070f, 1),
            CreateVoiceSyllableClip("Kael_Syl2", 115f, 104f, 0.080f, 1),
            CreateVoiceSyllableClip("Kael_Syl3", 142f, 130f, 0.068f, 1)
        };

        proceduralChispaSyllables = new AudioClip[]
        {
            CreateVoiceSyllableClip("Chispa_Syl0", 620f, 760f, 0.048f, 2),
            CreateVoiceSyllableClip("Chispa_Syl1", 740f, 580f, 0.045f, 2),
            CreateVoiceSyllableClip("Chispa_Syl2", 540f, 690f, 0.050f, 2),
            CreateVoiceSyllableClip("Chispa_Syl3", 810f, 880f, 0.042f, 2)
        };
    }

    // timbreMode: 0 = Vesper (medio-cálido), 1 = Kael (grave), 2 = CHISPA-02 (electrónico)
    private static AudioClip CreateVoiceSyllableClip(string clipName, float startFreq, float endFreq, float duration, int timbreMode)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(128, Mathf.RoundToInt(sampleRate * duration));
        float[] data = new float[sampleCount];

        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float env = Mathf.Sin(t * Mathf.PI);
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += freq / sampleRate;

            float wave;
            if (timbreMode == 2)
            {
                // Electrónico: pulso cuadrado suavizado + armónico agudo
                float sq = Mathf.Sin(phase * Mathf.PI * 2f) >= 0f ? 0.7f : -0.7f;
                wave = sq * 0.65f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.35f;
            }
            else if (timbreMode == 1)
            {
                // Grave cálido: fundamental + segundo armónico suave
                wave = Mathf.Sin(phase * Mathf.PI * 2f) * 0.78f + Mathf.Sin(phase * Mathf.PI * 4f) * 0.22f;
            }
            else
            {
                // Medio-cálido: seno + triángulo suave
                float tri = 2f * Mathf.Abs(2f * (phase - Mathf.Floor(phase + 0.5f))) - 1f;
                wave = Mathf.Sin(phase * Mathf.PI * 2f) * 0.65f + tri * 0.35f;
            }

            data[i] = wave * env * 0.42f;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
