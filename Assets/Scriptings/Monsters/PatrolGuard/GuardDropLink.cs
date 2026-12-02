using UnityEngine;

/// <summary>
/// 同一掉落物的 2D / 3D 副本共享一个 dropId。
/// 任意一份被拾取销毁时，通过 OnDestroy 通知工厂清掉另一份。
/// </summary>
public class GuardDropLink : MonoBehaviour
{
    public string dropId;

    private void OnDestroy()
    {
        if (!Application.isPlaying || !gameObject.scene.isLoaded)
        {
            return;
        }

        GuardDropFactory.Collect(dropId, gameObject);
    }
}
