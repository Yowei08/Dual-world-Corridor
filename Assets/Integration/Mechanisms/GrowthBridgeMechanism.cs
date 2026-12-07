// GrowthBridgeMechanism.cs
// 浇水 → 玻璃碎 → 切回 3D 树桥长出（对应交接表 1.03 / 3.02）
//
// 与川的 GrowthTree 的区别：维度判定走 DimensionState，
// 所以在白模（没有川的转场系统）、Map1（Yowei 的切换）、展厅里都能读对 2D/3D。
//
// 流程：2D 靠近树苗按 E 浇水 → 2D 玻璃碰撞立刻关、0.15 s 后隐藏
//       → 切回 3D，树桥从无到有长出来，长满后可通行

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GrowthBridgeMechanism : CanBeUseBehaviour
{
    [Header("规则")]
    [Tooltip("只能在 2D 浇水")]
    public DimensionMode waterIn = DimensionMode.Past2D;
    public float growDuration = 1.2f;
    public float interactRadius = 4f;
    public float shatterHold = 0.15f;

    [Header("引用")]
    [Tooltip("3D 玩家")]
    public Transform player;
    [Tooltip("2D 玩家（浇水在 2D 发生，必须填）")]
    public Transform player2D;
    [Tooltip("2D 树苗占位")]
    public Transform sapling;
    [Tooltip("2D 花洒占位（可选，只做表现）")]
    public Transform wateringCan;
    [Tooltip("2D 玻璃挡墙")]
    public Transform glassWall;
    public Collider glassCollider;
    [Tooltip("2D 玻璃的 2D 碰撞体（白模里玻璃是 BoxCollider2D，必须单独接）")]
    public Collider2D glassCollider2D;
    [Tooltip("3D 树桥实体")]
    public Transform bridge3D;
    public Collider bridgeCollider;
    [Tooltip("3D 树桥的 MeshCollider 可能挂在子物体上，这里可留空自动找")]
    public Collider[] extraBridgeColliders;
    [Tooltip("跟着树桥一起隐藏/出现的装饰件（例如白模里的树台、栏杆）")]
    public Transform[] extraVisuals;



    [Header("事件")]
    public UnityEvent onWatered;
    public UnityEvent onGlassShattered;
    public UnityEvent onGrown;

    public bool IsWatered { get; private set; }
    public bool IsGrown { get; private set; }

    private float grown;
    private float shatterTimer = -1f;
    private Vector3 bridgeHomeScale;
    private bool glassHidden;

    private void Awake()
    {
        if (onWatered == null) onWatered = new UnityEvent();
        if (onGlassShattered == null) onGlassShattered = new UnityEvent();
        if (onGrown == null) onGrown = new UnityEvent();

        if (sapling == null) Debug.LogError("[GrowthBridge] sapling 没接", this);
        if (bridge3D == null) Debug.LogError("[GrowthBridge] bridge3D 没接", this);

        if (bridge3D != null)
        {
            bridgeHomeScale = bridge3D.localScale;

            // 白模的树桥是整块 Mesh，直接缩到 2% 会露出底面，这里改成"整组隐藏 + 碰撞全关"
            foreach (Renderer r in bridge3D.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (Collider c in bridge3D.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            bridge3D.gameObject.SetActive(false);
        }

        if (bridgeCollider != null) bridgeCollider.enabled = false;
        if (extraBridgeColliders != null)
        {
            foreach (Collider c in extraBridgeColliders) if (c != null) c.enabled = false;
        }

        // 装饰件一起藏起来（树桥没长出来时不该有树台悬在空中）
        if (extraVisuals != null)
        {
            foreach (Transform t in extraVisuals)
            {
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (Collider c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                t.gameObject.SetActive(false);
            }
        }

        // 一开始 2D 玻璃是挡路的
        if (glassWall != null) glassWall.gameObject.SetActive(true);
        if (glassCollider != null) glassCollider.enabled = true;
        if (glassCollider2D != null) glassCollider2D.enabled = true;
    }

    private void Update()
    {
        // 1) 浇水（只在 2D、靠近树苗、按 E）
        if (!IsWatered && DimensionState.ActiveIn(waterIn) && !DimensionState.Busy)
        {
            Transform who = (DimensionState.Is2D && player2D != null) ? player2D : player;
            if (who != null && sapling != null)
            {
                float sqr = (who.position - sapling.position).sqrMagnitude;
                if (sqr <= interactRadius * interactRadius && MechanismInput.InteractDown)
                {
                    Water();
                }
            }
        }

        if (!IsWatered) return;

        // 2) 玻璃延迟消失（先关碰撞，0.15 s 后隐藏，看起来像被撑破）
        if (shatterTimer >= 0f && !glassHidden)
        {
            shatterTimer += Time.deltaTime;
            if (shatterTimer >= shatterHold)
            {
                glassHidden = true;
                if (glassWall != null) glassWall.gameObject.SetActive(false);
                if (onGlassShattered != null) onGlassShattered.Invoke();
            }
        }

        // 3) 树桥只在 3D 生长，玩家切回 3D 才看得见变化
        if (DimensionState.Is2D || bridge3D == null) return;

        if (grown < growDuration)
        {
            if (!bridge3D.gameObject.activeSelf)
            {
                bridge3D.gameObject.SetActive(true);
                foreach (Renderer r in bridge3D.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            }

            if (extraVisuals != null)
            {
                foreach (Transform deco in extraVisuals)
                {
                    if (deco == null || deco.gameObject.activeSelf) continue;
                    deco.gameObject.SetActive(true);
                    foreach (Renderer dr in deco.GetComponentsInChildren<Renderer>(true)) dr.enabled = true;
                }
            }

            grown = Mathf.Min(growDuration, grown + Time.deltaTime);
            float t = growDuration > 0f ? Mathf.Clamp01(grown / growDuration) : 1f;

            bridge3D.localScale = new Vector3(
                bridgeHomeScale.x,
                Mathf.Lerp(0.05f, bridgeHomeScale.y, t),
                bridgeHomeScale.z);

            bool walkable = t >= 0.92f;
            if (bridgeCollider != null) bridgeCollider.enabled = walkable;
            if (extraBridgeColliders != null)
            {
                foreach (Collider c in extraBridgeColliders) if (c != null) c.enabled = walkable;
            }
        }

        if (!IsGrown && grown >= growDuration)
        {
            IsGrown = true;
            if (bridgeCollider != null) bridgeCollider.enabled = true;
            if (extraBridgeColliders != null)
            {
                foreach (Collider c in extraBridgeColliders) if (c != null) c.enabled = true;
            }
            if (onGrown != null) onGrown.Invoke();
        }
    }

    /// <summary>浇水（也可被按钮 / 调试调用）。</summary>
    public void Water()
    {
        MechanismSounds.PlayTreeWater();
        if (IsWatered) return;
        IsWatered = true;
        shatterTimer = 0f;

        // 玻璃：碰撞立刻关，让它"当场被撑破"
        if (glassCollider != null) glassCollider.enabled = false;
        if (glassCollider2D != null) glassCollider2D.enabled = false;

        if (onWatered != null) onWatered.Invoke();
    }

    /// <summary>重置（调试用）。</summary>
    public void ResetPuzzle()
    {
        IsWatered = false;
        IsGrown = false;
        grown = 0f;
        shatterTimer = -1f;
        glassHidden = false;

        if (glassCollider != null) glassCollider.enabled = true;
        if (glassWall != null) glassWall.gameObject.SetActive(true);
        if (bridge3D != null)
        {
            bridge3D.gameObject.SetActive(false);
            bridge3D.localScale = new Vector3(bridgeHomeScale.x, 0.02f, bridgeHomeScale.z);
        }
        if (bridgeCollider != null) bridgeCollider.enabled = false;
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 提示挂在树苗上、只在 2D 显示；浇过水就不再提示（Update 里那条浇水分支也一起失效）。

    public override bool CanUse { get { return !IsWatered; } }

    public override float UseRange { get { return interactRadius; } }

    public override Vector3 UseAnchor
    {
        get { return sapling != null ? sapling.position + Vector3.up * 0.9f : transform.position; }
    }

    public override DimensionMode UseWorld { get { return waterIn; } }

    /// <summary>交互点在 2D 树苗上（本组件挂在根节点），所以只比 X/Y。</summary>
    public override float DistanceTo(Vector3 worldPoint)
    {
        if (sapling == null) return float.MaxValue;
        return Vector2.Distance(new Vector2(worldPoint.x, worldPoint.y),
            new Vector2(sapling.position.x, sapling.position.y));
    }
}
