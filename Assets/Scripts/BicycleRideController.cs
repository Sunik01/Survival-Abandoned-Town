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
    private const float ScanInterval = 0.08f;

    public float Speed => speed;

    private void Awake()
    {
        FindPlayer();
        CacheWheels();
    }

    private void Update()
    {
        if (rider == null || rider.IsDead)
        {
            FindPlayer();
            if (rider == null) return;
        }

        if (!rider.IsRidingBicycle)
        {
            speed = 0f;
            if (Input.GetKeyDown(KeyCode.E) && !rider.IsDead &&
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
        if (rider == null || !rider.IsRidingBicycle) return;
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
        float roll = speed * Time.deltaTime * 57.29578f / 0.34f;
        for (int i = 0; i < wheels.Length; i++)
            if (wheels[i] != null)
                wheels[i].localRotation = wheelRestRotations[i] * Quaternion.Euler(roll, 0f, 0f);
    }

    private void Mount()
    {
        if (!rider.BeginBicycleRide(this)) return;
        rider.transform.position = transform.position - transform.forward * 0.18f;
        rider.transform.rotation = transform.rotation;
        speed = 0f;
    }

    private void Dismount()
    {
        if (rider == null) return;
        CharacterController controller = rider.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        rider.transform.position = transform.position - transform.forward * 0.35f + transform.right * 1.25f;
        rider.transform.rotation = transform.rotation;
        rider.EndBicycleRide();
        if (controller != null) controller.enabled = true;
        speed = 0f;
    }

    private void ScanForZombieImpacts()
    {
        if (speed < hitSpeed) return;
        Vector3 front = transform.position + transform.forward * 1.1f + Vector3.up * 0.8f;
        Collider[] hits = Physics.OverlapSphere(front, 1.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            ZombieChaser zombie = hits[i].GetComponentInParent<ZombieChaser>();
            if (zombie == null || zombie.CurrentHealth <= 0f) continue;
            if (nextHitTime.TryGetValue(zombie, out float nextAllowed) && Time.time < nextAllowed) continue;

            nextHitTime[zombie] = Time.time + hitCooldown;
            Vector3 push = (zombie.transform.position - transform.position).normalized;
            push.y = 0f;
            if (push.sqrMagnitude < 0.01f) push = transform.forward;
            zombie.TakeBicycleImpact(zombieDamage + speed * 2.5f,
                                     push.normalized * (speed * 0.8f) + Vector3.up * 3.2f);
        }

        if (nextHitTime.Count > 32)
        {
            List<ZombieChaser> expired = new List<ZombieChaser>();
            foreach (KeyValuePair<ZombieChaser, float> entry in nextHitTime)
                if (entry.Key == null || entry.Value < Time.time - 2f) expired.Add(entry.Key);
            for (int i = 0; i < expired.Count; i++) nextHitTime.Remove(expired[i]);
        }
    }

    private void OnGUI()
    {
        if (rider == null || rider.IsDead) return;
        bool close = Vector3.Distance(rider.transform.position, transform.position) <= 2.8f;
        if (!rider.IsRidingBicycle && !close) return;

        float scale = Mathf.Clamp(Screen.height / 900f, 0.75f, 1.3f);
        Rect panel = new Rect((Screen.width - 350f * scale) * 0.5f, Screen.height - 100f * scale,
                              350f * scale, 42f * scale);
        GUI.Box(panel, rider.IsRidingBicycle
            ? "WASD  PEDAL / STEER     E  GET OFF     SPEED " + Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f) + " KM/H"
            : "PRESS E TO RIDE BICYCLE");
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + transform.forward * 1.1f + Vector3.up * 0.8f, 1.15f);
    }
}
