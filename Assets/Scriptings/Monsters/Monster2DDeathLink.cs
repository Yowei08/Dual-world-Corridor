// Monster2DDeathLink.cs
// 挂在 3D 小怪上：它死（销毁 / 失活）时，把对应的 2D 小怪一起清掉。

using UnityEngine;

public class Monster2DDeathLink : MonoBehaviour
{
    [Tooltip("对应的 2D 小怪")]
    public Transform twin2D;

    [Tooltip("3D 小怪失活多久后判定死亡（秒），0 = 立即")]
    public float deathDelay = 0f;

    private bool cleared;
    private float offTimer;

    private void Update()
    {
        if (cleared) return;

        if (twin2D == null)
        {
            cleared = true;
            return;
        }

        if (!gameObject.activeInHierarchy)
        {
            offTimer += Time.unscaledDeltaTime;
            if (offTimer >= deathDelay) Clear("3D 小怪失活");
        }
        else
        {
            offTimer = 0f;
        }
    }

    private void OnDestroy()
    {
        Clear("3D 小怪被销毁");
    }

    private void OnDisable()
    {
        // 被禁用也算死亡（很多小怪死亡是 SetActive(false)）
        if (!cleared) Clear("3D 小怪被禁用");
    }

    public void Clear(string reason)
    {
        if (cleared) return;
        cleared = true;

        if (twin2D != null)
        {
            Debug.Log("[Monster2DDeathLink] " + reason + " → 清除 2D 小怪: " + twin2D.name);
            Destroy(twin2D.gameObject);
            twin2D = null;
        }
    }
}