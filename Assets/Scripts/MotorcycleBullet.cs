
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public sealed class MotorcycleBullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float knockbackLift = 5f;

    [Header("Visual Settings")]
    [SerializeField]
    private Color bulletColor =
        new Color(1f, 0.65f, 0.05f, 1f);

    private Rigidbody rb;
    private Transform owner;

    private float damage;
    private float knockback;

    private bool launched;
    private bool hasHit;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.useGravity = false;
        rb.isKinematic = false;

        rb.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic;

        rb.interpolation =
            RigidbodyInterpolation.Interpolate;

        SphereCollider col =
            GetComponent<SphereCollider>();

        col.isTrigger = false;

        CreateBulletVisual();
    }

    // =====================================
    // VISUAL
    // =====================================

    private void CreateBulletVisual()
    {
        Renderer bulletRenderer =
            GetComponent<MeshRenderer>();

        if (bulletRenderer != null)
        {
            Material material =
                new Material(Shader.Find("Universal Render Pipeline/Lit"));

            if (material.shader == null)
                material.shader = Shader.Find("Standard");

            material.color = bulletColor;
            material.EnableKeyword("_EMISSION");
            material.SetColor(
                "_EmissionColor",
                bulletColor * 5f
            );

            bulletRenderer.material = material;
        }

        // Trail
        GameObject trailObject =
            new GameObject("Bullet Trail");

        trailObject.transform.SetParent(transform);
        trailObject.transform.localPosition = Vector3.zero;

        TrailRenderer trail =
            trailObject.AddComponent<TrailRenderer>();

        trail.time = 0.22f;
        trail.startWidth = 0.13f;
        trail.endWidth = 0f;

        trail.material =
            new Material(Shader.Find("Sprites/Default"));

        trail.startColor = bulletColor;
        trail.endColor =
            new Color(bulletColor.r, bulletColor.g,
                bulletColor.b, 0f);

        trail.minVertexDistance = 0.02f;

        // Light
        GameObject lightObject =
            new GameObject("Bullet Light");

        lightObject.transform.SetParent(transform);
        lightObject.transform.localPosition = Vector3.zero;

        Light light =
            lightObject.AddComponent<Light>();

        light.type = LightType.Point;
        light.color = bulletColor;
        light.intensity = 4f;
        light.range = 5f;
    }

    // =====================================
    // LAUNCH
    // =====================================

    public void Launch(
        Transform source,
        Vector3 direction,
        float bulletSpeed,
        float bulletDamage,
        float bulletKnockback,
        float lifetime)
    {
        owner = source;

        damage = bulletDamage;
        knockback = bulletKnockback;

        direction.Normalize();

        Collider bulletCollider =
            GetComponent<Collider>();

        if (owner != null)
        {
            Collider[] ownerColliders =
                owner.GetComponentsInChildren<Collider>(true);

            foreach (Collider ownerCollider in ownerColliders)
            {
                if (ownerCollider != null)
                {
                    Physics.IgnoreCollision(
                        bulletCollider,
                        ownerCollider,
                        true
                    );
                }
            }
        }

        rb.velocity = direction * bulletSpeed;

        launched = true;

        Destroy(gameObject, lifetime);
    }

    // =====================================
    // COLLISION
    // =====================================

    private void OnCollisionEnter(Collision collision)
    {
        if (!launched || hasHit)
            return;

        Transform hitTransform = collision.transform;

        if (owner != null &&
            (hitTransform == owner ||
             hitTransform.IsChildOf(owner)))
            return;

        hasHit = true;

        ZombieChaser zombie =
            collision.collider.GetComponentInParent<ZombieChaser>();

        if (zombie != null &&
            zombie.CurrentHealth > 0f)
        {
            Vector3 direction = rb.velocity.normalized;

            if (direction.sqrMagnitude < 0.001f)
                direction = transform.forward;

            Vector3 force =
                direction * knockback +
                Vector3.up * knockbackLift;

            zombie.TakeVehicleImpact(
                damage,
                force
            );
        }

        Destroy(gameObject);
    }
}
