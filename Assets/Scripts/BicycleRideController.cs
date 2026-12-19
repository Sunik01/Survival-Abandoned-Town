using System.Collections.Generic;
using UnityEngine;

/// <summary>Lets the survivor mount a nearby bicycle, pedal, steer, and knock zombies back.</summary>
public sealed class BicycleRideController : MonoBehaviour
{
    [SerializeField] private float maxSpeed = 9.5f;
    [SerializeField] private float reverseSpeed = 3.2f;
    [SerializeField] private float acceleration = 4.2f;
    [SerializeField] private float braking = 7.5f;
    [SerializeField] private float turnSpeed = 92f;
    [SerializeField] private float hitSpeed = 4.3f;
    [SerializeField] private float zombieDamage = 34f;
    [SerializeField] private float hitCooldown = 1.05f;
    private readonly Dictionary<ZombieChaser, float> nextHitTime = new Dictionary<ZombieChaser, float>();
    private SurvivalPlayerController rider;
    private float speed;
    private float impactScanTimer;
    private Transform[] wheels;
    private Quaternion[] wheelRestRotations;
    private bool mounted;
    private float wheelAngle;
    private const float ScanInterval = 0.08f;

    public float Speed => speed;

    private void Awake()
    {
        FindPlayer();
        CacheWheels();
    }

    private void Update()
    {
        if (mounted && (rider == null || !rider.IsRidingBicycle))
        {
            mounted = false;
            speed = 0f;
        }
        if (rider == null || rider.IsDead)
        {
            if (mounted)
            {
                Dismount(true);
                return;
            }
            FindPlayer();
            if (rider == null) return;
        }
        if (rider.IsDrivingVehicle || rider.IsRidingMotorcycle) return;

        if (!mounted)
        {
            speed = 0f;
            if (Input.GetKeyDown(KeyCode.E) && !rider.IsDead && !rider.IsRidingBicycle &&
                Vector3.Distance(rider.transform.position, transform.position) <= 2.8f)
                Mount();
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            Dismount();
            return;
        }

        float throttle = Input.GetAxisRaw("Vertical");
        float targetSpeed = throttle >= 0f ? throttle * maxSpeed : throttle * reverseSpeed;
        float rate = Mathf.Abs(throttle) > 0.01f ? acceleration : braking;
        speed = Mathf.MoveTowards(speed, targetSpeed, rate * Time.deltaTime);

        float steering = Input.GetAxisRaw("Horizontal");
        float speedFactor = Mathf.Clamp01(Mathf.Abs(speed) / 2.2f);
        float directionFactor = speed < -0.1f ? -1f : 1f;
        rider.transform.Rotate(Vector3.up, steering * turnSpeed * Mathf.Max(0.25f, speedFactor) * directionFactor * Time.deltaTime);
        rider.MoveWhileCycling(rider.transform.forward * speed, Time.deltaTime);
        AnimateWheels();

        impactScanTimer -= Time.deltaTime;
        if (impactScanTimer <= 0f)
        {
            impactScanTimer = ScanInterval;
            ScanForZombieImpacts();
        }
    }

    private void LateUpdate()
    {
        if (!mounted || rider == null || !rider.IsRidingBicycle) return;
        transform.SetPositionAndRotation(rider.transform.position + rider.transform.forward * 0.12f,
                                         rider.transform.rotation);
    }

    private void FindPlayer()
    {
        rider = FindFirstObjectByType<SurvivalPlayerController>();
    }

