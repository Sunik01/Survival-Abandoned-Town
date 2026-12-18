
using System.Collections.Generic;
using UnityEngine;

public sealed class ArmedMotorcycleController : MonoBehaviour
{
    [Header("Ride Settings")]
    [SerializeField] private float maxSpeed = 12f;
    [SerializeField] private float reverseSpeed = 3.5f;
    [SerializeField] private float acceleration = 5.5f;
    [SerializeField] private float braking = 8f;
    [SerializeField] private float turnSpeed = 82f;
    [SerializeField] private float mountDistance = 3.2f;

    [Header("Rider Direction")]
    [Tooltip("ปรับทิศตัวละครตอนนั่ง เช่น 180 ถ้าหันผิดทาง")]
    [SerializeField] private float riderYawOffset = 180f;

    [Header("Zombie Collision")]
    [SerializeField] private float impactSpeed = 3.2f;
    [SerializeField] private float impactDamage = 48f;
    [SerializeField] private float damagePerSpeed = 4.5f;
    [SerializeField] private float impactForcePerSpeed = 3.2f;
    [SerializeField] private float impactLift = 4.5f;
    [SerializeField] private float impactRepeatDelay = 0.85f;
    [SerializeField] private float impactRadius = 1.1f;

    [Header("Collision Detection")]
    [SerializeField] private LayerMask zombieLayers = ~0;

    private readonly Dictionary<ZombieChaser, float> nextImpactTime =
        new Dictionary<ZombieChaser, float>();

    private SurvivalPlayerController rider;

    private Transform driverSeat;

    private float speed;
    private float nextImpactScanTime;

    private Bounds motorcycleBounds;

    private Quaternion riderRotationOffset;

    public float Speed => speed;
    public bool IsRiding =>
        rider != null && rider.IsRidingMotorcycle;

    private void Awake()
    {
        riderRotationOffset =
            Quaternion.Euler(0f, riderYawOffset, 0f);

        CacheParts();
        FindRider();
        RefreshBounds();
    }

    private void Update()
    {
        if (rider == null || rider.IsDead)
            FindRider();

        if (rider == null || rider.IsDead)
            return;

        if (!rider.IsRidingMotorcycle)
        {
            speed = 0f;

            if (!rider.IsRidingBicycle &&
                !rider.IsDrivingVehicle &&
                Input.GetKeyDown(KeyCode.E) &&
                DistanceToMotorcycle(rider.transform.position) <= mountDistance)
            {
                Mount();
            }

            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            Dismount();
            return;
        }

        Drive(Time.deltaTime);
    }

    // =====================================
    // DRIVE
    // =====================================

    private void Drive(float dt)
    {
        float throttle = -Input.GetAxisRaw("Vertical");

        float targetSpeed = throttle >= 0f
            ? throttle * maxSpeed
            : throttle * reverseSpeed;

        float rate = Mathf.Abs(throttle) > 0.01f
            ? acceleration
            : braking;

        speed = Mathf.MoveTowards(
            speed,
            targetSpeed,
            rate * dt
        );

        float steering = -Input.GetAxisRaw("Horizontal");

        float steeringFactor = Mathf.Clamp01(
            Mathf.Abs(speed) / 2.4f
        );

        if (Mathf.Abs(speed) > 0.15f)
        {
            float reverse = speed < -0.1f ? -1f : 1f;

            rider.transform.Rotate(
                Vector3.up,
                steering *
                turnSpeed *
                Mathf.Max(0.2f, steeringFactor) *
                reverse * dt
            );
        }

        // เคลื่อนที่ตามทิศหน้าของมอเตอร์ไซค์
        rider.MoveWhileRidingMotorcycle(
            transform.forward * speed,
            dt
        );

        // ตรวจสอบการชนซอมบี้
        if (Time.time >= nextImpactScanTime)
        {
            nextImpactScanTime = Time.time + 0.06f;
            CheckForZombieImpacts();
        }
    }

    // =====================================
    // FOLLOW RIDER
    // =====================================

    private void LateUpdate()
    {
        if (rider == null || !rider.IsRidingMotorcycle)
            return;

        CacheParts();

        if (driverSeat == null)
            return;

        // ชดเชยองศาตัวละคร เพื่อไม่ให้รถหมุนกลับด้าน
        transform.rotation =
            rider.transform.rotation *
            Quaternion.Inverse(riderRotationOffset);

        transform.position =
            rider.transform.position -
            transform.TransformVector(driverSeat.localPosition);

        RefreshBounds();
    }

    // =====================================
    // MOUNT
    // =====================================

    private void Mount()
    {
        CacheParts();

        if (driverSeat == null)
        {
            Debug.LogError(
                "Motorcycle: Driver Seat not found!"
            );
            return;
        }

        Quaternion riderRotation =
            transform.rotation * riderRotationOffset;

        if (rider.BeginMotorcycleRide(
            driverSeat.position,
            riderRotation))
        {
            speed = 0f;
        }
    }

    // =====================================
    // DISMOUNT
    // =====================================

    private void Dismount()
    {
        Vector3 exit =
            transform.position +
            transform.right *
            (motorcycleBounds.extents.x + 0.9f);

        RaycastHit[] hits = Physics.RaycastAll(
            exit + Vector3.up * 3f,
            Vector3.down,
            12f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        System.Array.Sort(
            hits,
            (a, b) => a.distance.CompareTo(b.distance)
        );

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;

            if (hit == transform || hit.IsChildOf(transform))
                continue;

            exit.y = hits[i].point.y;
            break;
        }

        Quaternion exitRotation =
            transform.rotation * riderRotationOffset;

        rider.EndMotorcycleRide(exit, exitRotation);

        speed = 0f;
    }

