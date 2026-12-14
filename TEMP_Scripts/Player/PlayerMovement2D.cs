using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
public class PlayerMovement2D : MonoBehaviour
{
    [Header("Sprites de Animación")]
    [SerializeField] private Sprite idleSprite;
    [SerializeField] private Sprite walkSprite;
    [SerializeField] private Sprite[] runSprites;
    [SerializeField] private Sprite jumpSprite;

    [Header("Movimiento e Inercia")]
    [SerializeField] private float walkSpeed = 6.5f;
    [SerializeField] private float moveSpeed = 15f;
    [SerializeField] private float acceleration = 65f;
    [SerializeField] private float deceleration = 75f;
    [SerializeField] private float runAnimFps = 10f;

    [Header("Salto, Doble Salto y Gravedad")]
    [SerializeField] private float jumpForce = 24f;
    [SerializeField] private float fallGravityMultiplier = 2.1f;
    [SerializeField] private int maxJumps = 2;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.85f;
    [SerializeField] private LayerMask groundLayer;

    [Header("Dash Térmico")]
    [SerializeField] private float dashSpeed = 38f;
    [SerializeField] private float dashDuration = 0.18f;
    [SerializeField] private float dashCooldown = 2.0f;
    [SerializeField] private Color dashTint = new Color(1f, 0.55f, 0.15f, 1f);

    [Header("Fluidez Visual (Juice)")]
    [SerializeField] private float runTiltAngle = 10f;
    [SerializeField] private float runBobSpeed = 18f;
    [SerializeField] private float runBobAmount = 0.045f;
    [SerializeField] private float idleBreatheSpeed = 3f;
    [SerializeField] private float idleBreatheAmount = 0.025f;

    [Header("Comodidad de Plataformeo (QoL)")]
    [SerializeField] private float coyoteTimeDuration = 0.13f;
    [SerializeField] private float jumpBufferDuration = 0.14f;
    [Range(0.3f, 0.9f)]
    [SerializeField] private float jumpReleaseVelocityCut = 0.55f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Sprite dustSprite;
    private Vector3 baseScale;
    private Vector2 currentScaleMultiplier = Vector2.one;

    private float moveInput;
    private bool isWalkingMode;
    private float currentSpeedX;
    private float runAnimTimer;
    private int runFrameIndex;
    private float stepDustTimer;

    private int jumpsRemaining;
    private bool isGrounded;
    private bool wasGrounded;
    private bool facingRight = true;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private float externalSpeedMultiplier = 1f;

    private bool isDashing;
    private bool canDash = true;
    public bool IsInvulnerable { get; private set; }
    public bool FacingRight => facingRight;

