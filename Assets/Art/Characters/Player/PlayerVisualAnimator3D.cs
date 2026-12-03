using UnityEngine;

/// <summary>
/// Read-only visual animation & foot-grounding bridge for the rigged player model.
/// Drives Idle / Run / Jump Animator parameters and keeps sandal soles flush with the floor
/// without modifying any programmer gameplay scripts or colliders.
/// </summary>
[DisallowMultipleComponent]
public class PlayerVisualAnimator3D : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");

    [Tooltip("Animator on the rigged player model (auto-found if empty).")]
    public Animator animator;

    [Tooltip("Optional slash arc VFX component (auto-found if empty).")]
    public PlayerAttackSlashVFX slashVfx;

    [Tooltip("Attack animation cooldown in seconds (matches PlayerAttack.CD = 0.4s).")]
    public float attackCooldown = 0.4f;

    [Tooltip("Smoothing factor for horizontal speed parameter.")]
    public float speedDamp = 14f;

    [Tooltip("Upward velocity threshold (m/s) that triggers the Jump animation.")]
    public float jumpVelocityThreshold = 2.0f;

    [Tooltip("Enable for Player2D side-view mode: converts parent localScale.x flip into +/-90 deg Y rotation without inverting mesh normals.")]
    public bool is2DSideView = false;

    [Tooltip("Base uniform scale of the visual model.")]
    public float baseScale = 2.25f;

    [Tooltip("Base local Y offset from player center (0.92m above floor).")]
    public float baseLocalY = -0.92f;

    private CharacterController _cc;
    private Transform _rootTransform;
    private Transform _leftToe;
    private Transform _rightToe;
    private Transform _leftFoot;
    private Transform _rightFoot;

    private Vector3 _lastRootPos;
    private float _smoothedSpeed;
    private bool _wasGrounded = true;
    private float _airTimer;
    private bool _jumpTriggeredInAir;
    private bool _facingRight2D = true;
    private float _nextAttackTime = 0f;
    private float _lastAttackTime = -10f;
    private int _comboIndex = 0;
    private bool _pendingLeftPunch = false;
    private float _slashDelayTimer = -1f;
    private float _punchKickZ = 0f;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (slashVfx == null)
        {
            slashVfx = GetComponent<PlayerAttackSlashVFX>();
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheFootBones();
        }

        _cc = GetComponentInParent<CharacterController>();
        _rootTransform = ResolveRootTransform();
        _lastRootPos = _rootTransform.position;
    }

    private void CacheFootBones()
    {
        if (animator == null || !animator.isHuman)
        {
            return;
        }
        _leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
        _rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
        _leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        _rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    private Transform ResolveRootTransform()
    {
        if (_cc != null)
        {
            return _cc.transform;
        }
        if (transform.parent != null)
        {
            if (transform.parent.name == "Model" && transform.parent.parent != null)
            {
                return transform.parent.parent;
            }
            return transform.parent;
        }
        return transform;
    }

    private void OnEnable()
    {
        if (_cc == null)
        {
            _cc = GetComponentInParent<CharacterController>();
        }
        if (_rootTransform == null)
        {
            _rootTransform = ResolveRootTransform();
        }

        _lastRootPos = _rootTransform.position;
        _smoothedSpeed = 0f;
        _wasGrounded = true;
        _airTimer = 0f;
        _jumpTriggeredInAir = false;
        _slashDelayTimer = -1f;

        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheFootBones();
            animator.SetFloat(SpeedHash, 0f);
            animator.SetBool(IsGroundedHash, true);
        }
    }

    private void Update()
    {
        if (is2DSideView || animator == null)
        {
            return;
        }

        if (_slashDelayTimer >= 0f)
        {
            _slashDelayTimer -= Time.deltaTime;
            if (_slashDelayTimer < 0f)
            {
                // Snap visual body forward slightly on exact impact frame for punchy fighting-game hit-feel!
                _punchKickZ = 0.085f;
                if (slashVfx != null)
                {
                    slashVfx.PlayPunch(_pendingLeftPunch);
                }
            }
        }

        // Smoothly spring punch-kick forward impulse back to 0
        if (Mathf.Abs(_punchKickZ) > 0.0005f)
        {
            _punchKickZ = Mathf.Lerp(_punchKickZ, 0f, 1f - Mathf.Exp(-22f * Time.deltaTime));
            Vector3 lp = transform.localPosition;
            lp.z = _punchKickZ;
            transform.localPosition = lp;
        }

        InputCenter inp = InputCenter.Instance;
        if (inp != null && inp.attack && Time.time >= _nextAttackTime)
        {
            bool in3DWorld = WorldSwitchManage.Instance == null || WorldSwitchManage.Instance.nowWorld;
            if (in3DWorld)
            {
                // Alternate Right -> Left punch when attacking again within 0.95s combo window
                if (Time.time - _lastAttackTime <= 0.95f)
                {
                    _comboIndex = (_comboIndex + 1) % 2;
                }
                else
                {
                    _comboIndex = 0;
                }

                _lastAttackTime = Time.time;
                _nextAttackTime = Time.time + attackCooldown;
                _pendingLeftPunch = (_comboIndex == 1);

                animator.SetInteger(AttackIndexHash, _comboIndex);
                animator.ResetTrigger(AttackHash);
                animator.SetTrigger(AttackHash);
                _slashDelayTimer = 0.068f;
            }
        }
    }

    private void LateUpdate()
    {
        if (animator == null)
        {
            return;
        }

        if (_cc == null)
        {
            _cc = GetComponentInParent<CharacterController>();
            if (_cc != null)
            {
                _rootTransform = _cc.transform;
            }
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f)
        {
            return;
        }

        Vector3 currentPos = _rootTransform.position;
        Vector3 frameDelta = currentPos - _lastRootPos;
        _lastRootPos = currentPos;

        Vector3 velocity = frameDelta / dt;
        float horizSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        float vertSpeed = velocity.y;

        if (_cc != null)
        {
            float ccHoriz = new Vector2(_cc.velocity.x, _cc.velocity.z).magnitude;
            if (ccHoriz > horizSpeed)
            {
                horizSpeed = ccHoriz;
            }
            if (Mathf.Abs(_cc.velocity.y) > Mathf.Abs(vertSpeed))
            {
                vertSpeed = _cc.velocity.y;
            }
        }

        if (horizSpeed > 25f)
        {
            horizSpeed = 0f;
            vertSpeed = 0f;
        }

        _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, horizSpeed, 1f - Mathf.Exp(-speedDamp * dt));
        if (_smoothedSpeed < 0.02f)
        {
            _smoothedSpeed = 0f;
        }

        bool rawGrounded = _cc != null ? _cc.isGrounded : Mathf.Abs(vertSpeed) < 0.25f;
        if (rawGrounded && vertSpeed <= 0.5f)
        {
            _airTimer = 0f;
            _jumpTriggeredInAir = false;
        }
        else
        {
            _airTimer += dt;
        }

        bool isGrounded = rawGrounded || (_airTimer < 0.08f && vertSpeed < jumpVelocityThreshold);

        if (!_jumpTriggeredInAir && ((!isGrounded && vertSpeed > jumpVelocityThreshold) || (_wasGrounded && !isGrounded && vertSpeed > 0.8f)))
        {
            animator.SetTrigger(JumpHash);
            _jumpTriggeredInAir = true;
        }

        animator.SetFloat(SpeedHash, _smoothedSpeed);
        animator.SetBool(IsGroundedHash, isGrounded);
        _wasGrounded = isGrounded;

        if (is2DSideView && _rootTransform != null)
        {
            float parentScaleX = _rootTransform.localScale.x;
            bool parentFacingRight = parentScaleX >= 0f;
            if (Mathf.Abs(velocity.x) > 0.25f)
            {
                _facingRight2D = velocity.x > 0f;
            }
            else
            {
                _facingRight2D = parentFacingRight;
            }

            float signComp = parentScaleX < 0f ? -1f : 1f;
            transform.localScale = new Vector3(signComp * baseScale, baseScale, baseScale);

            float worldYaw = _facingRight2D ? 90f : -90f;
            transform.rotation = Quaternion.Euler(0f, worldYaw, 0f);
        }

        UpdateFootGrounding(rawGrounded, dt);
    }

    private void UpdateFootGrounding(bool grounded, float dt)
    {
        if (!grounded || is2DSideView || _cc == null || _leftFoot == null || _rightFoot == null)
        {
            return;
        }

        // Only calibrate vertical sole height while standing still; hold steady while running so stride never limps
        float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.6f, _smoothedSpeed));
        if (weight <= 0f)
        {
            return;
        }

        float floorY = _cc.bounds.min.y - _cc.skinWidth;
        if (Physics.Raycast(_cc.bounds.center, Vector3.down, out RaycastHit hit,
            _cc.bounds.extents.y + 0.35f, ~0, QueryTriggerInteraction.Ignore) &&
            hit.normal.y > 0.5f && !hit.transform.IsChildOf(_rootTransform))
        {
            floorY = hit.point.y;
        }

        // Foot rest bone sits horizontally at Y = 0.031m above the flat sandal sole in Player_Rigged.fbx
        float soleOffset = 0.031f * baseScale;
        float lowestSoleY = Mathf.Min(_leftFoot.position.y, _rightFoot.position.y) - soleOffset;
        if (_leftToe != null && _rightToe != null)
        {
            lowestSoleY = Mathf.Min(lowestSoleY, Mathf.Min(_leftToe.position.y, _rightToe.position.y) - 0.030f * baseScale);
        }

        float delta = (floorY - lowestSoleY) * weight;
        Vector3 local = transform.localPosition;
        float deltaLocal = transform.parent != null ? transform.parent.InverseTransformVector(Vector3.up * delta).y : delta;
        float target = Mathf.Clamp(local.y + deltaLocal, baseLocalY - 0.45f, baseLocalY + 0.45f);
        local.y = Mathf.Lerp(local.y, target, 1f - Mathf.Exp(-18f * dt));
        transform.localPosition = local;
    }
}
