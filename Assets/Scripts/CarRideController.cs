using System.Collections.Generic;
using UnityEngine;

/// <summary>Driveable vehicle controller for the car placed in the town scene.</summary>
public sealed class CarRideController : MonoBehaviour
{
    [Header("Driving")]
    [SerializeField] private float maxSpeed = 17f;
    [SerializeField] private float reverseSpeed = 4f;
    [SerializeField] private float acceleration = 7f;
    [SerializeField] private float braking = 12f;
    [SerializeField] private float turnSpeed = 72f;
    [SerializeField] private float enterDistance = 3.5f;
    [Tooltip("ติ๊กถ้าหน้ารถของโมเดลหันไปทาง -Z (กด W แล้วรถวิ่งถอยหลัง)")]
    [SerializeField] private bool invertDriveDirection = true;

    [Header("Zombie impact")]
    [SerializeField] private float minimumImpactSpeed = 2f;
    [SerializeField] private float baseImpactDamage = 75f;
    [SerializeField] private float damagePerMetrePerSecond = 5f;
    [SerializeField] private float impactCooldown = 0.8f;
    [SerializeField] private float knockbackPerSpeed = 3.1f;
    [SerializeField] private float knockbackLift = 6f;

    [Header("Camera")]
    [SerializeField] private float cameraFollowDistance = 5.5f;
    [SerializeField] private float cameraHeight = 2.8f;
    [SerializeField] private float cameraSharpness = 8f;

    private readonly Dictionary<ZombieChaser, float> nextImpactTime = new Dictionary<ZombieChaser, float>();
    private SurvivalPlayerController rider;
    private Transform driverSeat;
    private float speed;
    private float groundOffset;
    private float impactScanTimer;
    private Bounds carBounds;

    public float Speed => speed;

    // ทิศหน้ารถจริง (กลับด้านได้ถ้าโมเดลหันหน้าไปอีกฝั่ง)
    private Vector3 DriveForward => invertDriveDirection ? -transform.forward : transform.forward;

    // การหมุนของผู้เล่นตอนนั่งในรถ ให้หันไปทางหน้ารถจริง
    private Quaternion DriveRotation => invertDriveDirection
        ? transform.rotation * Quaternion.Euler(0f, 180f, 0f)
        : transform.rotation;

    private void Awake()
    {
        driverSeat = transform.Find("Driver Seat");
        CacheBounds();
        groundOffset = transform.position.y - carBounds.min.y;
        FindRider();
    }

    private void Update()
    {
        if (rider == null || rider.IsDead) FindRider();
        if (rider == null || rider.IsDead) return;

        if (!rider.IsDrivingVehicle)
        {
            speed = 0f;
            if (!rider.IsRidingBicycle && !rider.IsRidingMotorcycle && Input.GetKeyDown(KeyCode.E) &&
                DistanceToCar(rider.transform.position) <= enterDistance)
                EnterVehicle();
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            ExitVehicle();
            return;
        }

        Drive(Time.deltaTime);
    }

    private void Drive(float dt)
    {
        float throttle = Input.GetAxisRaw("Vertical");
        float targetSpeed = throttle >= 0f ? throttle * maxSpeed : throttle * reverseSpeed;
        float rate = Mathf.Abs(throttle) > 0.01f ? acceleration : braking;
        speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt);

        float steering = Input.GetAxisRaw("Horizontal");
        float steeringFactor = Mathf.Clamp01(Mathf.Abs(speed) / 2.5f);
        if (Mathf.Abs(speed) > 0.15f)
            transform.Rotate(Vector3.up, steering * turnSpeed * Mathf.Max(0.22f, steeringFactor) * Mathf.Sign(speed) * dt,
                Space.World);

        float distance = speed * dt;
        if (Mathf.Abs(distance) > 0.0001f)
        {
            Vector3 direction = DriveForward * Mathf.Sign(distance);
            float step = Mathf.Abs(distance);
            if (HasBlockingObstacle(direction, step))
                speed = 0f;
            else
                transform.position += direction * step;
        }

        FollowGround();
        CacheBounds();
        UpdateRiderPose();

