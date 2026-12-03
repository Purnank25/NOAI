using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Projectile : MonoBehaviour
{
    public float speed = 50f;
    public float lifetime = 6f;

    private Rigidbody projectileBody;
    private Collider projectileCollider;
    private Transform shooter;

    private void Awake()
    {
        projectileBody = GetComponent<Rigidbody>();
        projectileCollider = GetComponent<Collider>();
        if (projectileCollider != null)
        {
            projectileCollider.isTrigger = true;
        }

        if (projectileBody != null)
        {
            projectileBody.useGravity = false;
            projectileBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
    }

    private void Start()
    {
        Destroy(gameObject, lifetime);
    }

    public void Launch(Vector3 direction, Transform shooterTransform = null)
    {
        shooter = shooterTransform;

        // Ignore collisions with the shooter and all of the shooter's child colliders (hands, body, weapons)
        if (shooter != null && projectileCollider != null)
        {
            Collider[] shooterColliders = shooter.GetComponentsInChildren<Collider>(true);
            foreach (var col in shooterColliders)
            {
                if (col != null && col != projectileCollider)
                {
                    Physics.IgnoreCollision(projectileCollider, col, true);
                }
            }
        }

        if (projectileBody != null)
        {
            projectileBody.linearVelocity = direction.normalized * speed;
        }
    }

    public void Launch(Vector3 direction)
    {
        Launch(direction, null);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null) return;

        // Do not collide with shooter or any parts of the shooter (hands, weapons, capsule, controller)
        if (shooter != null)
        {
            if (other.transform == shooter || other.transform.IsChildOf(shooter) || other.transform.root == shooter.root)
            {
                return;
            }
        }

        // Do not collide with other projectiles
        if (other.GetComponent<Projectile>() != null) return;

        Destroy(gameObject);
    }
}
