// DimensionTransition.cs
// A 档维度切换过渡（0.35s）：全屏扫光 + 假色差 + 暗角 + 相机 FOV 冲击 + Volume 后处理权重
//
// 设计要点：
//   · 只读维度状态（DimensionState.Is2D），不接管切换本身，不锁输入 → 玩家切完立刻能走
//   · 幅度、时长、颜色、方向全在 Inspector 里调
//   · 禁止叠加：动画中再次切换只会重置一次，不会出现两套扫光
//   · 不依赖任何队友脚本的修改

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

public class DimensionTransition : MonoBehaviour
{
    [Header("引用（留空会自动找）")]
    [Tooltip("全屏过渡层（用 Integration/DimensionWipe 材质的 RawImage）")]
    public RawImage overlay;
    [Tooltip("可选：全局 Volume，用来带动色差/暗角等后处理")]
    public Volume volume;

    [Header("时长")]
    [Tooltip("整个过渡的时长（秒）")]
    public float duration = 0.5f;
    [Tooltip("扫光走完全屏占前多少比例（0~1），剩下的时间用于余辉淡出")]
    [Range(0.15f, 0.95f)] public float sweepPortion = 0.72f;

    [Header("强度")]
    [Range(0f, 1f)] public float flashStrength = 0.26f;
    [Range(0f, 1f)] public float vignetteStrength = 0.78f;
    [Range(0f, 0.08f)] public float aberration = 0.022f;
    [Tooltip("全屏色染强度：越大整屏被染色越明显")]
    [Range(0f, 1f)] public float washStrength = 0.55f;
    [Range(0f, 20f)] public float fovPunch = 10f;

    [Header("颜色")]
    public Color toPastColor = new Color(1.00f, 0.82f, 0.45f);   // 切去 2D：暖金
    public Color toPresentColor = new Color(0.45f, 0.78f, 1.00f); // 回 3D：冷蓝

    [Header("扫光形态")]
    [Range(0.02f, 0.6f)] public float bandWidth = 0.30f;
    [Range(0.5f, 8f)] public float edgeSharpness = 3f;

    [Header("调试")]
    public bool debugLog = false;

    private Material mat;
    private Camera activeCamera;
    private float baseFov = 60f;
    private float volumeWeightMax;
    private float volumeWeightBase;

    private bool lastIs2D;
    private bool inited;
    private float timer = -1f;
    private int playDir = 1;   // +1 = 切去 2D，-1 = 回 3D

    private int pProgress, pBandX, pColorA, pColorB, pFlash, pVignette, pAberration, pBandWidth, pEdge, pWash;

    private void Awake()
    {
        if (overlay == null)
        {
            RawImage[] all = GetComponentsInChildren<RawImage>(true);
            if (all.Length > 0) overlay = all[0];
        }

        if (overlay != null && overlay.material != null) mat = overlay.material;

        if (volume == null) volume = GetComponentInChildren<Volume>(true);
        if (volume != null)
        {
            volumeWeightMax = Mathf.Max(1f, volume.weight);
            volumeWeightBase = 0f;
        }

        pProgress   = Shader.PropertyToID("_Progress");
        pBandX      = Shader.PropertyToID("_BandX");
        pColorA     = Shader.PropertyToID("_ColorA");
        pColorB     = Shader.PropertyToID("_ColorB");
        pFlash      = Shader.PropertyToID("_Flash");
        pVignette   = Shader.PropertyToID("_Vignette");
        pAberration = Shader.PropertyToID("_Aberration");
        pBandWidth  = Shader.PropertyToID("_BandWidth");
        pEdge       = Shader.PropertyToID("_Edge");
        pWash       = Shader.PropertyToID("_Wash");

        ApplyIdle();
    }

    private void Update()
    {
        bool is2D = DimensionState.Is2D;

        if (!inited)
        {
            inited = true;
            lastIs2D = is2D;
            return;
        }

        if (is2D != lastIs2D)
        {
            lastIs2D = is2D;
            Play(is2D ? 1 : -1);
        }

        if (timer >= 0f) Advance();
    }

    /// <summary>播放一次过渡。dir = +1 去 2D（暖金），-1 回 3D（冷蓝）。</summary>
    public void Play(int dir)
    {
        playDir = dir;
        timer = 0f;

        if (dir > 0)
        {
            matSafe(pColorA, toPastColor);
            matSafe(pColorB, toPastColor);
        }
        else
        {
            matSafe(pColorA, toPresentColor);
            matSafe(pColorB, toPresentColor);
        }

        matSafe(pBandWidth, bandWidth);
        matSafe(pEdge, edgeSharpness);

        CaptureCamera();
        if (debugLog) Debug.Log("[Transition] 维度切换过渡 dir=" + dir);
    }

    private void Advance()
    {
        timer += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));

        // 扫光推进：0 → 1.25（跑到屏幕外一点）
        float sweepT = Mathf.Clamp01(t / Mathf.Max(0.05f, sweepPortion));
        float eased = Mathf.SmoothStep(0f, 1f, sweepT);
        float bandX = Mathf.Lerp(-0.30f, 1.30f, eased);

        // 整体强度：进入时快速拉起，结尾缓出
        float rise = Mathf.Clamp01(t / 0.18f);
        float fall = 1f - Mathf.Clamp01((t - sweepPortion) / Mathf.Max(0.05f, 1f - sweepPortion));
        float power = Mathf.SmoothStep(0f, 1f, rise) * Mathf.SmoothStep(0f, 1f, fall);

        matSafe(pProgress, power);
        matSafe(pBandX, bandX);
        matSafe(pFlash, flashStrength * power);
        matSafe(pVignette, vignetteStrength * power);
        matSafe(pAberration, aberration * power);
        matSafe(pWash, washStrength * power);

        if (activeCamera != null)
        {
            activeCamera.fieldOfView = baseFov + fovPunch * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
        }

        if (volume != null)
        {
            volume.weight = Mathf.Lerp(volumeWeightBase, volumeWeightMax, power);
        }

        if (t >= 1f)
        {
            timer = -1f;
            ApplyIdle();
        }
    }

    private void ApplyIdle()
    {
        matSafe(pProgress, 0f);
        matSafe(pFlash, 0f);
        matSafe(pVignette, 0f);
        matSafe(pAberration, 0f);
        matSafe(pWash, 0f);
        matSafe(pBandX, -0.3f);
        if (overlay != null) overlay.raycastTarget = false;
        if (activeCamera != null) activeCamera.fieldOfView = baseFov;
        if (volume != null) volume.weight = 0f;
    }

    private void CaptureCamera()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            Camera[] all = Camera.allCameras;
            if (all != null && all.Length > 0) cam = all[0];
        }

        if (cam != null && cam != activeCamera)
        {
            if (activeCamera != null) activeCamera.fieldOfView = baseFov;
            activeCamera = cam;
            baseFov = cam.fieldOfView;
        }
    }

    private void matSafe(int id, float v)
    {
        if (mat != null) mat.SetFloat(id, v);
    }

    private void matSafe(int id, Color c)
    {
        if (mat != null) mat.SetColor(id, c);
    }
}
