using UnityEngine;

public class SavePoint : MonoBehaviour
{
    public GameObject player3D;
    public GameObject player2D;

    [Header("触发范围")]
    [Tooltip("水平触发半径（米）：进这个圈就自动存档")]
    public float triggerRadius = 3f;

    [Tooltip("垂直容差（米）：只有站在同一层才触发，上下层平台不会互相误触")]
    public float verticalBand = 1.8f;

    public bool isUsed;

    private void Awake()
    {
        EventManage.Instance.AddDieEvent(ResetSavePoint);
    }

    private void Start()
    {
        isUsed = false;
    }

    private void Update()
    {
        UpdateSavePoint();
    }

    private void UpdateSavePoint()
    {
        if (player3D == null || player2D == null || isUsed)
        {
            return;
        }

        // 水平量半径、垂直量层高 —— 以前是拿三维距离跟 2m 比：
        // 玩家根节点本来就比存档点基准高约 0.4m，实际横向只剩 1.9m，
        // 站在旁边（2~3m）经常触发不了，看起来就是"存档点不灵敏"。
        Vector3 p = player3D.transform.position;
        float dx = p.x - transform.position.x;
        float dz = p.z - transform.position.z;
        float dy = Mathf.Abs(p.y - transform.position.y);

        bool near = (dx * dx + dz * dz) <= triggerRadius * triggerRadius && dy <= verticalBand;

        // 2D 玩家越过存档点所在 x 也算"到达过"（保留原有的走过即存档口径）
        bool passedIn2D = player2D.transform.position.x >= transform.position.x;

        if (near || passedIn2D)
        {
            PlayerSavePointManage.Instance.Save(transform);
            isUsed = true;
        }
    }

    private void ResetSavePoint()
    {
        if (isUsed)
        {
            isUsed = false;
        }
    }
}
