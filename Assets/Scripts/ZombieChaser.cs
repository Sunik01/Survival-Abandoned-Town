using UnityEngine;

/// <summary>Procedural chase AI for the unrigged NewZom mesh.</summary>
[RequireComponent(typeof(CharacterController))]
public sealed class ZombieChaser : MonoBehaviour
{
    [SerializeField] private Transform visualRoot;
    [SerializeField] private float detectionRange = 22f;
    [SerializeField] private float chaseSpeed = 3.8f;
    [SerializeField] private float attackRange = 1.65f;
    [SerializeField] private float attackDamage = 12f;
    [SerializeField] private float attackInterval = 1.15f;
    [SerializeField] private float turnSpeed = 8f;
    [SerializeField] private float gaitFrequency = 7f;
    [SerializeField] private float bobAmount = 0.045f;
    private CharacterController controller;
    private SurvivalPlayerController target;
    private Vector3 visualStartPosition;
    private Quaternion visualStartRotation;
    private float attackTimer;
    private float gaitTime;
    private bool alerted;
    public bool IsAlerted => alerted;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
        if (visualRoot != null)
        {
            visualStartPosition = visualRoot.localPosition;
            visualStartRotation = visualRoot.localRotation;
        }
    }

    private void Update()
    {
        if (target == null) target = FindFirstObjectByType<SurvivalPlayerController>();
        if (target == null || target.IsDead) { Animate(0f); return; }
        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        alerted = alerted ? distance <= detectionRange * 1.25f : distance <= detectionRange;
        if (!alerted) { Animate(0f); return; }

        if (distance > attackRange)
        {
            Vector3 direction = ChooseDirection(toTarget.normalized);
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion face = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, face, turnSpeed * Time.deltaTime);
                controller.SimpleMove(direction * chaseSpeed);
                Animate(1f);
            }
            else Animate(0f);
        }
        else
        {
            Animate(0f);
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0f)
            {
                target.TakeDamage(attackDamage);
                attackTimer = attackInterval;
            }
        }
    }

    private Vector3 ChooseDirection(Vector3 desired)
    {
        Vector3 origin = transform.position + Vector3.up * Mathf.Max(0.35f, controller.height * 0.55f);
        float distance = Mathf.Max(0.7f, controller.radius + 0.35f);
        float[] angles = { 0f, 35f, -35f, 70f, -70f, 135f, -135f };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 candidate = Quaternion.Euler(0f, angles[i], 0f) * desired;
            RaycastHit[] hits = Physics.SphereCastAll(origin, controller.radius * 0.78f, candidate, distance,
                                                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int h = 0; h < hits.Length; h++)
            {
                Transform hitTransform = hits[h].transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return candidate;
        }
        return Vector3.zero;
    }

    private void Animate(float movement)
    {
        if (visualRoot == null) return;
        gaitTime += Time.deltaTime * gaitFrequency * (movement > 0f ? 1f : 0.32f);
        float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
        Vector3 pos = visualStartPosition + Vector3.up * (Mathf.Abs(Mathf.Sin(gaitTime)) * bobAmount * movement);
        Quaternion rot = visualStartRotation * Quaternion.Euler(Mathf.Sin(gaitTime) * 3f * movement, 0f,
                                                                Mathf.Sin(gaitTime * 0.5f) * 2f * movement);
        visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, pos, blend);
        visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, rot, blend);
    }
}
