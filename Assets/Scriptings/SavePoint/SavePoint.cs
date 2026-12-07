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

        bool near3D = (dx * dx + dz * dz) <= triggerRadius * triggerRadius && dy <= verticalBand;

        // 2D 玩家靠近 2D 那份存档点也算到达（玩家在 2D 世界走过去时触发）。
        // ★ 必须用"距离"，不能用"x 坐标比大小" ★
        //   以前写的是 player2D.x >= transform.position.x：2D 玩家的 x 是关卡绝对进度，
        //   一旦走过就永远成立；而死亡重生时只有 3D 玩家被传回出生点，2D 玩家的 x 不动，
        //   于是死亡把 isUsed 清成 false 的下一帧，所有 x 在 2D 玩家左侧的存档点立刻又被置回 true ——
        //   表现就是"死亡重置存档点失效 / 存档点颜色变不回红"。
        //   另外 2D 玩家在 3D 世界里是未激活的，加 activeInHierarchy 判断后，
        //   待在 3D 世界时不会用那个"停着的 2D 玩家"去触发任何存档点。
        bool near2D = false;

        if (player2D.activeInHierarchy)
        {
            Vector2 a = new Vector2(player2D.transform.position.x, player2D.transform.position.y);
            Vector2 b = new Vector2(transform.position.x, transform.position.y);
            near2D = Vector2.Distance(a, b) <= triggerRadius;
        }

        if (near3D || near2D)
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
