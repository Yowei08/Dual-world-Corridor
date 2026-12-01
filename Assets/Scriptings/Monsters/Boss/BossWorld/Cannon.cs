using UnityEngine;

/// <summary>
/// 加农炮，当2D激活会击碎boss的护盾
/// </summary>
public class Cannon : MonoBehaviour, GetUse
{
    private GameObject cannon2D; // 2D加农炮对象
    public GameObject cannonSwitch; // 加农炮开关

    private void Awake()
    {
        EventManage.Instance.AddDieEvent(Reset);
    }

    private void OnDestroy()
    {
        // 防止玩家死亡后，克隆到2D的加农炮被销毁但逻辑还在运行，导致报错
        EventManage.Instance.RemoveDieEvent(Reset);
    }
    private void Start()
    {
        
    }

    private void Update()
    {
        
    }

    public void Use()
    {
        // 发射
        if (cannon2D != null)
        {
            Debug.Log("111111111111111111");
            Boss boss = FindFirstObjectByType<Boss>();
            if (boss != null)
            {
                boss.CleanProtect();
            }
            // 移除机关
            if (cannon2D != null)
            {
                Destroy(cannon2D);
                cannon2D = null;
            }
            cannonSwitch.SetActive(false);
            gameObject.SetActive(false);
        }
    }

    // 克隆到2D
    public void Clone()
    {
        if (cannon2D != null || BossWorld.Instance == null || BossWorld.Instance.boss2D == null)
        {
            return;
        }

        Vector3 position2D = transform.position;
        position2D.z = BossWorld.Instance.boss2D.transform.position.z;
        cannon2D = Instantiate(gameObject, position2D, transform.rotation);
        cannon2D.name = gameObject.name + "_2D";
        Vector3 scale2D = cannon2D.transform.localScale;
        scale2D.x = 0.1f;
        cannon2D.transform.localScale = scale2D;
    }

    private void Reset()
    {
        if (this == null || gameObject == null)
        {
            return;
        }

        if (cannon2D != null)
        {
            Destroy(cannon2D);
            cannon2D = null;
        }

        if (cannonSwitch != null)
        {
            cannonSwitch.SetActive(true);
        }

        gameObject.SetActive(true);
    }
}
