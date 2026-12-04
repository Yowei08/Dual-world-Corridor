using UnityEngine;

/// <summary>
/// 通用守卫 AI：巡逻 → 左右观察 → 发现玩家预警 → 冲撞 → 恢复。
/// 与 StaticGuard / ShieldGuard 共用，只负责移动和仇恨，不管血量和掉落。
/// 2D 世界冻结。
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class SentinelAI : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string sentinelId = "Sentinel_A";
    [SerializeField] private bool isShielded;

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolDistance = 4f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float observeDuration = 1.4f;
    [SerializeField] private float observeAngle = 60f;

    [Header("Detection")]
    [SerializeField] private float sightRange = 18f;
    [SerializeField] private float sightHalfAngle = 70f;
    [SerializeField] private float cliffProbeDistance = 1.2f;
    [SerializeField] private float wallProbeDistance = 0.8f;
    [SerializeField] private LayerMask groundLayer = 0;
    [SerializeField] private LayerMask wallLayer = 0;
    [SerializeField] private float sharedAggroRadius = 8f;

    [Header("Combat")]
    [SerializeField] private float alertDuration = 0.8f;
    [SerializeField] private float chargeSpeed = 9f;
    [SerializeField] private float chargeDuration = 1.2f;
    [SerializeField] private float recoverDuration = 1f;

    [Header("Attack")]
    [Tooltip("冲撞命中玩家造成的伤害")]
    [SerializeField] private int attackDamage = 1;
    [Tooltip("冲撞伤害判定距离")]
    [SerializeField] private float attackRange = 1.6f;
    [Tooltip("两次冲撞伤害的最小间隔（秒）")]
    [SerializeField] private float attackCooldown = 1.2f;
    [Tooltip("命中后把玩家击退多远（冲击的实感来源）")]
    [SerializeField] private float attackKnockback = 2f;

    [Header("Search")]
    [Tooltip("玩家脱离视野后，去最后看到的位置搜索的时长（秒）")]
    [SerializeField] private float searchDuration = 3f;
    [Tooltip("搜索时的移动速度")]
    [SerializeField] private float searchSpeed = 4f;

    private static readonly System.Collections.Generic.List<SentinelAI> live =
        new System.Collections.Generic.List<SentinelAI>();

    private CharacterController controller;
    private Transform player3D;
    private Vector3 spawnPosition;
    private Vector3 patrolRight;
    private Vector3 patrolTarget;
    private Vector3 chargeDirection;
    private Quaternion observeBaseRotation;

    private int patrolIndex;
    private float stateEndTime;
    private float observeStartTime;
    private float verticalSpeed;
    private float nextAttackTime;

    private bool isFrozen2D;
    private bool isDead;
    private E_SentinelState state;

    private Vector3 lastKnownPlayerPosition;
    private bool hasLastKnownPosition;

    private StaticGuard staticGuard;
    private ShieldGuard shieldGuard;

    public bool IsAlerting
    {
        get { return !isDead && (state == E_SentinelState.Alert || state == E_SentinelState.Charge); }
    }

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        if (controller == null)
        {
            controller = gameObject.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.5f;
            controller.center = new Vector3(0f, 1f, 0f);
        }

        spawnPosition = transform.position;
        patrolRight = transform.right;
        FindPlayer();

        if (!live.Contains(this))
        {
            live.Add(this);
        }

        // 官方血量脚本死亡时会禁用所有 Collider（CharacterController 也是 Collider）、
        // 并隐藏外观子物体，但根对象仍然存活，AI 会继续每帧 Move →
        // 报 "CharacterController.Move called on inactive controller"。
        // 这里订阅死亡事件，一旦阵亡立刻停掉 AI。
        staticGuard = GetComponent<StaticGuard>();
        if (staticGuard != null)
        {
            staticGuard.onKilled.AddListener(OnGuardKilled);
        }

        shieldGuard = GetComponent<ShieldGuard>();
        if (shieldGuard != null)
        {
            shieldGuard.onKilled.AddListener(OnGuardKilled);
        }

        EnterPatrol();
    }

    private void OnDestroy()
    {
        if (staticGuard != null)
        {
            staticGuard.onKilled.RemoveListener(OnGuardKilled);
        }

        if (shieldGuard != null)
        {
            shieldGuard.onKilled.RemoveListener(OnGuardKilled);
        }

        live.Remove(this);
    }

    /// <summary>血量脚本判定阵亡后回调：立即停止 AI，避免驱动已禁用的 CharacterController。</summary>
    private void OnGuardKilled()
    {
        isDead = true;
        state = E_SentinelState.Patrol;
        enabled = false;
    }

    private void FindPlayer()
    {
        if (PlayerCenter.Instance != null && PlayerCenter.Instance.player3D != null)
        {
            player3D = PlayerCenter.Instance.player3D.transform;
            return;
        }

        PlayerController3D player = FindFirstObjectByType<PlayerController3D>();
        if (player != null)
        {
            player3D = player.transform;
        }
    }

    private void Update()
    {
        if (isDead || controller == null || !controller.enabled || !controller.gameObject.activeInHierarchy)
        {
            return;
        }

        if (!WorldSwitchManage.Instance.nowWorld)
        {
            if (!isFrozen2D)
            {
                isFrozen2D = true;
                state = E_SentinelState.Patrol;
            }
            return;
        }

        if (isFrozen2D)
        {
            isFrozen2D = false;
            EnterRecover();
        }

        // 盾卫维度切换后的停滞期：AI 也停，保持「绕背窗口」的机制
        if (isShielded && shieldGuard != null && shieldGuard.Frozen)
        {
            return;
        }

        switch (state)
        {
            case E_SentinelState.Patrol:
                UpdatePatrol();
                break;
            case E_SentinelState.Observe:
                UpdateObserve();
                break;
            case E_SentinelState.Alert:
                UpdateAlert();
                break;
            case E_SentinelState.Charge:
                UpdateCharge();
                break;
            case E_SentinelState.Recover:
                UpdateRecover();
                break;
            case E_SentinelState.Search:
                UpdateSearch();
                break;
        }
    }

    private void EnterPatrol()
    {
        state = E_SentinelState.Patrol;
        ChoosePatrolTarget();
    }

    private void UpdatePatrol()
    {
        if (TryGetSharedAlertTarget(out Transform target))
        {
            player3D = target;
            EnterAlert();
            return;
        }

        if (player3D != null && CanSeePlayer())
        {
            EnterAlert();
            return;
        }

        if (Vector3.Distance(transform.position, patrolTarget) <= 0.2f)
        {
            EnterObserve();
            return;
        }

        Vector3 patrolDir = patrolTarget - transform.position;
        patrolDir.y = 0f;

        if (ShouldTurnAround(patrolDir))
        {
            patrolIndex++;
            ChoosePatrolTarget();
            return;
        }

        MoveTowards(patrolTarget, moveSpeed);
    }

    private void ChoosePatrolTarget()
    {
        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                int index = (patrolIndex + i) % patrolPoints.Length;
                Transform point = patrolPoints[index];

                if (point != null)
                {
                    patrolIndex = index;
                    patrolTarget = point.position;
                    return;
                }
            }
        }

        float side = patrolIndex % 2 == 0 ? 1f : -1f;
        patrolTarget = spawnPosition + patrolRight * patrolDistance * side;
    }

    private void EnterObserve()
    {
        state = E_SentinelState.Observe;
        observeStartTime = Time.time;
        stateEndTime = Time.time + observeDuration;
        observeBaseRotation = transform.rotation;
    }

    private void UpdateObserve()
    {
        if (TryGetSharedAlertTarget(out Transform target))
        {
            player3D = target;
            EnterAlert();
            return;
        }

        if (player3D != null && CanSeePlayer())
        {
            EnterAlert();
            return;
        }

        // 盾兵不做左右观察（盾牌始终朝玩家，由 ShieldGuard 控制朝向），普通哨兵才左右扫视
        if (!isShielded)
        {
            float progress = Mathf.Clamp01((Time.time - observeStartTime) / Mathf.Max(0.01f, observeDuration));
            float yawOffset;

            if (progress < 0.2f)
            {
                yawOffset = 0f;
            }
            else if (progress < 0.45f)
            {
                yawOffset = Mathf.Lerp(0f, -observeAngle, (progress - 0.2f) / 0.25f);
            }
            else if (progress < 0.7f)
            {
                yawOffset = Mathf.Lerp(-observeAngle, observeAngle, (progress - 0.45f) / 0.25f);
            }
            else
            {
                yawOffset = Mathf.Lerp(observeAngle, 0f, (progress - 0.7f) / 0.3f);
            }

            Quaternion targetRotation = observeBaseRotation * Quaternion.Euler(0f, yawOffset, 0f);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);
        }

        if (Time.time >= stateEndTime)
        {
            patrolIndex++;
            EnterPatrol();
        }
    }

    private void EnterAlert()
    {
        state = E_SentinelState.Alert;
        stateEndTime = Time.time + alertDuration;

        // 记住玩家最后出现的位置，追丢后好去那儿搜索
        if (player3D != null)
        {
            lastKnownPlayerPosition = player3D.position;
            hasLastKnownPosition = true;
        }

        FacePlayer();
        BroadcastAlert();
    }

    private void UpdateAlert()
    {
        FacePlayer();

        if (Time.time >= stateEndTime)
        {
            EnterCharge();
        }
    }

    private void EnterCharge()
    {
        state = E_SentinelState.Charge;
        stateEndTime = Time.time + chargeDuration;

        chargeDirection = player3D != null
            ? player3D.position - transform.position
            : transform.forward;

        chargeDirection.y = 0f;
        chargeDirection = chargeDirection.normalized;
        FaceDirection(chargeDirection);
    }

    private void UpdateCharge()
    {
        // 动态追踪：玩家移动了，跟着调整冲撞方向
        if (player3D != null)
        {
            Vector3 toPlayer = player3D.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                chargeDirection = toPlayer.normalized;
            }
        }

        // 前方是悬崖或墙：先尝试左右绕行，绕不过才收手
        if (ShouldTurnAround(chargeDirection))
        {
            if (TrySteerAround(chargeDirection, out Vector3 steerDir))
            {
                chargeDirection = steerDir;
                FaceDirection(chargeDirection);
                Move(chargeDirection, chargeSpeed);
            }
            else
            {
                EnterRecover();
                return;
            }
        }
        else
        {
            Move(chargeDirection, chargeSpeed);
        }

        // 命中玩家后立即收手：有节奏、不呆顶、不穿模
        if (TryDealDamage())
        {
            EnterRecover();
            return;
        }

        if (Time.time >= stateEndTime)
        {
            EnterRecover();
        }
    }

    /// <summary>前方被悬崖/墙挡住时，左右各试探几个角度，找一条能走的方向绕过去。</summary>
    private bool TrySteerAround(Vector3 forward, out Vector3 steerDir)
    {
        steerDir = forward;

        float[] angles = { 45f, -45f, 90f, -90f, 135f, -135f };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 candidate = Quaternion.Euler(0f, angles[i], 0f) * forward;
            if (!ShouldTurnAround(candidate))
            {
                steerDir = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>冲撞命中判定：距离 + 冷却，命中后对玩家扣血并击退。返回是否命中。</summary>
    private bool TryDealDamage()
    {
        if (player3D == null || Time.time < nextAttackTime)
        {
            return false;
        }

        if (Vector3.Distance(transform.position, player3D.position) > attackRange)
        {
            return false;
        }

        PlayerHealth health = player3D.GetComponent<PlayerHealth>();
        if (health == null)
        {
            return false;
        }

        // 盾兵：冲撞只负责「撞到就收手」，伤害和击退交给 ShieldGuard 的盾击，避免双份伤害
        if (!isShielded)
        {
            health.TakeDamage(attackDamage);

            if (attackKnockback > 0f)
            {
                Vector3 away = player3D.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                away = away.normalized;

                CharacterController cc = player3D.GetComponent<CharacterController>();
                if (cc != null) cc.Move(away * attackKnockback);
                else player3D.position += away * attackKnockback;
            }
        }

        nextAttackTime = Time.time + attackCooldown;
        return true;
    }

    private void EnterRecover()
    {
        state = E_SentinelState.Recover;
        stateEndTime = Time.time + recoverDuration;
    }

    private void UpdateRecover()
    {
        if (Time.time >= stateEndTime)
        {
            // 还看得到玩家 → 继续追；否则去最后位置搜索；从没发现过 → 回巡逻
            if (player3D != null && CanSeePlayer())
            {
                EnterAlert();
            }
            else if (hasLastKnownPosition)
            {
                EnterSearch();
            }
            else
            {
                EnterPatrol();
            }
        }
    }

    private void EnterSearch()
    {
        state = E_SentinelState.Search;
        stateEndTime = Time.time + searchDuration;
    }

    private void UpdateSearch()
    {
        // 搜索途中又看到玩家 → 重新追
        if (player3D != null && CanSeePlayer())
        {
            EnterAlert();
            return;
        }

        if (TryGetSharedAlertTarget(out Transform target))
        {
            player3D = target;
            EnterAlert();
            return;
        }

        // 走向最后看到玩家的位置，前方有悬崖就不硬走
        Vector3 toLast = lastKnownPlayerPosition - transform.position;
        toLast.y = 0f;

        if (toLast.sqrMagnitude > 0.3f * 0.3f && !ShouldTurnAround(toLast))
        {
            MoveTowards(lastKnownPlayerPosition, searchSpeed);
        }

        // 搜索超时 → 放弃，回巡逻
        if (Time.time >= stateEndTime)
        {
            hasLastKnownPosition = false;
            EnterPatrol();
        }
    }

    private bool CanSeePlayer()
    {
        if (player3D == null)
        {
            return false;
        }

        Vector3 toPlayer = player3D.position - transform.position;
        toPlayer.y = 0f;

        float distance = toPlayer.magnitude;
        if (distance > sightRange)
        {
            return false;
        }

        float angle = Vector3.Angle(transform.forward, toPlayer.normalized);
        if (angle > sightHalfAngle)
        {
            return false;
        }

        LayerMask wall = ResolveWallMask();
        Vector3 origin = transform.position + Vector3.up * 1f;
        Vector3 target = player3D.position + Vector3.up * 1f;

        if (Physics.Linecast(origin, target, out RaycastHit hit, wall))
        {
            return false;
        }

        return true;
    }

    private bool ShouldTurnAround(Vector3 forward)
    {
        LayerMask ground = ResolveGroundMask();
        LayerMask wall = ResolveWallMask();

        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
        {
            return false;
        }

        forward.Normalize();
        Vector3 origin = transform.position + Vector3.up * 1f;

        Vector3 cliffPoint = origin + forward * cliffProbeDistance;
        bool hasGround = Physics.Raycast(cliffPoint, Vector3.down, out RaycastHit groundHit, 3f, ground);

        if (!hasGround || groundHit.distance > 2.5f)
        {
            return true;
        }

        if (Physics.Raycast(origin, forward, wallProbeDistance, wall))
        {
            return true;
        }

        return false;
    }

    private bool TryGetSharedAlertTarget(out Transform target)
    {
        target = null;

        for (int i = 0; i < live.Count; i++)
        {
            SentinelAI other = live[i];

            if (other == null || other == this || !other.IsAlerting)
            {
                continue;
            }

            if (Vector3.Distance(other.transform.position, transform.position) <= sharedAggroRadius)
            {
                target = other.player3D;
                return true;
            }
        }

        return false;
    }

    private void BroadcastAlert()
    {
        for (int i = 0; i < live.Count; i++)
        {
            SentinelAI other = live[i];

            if (other == null || other == this)
            {
                continue;
            }

            if (Vector3.Distance(other.transform.position, transform.position) > sharedAggroRadius)
            {
                continue;
            }

            if (other.state == E_SentinelState.Patrol || other.state == E_SentinelState.Observe)
            {
                other.OnAlertBroadcast(player3D);
            }
        }
    }

    public void OnAlertBroadcast(Transform target)
    {
        if (isDead)
        {
            return;
        }

        if (target != null)
        {
            player3D = target;
        }

        EnterAlert();
    }

    private void MoveTowards(Vector3 target, float speed)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        direction.Normalize();
        FaceDirection(direction);
        Move(direction, speed);
    }

    private void Move(Vector3 direction, float speed)
    {
        if (controller == null || !controller.enabled)
        {
            return;
        }

        verticalSpeed += -9.81f * Time.deltaTime;

        Vector3 motion = direction * speed;
        motion.y = verticalSpeed;
        controller.Move(motion * Time.deltaTime);

        if (controller.isGrounded && verticalSpeed < 0f)
        {
            verticalSpeed = -2f;
        }
    }

    private void FacePlayer()
    {
        if (player3D == null)
        {
            return;
        }

        Vector3 direction = player3D.position - transform.position;
        direction.y = 0f;
        FaceDirection(direction);
    }

    private void FaceDirection(Vector3 direction)
    {
        // 盾兵：朝向交给 ShieldGuard（盾牌始终朝玩家），这里不干预，避免两个脚本抢 rotation
        if (isShielded)
        {
            return;
        }

        if (isFrozen2D || direction.sqrMagnitude < 0.001f)
        {
            return;
        }

        Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            target,
            turnSpeed * Time.deltaTime);
    }

    private LayerMask ResolveGroundMask()
    {
        if (groundLayer.value != 0)
        {
            return groundLayer;
        }

        int mask = LayerMask.GetMask("Ground");
        return mask != 0 ? mask : Physics.AllLayers;
    }

    private LayerMask ResolveWallMask()
    {
        if (wallLayer.value != 0)
        {
            return wallLayer;
        }

        int mask = LayerMask.GetMask("Wall");
        return mask != 0 ? mask : Physics.AllLayers;
    }
}
