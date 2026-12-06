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

    [Tooltip("忽略维度限制：2D 残余（残影）踩着时切回 3D 仍保持按下")]
    public bool ignoreDimension = false;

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
    private bool forced;   // 被外部（2D 对应板）强制压下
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
            if (IsDead(w)) { inside.RemoveAt(i); changed = true; continue; }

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

        // 每轮扫描都重算一次：位置判定（玩家/残影站在板上）不依赖触发体事件，
        // 只在 changed 时刷新会导致"人已经站上去但 IsPressed 一直是 false"。
        Refresh();
    }

    /// <summary>
    /// 真正判定一次：触发体重 + 外部强制 + 位置兜底（玩家/残影站在板上）。
    /// ignoreDimension = true 时不受当前维度限制（2D 板被残影踩着，切回 3D 也要保持 true）。
    /// </summary>
    public void Refresh()
    {
        if (latch && IsPressed) return;

        float sum = 0f;
        for (int i = inside.Count - 1; i >= 0; i--)
        {
            IMechanismWeight w = inside[i];
            if (IsDead(w)) { inside.RemoveAt(i); continue; }
            if (w.Counts) sum += w.Weight;
        }

        bool weightDown = sum >= requiredWeight;
        bool bodyDown = PlateProximity.Occupied(this);
        bool dimensionOk = ignoreDimension || DimensionState.ActiveIn(activeIn);

        bool now = (weightDown || forced || bodyDown) && dimensionOk;
        if (now == IsPressed) return;

        IsPressed = now;
        Paint(now ? pressedColor : idleColor);
        Debug.Log("[Plate] " + name + (now ? " 已压下" : " 抬起") + "（总重 " + sum.ToString("F1") + " / 需要 " + requiredWeight + "）");

        if (now) { if (onPressed != null) onPressed.Invoke(); }
        else { if (onReleased != null) onReleased.Invoke(); }
    }

    /// <summary>
    /// 重量是否已经失效。接口变量 == null 只能判断"引用为空"，
    /// 对已 Destroy 的 MonoBehaviour 仍是非空引用，访问其属性会抛 MissingReferenceException。
    /// </summary>
    private static bool IsDead(IMechanismWeight w)
    {
        if (w == null) return true;

        UnityEngine.Object o = w as UnityEngine.Object;
        if (o == null) return true;          // 已被销毁
        return false;
    }

    public void ForceRelease()
    {
        inside.Clear();
        forced = false;
        Refresh();
    }

    /// <summary>
    /// 外部强制压下/抬起：2D 对应板被踩时，把 3D 这块也视为被踩。
    /// 用于「2D 残影踩一块 + 玩家在 3D 踩另一块 → 两块都满足 → 开门」的双板机关。
    /// </summary>
    public void ForcePress(bool on)
    {
        forced = on;
        Refresh();
    }

    /// <summary>当前是否被外部强制压下</summary>
    public bool IsForced { get { return forced; } }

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