    public void SetExternalSpeedMultiplier(float multiplier)
    {
        externalSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 2f);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb.freezeRotation = true;
        baseScale = transform.localScale;
        CreateDustSprite();
    }

    private void Update()
    {
        if (!isDashing)
        {
            ReadInputs();
            HandleFlip();
        }

        UpdateCharacterSprite();
        AnimateProceduralJuice();
    }

    private void FixedUpdate()
    {
        CheckGround();

        if (isDashing) return;

        float maxTargetSpeed = (isWalkingMode ? walkSpeed : moveSpeed) * externalSpeedMultiplier;
        float targetSpeed = moveInput * maxTargetSpeed;
        float accelRate = Mathf.Abs(targetSpeed) > 0.01f ? acceleration : deceleration;
        currentSpeedX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeed, accelRate * Time.fixedDeltaTime);

        rb.linearVelocity = new Vector2(currentSpeedX, rb.linearVelocity.y);

        if (rb.linearVelocity.y < 0f)
        {
            rb.linearVelocity += Vector2.up * (Physics2D.gravity.y * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime);
        }
    }

    private void ReadInputs()
    {
        if (Time.timeScale <= 0.001f)
        {
            moveInput = 0f;
            return;
        }

        if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen)
        {
            moveInput = 0f;
            return;
        }

        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        if (keyboard == null && gamepad == null) return;

        float kbAxis = 0f;
        if (keyboard != null)
        {
            float left = (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) ? -1f : 0f;
            float right = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) ? 1f : 0f;
            kbAxis = left + right;
        }

        float padAxis = 0f;
        if (gamepad != null)
        {
            float stickX = gamepad.leftStick.x.ReadValue();
            float dpadX = gamepad.dpad.x.ReadValue();
            padAxis = Mathf.Abs(stickX) > 0.2f ? stickX : (Mathf.Abs(dpadX) > 0.2f ? Mathf.Sign(dpadX) : 0f);
        }

        moveInput = Mathf.Clamp(kbAxis + padAxis, -1f, 1f);

        // Mantener Ctrl Izquierdo o C activa la caminata normal
        isWalkingMode = (keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed)) ||
                        (gamepad != null && Mathf.Abs(padAxis) > 0.15f && Mathf.Abs(padAxis) < 0.55f && Mathf.Abs(kbAxis) < 0.01f);

        bool jumpPressed = (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) ||
                           (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

        bool jumpReleased = (keyboard != null && keyboard.spaceKey.wasReleasedThisFrame) ||
                            (gamepad != null && gamepad.buttonSouth.wasReleasedThisFrame);

        if (jumpPressed)
        {
            jumpBufferTimer = jumpBufferDuration;
        }
        else if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        if (isGrounded)
        {
            coyoteTimer = coyoteTimeDuration;
        }
        else if (coyoteTimer > 0f)
        {
            coyoteTimer -= Time.deltaTime;
        }

        bool canUseCoyoteFirstJump = coyoteTimer > 0f && jumpsRemaining == maxJumps;
        if (jumpBufferTimer > 0f && (canUseCoyoteFirstJump || jumpsRemaining > 0))
        {
            // Si cayó de un borde fuera de Coyote Time sin haber saltado, consume el primer salto y deja el aéreo
            if (!isGrounded && coyoteTimer <= 0f && jumpsRemaining == maxJumps)
            {
                jumpsRemaining = Mathf.Max(1, maxJumps - 1);
            }

            ExecuteJump();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
        }

        // Salto de altura variable: soltar Espacio temprano recorta suavemente el impulso vertical
        if (jumpReleased && rb.linearVelocity.y > 4f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpReleaseVelocityCut);
        }

        bool dashPressed = (keyboard != null && (keyboard.leftShiftKey.wasPressedThisFrame || keyboard.kKey.wasPressedThisFrame)) ||
                           (gamepad != null && (gamepad.rightShoulder.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame || gamepad.rightTrigger.wasPressedThisFrame));

        if (dashPressed && canDash)
        {
            ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Dash, 0.85f, 0.05f);
            StartCoroutine(PerformThermalDash());
        }
    }

    private void ExecuteJump()
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        jumpsRemaining = Mathf.Max(0, jumpsRemaining - 1);
        currentScaleMultiplier = new Vector2(0.86f, 1.14f);
        SpawnDustBurst(4);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Jump, 0.65f, 0.08f);
    }

    private void CheckGround()
    {
        if (groundCheck == null) return;

        wasGrounded = isGrounded;
        isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        if (isGrounded && !wasGrounded && rb.linearVelocity.y <= 0.1f)
        {
            currentScaleMultiplier = new Vector2(1.16f, 0.85f);
            SpawnDustBurst(5);
        }

        if (isGrounded && rb.linearVelocity.y <= 0.05f)
        {
            jumpsRemaining = maxJumps;
        }
    }

    private void HandleFlip()
    {
        if (moveInput > 0 && !facingRight)
        {
            facingRight = true;
            spriteRenderer.flipX = false;
            if (isGrounded && !isWalkingMode) SpawnDustBurst(3);
        }
        else if (moveInput < 0 && facingRight)
        {
            facingRight = false;
            spriteRenderer.flipX = true;
            if (isGrounded && !isWalkingMode) SpawnDustBurst(3);
        }
    }

    private void UpdateCharacterSprite()
    {
        float absSpeed = Mathf.Abs(rb.linearVelocity.x);

        if (isDashing)
        {
            if (runSprites != null && runSprites.Length > 0) spriteRenderer.sprite = runSprites[0];
            return;
        }

        if (!isGrounded)
        {
            if (jumpSprite != null) spriteRenderer.sprite = jumpSprite;
            else if (runSprites != null && runSprites.Length > 0) spriteRenderer.sprite = runSprites[0];
            return;
        }

        if (absSpeed < 1.0f)
        {
            if (idleSprite != null) spriteRenderer.sprite = idleSprite;
            runAnimTimer = 0f;
            runFrameIndex = 0;
        }
        else if ((isWalkingMode || absSpeed <= walkSpeed + 0.5f) && walkSprite != null)
        {
            spriteRenderer.sprite = walkSprite;
        }
        else if (runSprites != null && runSprites.Length > 0)
        {
            runAnimTimer += Time.deltaTime * (absSpeed / moveSpeed);
            if (runAnimTimer >= 1f / runAnimFps)
            {
                runAnimTimer = 0f;
                runFrameIndex = (runFrameIndex + 1) % runSprites.Length;
            }
            spriteRenderer.sprite = runSprites[runFrameIndex];

            stepDustTimer += Time.deltaTime;
            if (stepDustTimer >= 0.22f)
            {
                stepDustTimer = 0f;
                SpawnDustBurst(1);
            }
        }
    }

    private void AnimateProceduralJuice()
    {
        currentScaleMultiplier = Vector2.Lerp(currentScaleMultiplier, Vector2.one, Time.deltaTime * 14f);

        float speedRatio = Mathf.Clamp01(Mathf.Abs(rb.linearVelocity.x) / moveSpeed);
        float targetTilt = 0f;
        float extraScaleY = 0f;

        if (isDashing)
        {
            targetTilt = facingRight ? -14f : 14f;
        }
        else if (!isGrounded)
        {
            targetTilt = Mathf.Clamp(rb.linearVelocity.y * 0.5f, -12f, 12f) * (facingRight ? 1f : -1f);
        }
        else if (speedRatio > 0.08f)
        {
            float dir = Mathf.Sign(rb.linearVelocity.x);
            float tiltScale = isWalkingMode ? 0.35f : 1f;
            float bobSpeed = isWalkingMode ? runBobSpeed * 0.65f : runBobSpeed;
            float bobAmount = isWalkingMode ? runBobAmount * 0.5f : runBobAmount;

            targetTilt = -dir * runTiltAngle * speedRatio * tiltScale;
            extraScaleY = Mathf.Abs(Mathf.Sin(Time.time * bobSpeed)) * bobAmount * speedRatio;
        }
        else
        {
            extraScaleY = Mathf.Sin(Time.time * idleBreatheSpeed) * idleBreatheAmount;
        }

        Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetTilt);
        transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, Time.deltaTime * 16f);

        transform.localScale = new Vector3(
            baseScale.x * currentScaleMultiplier.x,
            baseScale.y * (currentScaleMultiplier.y + extraScaleY),
            baseScale.z
        );
    }

    private IEnumerator PerformThermalDash()
    {
        canDash = false;
        isDashing = true;
        IsInvulnerable = true;

        float originalGravity = rb.gravityScale;
        rb.gravityScale = 0f;
        spriteRenderer.color = dashTint;
        currentScaleMultiplier = new Vector2(1.22f, 0.82f);

        float dashDirection = facingRight ? 1f : -1f;
        rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);

        float elapsed = 0f;
        float ghostTimer = 0f;
        while (elapsed < dashDuration)
        {
            elapsed += Time.deltaTime;
            ghostTimer += Time.deltaTime;
            if (ghostTimer >= 0.04f)
            {
                SpawnDashGhost();
                ghostTimer = 0f;
            }
            yield return null;
        }

        rb.gravityScale = originalGravity;
        spriteRenderer.color = Color.white;
        rb.linearVelocity = new Vector2(dashDirection * moveSpeed * 0.6f, rb.linearVelocity.y);
        isDashing = false;
        IsInvulnerable = false;

        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    private void SpawnDashGhost()
    {
        GameObject ghost = new GameObject("DashGhost");
        ghost.transform.SetPositionAndRotation(transform.position, transform.rotation);
        ghost.transform.localScale = transform.localScale;

        SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
        sr.sprite = spriteRenderer.sprite;
        sr.flipX = spriteRenderer.flipX;
        sr.sortingLayerID = spriteRenderer.sortingLayerID;
        sr.sortingOrder = spriteRenderer.sortingOrder - 1;
        sr.color = new Color(1f, 0.45f, 0.1f, 0.65f);

        StartCoroutine(FadeAndDestroy(sr, Vector2.zero, 0.22f));
    }

    private void SpawnDustBurst(int count)
    {
        if (groundCheck == null || dustSprite == null) return;

        for (int i = 0; i < count; i++)
        {
            GameObject dust = new GameObject("BootDust");
            Vector3 offset = new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0f, 0.25f), 0f);
            dust.transform.position = groundCheck.position + offset;
            float size = Random.Range(0.18f, 0.35f);
            dust.transform.localScale = new Vector3(size, size, 1f);

            SpriteRenderer sr = dust.AddComponent<SpriteRenderer>();
            sr.sprite = dustSprite;
            sr.sortingLayerID = spriteRenderer.sortingLayerID;
            sr.sortingOrder = spriteRenderer.sortingOrder + 1;
            sr.color = new Color(0.85f, 0.82f, 0.78f, 0.7f);

            Vector2 drift = new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(0.8f, 2.2f));
            StartCoroutine(FadeAndDestroy(sr, drift, 0.3f));
        }
    }

    private IEnumerator FadeAndDestroy(SpriteRenderer sr, Vector2 velocity, float duration)
    {
        float t = 0f;
        Color startColor = sr.color;
        while (t < duration && sr != null)
        {
            t += Time.deltaTime;
            sr.transform.position += (Vector3)(velocity * Time.deltaTime);
            float alpha = Mathf.Lerp(startColor.a, 0f, t / duration);
            sr.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
            yield return null;
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    private void CreateDustSprite()
    {
        Texture2D tex = new Texture2D(4, 4);
        Color[] colors = new Color[16];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        tex.SetPixels(colors);
        tex.Apply();
        dustSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}