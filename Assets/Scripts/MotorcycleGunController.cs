
using UnityEngine;

public sealed class MotorcycleGunController : MonoBehaviour
{
    [Header("Gun Settings")]
    [SerializeField] private float fireInterval = 0.12f;
    [SerializeField] private float bulletSpeed = 160f;
    [SerializeField] private float bulletDamage = 100f;
    [SerializeField] private float bulletKnockback = 18f;

    [Header("Bullet Appearance")]
    [SerializeField] private float bulletSize = 0.16f;
    [SerializeField] private float bulletLifetime = 4f;

    [Header("Muzzles")]
    [SerializeField] private Transform leftGunMuzzle;
    [SerializeField] private Transform rightGunMuzzle;

    private ArmedMotorcycleController motorcycle;
    private float nextShotTime;

    private void Awake()
    {
        motorcycle =
            GetComponent<ArmedMotorcycleController>();

        if (motorcycle == null)
            motorcycle =
                GetComponentInParent<ArmedMotorcycleController>();

        if (leftGunMuzzle == null)
            leftGunMuzzle = FindPart("Left Gun Muzzle");

        if (rightGunMuzzle == null)
            rightGunMuzzle = FindPart("Right Gun Muzzle");
    }

    private void Update()
    {
        if (motorcycle == null ||
            !motorcycle.IsRiding)
            return;

        if (Input.GetMouseButton(0) &&
            Time.time >= nextShotTime)
        {
            nextShotTime =
                Time.time + fireInterval;

            Fire();
        }
    }

    private Transform FindPart(string partName)
    {
        Transform[] children =
            transform.root.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child.name == partName)
                return child;
        }

        return null;
    }

    private void Fire()
    {
        FireFromMuzzle(leftGunMuzzle);
        FireFromMuzzle(rightGunMuzzle);
    }

    private void FireFromMuzzle(Transform muzzle)
    {
        if (muzzle == null)
            return;

        GameObject bulletObject =
            GameObject.CreatePrimitive(PrimitiveType.Sphere);

        bulletObject.name = "Heavy Motorcycle Bullet";

        bulletObject.transform.SetPositionAndRotation(
            muzzle.position,
            muzzle.rotation
        );

        bulletObject.transform.localScale =
            Vector3.one * bulletSize;

        // Rigidbody
        Rigidbody rb =
            bulletObject.AddComponent<Rigidbody>();

        rb.useGravity = false;
        rb.mass = 0.08f;
        rb.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic;

        rb.interpolation =
            RigidbodyInterpolation.Interpolate;

        // Bullet script
        MotorcycleBullet bullet =
            bulletObject.AddComponent<MotorcycleBullet>();

        bullet.Launch(
            transform.root,
            muzzle.forward,
            bulletSpeed,
            bulletDamage,
            bulletKnockback,
            bulletLifetime
        );
    }
}
