// DimensionTransition.cs
// A 档维度切换过渡（0.5s）——"开屏式"视觉：径向光爆 + 放射光束 + 粒子拖尾 + 镜头推进
//
// 视觉层次（从后到前）：
//   ① 屏幕空间：DimensionRush 着色器 —— 中心白热核 + 扩散光环 + 放射光束
//   ② 相机空间：粒子爆发（发光碎片向外拖尾）
//   ③ 镜头：FOV 冲击 + 前推 0.35m
//   ④ 后处理：Volume 权重（色差 / 暗角 / 泛光）
//
// 约束：只读 DimensionState.Is2D，不接管切换、不锁输入；连按不会叠加。

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class DimensionTransition : MonoBehaviour
{
    [Header("引用（留空自动找）")]
    public RawImage overlay;
    public Volume volume;
    public ParticleSystem burst;

    [Header("时长")]
    [Tooltip("整个过渡的时长（秒）")]
    public float duration = 0.5f;
    [Tooltip("光环扩散占前多少比例，其余时间淡出")]
    [Range(0.2f, 0.95f)] public float expandPortion = 0.7f;

    [Header("屏幕空间")]
    [Range(0f, 1.2f)] public float spokesPower = 0.95f;
    [Range(4f, 80f)] public float streakCount = 34f;
    [Range(2f, 40f)] public float streakSharpness = 14f;
    [Range(0.05f, 1.5f)] public float streakLength = 0.85f;
    [Range(0f, 1f)] public float coreFlash = 1f;
    [Range(0f, 1f)] public float vignetteStrength = 0.8f;
    [Tooltip("整屏铺色：0 = 不铺（推荐，纯色铺满会很难看）")]
    [Range(0f, 1f)] public float washStrength = 0f;

    [Header("镜头")]
    [Range(0f, 20f)] public float fovPunch = 12f;
    [Range(0f, 1.5f)] public float dollyForward = 0.35f;

    [Header("粒子")]
    public int particleCount = 90;
    [Range(0f, 30f)] public float particleSpeed = 11f;

    [Header("颜色")]
    public Color toPastColor = new Color(1.00f, 0.82f, 0.42f);    // 切去 2D：暖金
    public Color toPresentColor = new Color(0.42f, 0.78f, 1.00f); // 回 3D：冷蓝

    [Header("调试")]
    public bool debugLog = false;

    private Material mat;
    private Camera cam;
    private float baseFov;
    private Vector3 camLocalHome;
    private bool camCaptured;

    private bool lastIs2D, inited;
    private float timer = -1f;

    private int pPower, pCore, pRingR, pRingW, pStreaks, pStreakPow, pStreakLen;
    private int pColorA, pColorB, pWash, pVignette;

    private float volumeMax = 1f;

    private void Awake()
    {
        if (overlay == null) overlay = GetComponentInChildren<RawImage>(true);
        if (overlay != null && overlay.material != null) mat = overlay.material;
        if (volume == null) volume = GetComponentInChildren<Volume>(true);
        if (volume != null) volumeMax = Mathf.Max(1f, volume.weight);

        pPower     = Shader.PropertyToID("_Power");
        pCore      = Shader.PropertyToID("_Core");
        pRingR     = Shader.PropertyToID("_RingR");
        pRingW     = Shader.PropertyToID("_RingW");
        pStreaks   = Shader.PropertyToID("_Streaks");
        pStreakPow = Shader.PropertyToID("_StreakPow");
        pStreakLen = Shader.PropertyToID("_StreakLen");
        pColorA    = Shader.PropertyToID("_ColorA");
        pColorB    = Shader.PropertyToID("_ColorB");
        pWash      = Shader.PropertyToID("_Wash");
        pVignette  = Shader.PropertyToID("_Vignette");

        Idle();
    }

    private void Update()
    {
        bool is2D = DimensionState.Is2D;
        if (!inited) { inited = true; lastIs2D = is2D; return; }
        if (is2D != lastIs2D) { lastIs2D = is2D; Play(is2D ? 1 : -1); }
        if (timer >= 0f) Advance();
    }

    public void Play(int dir)
    {
        timer = 0f;

        Color c = dir > 0 ? toPastColor : toPresentColor;
        Mat(pColorA, c);
        Mat(pColorB, Color.Lerp(c, Color.white, 0.35f));
        Mat(pStreaks, streakCount);
        Mat(pStreakPow, streakSharpness);
        Mat(pStreakLen, streakLength);
        Mat(pWash, washStrength);
        Mat(pRingW, 0.16f);

        CaptureCamera();
        PlayParticles(c);
        if (debugLog) Debug.Log("[Transition] 开屏式过渡 dir=" + dir);
    }

    private void Advance()
    {
        timer += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));

        // 光环：0.06 → 1.45
        float e = Mathf.Clamp01(t / Mathf.Max(0.05f, expandPortion));
        float ring = Mathf.Lerp(0.06f, 1.45f, Mathf.SmoothStep(0f, 1f, e));

        // 强度包络：0.12s 拉起，末尾缓出
        float rise = Mathf.Clamp01(t / 0.12f);
        float fall = 1f - Mathf.Clamp01((t - expandPortion) / Mathf.Max(0.05f, 1f - expandPortion));
        float power = Mathf.SmoothStep(0f, 1f, rise) * Mathf.SmoothStep(0f, 1f, fall);

        // 中心核只在前 0.16s
        float core = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - t / 0.16f));

        Mat(pPower, power * spokesPower);
        Mat(pRingR, ring);
        Mat(pCore, core * coreFlash);
        Mat(pVignette, vignetteStrength * power);

        if (camCaptured && cam != null)
        {
            float k = Mathf.Sin(t * Mathf.PI);
            cam.fieldOfView = baseFov + fovPunch * k;
            cam.transform.localPosition = camLocalHome + cam.transform.forward * (dollyForward * k);
        }

        if (volume != null) volume.weight = volumeMax * power;

        if (t >= 1f) { timer = -1f; Idle(); }
    }

    private void Idle()
    {
        Mat(pPower, 0f);
        Mat(pCore, 0f);
        Mat(pVignette, 0f);
        Mat(pWash, 0f);
        if (overlay != null) overlay.raycastTarget = false;

        if (camCaptured && cam != null)
        {
            cam.fieldOfView = baseFov;
            cam.transform.localPosition = camLocalHome;
        }

        if (volume != null) volume.weight = 0f;
    }

    private void CaptureCamera()
    {
        if (camCaptured) return;

        Camera c = Camera.main;
        if (c == null)
        {
            Camera[] all = Camera.allCameras;
            if (all != null && all.Length > 0) c = all[0];
        }
        if (c == null) return;

        cam = c;
        baseFov = c.fieldOfView;
        camLocalHome = c.transform.localPosition;
        camCaptured = true;

        EnsureBurst(c.transform);
    }

    private void EnsureBurst(Transform camT)
    {
        if (burst != null)
        {
            burst.transform.SetParent(camT, false);
            burst.transform.localPosition = new Vector3(0f, 0f, 1.1f);
            return;
        }

        GameObject go = new GameObject("DimensionFx_Burst");
        go.transform.SetParent(camT, false);
        go.transform.localPosition = new Vector3(0f, 0f, 1.1f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.startLifetime = 0.55f;
        main.startSpeed = particleSpeed;
        main.startSize = 0.10f;
        main.startColor = new Color(1f, 0.95f, 0.85f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.playOnAwake = false;

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.05f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.9f, 0.7f), 0.25f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.velocityScale = 0.22f;
        pr.lengthScale = 6f;
        pr.alignment = ParticleSystemRenderSpace.View;

        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Particles/Standard Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");

        if (s != null)
        {
            Material m = new Material(s);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.renderQueue = 3100;
            pr.sharedMaterial = m;
        }

        burst = ps;
    }

    private void PlayParticles(Color tint)
    {
        if (burst == null) return;

        burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = burst.main;
        main.startSpeed = particleSpeed;
        main.startColor = Color.Lerp(tint, Color.white, 0.45f);

        ParticleSystem.EmissionModule em = burst.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

        burst.Play(true);
    }

    private void Mat(int id, float v) { if (mat != null) mat.SetFloat(id, v); }
    private void Mat(int id, Color c) { if (mat != null) mat.SetColor(id, c); }
}
