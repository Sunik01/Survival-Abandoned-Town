using UnityEngine;

/// <summary>Chases the survivor and drives the zombie's rigged animation controller.</summary>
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
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float jumpHeight = 1.05f;
    [SerializeField] private float obstacleJumpCooldown = 1.5f;
    private CharacterController controller;
    private Animator animator;
    private SurvivalPlayerController target;
    private Vector3 visualStartPosition;
    private Quaternion visualStartRotation;
    private float attackTimer;
    private float gaitTime;
    private bool alerted;
    private float verticalVelocity;
    private float blockedTime;
    private float jumpTimer;
    public bool IsAlerted => alerted;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
        if (visualRoot != null)
        {
            animator = visualRoot.GetComponentInChildren<Animator>();
            visualStartPosition = visualRoot.localPosition;
            visualStartRotation = visualRoot.localRotation;
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        jumpTimer -= dt;
        if (target == null) target = FindFirstObjectByType<SurvivalPlayerController>();
        if (target == null || target.IsDead) { Animate(0f); ApplyGravity(dt); return; }
        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        alerted = alerted ? distance <= detectionRange * 1.25f : distance <= detectionRange;
        if (!alerted) { Animate(0f); ApplyGravity(dt); return; }

        if (distance > attackRange)
        {
            Vector3 direction = ChooseDirection(toTarget.normalized);
            if (direction.sqrMagnitude > 0.01f)
            {
                blockedTime = 0f;
                Quaternion face = Quaternion.LookRotation(direction, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, face, turnSpeed * Time.deltaTime);
                Move(direction * chaseSpeed, dt);
                Animate(1f);
            }
            else
            {
                blockedTime += dt;
                if (controller.isGrounded && blockedTime > .18f && jumpTimer <= 0f)
                {
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                    jumpTimer = obstacleJumpCooldown;
                    blockedTime = 0f;
                    if (animator != null) animator.SetTrigger("Jump");
                }
                Move(toTarget.normalized * chaseSpeed * .65f, dt);
                Animate(0f);
            }
        }
        else
        {
            Animate(0f);
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0f)
            {
                target.TakeDamage(attackDamage);
                attackTimer = attackInterval;
                if (animator != null) animator.SetTrigger("Attack");
            }
        }
    }

    private void Move(Vector3 horizontalVelocity, float dt)
    {
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -1.5f;
        verticalVelocity += gravity * dt;
        controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
    }

    private void ApplyGravity(float dt)
    {
        Move(Vector3.zero, dt);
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
        if (animator != null)
        {
            animator.SetFloat("Speed", movement, .12f, Time.deltaTime);
            return;
        }
        gaitTime += Time.deltaTime * gaitFrequency * (movement > 0f ? 1f : 0.32f);
        float blend = 1f - Mathf.Exp(-8f * Time.deltaTime);
        Vector3 pos = visualStartPosition + Vector3.up * (Mathf.Abs(Mathf.Sin(gaitTime)) * bobAmount * movement);
        Quaternion rot = visualStartRotation * Quaternion.Euler(Mathf.Sin(gaitTime) * 3f * movement, 0f,
                                                                Mathf.Sin(gaitTime * 0.5f) * 2f * movement);
        visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, pos, blend);
        visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, rot, blend);
    }
}