    private void CacheWheels()
    {
        List<Transform> found = new List<Transform>();
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string part = children[i].name.ToLowerInvariant();
            if (part.Contains("wheel") || part.Contains("tire") || part.Contains("tyre"))
                found.Add(children[i]);
        }
        wheels = found.ToArray();
        wheelRestRotations = new Quaternion[wheels.Length];
        for (int i = 0; i < wheels.Length; i++) wheelRestRotations[i] = wheels[i].localRotation;
    }

    private void AnimateWheels()
    {
        if (wheels == null) return;
        wheelAngle = Mathf.Repeat(wheelAngle + speed * Time.deltaTime * 57.29578f / 0.34f, 360f);
        for (int i = 0; i < wheels.Length; i++)
            if (wheels[i] != null)
                wheels[i].localRotation = wheelRestRotations[i] * Quaternion.Euler(wheelAngle, 0f, 0f);
    }

    private void Mount()
    {
        if (!rider.BeginBicycleRide(this)) return;
        mounted = true;
        CharacterController controller = rider.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        rider.transform.SetPositionAndRotation(transform.position - transform.forward * 0.18f, transform.rotation);
        if (controller != null) controller.enabled = true;
        speed = 0f;
        impactScanTimer = 0f;
    }

    private void Dismount(bool force = false)
    {
        if (rider == null) return;
        CharacterController controller = rider.GetComponent<CharacterController>();
        Vector3 exit = transform.position + transform.right * 1.25f - transform.forward * 0.35f;
        if (!force && !TryFindExit(out exit)) return;
        if (controller != null) controller.enabled = false;
        rider.transform.position = exit;
        rider.transform.rotation = transform.rotation;
        rider.EndBicycleRide();
        if (controller != null) controller.enabled = true;
        mounted = false;
        speed = 0f;
    }

    private bool TryFindExit(out Vector3 exit)
    {
        Vector3[] offsets = { transform.right * 1.25f, -transform.right * 1.25f, -transform.forward * 1.6f };
        CharacterController controller = rider.GetComponent<CharacterController>();
        float height = controller != null ? Mathf.Max(1.8f, controller.height) : 1.8f;
        float radius = controller != null ? controller.radius : 0.35f;
        foreach (Vector3 offset in offsets)
        {
            Vector3 candidate = transform.position + offset;
            RaycastHit[] ground = Physics.RaycastAll(candidate + Vector3.up * 1.5f, Vector3.down, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            bool found = false;
            foreach (RaycastHit hit in ground)
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(rider.transform) ||
                    hit.normal.y < 0.7f || hit.distance >= best) continue;
                candidate.y = hit.point.y + 0.05f;
                best = hit.distance;
                found = true;
            }
            if (!found) continue;
            Collider[] overlaps = Physics.OverlapCapsule(candidate + Vector3.up * radius,
                candidate + Vector3.up * (height - radius), radius, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool blocked = false;
            foreach (Collider overlap in overlaps)
            {
                if (overlap.transform.IsChildOf(transform) || overlap.transform.IsChildOf(rider.transform)) continue;
                blocked = true;
                break;
            }
            if (!blocked)
            {
                exit = candidate;
                return true;
            }
        }
        exit = rider.transform.position;
        return false;
    }

    private void OnDisable()
    {
        if (mounted && rider != null && rider.IsRidingBicycle) Dismount(true);
        mounted = false;
    }


    private void ScanForZombieImpacts()
    {
        if (speed < hitSpeed) return;

        // Collision scan in front of the bicycle.
        Vector3 front = transform.position
                        + transform.forward * 1.3f
                        + Vector3.up * 0.9f;

        // Find nearby zombie hit colliders.
        Collider[] hits = Physics.OverlapSphere(
            front,
            1.5f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide
        );

        for (int i = 0; i < hits.Length; i++)
        {
            ZombieChaser zombie =
                hits[i].GetComponentInParent<ZombieChaser>();

            if (zombie == null || zombie.CurrentHealth <= 0f)
                continue;

            // Skip zombies that were hit recently.
            if (nextHitTime.TryGetValue(zombie, out float nextAllowed)
                && Time.time < nextAllowed)
                continue;

            nextHitTime[zombie] = Time.time + hitCooldown;

            // Choose knockback direction away from the bicycle.
            Vector3 push = zombie.transform.position - transform.position;
            push.y = 0f;

            if (push.sqrMagnitude < 0.01f)
                push = transform.forward;

            push.Normalize();

            // Calculate impact damage from bicycle speed.
            float damage = zombieDamage + Mathf.Abs(speed) * 3.5f;

            // Calculate knockback strength.
            float knockbackPower = Mathf.Abs(speed) * 2.5f;

            Vector3 knockback =
                push * knockbackPower
                + Vector3.up * 5f;

            // Apply damage and knockback to the zombie.
            zombie.TakeBicycleImpact(damage, knockback);

            Debug.Log(
                "BICYCLE HIT ZOMBIE! Damage: " + damage +
                " Knockback: " + knockback
            );
        }

        // Remove expired zombie cooldown entries.
        if (nextHitTime.Count > 32)
        {
            List<ZombieChaser> expired =
                new List<ZombieChaser>();

            foreach (KeyValuePair<ZombieChaser, float> entry in nextHitTime)
            {
                if (entry.Key == null ||
                    entry.Value < Time.time - 2f)
                {
                    expired.Add(entry.Key);
                }
            }

            for (int i = 0; i < expired.Count; i++)
                nextHitTime.Remove(expired[i]);
        }
    }




    private void OnGUI()
    {
        if (rider == null || rider.IsDead) return;
        if (rider.IsDrivingVehicle || rider.IsRidingMotorcycle) return;

        float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.5f);

        float distance = Vector3.Distance(
            rider.transform.position,
            transform.position
        );

        bool isRiding = rider.IsRidingBicycle;
        bool isNear = distance <= 2.8f;

        // =========================
        // GET IN / GET OFF UI
        // =========================

        if (!isRiding && isNear)
        {
            float width = 350f * scale;
            float height = 48f * scale;

            Rect panel = new Rect(
                (Screen.width - width) / 2f,
                Screen.height - 105f * scale,
                width,
                height
            );

            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.fontSize = Mathf.RoundToInt(17f * scale);
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = Color.white;

            GUI.Box(
                panel,
                "PRESS E TO GET IN BICYCLE",
                style
            );
        }

        if (isRiding)
        {
            // =========================
            // SPEEDOMETER
            // =========================

            float speedKmh = Mathf.Abs(speed) * 3.6f;

            float panelWidth = 190f * scale;
            float panelHeight = 105f * scale;

            Rect speedPanel = new Rect(
                Screen.width - panelWidth - 20f * scale,
                25f * scale,
                panelWidth,
                panelHeight
            );

            GUI.Box(speedPanel, GUIContent.none);

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = Mathf.RoundToInt(15f * scale);
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.normal.textColor = Color.white;

            GUI.Label(
                new Rect(speedPanel.x, speedPanel.y + 5f * scale,
                    panelWidth, 25f * scale),
                "BICYCLE SPEED",
                titleStyle
            );

            GUIStyle speedStyle = new GUIStyle(GUI.skin.label);
            speedStyle.fontSize = Mathf.RoundToInt(36f * scale);
            speedStyle.fontStyle = FontStyle.Bold;
            speedStyle.alignment = TextAnchor.MiddleCenter;
            speedStyle.normal.textColor = Color.cyan;

            GUI.Label(
                new Rect(speedPanel.x, speedPanel.y + 30f * scale,
                    panelWidth, 45f * scale),
                Mathf.RoundToInt(speedKmh).ToString(),
                speedStyle
            );

            GUIStyle unitStyle = new GUIStyle(GUI.skin.label);
            unitStyle.fontSize = Mathf.RoundToInt(13f * scale);
            unitStyle.alignment = TextAnchor.MiddleCenter;
            unitStyle.normal.textColor = Color.white;

            GUI.Label(
                new Rect(speedPanel.x, speedPanel.y + 73f * scale,
                    panelWidth, 22f * scale),
                "KM/H",
                unitStyle
            );

            // =========================
            // CONTROL UI
            // =========================

            float controlWidth = 350f * scale;
            float controlHeight = 42f * scale;

            Rect controlPanel = new Rect(
                (Screen.width - controlWidth) / 2f,
                Screen.height - 100f * scale,
                controlWidth,
                controlHeight
            );

            GUIStyle controlStyle = new GUIStyle(GUI.skin.box);
            controlStyle.fontSize = Mathf.RoundToInt(14f * scale);
            controlStyle.alignment = TextAnchor.MiddleCenter;
            controlStyle.normal.textColor = Color.white;

            GUI.Box(
                controlPanel,
                "WASD PEDAL / STEER     E GET OFF",
                controlStyle
            );
        }
    }



    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + transform.forward * 1.1f + Vector3.up * 0.8f, 1.15f);
    }
}
