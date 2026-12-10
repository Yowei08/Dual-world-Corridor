// DimensionCover.cs
// 异面掩体：同一根柱子，在 3D 里挡光，在 2D 里可能不挡——按维度开关碰撞与渲染。
// 策划案 5.3-1 的核心：左墙柱子投影挡住激光，扫过之后才能前进。

using UnityEngine;

public class DimensionCover : MonoBehaviour
{
    public DimensionMode existsIn = DimensionMode.Present3D;

    [Tooltip("是否同时隐藏渲染（2D 侧视需要剔除 3D 物件时才勾）")]
    public bool toggleRenderers = true;

    private Collider[] colliders;
    private Renderer[] renderers;
    private bool applied;

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider>(true);
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    private void Update()
    {
        bool on = DimensionState.ActiveIn(existsIn);

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null && colliders[i].enabled != on) colliders[i].enabled = on;
        }

        if (!toggleRenderers) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].enabled != on) renderers[i].enabled = on;
        }

        applied = on;
    }
}
