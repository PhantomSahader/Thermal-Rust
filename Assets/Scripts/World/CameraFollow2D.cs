using UnityEngine;

public class CameraFollow2D : MonoBehaviour
{
    [Header("Objetivo y Suavizado")]
    [SerializeField] private Transform target;
    [SerializeField] private SpriteRenderer targetSprite;
    [SerializeField] private Vector3 baseOffset = new Vector3(0f, 2.2f, -10f);
    [SerializeField] private float lookAheadX = 2.5f;
    [SerializeField] private float smoothTime = 0.16f;

    [Header("Límites de Escena (Opcional)")]
    [SerializeField] private bool clampY = true;
    [SerializeField] private float minY = 1.5f;
    [SerializeField] private float maxY = 25f;

    private Vector3 velocity = Vector3.zero;
    private float currentLookAhead;

    private void LateUpdate()
    {
        if (target == null) return;

        float targetLook = 0f;
        if (targetSprite != null)
        {
            targetLook = targetSprite.flipX ? -lookAheadX : lookAheadX;
        }

        currentLookAhead = Mathf.Lerp(currentLookAhead, targetLook, Time.deltaTime * 5f);

        Vector3 desiredPosition = target.position + baseOffset + new Vector3(currentLookAhead, 0f, 0f);

        if (clampY)
        {
            desiredPosition.y = Mathf.Clamp(desiredPosition.y, minY, maxY);
        }

        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref velocity, smoothTime);
    }
}