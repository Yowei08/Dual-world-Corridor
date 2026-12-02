using UnityEngine;

/// <summary>
/// 把小怪所有身体渲染器染成指定颜色（跳过 Plinth 底座）。
/// 用 MaterialPropertyBlock，不生成材质实例，也不会污染共享材质。
/// </summary>
[ExecuteAlways]
public class SentinelRedTint : MonoBehaviour
{
    [SerializeField] private Color tintColor = Color.red;
    [SerializeField] private bool skipPlinth = true;

    private void OnEnable()
    {
        ApplyTint();
    }

    private void OnValidate()
    {
        ApplyTint();
    }

    public void ApplyTint()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            if (renderer == null)
            {
                continue;
            }

            if (skipPlinth && renderer.name == "Plinth")
            {
                continue;
            }

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);

            block.SetColor("_BaseColor", tintColor);
            block.SetColor("_Color", tintColor);

            renderer.SetPropertyBlock(block);
        }
    }
}
