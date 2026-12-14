using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public class ThermalGrapplePoint2D : MonoBehaviour
{
    private static readonly List<ThermalGrapplePoint2D> AllPoints = new List<ThermalGrapplePoint2D>();
    private static bool isPlayerGrappling;

    [Header("Anclaje de Gancho Magnético ([F])")]
    [SerializeField] private float grappleRange = 17.5f;
    [SerializeField] private float pullDuration = 0.22f;
    [SerializeField] private float exitLaunchY = 14.5f;

    private SpriteRenderer ringRenderer;
    private Transform reticleTransform;
    private TextMesh promptLabel;
    private Light2D anchorLight;
    private PlayerMovement2D cachedPlayer;

    private readonly Color idleOrange = new Color(1f, 0.52f, 0.12f, 1f);
    private readonly Color targetCyan = new Color(0.24f, 0.96f, 1f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AllPoints.Clear();
        isPlayerGrappling = false;
    }

    private void OnEnable()
    {
        if (!AllPoints.Contains(this)) AllPoints.Add(this);
    }

    private void OnDisable()
    {
        AllPoints.Remove(this);
        isPlayerGrappling = false;
    }

    private void OnDestroy()
    {
        AllPoints.Remove(this);
        isPlayerGrappling = false;
        cachedPlayer = null;
    }

    private void Awake()
    {
        BuildAnchorVisual();
    }

    private void Start()
    {
        cachedPlayer = FindFirstObjectByType<PlayerMovement2D>();
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f || isPlayerGrappling)
        {
            SetTargetedVisual(false);
            return;
        }

        if ((CutsceneDirector2D.Instance != null && CutsceneDirector2D.Instance.IsPlayingCutscene) ||
            (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen))
        {
            SetTargetedVisual(false);
            return;
        }

        Transform playerTransform = PlayerStats2D.Instance != null
            ? PlayerStats2D.Instance.transform
            : (cachedPlayer != null ? cachedPlayer.transform : null);

        if (playerTransform == null)
        {
            cachedPlayer = FindFirstObjectByType<PlayerMovement2D>();
            if (cachedPlayer != null) playerTransform = cachedPlayer.transform;
        }

        if (playerTransform == null)
        {
            SetTargetedVisual(false);
            return;
        }

        ThermalGrapplePoint2D best = FindBestCandidateForPlayer(playerTransform.position);
        bool isBest = best == this;
        SetTargetedVisual(isBest);

        if (!isBest) return;

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;

        bool grapplePressed =
            (kb != null && kb.fKey.wasPressedThisFrame) ||
            (mouse != null && mouse.middleButton.wasPressedThisFrame) ||
            (pad != null && pad.rightStickButton.wasPressedThisFrame);

        if (grapplePressed)
        {
            StartCoroutine(ExecuteGrapplePullRoutine(playerTransform));
        }
    }

    private static ThermalGrapplePoint2D FindBestCandidateForPlayer(Vector3 playerPos)
    {
        ThermalGrapplePoint2D best = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < AllPoints.Count; i++)
        {
            ThermalGrapplePoint2D pt = AllPoints[i];
            if (pt == null || !pt.gameObject.activeInHierarchy) continue;

            float d = Vector2.Distance(playerPos, pt.transform.position);
            if (d <= pt.grappleRange && d >= 2.2f && d < bestDist)
            {
                bestDist = d;
                best = pt;
            }
        }

        return best;
    }

    private IEnumerator ExecuteGrapplePullRoutine(Transform player)
    {
        if (player == null) yield break;
        isPlayerGrappling = true;
        SetTargetedVisual(false);

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        float savedGravity = rb != null ? rb.gravityScale : 3.5f;
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
        }

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Dash, 0.9f, 0.08f);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.ThermalDodge, 0.7f, 0.06f);

        GameObject lineObj = new GameObject("MagneticGrappleBeam");
        LineRenderer lr = lineObj.AddComponent<LineRenderer>();
        Shader sprShader = Shader.Find("Sprites/Default");
        if (sprShader != null) lr.material = new Material(sprShader);
        lr.positionCount = 2;
        lr.startWidth = 0.28f;
        lr.endWidth = 0.18f;
        lr.startColor = targetCyan;
        lr.endColor = idleOrange;
        lr.sortingOrder = 24;

        Vector3 startPos = player.position;
        Vector3 endPos = transform.position + Vector3.down * 1.2f;
        float elapsed = 0f;

        while (elapsed < pullDuration && player != null)
        {
            elapsed += Time.deltaTime;
            float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / pullDuration), 2.4f);
            Vector3 next = Vector3.Lerp(startPos, endPos, p);
            player.position = next;

            if (lr != null)
            {
                lr.SetPosition(0, player.position + Vector3.up * 0.8f);
                lr.SetPosition(1, transform.position);
            }
            yield return null;
        }

        if (lineObj != null) Destroy(lineObj);

        if (rb != null)
        {
            rb.gravityScale = savedGravity;
            float horizDir = Mathf.Sign(transform.position.x - startPos.x);
            rb.linearVelocity = new Vector2(horizDir * 8.5f, exitLaunchY);
        }

        ScreenFeedback2D.SpawnSparkBurst(transform.position, targetCyan, 12, 14f);
        TacticalToastManager2D.UnlockFeat("magnetic_grapple", "IMPULSO MAGNÉTICO", "Usaste un anclaje de Gancho Térmico [F] para cruzar el sector");
        isPlayerGrappling = false;
    }

    private void SetTargetedVisual(bool targeted)
    {
        if (ringRenderer != null)
        {
            ringRenderer.color = targeted ? targetCyan : idleOrange;
        }

        if (anchorLight != null)
        {
            anchorLight.color = targeted ? targetCyan : idleOrange;
            anchorLight.intensity = targeted ? 2.1f : 1.15f;
        }

        if (reticleTransform != null)
        {
            reticleTransform.gameObject.SetActive(targeted);
            if (targeted)
            {
                reticleTransform.Rotate(0f, 0f, 140f * Time.deltaTime);
                float pulse = 1.15f + Mathf.Sin(Time.time * 9f) * 0.12f;
                reticleTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        if (promptLabel != null)
        {
            promptLabel.gameObject.SetActive(targeted);
        }
    }

    private void BuildAnchorVisual()
    {
        const int size = 16;
        Texture2D ringTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        ringTex.filterMode = FilterMode.Point;
        Vector2 c = new Vector2(7.5f, 7.5f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                if (d >= 4.2f && d <= 7.2f)
                {
                    ringTex.SetPixel(x, y, d > 6.3f ? new Color(0.12f, 0.14f, 0.18f, 1f) : Color.white);
                }
                else if (d <= 2.0f)
                {
                    ringTex.SetPixel(x, y, Color.white);
                }
                else
                {
                    ringTex.SetPixel(x, y, Color.clear);
                }
            }
        }
        ringTex.Apply();
        Sprite ringSprite = Sprite.Create(ringTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 7f);

        GameObject ringObj = new GameObject("GrappleAnchorPixel");
        ringObj.transform.SetParent(transform, false);
        ringRenderer = ringObj.AddComponent<SpriteRenderer>();
        ringRenderer.sprite = ringSprite;
        ringRenderer.color = idleOrange;
        ringRenderer.sortingOrder = 8;

        GameObject retObj = new GameObject("TargetReticle");
        retObj.transform.SetParent(transform, false);
        reticleTransform = retObj.transform;
        SpriteRenderer retSr = retObj.AddComponent<SpriteRenderer>();
        retSr.sprite = ringSprite;
        retSr.color = new Color(targetCyan.r, targetCyan.g, targetCyan.b, 0.65f);
        retSr.sortingOrder = 9;
        retObj.SetActive(false);

        GameObject lblObj = new GameObject("GrapplePrompt");
        lblObj.transform.SetParent(transform, false);
        lblObj.transform.localPosition = new Vector3(0f, 2.2f, 0f);
        promptLabel = lblObj.AddComponent<TextMesh>();
        promptLabel.text = "[F] GANCHO";
        promptLabel.fontSize = 36;
        promptLabel.characterSize = 0.11f;
        promptLabel.fontStyle = FontStyle.Bold;
        promptLabel.anchor = TextAnchor.MiddleCenter;
        promptLabel.color = targetCyan;
        MeshRenderer mr = lblObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 30;
        lblObj.SetActive(false);

        GameObject lObj = new GameObject("GrappleLight2D");
        lObj.transform.SetParent(transform, false);
        anchorLight = lObj.AddComponent<Light2D>();
        anchorLight.lightType = Light2D.LightType.Point;
        anchorLight.pointLightOuterRadius = 6.8f;
        anchorLight.color = idleOrange;
        anchorLight.intensity = 1.15f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.24f, 0.96f, 1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, grappleRange);
    }
}
