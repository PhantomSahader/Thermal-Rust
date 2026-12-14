using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class MovingPlatform2D : MonoBehaviour
{
    [Header("Recorrido de la Plataforma")]
    [SerializeField] private Vector3 localMoveOffset = new Vector3(0f, 10f, 0f);
    [SerializeField] private float moveSpeed = 5.5f;
    [SerializeField] private float waitAtEnds = 0.65f;

    private Vector3 startWorldPos;
    private Vector3 endWorldPos;
    private bool goingToEnd = true;
    private float waitUntilTime;
    private Transform carriedPassenger;

    private void Awake()
    {
        startWorldPos = transform.position;
        endWorldPos = startWorldPos + localMoveOffset;
    }

    public void ConfigureRoute(Vector3 offset, float speed, float holdSeconds = 0.65f)
    {
        startWorldPos = transform.position;
        localMoveOffset = offset;
        endWorldPos = startWorldPos + offset;
        moveSpeed = speed;
        waitAtEnds = holdSeconds;
    }

    private void FixedUpdate()
    {
        if (Time.time < waitUntilTime) return;

        Vector3 target = goingToEnd ? endWorldPos : startWorldPos;
        Vector3 prevPos = transform.position;
        Vector3 nextPos = Vector3.MoveTowards(prevPos, target, moveSpeed * Time.fixedDeltaTime);
        Vector3 delta = nextPos - prevPos;

        transform.position = nextPos;

        if (carriedPassenger != null)
        {
            carriedPassenger.position += delta;
        }

        if (Vector3.Distance(nextPos, target) <= 0.02f)
        {
            goingToEnd = !goingToEnd;
            waitUntilTime = Time.time + waitAtEnds;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        PlayerMovement2D player = collision.collider.GetComponent<PlayerMovement2D>();
        if (player != null && player.transform.position.y > transform.position.y + 0.35f)
        {
            carriedPassenger = player.transform;
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (carriedPassenger != null) return;
        PlayerMovement2D player = collision.collider.GetComponent<PlayerMovement2D>();
        if (player != null && player.transform.position.y > transform.position.y + 0.35f)
        {
            carriedPassenger = player.transform;
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (carriedPassenger != null && collision.collider.transform == carriedPassenger)
        {
            carriedPassenger = null;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = Application.isPlaying ? startWorldPos : transform.position;
        Vector3 b = Application.isPlaying ? endWorldPos : transform.position + localMoveOffset;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(a, b);
    }
}