        impactScanTimer -= dt;
        if (impactScanTimer <= 0f)
        {
            impactScanTimer = 0.06f;
            ScanForZombieImpacts();
        }
    }

    private bool HasBlockingObstacle(Vector3 direction, float distance)
    {
        Vector3 half = carBounds.extents;
        half.x = Mathf.Max(0.25f, half.x * 0.78f);
        half.y = Mathf.Max(0.25f, half.y * 0.65f);
        half.z = Mathf.Max(0.3f, half.z * 0.8f);
        RaycastHit[] hits = Physics.BoxCastAll(carBounds.center, half, direction, transform.rotation,
            distance + 0.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;
            if (hit == transform || hit.IsChildOf(transform) || hit.IsChildOf(rider.transform)) continue;
            if (hit.GetComponentInParent<ZombieChaser>() != null) continue;
            return true;
        }
        return false;
    }

    private void FollowGround()
    {
        Vector3 origin = transform.position + Vector3.up * 3f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 12f, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;
            if (hit == transform || hit.IsChildOf(transform) || hit.IsChildOf(rider.transform)) continue;
            transform.position = new Vector3(transform.position.x, hits[i].point.y + groundOffset,
                transform.position.z);
            return;
        }
    }

    private void ScanForZombieImpacts()
    {
        if (Mathf.Abs(speed) < minimumImpactSpeed) return;
        Vector3 forward = DriveForward * Mathf.Sign(speed);
        Vector3 center = carBounds.center + forward * (carBounds.extents.z * 0.82f + 0.55f);
        center.y = carBounds.center.y;
        float radius = Mathf.Max(1.1f, carBounds.extents.x * 0.8f);
        Collider[] hits = Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);
        for (int i = 0; i < hits.Length; i++)
        {
            ZombieChaser zombie = hits[i].GetComponentInParent<ZombieChaser>();
            if (zombie == null || zombie.CurrentHealth <= 0f) continue;
            if (nextImpactTime.TryGetValue(zombie, out float allowed) && Time.time < allowed) continue;
            nextImpactTime[zombie] = Time.time + impactCooldown;

            Vector3 direction = zombie.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = forward;
            direction.Normalize();
            float velocity = Mathf.Abs(speed);
            float damage = baseImpactDamage + velocity * damagePerMetrePerSecond;
            Vector3 force = direction * (velocity * knockbackPerSpeed) + Vector3.up * knockbackLift;
            zombie.TakeVehicleImpact(damage, force);
        }
        if (nextImpactTime.Count > 48) nextImpactTime.Clear();
    }

    private void EnterVehicle()
    {
        if (driverSeat == null) driverSeat = transform.Find("Driver Seat");
        Vector3 seatPosition = driverSeat != null ? driverSeat.position : transform.position + Vector3.up * 0.9f;
        if (!rider.BeginCarRide(this, seatPosition)) return;
        rider.transform.rotation = DriveRotation;
        speed = 0f;
        UpdateRiderPose();
    }

    private void ExitVehicle()
    {
        Vector3 exit = transform.position + transform.right * (carBounds.extents.x + 1.1f);
        RaycastHit[] hits = Physics.RaycastAll(exit + Vector3.up * 3f, Vector3.down, 12f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;
            if (hit == transform || hit.IsChildOf(transform)) continue;
            exit.y = hits[i].point.y + 0.05f;
            break;
        }
        rider.EndCarRide(exit, DriveRotation);
        speed = 0f;
    }

    private void UpdateRiderPose()
    {
        if (rider == null || !rider.IsDrivingVehicle) return;
        if (driverSeat != null)
            rider.transform.SetPositionAndRotation(driverSeat.position, DriveRotation);
        else
            rider.transform.SetPositionAndRotation(transform.position + Vector3.up * 0.9f, DriveRotation);
    }

    private void LateUpdate()
    {
        if (rider == null || !rider.IsDrivingVehicle || rider.PlayerCamera == null) return;
        UpdateRiderPose();
        Camera camera = rider.PlayerCamera;
        Vector3 lookPoint = carBounds.center + DriveForward * 1.1f + Vector3.up * 0.25f;
        Vector3 desired = transform.position - DriveForward * cameraFollowDistance + Vector3.up * cameraHeight;
        camera.transform.position = Vector3.Lerp(camera.transform.position, desired,
            1f - Mathf.Exp(-cameraSharpness * Time.deltaTime));
        camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation,
            Quaternion.LookRotation(lookPoint - camera.transform.position, Vector3.up),
            1f - Mathf.Exp(-cameraSharpness * Time.deltaTime));
    }

    private void FindRider()
    {
        rider = FindFirstObjectByType<SurvivalPlayerController>();
    }

    private void CacheBounds()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            carBounds = new Bounds(transform.position, new Vector3(2f, 1.5f, 4f));
            return;
        }
        carBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) carBounds.Encapsulate(renderers[i].bounds);
    }

    private float DistanceToCar(Vector3 point) => Vector3.Distance(point, carBounds.ClosestPoint(point));

    private void OnGUI()
    {
        if (rider == null || rider.IsDead || (rider.IsRidingMotorcycle && !rider.IsDrivingVehicle)) return;
        float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.5f);
        bool driving = rider.IsDrivingVehicle;
        if (!driving && (rider.IsRidingBicycle || DistanceToCar(rider.transform.position) > enterDistance)) return;

        GUIStyle box = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(15f * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        box.normal.textColor = Color.white;
        float width = 390f * scale;
        float height = driving ? 88f * scale : 48f * scale;
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height - 116f * scale, width, height);
        string label = driving
            ? "WASD DRIVE   |   E EXIT\nSPEED  " + Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f) + " KM/H"
            : "PRESS E TO ENTER CAR";
        GUI.Box(panel, label, box);
    }

    private void OnDrawGizmosSelected()
    {
        CacheBounds();
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(carBounds.center, carBounds.size);
    }
}