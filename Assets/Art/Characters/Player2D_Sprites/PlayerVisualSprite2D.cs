using UnityEngine;

/// <summary>
/// True 2D frame-by-frame SpriteRenderer animation driver for Player2D.
/// Plays cel-illustrated 2D Idle / Run / Jump sprite sequences matching the protagonist's design
/// without modifying any programmer gameplay scripts or colliders.
/// </summary>
[DisallowMultipleComponent]
public class PlayerVisualSprite2D : MonoBehaviour
{
    public SpriteRenderer spriteRenderer;
    public Sprite[] idleFrames;
    public Sprite[] runFrames;
    public Sprite[] jumpFrames;

    [Tooltip("Playback frame rate for 2D Idle breathing loop.")]
    public float idleFps = 9f;

    [Tooltip("Playback frame rate for 2D Run cycle.")]
    public float runFps = 15f;

    [Tooltip("Playback frame rate for 2D Jump takeoff/air sequence.")]
    public float jumpFps = 13f;

    [Tooltip("地面检测层（默认取 Ground 层）。上下坡时靠它判断是不是还踩着地，避免被误判成空中。")]
    public LayerMask groundMask;

    [Tooltip("脚底向下探的距离（米）。要比角色离地间隙大一点。")]
    public float groundProbeDistance = 0.28f;

    [Tooltip("接地判定宽限期（秒）。贴地抖动时不至于在跑步/跳跃之间闪烁。")]
    public float groundGraceTime = 0.06f;

    private Transform _player2DRoot;
    private Vector3 _lastRootPos;
    private float _frameTimer;
    private int _frameIndex;
    private int _currentState; // 0 = Idle, 1 = Run, 2 = Jump/Air
    private float _airTimer;
    private float _groundedTimer;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        // 没在 Inspector 里指定就用【全层】：脚底接地判定不该锁层。
        // 以前退回 Ground 层，站在 Default 层的平台上就会被当成空中，跳跃帧一直播。
        if (groundMask == 0)
        {
            groundMask = Physics2D.AllLayers & ~LayerMask.GetMask("Ignore Raycast");
        }

        _player2DRoot = ResolvePlayer2DRoot();
        _lastRootPos = _player2DRoot.position;
        ApplyInitialFrame();
    }

    private void OnEnable()
    {
        if (_player2DRoot == null)
        {
            _player2DRoot = ResolvePlayer2DRoot();
        }
        _lastRootPos = _player2DRoot.position;
        _frameTimer = 0f;
        _frameIndex = 0;
        _currentState = 0;
        _airTimer = 0f;
        _groundedTimer = 0f;
        ApplyInitialFrame();
    }

    /// <summary>
    /// 脚底是否踩在地面：从精灵包围盒底部向下做一次 BoxCast，命中 Ground 层就算接地。
    /// 斜坡（法线不是正上方）同样算地面，所以上下坡时不会被判成空中。
    /// </summary>
    private bool CheckGrounded()
    {
        if (spriteRenderer == null || spriteRenderer.sprite == null)
        {
            return false;
        }

        Bounds bounds = spriteRenderer.bounds;

        // 从脚底稍往下一点开始探，避免一开始就卡在自身碰撞体里
        Vector2 origin = new Vector2(bounds.center.x, bounds.min.y - 0.02f);
        Vector2 size = new Vector2(Mathf.Max(0.05f, bounds.size.x * 0.7f), 0.05f);

        RaycastHit2D hit = Physics2D.BoxCast(
            origin,
            size,
            0f,
            Vector2.down,
            Mathf.Max(0.02f, groundProbeDistance),
            groundMask);

        // 全层检测后触发器（拾取物/存档点/机关感应区）会挡在脚下，必须排除
        return hit.collider != null && !hit.collider.isTrigger;
    }

    private Transform ResolvePlayer2DRoot()
    {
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

    private void ApplyInitialFrame()
    {
        if (spriteRenderer != null && idleFrames != null && idleFrames.Length > 0)
        {
            spriteRenderer.sprite = idleFrames[0];
        }
    }

    private void LateUpdate()
    {
        if (spriteRenderer == null || _player2DRoot == null)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f)
        {
            return;
        }

        Vector3 pos = _player2DRoot.position;
        Vector3 delta = pos - _lastRootPos;
        _lastRootPos = pos;

        Vector3 vel = delta / dt;
        if (Mathf.Abs(vel.x) > 25f || Mathf.Abs(vel.y) > 35f)
        {
            vel = Vector3.zero;
        }

        float absVx = Mathf.Abs(vel.x);
        float vy = vel.y;

        // ===== 接地判定：上下坡时竖直速度天生不为 0，不能再用 vy 判断空中 =====
        // 用脚底向下的几何检测判断有没有踩到地面（斜坡也算地面），这样走上/下坡时才会继续播跑步动画。
        bool grounded = CheckGrounded();

        if (grounded)
        {
            _groundedTimer = 0f;
            _airTimer = 0f;
        }
        else
        {
            _groundedTimer += dt;

            if (Mathf.Abs(vy) > 0.35f)
            {
                _airTimer += dt;
            }
        }

        // 宽限期内仍当作在地面，避免贴地/坡面抖动导致动画状态来回闪
        bool inAir = !grounded
            && _groundedTimer > groundGraceTime
            && (_airTimer > 0.05f || Mathf.Abs(vy) > 1.8f);

        int nextState = inAir ? 2 : (absVx > 0.25f ? 1 : 0);

        if (nextState != _currentState)
        {
            _currentState = nextState;
            _frameTimer = 0f;
            _frameIndex = 0;
        }

        if (_currentState == 0 && idleFrames != null && idleFrames.Length > 0)
        {
            _frameTimer += dt * idleFps;
            int idx = Mathf.FloorToInt(_frameTimer) % idleFrames.Length;
            spriteRenderer.sprite = idleFrames[idx];
        }
        else if (_currentState == 1 && runFrames != null && runFrames.Length > 0)
        {
            float speedRatio = Mathf.Clamp(absVx / 5.5f, 0.75f, 1.25f);
            _frameTimer += dt * runFps * speedRatio;
            int idx = Mathf.FloorToInt(_frameTimer) % runFrames.Length;
            spriteRenderer.sprite = runFrames[idx];
        }
        else if (_currentState == 2 && jumpFrames != null && jumpFrames.Length > 0)
        {
            // Map upward launch -> apex -> fall cleanly across jumpFrames!
            _frameTimer += dt * jumpFps;
            int maxIdx = jumpFrames.Length - 1;
            int idx;
            if (vy > 1.2f)
            {
                // Rising: play launch frames up to mid-air pose
                int apexIdx = Mathf.Max(0, maxIdx / 2);
                idx = Mathf.Min(Mathf.FloorToInt(_frameTimer), apexIdx);
            }
            else
            {
                // Apex / Falling: hold graceful airborne descent frames
                int fallStart = Mathf.Max(0, maxIdx / 2);
                idx = Mathf.Clamp(fallStart + Mathf.FloorToInt(_frameTimer * 0.5f), fallStart, maxIdx);
            }
            spriteRenderer.sprite = jumpFrames[idx];
        }
    }
}
