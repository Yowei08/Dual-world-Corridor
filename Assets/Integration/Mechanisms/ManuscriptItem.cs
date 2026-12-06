// ManuscriptItem.cs
// 手稿收集（对应白模各处 Manuscript 占位：Manuscript_Vista / Manuscript_02_Pedestal /
// Cliff_Manuscript / Left_Manuscript_Lookout / Manuscript_Winch_Wing / Echo_Manuscript …）
//
// 用法：挂在白模现成的手稿占位物体上，不改模型。
// 玩家走近按 E 收集 → 占位物的网格隐藏 → 计数 +1 → Console 打日志。

using UnityEngine;

public class ManuscriptItem : CanBeUseBehaviour
{
    [Header("规则")]
    public string displayName = "手稿";
    public float radius = 3.5f;
    public Transform player;
    [Tooltip("收集后是否隐藏本物体")]
    public bool hideOnCollect = true;
    public bool managedByStory;

    [Header("表现")]
    public Color collectedColor = new Color(0.35f, 0.95f, 0.55f);

    public bool Collected { get; private set; }

    [Header("调试")]
    public string spotHint = "";

    private void Start()
    {
        if (managedByStory) return;
        if (player == null)
        {
            GameObject p = GameObject.Find("Player3D");
            if (p != null) player = p.transform;
        }

        ManuscriptRegistry.Register(this);
    }

    private void Update()
    {
        if (managedByStory || Collected || player == null) return;

        float sqr = (player.position - transform.position).sqrMagnitude;
        if (sqr > radius * radius) return;

        if (MechanismInput.InteractDown) Collect();
    }

    public void Collect()
    {
        if (Collected) return;
        Collected = true;

        if (hideOnCollect)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        ManuscriptRegistry.OnCollected(this);

        // 捡到手稿 = 自动存档一次（玩家已到达的位置，不能用来跳关）
        if (player != null)
        {
            Vector3 p3 = player.position;
            CheckpointSystem.Save(p3, new Vector3(p3.x, p3.y, 200f), "手稿《" + displayName + "》");
        }

        Debug.Log("[Manuscript] 已收集《" + displayName + "》 " + spotHint
            + " → " + ManuscriptRegistry.Collected + "/" + ManuscriptRegistry.Total);
    }

    public void RecordReading()
    {
        if (Collected) return;
        Collected = true;
        ManuscriptRegistry.OnCollected(this);
    }

    // ---------------- 交互提示（CanBeUse）----------------
    // 剧情托管的手稿（managedByStory）由 ChronoStory 统一处理，不挂 E 提示。

    public override bool CanUse { get { return !managedByStory && !Collected; } }

    public override float UseRange { get { return radius; } }
}

/// <summary>手稿收集统计（HUD 用）。</summary>
public static class ManuscriptRegistry
{
    public static int Total { get; private set; }
    public static int Collected { get; private set; }

    public static void Register(ManuscriptItem item)
    {
        Total++;
    }

    public static void OnCollected(ManuscriptItem item)
    {
        Collected++;
    }

    public static void ResetCounters()
    {
        Total = 0;
        Collected = 0;
    }
}
