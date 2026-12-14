using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class PlayerAcrobatics2D : MonoBehaviour
{
    [Header("Slam Térmico Aéreo ([S / Abajo + Ataque])")]
    [SerializeField] private float slamFallSpeed = 44f;
    [SerializeField] private float slamImpactRadius = 7.8f;
    [SerializeField] private float slamDamage = 38f;
    [SerializeField] private float slamCooldown = 0.8f;

    [Header("Deslizamiento y Salto en Pared")]
    [SerializeField] private float wallSlideMaxFallSpeed = 5.5f;
    [SerializeField] private float wallJumpForceX = 16.5f;
    [SerializeField] private float wallJumpForceY = 23.5f;
    [SerializeField] private LayerMask wallAndGroundMask;

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private PlayerStats2D playerStats;
    private PlayerMovement2D playerMovement;

    private bool isSlamming;
    private float slamStartedTime;
    private float nextSlamAllowedTime;
    private float trailTimer;
    private float wallSparkTimer;
    private int touchingWallDir;
    private bool isWallSliding;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<Collider2D>();
        playerStats = GetComponent<PlayerStats2D>();
        playerMovement = GetComponent<PlayerMovement2D>();

        if (wallAndGroundMask.value == 0)
        {
            int ground = LayerMask.GetMask("Ground");
            wallAndGroundMask = ground != 0 ? ground : (LayerMask)(1 << 6);
        }
    }

    private void Update()
    {
        if (Time.timeScale <= 0.001f) return;
        if (playerMovement != null && !playerMovement.enabled) return;
        if (DialogueManagerZZZ.Instance != null && DialogueManagerZZZ.Instance.IsDialogueOpen) return;

        bool grounded = CheckIsGrounded(out float groundDist);

        if (isSlamming)
        {
            trailTimer += Time.deltaTime;
            if (trailTimer >= 0.03f)
            {
                trailTimer = 0f;
                ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(1f, 0.52f, 0.12f, 1f), 3, 7f);
            }

            if (grounded || Time.time - slamStartedTime > 1.15f)
            {
                FinishSlamImpact(grounded);
            }
            return;
        }

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        var pad = Gamepad.current;

        bool holdingDown =
            (kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed)) ||
            (pad != null && (pad.leftStick.y.ReadValue() < -0.55f || pad.dpad.down.isPressed));

        bool attackPressed =
            (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
            (kb != null && kb.jKey.wasPressedThisFrame) ||
            (pad != null && pad.buttonWest.wasPressedThisFrame);

        if (!grounded && groundDist > 2.0f && holdingDown && attackPressed && Time.time >= nextSlamAllowedTime)
        {
            StartThermalSlam();
            return;
        }

        UpdateWallSlideAndWallJump(grounded, kb, pad);
    }

    private void FixedUpdate()
    {
        if (isSlamming)
        {
            rb.linearVelocity = new Vector2(0f, -slamFallSpeed);
        }
        else if (isWallSliding && rb.linearVelocity.y < -wallSlideMaxFallSpeed)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -wallSlideMaxFallSpeed);
        }
    }

    private void StartThermalSlam()
    {
        isSlamming = true;
        isWallSliding = false;
        slamStartedTime = Time.time;
        nextSlamAllowedTime = Time.time + slamCooldown;
        rb.linearVelocity = new Vector2(0f, -slamFallSpeed);
        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Dash, 0.9f, 0.05f);
    }

    private void FinishSlamImpact(bool hitGround)
    {
        isSlamming = false;
        if (!hitGround) return;

        Bounds b = bodyCollider.bounds;
        Vector3 impactPos = new Vector3(b.center.x, b.min.y + 0.4f, 0f);

        ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.HeavyFinisher, 1f, 0.03f);
        ScreenFeedback2D.Shake(0.54f);
        ScreenFeedback2D.Hitstop(0.045f, 0.09f);
        PixelArtSpriteFactory2D.SpawnPixelExplosion(impactPos + Vector3.up * 0.8f, 2.25f);
        ScreenFeedback2D.SpawnSparkBurst(impactPos, new Color(1f, 0.50f, 0.10f, 1f), 20, 19f);

        Collider2D[] hits = Physics2D.OverlapCircleAll(impactPos, slamImpactRadius);
        HashSet<GameObject> processed = new HashSet<GameObject>();
        int enemiesHit = 0;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];
            if (col == null || col.transform.root == transform.root) continue;

            ThermalEnemyUnit2D unit = col.GetComponentInParent<ThermalEnemyUnit2D>();
            if (unit != null && processed.Add(unit.gameObject))
            {
                enemiesHit++;
                bool killed = unit.ApplyPlayerAttack(slamDamage, impactPos, heavyImpact: true);
                if (playerStats != null) playerStats.RegisterCombatHit(slamDamage, isMelee: true, killedTarget: killed);
                continue;
            }

            EnemyPatrol2D patrol = col.GetComponentInParent<EnemyPatrol2D>();
            if (patrol != null && processed.Add(patrol.gameObject))
            {
                enemiesHit++;
                patrol.TakeDamage(slamDamage);
                if (playerStats != null) playerStats.RegisterCombatHit(slamDamage, isMelee: true, killedTarget: false);
                continue;
            }

            IThermalReactiveTarget2D reactive = col.GetComponentInParent<IThermalReactiveTarget2D>();
            if (reactive != null)
            {
                GameObject key = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
                if (processed.Add(key))
                {
                    reactive.OnThermalWeaponHit(slamDamage, impactPos, isMelee: true);
                }
            }
        }

        if (enemiesHit > 0)
        {
            TacticalToastManager2D.UnlockFeat("meteor_slam", "METEORO TÉRMICO", "Aplastaste fuerzas de CIBER-SEC con un Slam Aéreo [S + Ataque]");
        }
    }

    private void UpdateWallSlideAndWallJump(bool grounded, Keyboard kb, Gamepad pad)
    {
        if (grounded)
        {
            isWallSliding = false;
            touchingWallDir = 0;
            return;
        }

        float inputX = 0f;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) inputX -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) inputX += 1f;
        }
        if (pad != null)
        {
            float sx = pad.leftStick.x.ReadValue();
            if (Mathf.Abs(sx) > 0.3f) inputX = Mathf.Sign(sx);
        }

        touchingWallDir = DetectAdjacentWall();
        isWallSliding = touchingWallDir != 0 && rb.linearVelocity.y < -0.5f && Mathf.Sign(inputX) == touchingWallDir && Mathf.Abs(inputX) > 0.1f;

        if (isWallSliding)
        {
            wallSparkTimer += Time.deltaTime;
            if (wallSparkTimer >= 0.08f)
            {
                wallSparkTimer = 0f;
                Bounds b = bodyCollider.bounds;
                Vector3 contact = new Vector3(b.center.x + touchingWallDir * b.extents.x, b.center.y - 1.2f, 0f);
                ScreenFeedback2D.SpawnSparkBurst(contact, new Color(1f, 0.65f, 0.2f, 1f), 2, 5f);
            }

            bool jumpPressed =
                (kb != null && kb.spaceKey.wasPressedThisFrame) ||
                (pad != null && pad.buttonSouth.wasPressedThisFrame);

            if (jumpPressed)
            {
                isWallSliding = false;
                rb.linearVelocity = new Vector2(-touchingWallDir * wallJumpForceX, wallJumpForceY);
                ThermalAudioSFX2D.Play(ThermalAudioSFX2D.SfxType.Jump, 0.8f, 0.06f);
                ScreenFeedback2D.SpawnSparkBurst(transform.position, new Color(0.25f, 0.94f, 1f, 1f), 8, 10f);
            }
        }
    }

    private bool CheckIsGrounded(out float distanceToGround)
    {
        Bounds b = bodyCollider.bounds;
        Vector2 origin = new Vector2(b.center.x, b.min.y + 0.25f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 12f, wallAndGroundMask);
        if (hit.collider != null)
        {
            distanceToGround = hit.distance;
            return hit.distance <= 0.75f;
        }

        distanceToGround = 99f;
        return false;
    }

    private int DetectAdjacentWall()
    {
        Bounds b = bodyCollider.bounds;
        Vector2 center = b.center;
        float reach = b.extents.x + 0.42f;

        if (Physics2D.Raycast(center, Vector2.right, reach, wallAndGroundMask).collider != null) return 1;
        if (Physics2D.Raycast(center, Vector2.left, reach, wallAndGroundMask).collider != null) return -1;
        return 0;
    }
}
