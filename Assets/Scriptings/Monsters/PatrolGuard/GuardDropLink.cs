using UnityEngine;

/// <summary>
/// 同一掉落物的 2D / 3D 副本共享一个 dropId。
/// 任意一份被拾取销毁时，通过 OnDestroy 通知工厂清掉另一份。
/// </summary>
public class GuardDropLink : MonoBehaviour
{
    public string dropId;

    /// <summary>拾取时显式调用（比依赖 OnDestroy 可靠）</summary>
    public void NotifyCollected()
    {
        if (!Application.isPlaying) return;
        GuardDropFactory.Collect(dropId, gameObject);
    }

    private void OnDestroy()
    {
        if (!Application.isPlaying) return;

        GuardDropFactory.Collect(dropId, gameObject);
    }
}
