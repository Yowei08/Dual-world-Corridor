using Unity.VisualScripting;
using UnityEngine;

public class BossWorld : MonoBehaviour
{
    public static BossWorld Instance { get; private set; }
    public Transform limit; // 边界
    // 玩家和boss
    public GameObject player2D;
    public GameObject player3D;
    public GameObject boss2D;
    public GameObject boss3D;
    // 摄像机
    public Camera camera2D;
    public Camera camera3D;
    // 位置初始化点位
    public Transform player2DPoint;
    public Transform player3DPoint;
    public Transform boss2DPoint;
    public Transform boss3DPoint;
    // 记录原本点位
    private Vector3 player2DPos;
    private Vector3 player3DPos;
    private Vector3 boss2DPos;
    private Vector3 boss3DPos;

    // 战斗点位
    // attack1
    public Transform attack2D1;
    public Transform attack3D1_1;
    public Transform attack3D1_2;
    public Transform attack3D1_3;
    // attack2
    public Transform attack2D2_1;
    public Transform attack2D2_2;
    public Transform attack2D2_3;
    public Transform attack2D2_4;
    public Transform attack3D2_1;
    public Transform attack3D2_2;
    public Transform attack3D2_3;
    public Transform attack3D2_4;

    // 机关
    public GameObject machine1;
    public GameObject machine2;
    public GameObject machine3;

    private void Awake()
    {
        Instance = this;
    }

    /// <summary>
    /// 兜底清场：任何让 BossWorld 消失的路径（Remove / 直接 SetActive(false) / 切场景 / 退出播放）
    /// 都会走到这里，所以残留在场上的攻击特效不会因为"没人记得清"而留下来。
    /// </summary>
    private void OnDisable()
    {
        BossAttack.ClearAll();
    }

    private void Start()
    {
        this.gameObject.SetActive(false);
        boss2DPos = boss2D.transform.position;
        boss3DPos = boss3D.transform.position;
    }

    private void Update()
    {
        Fall();
    }

    // boss世界玩家掉落处理
    private void Fall()
    {
        if (player2D.transform.position.y < limit.position.y || player3D.transform.position.y < limit.position.y)
        {
            if (player2D.activeSelf == true)
            {
                player2D.SetActive(false);
                player2D.transform.position = player2DPoint.position;
                player3D.transform.position = player3DPoint.position;
                player2D.SetActive(true);
                player2D.GetComponent<PlayerHealth>().TakeDamage(1);
            }
            else
            {
                player3D.SetActive(false);
                player2D.transform.position = player2DPoint.position;
                player3D.transform.position = player3DPoint.position;
                player3D.SetActive(true);
                player3D.GetComponent<PlayerHealth>().TakeDamage(1);
            }
        }
    }

    // 构建bossworld（战斗开始）
    public void Build()
    {
        this.gameObject.SetActive(true);
        // 单独关闭机关
        machine1.SetActive(false);
        machine2.SetActive(false);
        machine3.SetActive(false);
        // 记录原本点位
        player2DPos = player2D.transform.position;
        player3DPos = player3D.transform.position;
        // 位置迁移
        if (player2D.activeSelf == true)
        {
            player2D.SetActive(false);
            player2D.transform.position = player2DPoint.position;
            player3D.transform.position = player3DPoint.position;
            player2D.SetActive(true);
        }
        else
        {
            player3D.SetActive(false);
            player2D.transform.position = player2DPoint.position;
            player3D.transform.position = player3DPoint.position;
            player3D.SetActive(true);
        }
        boss2D.transform.position = boss2DPoint.position;
        boss3D.transform.position = boss3DPoint.position;
        // 摄像机视觉调整
        float targetView2D = 12f;
        float targetView3D = 80;
        camera2D.orthographicSize = targetView2D;
        camera2D.GetComponent<Camera2D>().offsetY = 4;
        camera3D.fieldOfView = targetView3D;
    }

    //关闭bossworld（战斗结束）
    public void Remove(bool isReset)
    {
        // ★ 关世界 = 清场 ★
        //   攻击特效/预警框都是 Instantiate 到场景根的，和 BossWorld 没有父子关系，
        //   只把世界 SetActive(false) 的话它们会留在原地继续播（prefab 里是 loop=true）。
        //   收世界这一个动作必须自带清场，而不是指望每个调用方按顺序清干净。
        BossAttack.ClearAll();

        float lastView2D = 7.2f;
        float lastView3D = 61f;
        if (isReset)
        {
            boss2D.transform.position = boss2DPos;
            boss3D.transform.position = boss3DPos;
            // 摄像机视觉调整
            camera2D.orthographicSize = lastView2D;
            camera2D.GetComponent<Camera2D>().offsetY = 2;
            camera3D.fieldOfView = lastView3D;

            this.gameObject.SetActive(false);
            return;
        }
        // 恢复到原本世界
        if (player2D.activeSelf == true)
        {
            player2D.SetActive(false);
            player2D.transform.position = player2DPos;
            player3D.transform.position = player3DPos;
            player2D.SetActive(true);
        }
        else
        {
            player3D.SetActive(false);
            player2D.transform.position = player2DPos;
            player3D.transform.position = player3DPos;
            player3D.SetActive(true);
        }
        boss2D.transform.position = boss2DPos;
        boss3D.transform.position = boss3DPos;
        // 摄像机视觉调整
        camera2D.orthographicSize = lastView2D;
        camera2D.GetComponent<Camera2D>().offsetY = 2;
        camera3D.fieldOfView = lastView3D;

        this.gameObject.SetActive(false);
    }
}
