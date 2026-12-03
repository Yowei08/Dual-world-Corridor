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

    private Transform _player2DRoot;
    private Vector3 _lastRootPos;
    private float _frameTimer;
    private int _frameIndex;
    private int _currentState; // 0 = Idle, 1 = Run, 2 = Jump/Air
    private float _airTimer;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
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
        ApplyInitialFrame();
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

        if (Mathf.Abs(vy) > 0.65f)
        {
            _airTimer += dt;
        }
        else
        {
            _airTimer = 0f;
        }

        bool inAir = _airTimer > 0.04f || Mathf.Abs(vy) > 1.8f;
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
