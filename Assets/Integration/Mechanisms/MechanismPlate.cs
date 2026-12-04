// MechanismPlate.cs
// 压力踏板（我这一版）：踩下 -> onPressed；离开 -> onReleased。
// 与川的 PressurePlate 的区别：维度判定走 DimensionState，因此 Map1 / 展厅 都能用。

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class MechanismPlate : MonoBehaviour
{
    [Header("规则")]
    public DimensionMode activeIn = DimensionMode.Both;
    public float requiredWeight = 1f;
    public bool latch = false;

    [Header("表现")]
    public Transform plateVisual;
    public float pressDepth = 0.08f;
    public float pressSpeed = 12f;
    public Renderer plateRenderer;
    public Color idleColor = new Color(0.34f, 0.34f, 0.37f);
    public Color pressedColor = new Color(0.96f, 0.72f, 0.24f);

    [Header("事件")]
    public UnityEvent onPressed;
    public UnityEvent onReleased;

    public bool IsPressed { get; private set; }

    [Header("安全网")]
    [Tooltip("兜底扫描间隔（秒）：防止 OnTriggerEnter 漏事件")]
    public float scanInterval = 0.1f;

    private float scanTimer;
    private readonly List<IMechanismWeight> inside = new List<IMechanismWeight>();
    private Vector3 visualHome;
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        if (onPressed == null) onPressed = new UnityEvent();
        if (onReleased == null) onReleased = new UnityEvent();

        Collider c = GetComponent<Collider>();
        c.isTrigger = true;

        if (plateVisual != null) visualHome = plateVisual.localPosition;
        mpb = new MaterialPropertyBlock();
        Paint(idleColor);
    }

    private void OnTriggerEnter(Collider other)
    {
        MechanismSounds.PlayGateOpen();
        IMechanismWeight w = other.GetComponentInParent<IMechanismWeight>();
        if (w == null || inside.Contains(w)) return;
        inside.Add(w);
        Refresh();
    }

    private void OnTriggerExit(Collider other)
    {
        IMechanismWeight w = other.GetComponentInParent<IMechanismWeight>();
        if (w == null) return;
        inside.Remove(w);
        Refresh();
    }

    private void Update()
    {
        // 触发回调在 CharacterController / 快速移动时可能漏，这里做一次周期性兜底扫描
        scanTimer += Time.deltaTime;
        if (scanTimer >= scanInterval)
        {
            scanTimer = 0f;
            ScanOverlap();
        }

        // 切维度时，另一侧的重量瞬间“不存在”了
        if (!DimensionState.ActiveIn(activeIn) && IsPressed && !latch)
        {
            Refresh();
        }

        if (plateVisual != null)
        {
            Vector3 target = IsPressed ? visualHome + Vector3.down * pressDepth : visualHome;
            plateVisual.localPosition = Vector3.Lerp(plateVisual.localPosition, target,
                1f - Mathf.Exp(-pressSpeed * Time.deltaTime));
        }
    }

    /// <summary>兜底：直接按包围盒重算一次，避免 OnTriggerEnter 漏事件 / 重量离开后不消失。</summary>
    private void ScanOverlap()
    {
        Collider self = GetComponent<Collider>();
        if (self == null) return;

        Bounds b = self.bounds;
        Collider[] found = Physics.OverlapBox(b.center, b.extents, Quaternion.identity,
            ~0, QueryTriggerInteraction.Ignore);

        bool changed = false;

        // 先把已经不在范围内的重量剔除（之前的实现只加不减，踏板会一直处于按下状态）
        for (int i = inside.Count - 1; i >= 0; i--)
        {
            IMechanismWeight w = inside[i];
            if (w == null) { inside.RemoveAt(i); changed = true; continue; }

            Component c = w as Component;
            if (c == null) continue;

            bool stillHere = false;
            for (int k = 0; k < found.Length; k++)
            {
                if (found[k] == null) continue;
                if (found[k].GetComponentInParent<IMechanismWeight>() == w) { stillHere = true; break; }
            }

            if (!stillHere) { inside.RemoveAt(i); changed = true; }
        }

        for (int i = 0; i < found.Length; i++)
        {
            if (found[i] == null || found[i] == self) continue;

            IMechanismWeight w = found[i].GetComponentInParent<IMechanismWeight>();
            if (w == null || inside.Contains(w)) continue;

            inside.Add(w);
            changed = true;
        }

        if (changed) Refresh();
    }

    /// <summary>重新统计一次（重量被销毁、被移出维度时也可手动调用）。</summary>
    public void Refresh()
    {
        if (latch && IsPressed) return;

        float sum = 0f;
        for (int i = inside.Count - 1; i >= 0; i--)
        {
            IMechanismWeight w = inside[i];
            if (w == null) { inside.RemoveAt(i); continue; }
            if (w.Counts) sum += w.Weight;
        }

        bool now = sum >= requiredWeight && DimensionState.ActiveIn(activeIn);
        if (now == IsPressed) return;

        IsPressed = now;
        Paint(now ? pressedColor : idleColor);
        Debug.Log("[Plate] " + name + (now ? " 已压下" : " 抬起") + "（总重 " + sum.ToString("F1") + " / 需要 " + requiredWeight + "）");

        if (now) { if (onPressed != null) onPressed.Invoke(); }
        else { if (onReleased != null) onReleased.Invoke(); }
    }

    public void ForceRelease()
    {
        inside.Clear();
        Refresh();
    }

    private void Paint(Color c)
    {
        if (plateRenderer == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        plateRenderer.GetPropertyBlock(mpb);
        mpb.SetColor(BaseColorId, c);
        mpb.SetColor(ColorId, c);
        plateRenderer.SetPropertyBlock(mpb);
    }
}
