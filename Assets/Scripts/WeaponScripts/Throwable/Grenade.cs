using UnityEngine;

// A gránát prefabra kerül (Rigidbody + Collider + ez a script).
[RequireComponent(typeof(Rigidbody))]
public class Grenade : MonoBehaviour
{
    [SerializeField] float fuse = 3f;            // mp a robbanásig
    [SerializeField] float radius = 6f;
    [SerializeField] float explosionForce = 15f;
    [SerializeField] float maxDamage = 100f;
    [SerializeField] GameObject explosionEffect; // opcionális (particle prefab)

    [Header("Bounce")]
    [Tooltip("How much of its speed the grenade keeps when it hits an enemy (0 = drops at its feet, 1 = bounces back fully).")]
    [Range(0f, 1f)]
    [SerializeField] float enemyBounce = 0.25f;
    [Tooltip("Bounciness of the grenade on the ground and walls (0 = no bounce, 1 = rubber ball).")]
    [Range(0f, 1f)]
    [SerializeField] float bounciness = 0.15f;
    [Tooltip("Friction on the ground: it rolls on with its momentum, then slows down (higher = stops sooner).")]
    [SerializeField] float groundDamping = 1.5f;
    [Tooltip("Thickness of the check along the flight path, so a fast grenade can not fly through an enemy.")]
    [SerializeField] float hitRadius = 0.1f;

    static readonly RaycastHit[] pathHits = new RaycastHit[16];

    Rigidbody rb;
    Transform owner;
    bool landed;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // fast object
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // A heavy, dull object: hardly bounces, rubs on the ground
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            PhysicsMaterial material = new PhysicsMaterial("Grenade");
            material.bounciness = bounciness;
            material.dynamicFriction = 0.6f;
            material.staticFriction = 0.8f;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            material.frictionCombine = PhysicsMaterialCombine.Maximum;
            col.material = material;
        }
    }

    public void Launch(Vector3 velocity) => Launch(velocity, null);

    public void Launch(Vector3 velocity, Transform thrower)
    {
        owner = thrower;

        // Does not hit the player who threw it (it starts next to the player's colliders)
        Collider own = GetComponent<Collider>();
        if (owner != null && own != null)
        {
            foreach (Collider ownerCollider in owner.GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(own, ownerCollider);
        }

        rb.linearVelocity = velocity;   // Unity 6 előtt: .velocity
        Invoke(nameof(Explode), fuse);
    }

    void FixedUpdate()
    {
        if (landed) return;

        // Checks the path of this physics step: enemies move, the physics alone can miss them
        Vector3 step = rb.linearVelocity * Time.fixedDeltaTime;
        float length = step.magnitude;
        if (length < 0.0001f) return;

        Vector3 dir = step / length;
        int count = Physics.SphereCastNonAlloc(rb.position, hitRadius, dir, pathHits, length, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        RaycastHit hit = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = pathHits[i];
            if (h.distance <= 0f) continue;                                    // already touching: the physics handles it
            if (h.collider.attachedRigidbody == rb) continue;
            if (owner != null && h.transform.IsChildOf(owner)) continue;
            if (h.normal.y > 0.7f) continue;                                   // the ground: the physics bounce is enough
            if (h.distance < best) { best = h.distance; hit = h; }
        }
        if (best == float.MaxValue) return;

        // Bounces off the enemy (or wall) losing most of its speed, and falls down there
        rb.position += dir * best;
        rb.linearVelocity = Vector3.Reflect(rb.linearVelocity, hit.normal) * enemyBounce;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (landed) return;
        if (collision.GetContact(0).normal.y < 0.5f) return;   // a wall, not the ground

        // From the first touch of the ground it rolls on with its momentum and slows down
        landed = true;
        rb.linearDamping = groundDamping;
        rb.angularDamping = groundDamping;
    }

    void Explode()
    {
        Vector3 pos = transform.position;

        foreach (Collider col in Physics.OverlapSphere(pos, radius))
        {
            if (col.attachedRigidbody)
                col.attachedRigidbody.AddExplosionForce(explosionForce, pos, radius, 1f, ForceMode.Impulse);

            float dist = Vector3.Distance(pos, col.bounds.ClosestPoint(pos));
            float dmg = maxDamage * (1f - Mathf.Clamp01(dist / radius));
            col.SendMessage("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
        }

        if (explosionEffect) Instantiate(explosionEffect, pos, Quaternion.identity);
        Destroy(gameObject);
    }
}
