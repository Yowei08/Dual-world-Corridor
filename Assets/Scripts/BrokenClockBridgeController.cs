using UnityEngine;

// Both worlds sample scene time, so changing dimensions never restarts the clock.
public sealed class BrokenClockBridgeController : MonoBehaviour
{
    [Min(.81f)] public float disperseDuration = 4f;
    [Min(.1f)] public float convergeHoldDuration = 5.5f;
    [Min(0f)] public float warningBeforeDisperse = 1.6f;
    public Transform[] pointerPivots3D;
    public float[] speeds = { 90f, -120f, 150f, -80f };
    public GameObject fullBridge2D;
    public Renderer[] segmentRenderers2D;
    public BrokenClockBridgeController clockInReality;
    private static readonly Color Gold = new Color(1f, .820f, .4f);
    private static readonly Color Coral = new Color(.957f, .247f, .369f);
    private MaterialPropertyBlock paint;
    private Renderer[] surfaces;
    private bool? solid;
    private float lastPulse = -1f;

    private void OnEnable() => Tick();
    private void Update() => Tick();

    private void Tick()
    {
        if (clockInReality)
        {
            if (!clockInReality.isActiveAndEnabled) clockInReality.Sample(Time.timeSinceLevelLoad);
            return;
        }
        Sample(Time.timeSinceLevelLoad);
    }

    private void Sample(float elapsed)
    {
        if (!fullBridge2D) return;
        if (paint == null)
        {
            paint = new MaterialPropertyBlock();
            surfaces = fullBridge2D.GetComponentsInChildren<Renderer>(true);
        }
        float red = Mathf.Max(.81f, disperseDuration);
        float hold = Mathf.Max(.1f, convergeHoldDuration);
        float phase = Mathf.Repeat(elapsed, red + hold);
        float turnEnd = red - .8f;
        bool aligned = phase >= red;
        for (int i = 0; i < pointerPivots3D.Length; i++)
        {
            if (!pointerPivots3D[i]) continue;
            float speed = speeds != null && speeds.Length > 0 ? speeds[i % speeds.Length] : 90f;
            Quaternion spin = Quaternion.AngleAxis(speed * Mathf.Min(phase, turnEnd), Vector3.up);
            pointerPivots3D[i].localRotation = aligned ? Quaternion.identity :
                Quaternion.Slerp(spin, Quaternion.identity, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(turnEnd, red, phase)));
        }
        if (solid != aligned)
        {
            fullBridge2D.SetActive(aligned);
            foreach (var fragment in segmentRenderers2D) fragment.enabled = !aligned;
            solid = aligned;
            lastPulse = -1f;
        }
        if (!aligned) return;
        float left = red + hold - phase;
        float pulse = left < Mathf.Min(warningBeforeDisperse, hold)
            ? .5f - .5f * Mathf.Cos((Mathf.Min(warningBeforeDisperse, hold) - left) * Mathf.PI * 8f) : 0f;
        if (Mathf.Approximately(lastPulse, pulse)) return;
        lastPulse = pulse;
        Color color = Color.Lerp(Gold, Coral, pulse);
        paint.SetColor("_BaseColor", color);
        paint.SetColor("_EmissionColor", color * 1.6f);
        foreach (var r in surfaces) r.SetPropertyBlock(paint);
    }
}