    // =====================================
    // ZOMBIE IMPACT
    // =====================================

    private void CheckForZombieImpacts()
    {
        if (Mathf.Abs(speed) < impactSpeed)
            return;

        Vector3 forward =
            transform.forward * Mathf.Sign(speed);

        Vector3 center =
            motorcycleBounds.center +
            forward * (motorcycleBounds.extents.z * 0.65f);

        Collider[] hits = Physics.OverlapSphere(
            center,
            Mathf.Max(
                impactRadius,
                motorcycleBounds.extents.x * 0.7f
            ),
            zombieLayers,
            QueryTriggerInteraction.Collide
        );

        HashSet<ZombieChaser> processed =
            new HashSet<ZombieChaser>();

        foreach (Collider hit in hits)
        {
            ZombieChaser zombie =
                hit.GetComponentInParent<ZombieChaser>();

            if (zombie == null ||
                zombie.CurrentHealth <= 0f ||
                !processed.Add(zombie))
                continue;

            if (nextImpactTime.TryGetValue(
                zombie, out float nextAllowed) &&
                Time.time < nextAllowed)
                continue;

            nextImpactTime[zombie] =
                Time.time + impactRepeatDelay;

            Vector3 away =
                zombie.transform.position - transform.position;

            away.y = 0f;

            if (away.sqrMagnitude < 0.001f)
                away = forward;

            away.Normalize();

            float speedMagnitude = Mathf.Abs(speed);

            float damage =
                impactDamage +
                speedMagnitude * damagePerSpeed;

            Vector3 force =
                away * (speedMagnitude * impactForcePerSpeed) +
                Vector3.up * impactLift;

            zombie.TakeVehicleImpact(damage, force);
        }

        if (nextImpactTime.Count > 100)
            nextImpactTime.Clear();
    }

    // =====================================
    // MOTORCYCLE PARTS
    // =====================================

    private void CacheParts()
    {
        if (driverSeat == null)
            driverSeat = FindPart("Driver Seat");
    }

    private Transform FindPart(string partName)
    {
        Transform[] children =
            GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child.name == partName)
                return child;
        }

        return null;
    }

    // =====================================
    // BOUNDS
    // =====================================

    private void RefreshBounds()
    {
        Renderer[] renderers =
            GetComponentsInChildren<Renderer>(true);

        if (renderers.Length == 0)
        {
            motorcycleBounds = new Bounds(
                transform.position,
                new Vector3(1.8f, 1.4f, 2.8f)
            );
            return;
        }

        motorcycleBounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            motorcycleBounds.Encapsulate(renderers[i].bounds);
    }

    private float DistanceToMotorcycle(Vector3 point)
    {
        return Vector3.Distance(
            point,
            motorcycleBounds.ClosestPoint(point)
        );
    }

    private void FindRider()
    {
        rider = FindFirstObjectByType<SurvivalPlayerController>();
    }

    // =====================================
    // UI
    // =====================================

    private void OnGUI()
    {
        if (rider == null ||
            rider.IsDead ||
            rider.IsDrivingVehicle)
            return;

        if (rider.IsRidingBicycle &&
            !rider.IsRidingMotorcycle)
            return;

        bool riding = rider.IsRidingMotorcycle;

        if (!riding &&
            DistanceToMotorcycle(rider.transform.position) > mountDistance)
            return;

        float scale = Mathf.Clamp(
            Mathf.Min(Screen.width / 1280f, Screen.height / 720f),
            0.65f,
            1.3f
        );

        float margin = 12f * scale;

        float panelHeight = 76f * scale;

        Rect panel = new Rect(
            margin,
            Screen.height - panelHeight - margin,
            Screen.width - margin * 2f,
            panelHeight
        );

        GUI.Box(panel, GUIContent.none);

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.RoundToInt(17f * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };

        style.normal.textColor = Color.white;

        string controls = riding
            ? "WASD RIDE / STEER  |  E DISMOUNT"
            : "PRESS E TO RIDE ARMED MOTORCYCLE";

        GUI.Label(
            new Rect(
                panel.x + 8f * scale,
                panel.y + 5f * scale,
                panel.width - 16f * scale,
                35f * scale
            ),
            controls,
            style
        );

        if (riding)
        {
            GUIStyle speedStyle =
                new GUIStyle(style);

            speedStyle.fontSize =
                Mathf.RoundToInt(18f * scale);

            speedStyle.normal.textColor = Color.cyan;

            GUI.Label(
                new Rect(
                    panel.x,
                    panel.y + 39f * scale,
                    panel.width,
                    30f * scale
                ),
                "MOTORCYCLE SPEED: " +
                Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f) +
                " KM/H",
                speedStyle
            );
        }
    }

    private void OnDrawGizmosSelected()
    {
        RefreshBounds();

        Vector3 forward =
            transform.forward * (speed < 0f ? -1f : 1f);

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            motorcycleBounds.center +
            forward * (motorcycleBounds.extents.z * 0.65f),
            Mathf.Max(
                impactRadius,
                motorcycleBounds.extents.x * 0.7f
            )
        );
    }
}
