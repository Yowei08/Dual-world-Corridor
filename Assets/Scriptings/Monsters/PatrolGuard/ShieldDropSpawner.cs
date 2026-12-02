using UnityEngine;

/// <summary>
/// 挂在盾巡卫上，监听 ShieldGuard 的 onKilled 事件，死亡后生成无效果掉落物。
/// </summary>
public class ShieldDropSpawner : MonoBehaviour
{
    [SerializeField] private ShieldGuard guard;
    [SerializeField] private string guardId = "Shield_Sentinel";

    private void Awake()
    {
        if (guard == null)
        {
            guard = GetComponent<ShieldGuard>();
        }

        if (guard == null)
        {
            return;
        }

        guard.onKilled.AddListener(SpawnDrop);
    }

    private void OnDestroy()
    {
        if (guard != null)
        {
            guard.onKilled.RemoveListener(SpawnDrop);
        }
    }

    private void SpawnDrop()
    {
        GuardDropFactory.SpawnShieldDrop(transform.position, guardId);
    }
}
