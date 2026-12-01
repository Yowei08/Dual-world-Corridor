// CheckpointRestore.cs
// 掉落虚空自动回退 + F9 手动回退
//
// 注意：本组件必须单独一个文件、类名与文件名一致，否则 Unity 不会正确序列化。

using UnityEngine;

public class CheckpointRestore : MonoBehaviour
{
    public Transform player3D;
    public Transform player2D;

    [Header("掉落判定")]
    [Tooltip("从最后一次站稳的高度往下掉多少米算掉进虚空")]
    public float fallFromGround = 6f;
    [Tooltip("绝对下限（低于这个高度一定算掉出关卡）")]
    public float absoluteFloor = -25f;

    private float cooldownUntil;
    private float lastLogTime;
    private float lastGroundedY = float.NegativeInfinity;
    private bool wasGrounded;

    private void Update()
    {
        if (player3D == null) return;

        // 手动回退（调试用）
        if (Input.GetKeyDown(KeyCode.F9))
        {
            Restore("手动按 F9");
            return;
        }

        if (Time.time < cooldownUntil) return;

        // 记录"最后一次站稳的高度"：判定用相对高度，不依赖关卡绝对高度
        CharacterController cc = player3D.GetComponent<CharacterController>();
        bool grounded = cc != null && cc.isGrounded;

        if (grounded)
        {
            lastGroundedY = player3D.position.y;
            wasGrounded = true;
        }

        if (!CheckpointSystem.HasSave) return;

        float y = player3D.position.y;
        bool fellRelatively = wasGrounded && lastGroundedY > float.NegativeInfinity
                              && y < lastGroundedY - fallFromGround;
        bool fellAbsolute = y < absoluteFloor;

        if (fellRelatively || fellAbsolute)
        {
            Restore(fellAbsolute ? "掉出关卡边界" : "掉落虚空");
        }
    }

    public void Restore(string reason)
    {
        if (!CheckpointSystem.HasSave)
        {
            if (Time.time - lastLogTime > 3f)
            {
                lastLogTime = Time.time;
                Debug.Log("[Checkpoint] 还没有存档点（先走过任意大场景入口）");
            }
            return;
        }

        Vector3 p = CheckpointSystem.Saved3D;

        CharacterController cc = player3D.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player3D.position = p;
        if (cc != null) cc.enabled = true;

        Rigidbody rb = player3D.GetComponent<Rigidbody>();
        if (rb != null) rb.linearVelocity = Vector3.zero;

        if (player2D != null)
        {
            player2D.position = new Vector3(p.x, p.y, 200f);
        }

        // 给一点缓冲，避免刚回去又被判成掉落
        cooldownUntil = Time.time + 1.2f;
        lastGroundedY = p.y;

        Debug.Log("[Checkpoint] " + reason + " → 回到存档点：" + CheckpointSystem.Label + " " + p.ToString("F1"));
    }
}
