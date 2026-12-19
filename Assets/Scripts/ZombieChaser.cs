
using UnityEngine;

/// <summary>
/// Chases the survivor and drives the zombie's rigged animation controller.
/// Supports bicycle damage and knockback.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class ZombieChaser : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private float detectionRange = 22f;
    [SerializeField] private float chaseSpeed = 4.2f;
    [SerializeField] private float turnSpeed = 8f;

    [Header("Patrol")]
    [SerializeField, Min(1f)] private float patrolRadius = 10f;
    [SerializeField, Min(0.1f)] private float patrolSpeed = 1.35f;
    [SerializeField, Min(0f)] private float patrolPause = 2f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 0.9f;
    [SerializeField] private float attackDamage = 12f;
    [SerializeField] private float attackInterval = 1.15f;

    [Header("Animation")]
    [SerializeField] private float gaitFrequency = 7f;
    [SerializeField] private float bobAmount = 0.045f;

    [Header("Gravity")]
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float jumpHeight = 1.05f;
    [SerializeField] private float obstacleJumpCooldown = 1.5f;

    [Header("Health")]
    [SerializeField] private float maxHealth = 90f;
    [SerializeField] private Sprite corpseIcon;

    [Header("Bicycle Knockback")]
    [SerializeField] private float bicycleKnockbackDuration = 0.7f;
    [SerializeField] private float knockbackDecay = 5f;

    private CharacterController controller;
    private Animator animator;
    private SurvivalPlayerController target;

    private Vector3 visualStartPosition;
    private Quaternion visualStartRotation;

    private Transform leftUpperArm;
    private Transform rightUpperArm;
    private Transform leftThigh;
    private Transform rightThigh;
    private Transform leftShin;
    private Transform rightShin;
    private Transform leftHand;
    private Transform rightHand;

    private float attackTimer;
    private float gaitTime;
    private bool alerted;
    private Vector3 patrolHome;
    private Vector3 patrolDestination;
    private bool hasPatrolDestination;
    private float patrolWait;
    private float patrolRetry;
    private float speedMultiplier;

    private float verticalVelocity;
    private float blockedTime;
    private float jumpTimer;

    private float currentHealth;
    private bool dead;

    // Bicycle knockback
    private Vector3 bicycleKnockback;
    private float bicycleKnockbackTime;

    public bool IsAlerted => alerted;
    public float CurrentHealth => currentHealth;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        speedMultiplier = Random.Range(0.5f, 1.5f);
        patrolHome = transform.position;
        patrolWait = Random.Range(0f, patrolPause);
        currentHealth = maxHealth;

        if (visualRoot == null && transform.childCount > 0)
            visualRoot = transform.GetChild(0);

        if (visualRoot != null)
        {
            animator = visualRoot.GetComponentInChildren<Animator>();

            CacheAttackBones();
            AlignVisualFeetToController();

            visualStartPosition = visualRoot.localPosition;
            visualStartRotation = visualRoot.localRotation;
        }
    }

    // =========================
    // NORMAL DAMAGE
    // =========================

    public void TakeDamage(float amount)
    {
        if (dead || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    // =========================
    // BICYCLE DAMAGE + KNOCKBACK
    // =========================

    public void TakeBicycleImpact(float amount, Vector3 force)
    {
        TakeVehicleImpact(amount, force);
    }

    public void TakeVehicleImpact(float amount, Vector3 force)
    {
        if (dead || amount <= 0f) return;

        // Apply damage
        currentHealth = Mathf.Max(0f, currentHealth - amount);

        // Apply knockback force
        bicycleKnockback = force;

        // Keep zombie stunned while flying backward
        bicycleKnockbackTime = bicycleKnockbackDuration;

        // Stop current vertical movement
        verticalVelocity = 0f;

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    // =========================
    // DEATH
    // =========================

    private void Die()
    {
        if (dead) return;

        dead = true;

        if (controller != null)
            controller.enabled = false;

        if (animator != null) animator.enabled = false;
        ZombieCorpseLoot corpse = gameObject.AddComponent<ZombieCorpseLoot>();
        corpse.Initialize(corpseIcon, visualRoot);
    }

    // =========================
    // CACHE BONES
    // =========================

    private void CacheAttackBones()
    {
        Transform[] bones =
            visualRoot.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < bones.Length; i++)
        {
            switch (bones[i].name)
            {
                case "DEF-upper_arm.L":
                    if (leftUpperArm == null)
                        leftUpperArm = bones[i];
                    break;

                case "DEF-upper_arm.R":
                    if (rightUpperArm == null)
                        rightUpperArm = bones[i];
                    break;

                case "DEF-thigh.L":
                    if (leftThigh == null)
                        leftThigh = bones[i];
                    break;

                case "DEF-thigh.R":
                    if (rightThigh == null)
                        rightThigh = bones[i];
                    break;

                case "DEF-shin.L":
                    if (leftShin == null)
                        leftShin = bones[i];
                    break;

                case "DEF-shin.R":
                    if (rightShin == null)
                        rightShin = bones[i];
                    break;

                case "DEF-hand.L":
                    if (leftHand == null)
                        leftHand = bones[i];
                    break;

                case "DEF-hand.R":
                    if (rightHand == null)
                        rightHand = bones[i];
                    break;
            }
        }
    }

    // =========================
    // ALIGN VISUAL
    // =========================

    private void AlignVisualFeetToController()
    {
        Renderer[] renderers =
            visualRoot.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length == 0) return;

        Bounds visualBounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            visualBounds.Encapsulate(renderers[i].bounds);

        float correction =
            controller.bounds.min.y - visualBounds.min.y;

        visualRoot.position += Vector3.up * correction;
    }

    // =========================
    // UPDATE
    // =========================

    private void Update()
    {
        float dt = Time.deltaTime;

        jumpTimer -= dt;
        attackTimer -= dt;

        if (dead) return;

        // PRIORITY: BICYCLE KNOCKBACK
        // Stop zombie AI temporarily while being hit.
        if (bicycleKnockbackTime > 0f)
        {
            Move(Vector3.zero, dt);
            Animate(0f);
            return;
        }

        // Find player
        if (target == null)
            target = FindFirstObjectByType<SurvivalPlayerController>();

        if (target == null || target.IsDead)
        {
            alerted = false;
            Patrol(dt);
            return;
        }

        if (target.IsDrivingVehicle)
        {
            alerted = false;
            Patrol(dt);
            return;
        }

        Vector3 toTarget =
            target.transform.position - transform.position;

        toTarget.y = 0f;

        float distance = toTarget.magnitude;

        alerted = alerted
            ? distance <= detectionRange * 1.25f
            : distance <= detectionRange;

        if (!alerted)
        {
            Patrol(dt);
            return;
        }

        hasPatrolDestination = false;

        // CHASE PLAYER
        if (distance > attackRange)
        {
            Vector3 direction =
                ChooseDirection(toTarget.normalized);

            if (direction.sqrMagnitude > 0.01f)
            {
                blockedTime = 0f;

                Quaternion face =
                    Quaternion.LookRotation(direction, Vector3.up);

                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    face,
                    turnSpeed * Time.deltaTime
                );

                Move(direction * (chaseSpeed * speedMultiplier), dt);
                Animate(1f);
            }
            else
            {
                blockedTime += dt;

                if (controller.isGrounded &&
                    blockedTime > 0.18f &&
                    jumpTimer <= 0f)
                {
                    verticalVelocity =
                        Mathf.Sqrt(jumpHeight * -2f * gravity);

                    jumpTimer = obstacleJumpCooldown;
                    blockedTime = 0f;

                    if (animator != null)
                        animator.SetTrigger("Jump");
                }

                Move(
                    toTarget.normalized * chaseSpeed * speedMultiplier * 0.65f,
                    dt
                );

                Animate(0f);
            }

            return;
        }

        // ATTACK PLAYER
        if (distance > 0.001f)
        {
            Quaternion face =
                Quaternion.LookRotation(toTarget.normalized, Vector3.up);

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                face,
                turnSpeed * dt
            );
        }

        Animate(0f);

        if (attackTimer <= 0f)
        {
            attackTimer = attackInterval;

            target.TakeDamage(attackDamage);

            if (animator != null)
                animator.SetTrigger("Attack");
        }
    }

    // =========================
    // LATE UPDATE
    // =========================

    private void LateUpdate()
    {
        if (dead || animator == null ||
            target == null || target.IsDead)
            return;

        // Do not override animation while being knocked back
        if (bicycleKnockbackTime > 0f)
            return;

        AnimatorStateInfo state =
            animator.GetCurrentAnimatorStateInfo(0);

        if (state.IsName("Attack"))
        {
            AimAttackArm(state);
            return;
        }

        if (animator.GetFloat("Speed") > 0.12f &&
            controller.isGrounded)
        {
            ApplyWalkCycle();
        }
    }

    // =========================
    // ATTACK ARM
    // =========================

    private void AimAttackArm(AnimatorStateInfo state)
    {
        if (target == null || target.IsDead) return;

        Vector3 contactPoint =
            target.transform.position + Vector3.up * 0.95f;

        Transform arm = null;
        Transform hand = null;

        float leftDistance =
            leftUpperArm != null && leftHand != null
            ? Vector3.Distance(leftHand.position, contactPoint)
            : float.MaxValue;

        float rightDistance =
            rightUpperArm != null && rightHand != null
            ? Vector3.Distance(rightHand.position, contactPoint)
            : float.MaxValue;

        if (leftDistance <= rightDistance)
        {
            arm = leftUpperArm;
            hand = leftHand;
        }
        else
        {
            arm = rightUpperArm;
            hand = rightHand;
        }

        if (arm == null || hand == null) return;

        Vector3 currentReach = hand.position - arm.position;
        Vector3 desiredReach = contactPoint - arm.position;

        if (currentReach.sqrMagnitude < 0.0001f ||
            desiredReach.sqrMagnitude < 0.0001f)
            return;

        Quaternion aimedRotation =
            Quaternion.FromToRotation(currentReach, desiredReach)
            * arm.rotation;

        float swing =
            Mathf.Sin(Mathf.Clamp01(state.normalizedTime) * Mathf.PI);

        arm.rotation = Quaternion.Slerp(
            arm.rotation,
            aimedRotation,
            swing * 0.95f
        );
    }

    // =========================
    // WALK ANIMATION
    // =========================

    private void ApplyWalkCycle()
    {
        gaitTime += Time.deltaTime * gaitFrequency;

        float left = Mathf.Sin(gaitTime);
        float right = -left;

        Vector3 axis = transform.right;

        if (leftThigh != null)
            leftThigh.rotation =
                Quaternion.AngleAxis(left * 18f, axis)
                * leftThigh.rotation;

        if (rightThigh != null)
            rightThigh.rotation =
                Quaternion.AngleAxis(right * 18f, axis)
                * rightThigh.rotation;

        if (leftShin != null)
            leftShin.rotation =
                Quaternion.AngleAxis(
                    Mathf.Max(0f, -left) * 20f,
                    axis
                ) * leftShin.rotation;

        if (rightShin != null)
            rightShin.rotation =
                Quaternion.AngleAxis(
                    Mathf.Max(0f, -right) * 20f,
                    axis
                ) * rightShin.rotation;

        if (leftUpperArm != null)
            leftUpperArm.rotation =
                Quaternion.AngleAxis(-left * 11f, axis)
                * leftUpperArm.rotation;

        if (rightUpperArm != null)
            rightUpperArm.rotation =
                Quaternion.AngleAxis(-right * 11f, axis)
                * rightUpperArm.rotation;
    }

    // =========================
    // MOVEMENT + KNOCKBACK
    // =========================

    private void Move(Vector3 horizontalVelocity, float dt)
    {
        if (controller == null || !controller.enabled)
            return;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -1.5f;

        verticalVelocity += gravity * dt;

        // Bicycle knockback
        if (bicycleKnockbackTime > 0f)
        {
            bicycleKnockbackTime -= dt;

            bicycleKnockback = Vector3.MoveTowards(
                bicycleKnockback,
                Vector3.zero,
                knockbackDecay * dt
            );
        }
        else
        {
            bicycleKnockback = Vector3.zero;
        }

        // Combine normal movement and knockback
        Vector3 finalVelocity =
            horizontalVelocity +
            bicycleKnockback +
            Vector3.up * verticalVelocity;

        controller.Move(finalVelocity * dt);
    }

    private void ApplyGravity(float dt)
    {
        Move(Vector3.zero, dt);
    }

    private void Patrol(float dt)
    {
        patrolWait -= dt;
        patrolRetry -= dt;
        if (patrolWait > 0f)
        {
            Animate(0f);
            ApplyGravity(dt);
            return;
        }

        if (!hasPatrolDestination && patrolRetry <= 0f)
        {
            Vector3 awayFromHome = transform.position - patrolHome;
            awayFromHome.y = 0f;
            if (awayFromHome.sqrMagnitude > patrolRadius * patrolRadius)
            {
                patrolDestination = patrolHome;
                hasPatrolDestination = true;
            }
            for (int i = 0; i < 8 && !hasPatrolDestination; i++)
            {
                Vector2 offset = Random.insideUnitCircle * patrolRadius;
                Vector3 point = patrolHome + new Vector3(offset.x, 0f, offset.y);
                if ((point - transform.position).sqrMagnitude < 2f || !HasPatrolGround(point))
                    continue;
                patrolDestination = point;
                hasPatrolDestination = true;
                break;
            }
            patrolRetry = 1f;
        }

        Vector3 delta = patrolDestination - transform.position;
        delta.y = 0f;
        if (!hasPatrolDestination || delta.sqrMagnitude < 0.5f)
        {
            hasPatrolDestination = false;
            patrolWait = patrolPause * Random.Range(0.6f, 1.4f);
            Animate(0f);
            ApplyGravity(dt);
            return;
        }

        Vector3 direction = ChooseDirection(delta.normalized);
        float currentPatrolSpeed = patrolSpeed * speedMultiplier;
        Vector3 next = transform.position + direction * Mathf.Max(controller.radius + 0.2f, currentPatrolSpeed * dt);
        Vector3 homeOffset = next - patrolHome;
        homeOffset.y = 0f;
        Vector3 currentOffset = transform.position - patrolHome;
        currentOffset.y = 0f;
        bool movingHome = homeOffset.sqrMagnitude < currentOffset.sqrMagnitude;
        if (direction.sqrMagnitude < 0.01f ||
            (homeOffset.sqrMagnitude > patrolRadius * patrolRadius && !movingHome) || !HasPatrolGround(next))
        {
            hasPatrolDestination = false;
            patrolWait = 0.5f;
            Animate(0f);
            ApplyGravity(dt);
            return;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * dt);
        Move(direction * currentPatrolSpeed, dt);
        Animate(0.45f);
    }

    private bool HasPatrolGround(Vector3 point)
    {
        float feetY = transform.position.y + controller.center.y - controller.height * 0.5f;
        Vector3 origin = new Vector3(point.x, feetY + 0.45f, point.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 0.9f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.normal.y >= 0.7f) return true;
        }
        return false;
    }

    // =========================
    // OBSTACLE DETECTION
    // =========================

    private Vector3 ChooseDirection(Vector3 desired)
    {
        Vector3 origin =
            transform.position +
            Vector3.up * Mathf.Max(0.35f, controller.height * 0.55f);

        float distance =
            Mathf.Max(0.7f, controller.radius + 0.35f);

        float[] angles =
        {
            0f, 35f, -35f, 70f, -70f, 135f, -135f
        };

        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 candidate =
                Quaternion.Euler(0f, angles[i], 0f) * desired;

            RaycastHit[] hits = Physics.SphereCastAll(
                origin,
                controller.radius * 0.78f,
                candidate,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );

            bool blocked = false;

            for (int h = 0; h < hits.Length; h++)
            {
                Transform hitTransform = hits[h].transform;

                if (hitTransform == transform ||
                    hitTransform.IsChildOf(transform))
                    continue;

                blocked = true;
                break;
            }

            if (!blocked)
                return candidate;
        }

        return Vector3.zero;
    }

    // =========================
    // ANIMATION
    // =========================

    private void Animate(float movement)
    {
        if (visualRoot == null) return;

        if (animator != null)
        {
            animator.SetFloat(
                "Speed",
                movement,
                0.12f,
                Time.deltaTime
            );

            return;
        }

        gaitTime += Time.deltaTime * gaitFrequency *
            (movement > 0f ? 1f : 0.32f);

        float blend =
            1f - Mathf.Exp(-8f * Time.deltaTime);

        Vector3 pos =
            visualStartPosition +
            Vector3.up *
            (Mathf.Abs(Mathf.Sin(gaitTime)) *
            bobAmount * movement);

        Quaternion rot =
            visualStartRotation *
            Quaternion.Euler(
                Mathf.Sin(gaitTime) * 3f * movement,
                0f,
                Mathf.Sin(gaitTime * 0.5f) * 2f * movement
            );

        visualRoot.localPosition =
            Vector3.Lerp(visualRoot.localPosition, pos, blend);

        visualRoot.localRotation =
            Quaternion.Slerp(
                visualRoot.localRotation,
                rot,
                blend
            );
    }
}
