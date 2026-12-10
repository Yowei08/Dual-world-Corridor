using UnityEngine;

/// <summary>
/// Fighting-game punch air-shockwave & fist-impact flash VFX.
/// Fires right in front of the extended right fist on the impact frame for snappy hit-feel.
/// </summary>
public class PlayerAttackSlashVFX : MonoBehaviour
{
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

    [Tooltip("Forward distance of the punch shockwave in front of Player3D center.")]
    public float forwardOffset = 1.05f;

    [Tooltip("Right-hand horizontal offset in Player3D local space.")]
    public float rightOffset = 0.22f;

    [Tooltip("Chest/fist height offset relative to Player3D center.")]
    public float heightOffset = 0.28f;

    [Tooltip("Maximum diameter of the expanding sonic shockwave ring (meters).")]
    public float maxRingSize = 1.15f;

    [Tooltip("Snappy fighting-game impact duration (seconds).")]
    public float duration = 0.14f;

    private GameObject _ringObj;
    private Material _matInstance;
    private float _timer = -1f;
    private float _activeSideSign = 1f;

    private void Awake()
    {
        EnsureRingObject();
        if (_ringObj != null)
        {
            _ringObj.SetActive(false);
        }
    }

    private void OnDisable()
    {
        _timer = -1f;
        if (_ringObj != null)
        {
            _ringObj.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_matInstance != null)
        {
            Destroy(_matInstance);
        }
        if (_ringObj != null)
        {
            Destroy(_ringObj);
        }
    }

    public void PlaySlash()
    {
        PlayPunch(false);
    }

    public void PlayPunch(bool isLeftHand)
    {
        EnsureRingObject();
        if (_ringObj == null || _matInstance == null)
        {
            return;
        }

        _activeSideSign = isLeftHand ? -1f : 1f;
        _timer = 0f;
        _ringObj.transform.localPosition = new Vector3(rightOffset * _activeSideSign, heightOffset, forwardOffset);
        _ringObj.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
        _ringObj.transform.localScale = Vector3.one * (maxRingSize * 0.45f);

        _matInstance.SetFloat(ProgressId, 0f);
        _matInstance.SetFloat(AlphaId, 1f);
        _ringObj.SetActive(true);
    }

    private void LateUpdate()
    {
        if (_timer < 0f || _ringObj == null || _matInstance == null)
        {
            return;
        }

        _timer += Time.deltaTime;
        float t = Mathf.Clamp01(_timer / Mathf.Max(0.04f, duration));

        // Explosive ease-out expansion + crisp fade
        float expand = 1f - Mathf.Pow(1f - t, 2.5f);
        float scale = Mathf.Lerp(maxRingSize * 0.45f, maxRingSize, expand);
        _ringObj.transform.localScale = new Vector3(scale, scale, scale);
        _ringObj.transform.localPosition = new Vector3(rightOffset * _activeSideSign, heightOffset, forwardOffset + expand * 0.35f);

        float alpha = 1f - Mathf.SmoothStep(0.35f, 1.0f, t);
        _matInstance.SetFloat(ProgressId, expand);
        _matInstance.SetFloat(AlphaId, alpha);

        if (t >= 1f)
        {
            _timer = -1f;
            _ringObj.SetActive(false);
        }
    }

    private void EnsureRingObject()
    {
        if (_ringObj != null)
        {
            return;
        }

        Transform parentRoot = transform;
        CharacterController cc = GetComponentInParent<CharacterController>();
        if (cc != null)
        {
            parentRoot = cc.transform;
        }
        else if (transform.parent != null && transform.parent.name == "Model" && transform.parent.parent != null)
        {
            parentRoot = transform.parent.parent;
        }

        _ringObj = new GameObject("Player_PunchShockwave_VFX");
        _ringObj.transform.SetParent(parentRoot, false);

        MeshFilter mf = _ringObj.AddComponent<MeshFilter>();
        mf.sharedMesh = BuildQuadMesh();

        MeshRenderer mr = _ringObj.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Shader sh = Shader.Find("DualWorld/TimewornSlashArc");
        if (sh == null)
        {
            sh = Shader.Find("Universal Render Pipeline/Unlit");
        }
        _matInstance = new Material(sh);
        mr.sharedMaterial = _matInstance;
    }

    private static Mesh BuildQuadMesh()
    {
        Mesh mesh = new Mesh { name = "PunchShockwave_Quad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f),
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f),
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
