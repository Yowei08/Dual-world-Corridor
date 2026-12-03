using UnityEngine;

/// <summary>
/// Procedural visual animator for Sentinel_PendulumGuard.
/// Drives levitation bob, broken clockwork halo rotation, gyro ring spin,
/// forward ram tilt during Charge, eye flare, and complete 2D-world freeze
/// without modifying SentinelAI or any gameplay scripts/colliders.
/// </summary>
[DisallowMultipleComponent]
public class SentinelVisualAnimator : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Procedural Motion")]
    public float bobAmplitude = 0.055f;
    public float bobFrequency = 2.2f;
    public float haloSpinSpeed = 24f;
    public float gyroSpinSpeed = 110f;
    public float chargeSpeedThreshold = 6.2f;

    private Transform _rootTransform;
    private Transform _bodyRoot;
    private Transform _brokenHalo;
    private Transform _gyroRing;
    private Transform _shield;
    private Renderer _eyeRenderer;
    private Renderer _pendGlowRenderer;

    private Vector3 _baseLocalPos;
    private Vector3 _lastRootPos;
    private float _phase;
    private float _smoothedSpeed;
    private float _currentTiltX;
    private MaterialPropertyBlock _mpb;

    private void Awake()
    {
        _rootTransform = transform.parent != null ? transform.parent : transform;
        _baseLocalPos = transform.localPosition;
        _lastRootPos = _rootTransform.position;
        _phase = Random.Range(0f, Mathf.PI * 2f);
        _mpb = new MaterialPropertyBlock();

        CacheParts();
    }

    private void OnEnable()
    {
        if (_rootTransform == null)
        {
            _rootTransform = transform.parent != null ? transform.parent : transform;
        }
        _lastRootPos = _rootTransform.position;
        _smoothedSpeed = 0f;
        _currentTiltX = 0f;

        // Clear any stray PropertyBlock on stone/brass renderers so they keep their true URP Lit colors
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r != _eyeRenderer && r != _pendGlowRenderer)
            {
                r.SetPropertyBlock(null);
            }
        }
    }

    private void CacheParts()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Sentinel_BrokenHaloPivot" || t.name == "Sentinel_BrokenHalo")
            {
                if (_brokenHalo == null || t.name == "Sentinel_BrokenHaloPivot")
                {
                    _brokenHalo = t;
                }
            }
            else if (t.name == "Sentinel_GyroRing")
            {
                _gyroRing = t;
            }
            else if (t.name == "Sentinel_Shield")
            {
                _shield = t;
            }
            else if (t.name == "Sentinel_EyeGlow")
            {
                _eyeRenderer = t.GetComponent<Renderer>();
            }
            else if (t.name == "Sentinel_PendulumGlow")
            {
                _pendGlowRenderer = t.GetComponent<Renderer>();
            }
        }
    }

    private void LateUpdate()
    {
        // Freeze completely in 2D Past world like an ancient clockwork stone statue!
        if (WorldSwitchManage.Instance != null && !WorldSwitchManage.Instance.nowWorld)
        {
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f)
        {
            return;
        }

        Vector3 curPos = _rootTransform.position;
        Vector3 delta = curPos - _lastRootPos;
        _lastRootPos = curPos;

        float horizSpeed = new Vector2(delta.x, delta.z).magnitude / dt;
        if (horizSpeed > 30f)
        {
            horizSpeed = 0f;
        }
        _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, horizSpeed, 1f - Mathf.Exp(-10f * dt));

        bool isCharging = _smoothedSpeed > chargeSpeedThreshold;
        float speedMult = isCharging ? 3.2f : (_smoothedSpeed > 0.5f ? 1.5f : 1.0f);

        // 1. Levitation bob
        _phase += dt * bobFrequency * (isCharging ? 1.8f : 1.0f);
        float bobY = Mathf.Sin(_phase) * bobAmplitude * (isCharging ? 0.45f : 1.0f);
        transform.localPosition = _baseLocalPos + new Vector3(0f, bobY, 0f);

        // 2. Forward ram tilt when patrolling or charging
        float targetTilt = isCharging ? 18f : (_smoothedSpeed > 0.6f ? 6f : 0f);
        _currentTiltX = Mathf.Lerp(_currentTiltX, targetTilt, 1f - Mathf.Exp(-10f * dt));
        transform.localRotation = Quaternion.Euler(_currentTiltX, 0f, 0f);

        // 3. Spin broken brass gear halo & lower gyro ring
        if (_brokenHalo != null)
        {
            _brokenHalo.Rotate(0f, 0f, haloSpinSpeed * speedMult * dt, Space.Self);
        }
        if (_gyroRing != null)
        {
            _gyroRing.Rotate(0f, gyroSpinSpeed * speedMult * dt, 0f, Space.Self);
        }

        // 4. Subtle shield hover counter-bob
        if (_shield != null && _shield.gameObject.activeSelf)
        {
            Vector3 sp = _shield.localPosition;
            sp.y = 1.05f + Mathf.Cos(_phase * 1.15f) * 0.025f;
            _shield.localPosition = sp;
        }

        // 5. Eye & pendulum core emission pulse (bright crimson flare when charging!)
        float pulse = 0.85f + 0.15f * Mathf.Sin(_phase * 2.5f);
        Color glow = isCharging
            ? new Color(3.6f * pulse, 0.25f, 0.12f, 1f)
            : new Color(1.9f * pulse, 0.32f * pulse, 0.16f, 1f);

        ApplyGlow(_eyeRenderer, glow);
        ApplyGlow(_pendGlowRenderer, glow * 0.8f);
    }

    private void ApplyGlow(Renderer r, Color hdrColor)
    {
        if (r == null)
        {
            return;
        }
        r.GetPropertyBlock(_mpb);
        _mpb.SetColor(EmissionColorId, hdrColor);
        r.SetPropertyBlock(_mpb);
    }
}
