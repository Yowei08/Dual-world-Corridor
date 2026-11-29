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

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        this.gameObject.SetActive(false);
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
        // 记录原本点位
        player2DPos = player2D.transform.position;
        player3DPos = player3D.transform.position;
        boss2DPos = boss2D.transform.position;
        boss3DPos = boss3D.transform.position;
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
    }

    //关闭bossworld（战斗结束）
    public void Remove(bool isReset)
    {
        if (isReset)
        {
            boss2D.transform.position = boss2DPos;
            boss3D.transform.position = boss3DPos;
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
        this.gameObject.SetActive(false);
    }
}
