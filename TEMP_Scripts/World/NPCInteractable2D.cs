using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SpriteRenderer))]
public class NPCInteractable2D : MonoBehaviour
{
    [Header("Identidad y Retrato")]
    [SerializeField] private string characterName = "Kael - Técnico de Calderas";
    [SerializeField] private Sprite portraitSprite;

    [Header("Líneas de Diálogo")]
    [TextArea(2, 4)]
    [SerializeField]
    private string[] dialogueLines = new string[]
    {
        "¿Una hoja térmica que también dispara pulsos? Buen truco para recortar gastos, Vesper...",
        "En este sector también nos congelaron el presupuesto de renderizado hasta el próximo reinicio diario.",
        "Ten cuidado más adelante: las patrullas de CIBER-SEC ya bloquearon el acceso al núcleo."
    };

    [Header("Interacción y Animación")]
    [SerializeField] private float interactRadius = 6f;
    [SerializeField] private float promptPaddingAboveHead = 0.6f;

    private SpriteRenderer spriteRenderer;
    private GameObject promptObj;
    private Transform playerTransform;
    private bool playerInRange;
    private Vector3 baseScale;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseScale = transform.localScale;

        if (portraitSprite == null)
        {
            portraitSprite = spriteRenderer.sprite;
        }

        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;

        CreateFloatingPrompt();
    }

    private void Start()
    {
        PlayerMovement2D player = FindFirstObjectByType<PlayerMovement2D>();
        if (player != null)
        {
            playerTransform = player.transform;
        }
    }

    private void Update()
    {
        // Animación idle viva: respiración marcada + micro-balanceo corporal
        float breathe = Mathf.Sin(Time.time * 3.2f) * 0.035f;
        float sway = Mathf.Sin(Time.time * 1.6f) * 1.5f;
        transform.localScale = new Vector3(
            baseScale.x * (1f - breathe * 0.4f),
            baseScale.y * (1f + breathe),
            baseScale.z
        );
        transform.rotation = Quaternion.Euler(0f, 0f, sway);

        if (playerTransform == null) return;

        // Detección por distancia directa
        float dist = Vector2.Distance(transform.position, playerTransform.position);
        bool currentlyNear = dist <= interactRadius;

        if (currentlyNear != playerInRange)
        {
            playerInRange = currentlyNear;
            if (!playerInRange)
            {
                if (promptObj != null) promptObj.SetActive(false);
                if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen)
                {
                    DialogueManagerZZZ.Instance.CloseDialogue();
                }
            }
        }

        if (!playerInRange) return;

        // Girar hacia Vesper
        spriteRenderer.flipX = playerTransform.position.x < transform.position.x;

        // Mantener el aviso [E] Hablar flotando justo encima de su cabeza
        if (promptObj != null)
        {
            bool dialogueClosed = DialogueManagerZZZ.Instance == null || !DialogueManagerZZZ.Instance.IsDialogueOpen;
            promptObj.SetActive(dialogueClosed);

            if (dialogueClosed)
            {
                float headY = spriteRenderer.bounds.max.y + promptPaddingAboveHead;
                float bob = Mathf.Sin(Time.time * 5f) * 0.12f;
                promptObj.transform.position = new Vector3(transform.position.x, headY + bob, transform.position.z);
                promptObj.transform.rotation = Quaternion.identity;
            }
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool interactPressed =
            (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
            (gamepad != null && (gamepad.buttonNorth.wasPressedThisFrame || gamepad.dpad.up.wasPressedThisFrame));

        if (interactPressed && Time.timeScale > 0.001f)
        {
            if (DialogueManagerZZZ.Instance != null && !DialogueManagerZZZ.Instance.IsDialogueOpen)
            {
                if (promptObj != null) promptObj.SetActive(false);
                DialogueManagerZZZ.Instance.StartDialogue(characterName, portraitSprite, dialogueLines);
            }
        }
    }

    private void CreateFloatingPrompt()
    {
        promptObj = new GameObject("InteractPrompt");
        promptObj.transform.SetParent(transform);

        TextMesh tm = promptObj.AddComponent<TextMesh>();
        tm.text = "[E] Hablar";
        tm.fontSize = 40;
        tm.characterSize = 0.12f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(1f, 0.55f, 0.12f, 1f);

        MeshRenderer mr = promptObj.GetComponent<MeshRenderer>();
        mr.sortingLayerID = spriteRenderer.sortingLayerID;
        mr.sortingOrder = spriteRenderer.sortingOrder + 10;

        promptObj.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.55f, 0.12f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, interactRadius);
    }
}