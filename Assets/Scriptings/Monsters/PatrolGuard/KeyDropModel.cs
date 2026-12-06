// KeyDropModel.cs —— 程序化生成"钥匙"形状的掉落物（低模，金色）
// 用法：KeyDropModel.Build(parent) 生成子物体并返回 MeshRenderer

using System.Collections.Generic;
using UnityEngine;

public static class KeyDropModel
{
    /// <summary>在 parent 下生成一把钥匙（朝向 +Z，长约 0.55m）</summary>
    public static GameObject Build(Transform parent, Color color, float scale = 2.0f)
    {
        GameObject root = new GameObject("KeyModel");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        root.transform.localScale = Vector3.one * scale;   // 整体放大

        Mesh mesh = BuildMesh();
        mesh.name = "KeyMesh";

        MeshFilter mf = root.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = MakeMaterial(color);
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        return root;
    }

    // ---------------------------------------------------------------- 网格

    private static Mesh BuildMesh()
    {
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();

        // 尺寸（米）—— 竖立造型：环在上、杆向下、齿在杆下端
        const float bowR = 0.135f;      // 钥匙环外半径
        const float bowTube = 0.019f;   // 环的管径
        const float shaftR = 0.024f;    // 杆半径
        const float bowCenterY = 0.26f; // 环心高度
        const float shaftBottomY = -0.30f;

        // 环：12 段小方块拼成圆环（在 XY 平面内，正面朝向 +Z，看得到中间的孔）
        const int seg = 12;
        for (int i = 0; i < seg; i++)
        {
            float a = (Mathf.PI * 2f * i) / seg;
            Vector3 pos = new Vector3(Mathf.Cos(a) * bowR, bowCenterY + Mathf.Sin(a) * bowR, 0f);
            AddBox(v, t, pos,
                new Vector3(bowTube * 2.2f, bowTube * 2.2f, bowTube * 2.0f),
                Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
        }

        // 杆：8 边棱柱，沿 Y 方向（竖直）
        float shaftTopY = bowCenterY - bowR + 0.02f;
        float shaftLen = shaftTopY - shaftBottomY;
        AddPrismY(v, t, new Vector3(0f, (shaftTopY + shaftBottomY) * 0.5f, 0f), shaftR, shaftLen, 8, true);

        // 杆末端小圆头
        AddPrismY(v, t, new Vector3(0f, shaftBottomY - 0.02f, 0f), shaftR * 1.4f, 0.04f, 8, true);

        // 钥匙齿：两根横向小齿（朝 +X）
        AddBox(v, t, new Vector3(0.055f, shaftBottomY + 0.10f, 0f), new Vector3(0.095f, 0.032f, 0.034f), Quaternion.identity);
        AddBox(v, t, new Vector3(0.045f, shaftBottomY + 0.02f, 0f), new Vector3(0.075f, 0.028f, 0.030f), Quaternion.identity);

        Mesh m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static void AddBox(List<Vector3> v, List<int> t, Vector3 c, Vector3 s, Quaternion rot)
    {
        int b = v.Count;
        Vector3 h = s * 0.5f;

        Vector3[] corners =
        {
            new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
            new Vector3(h.x, -h.y, h.z),   new Vector3(-h.x, -h.y, h.z),
            new Vector3(-h.x, h.y, -h.z),  new Vector3(h.x, h.y, -h.z),
            new Vector3(h.x, h.y, h.z),    new Vector3(-h.x, h.y, h.z),
        };

        for (int i = 0; i < 8; i++) v.Add(c + rot * corners[i]);

        int[][] f =
        {
            new[]{0,2,1}, new[]{0,3,2},
            new[]{4,5,6}, new[]{4,6,7},
            new[]{0,1,5}, new[]{0,5,4},
            new[]{1,2,6}, new[]{1,6,5},
            new[]{2,3,7}, new[]{2,7,6},
            new[]{3,0,4}, new[]{3,4,7},
        };

        foreach (int[] q in f) { t.Add(b + q[0]); t.Add(b + q[1]); t.Add(b + q[2]); }
    }

    /// <summary>沿 Y 轴的棱柱（用 Z 轴棱柱旋转而来）</summary>
    private static void AddPrismY(List<Vector3> v, List<int> t, Vector3 c, float r, float len, int seg, bool caps)
    {
        int before = v.Count;
        int triBefore = t.Count;

        AddPrism(v, t, Vector3.zero, r, len, seg, caps);

        // 把新加的顶点从"沿 Z"旋成"沿 Y"
        Quaternion q = Quaternion.Euler(90f, 0f, 0f);

        for (int i = before; i < v.Count; i++) v[i] = c + q * v[i];
    }

    private static void AddPrism(List<Vector3> v, List<int> t, Vector3 c, float r, float len, int seg, bool caps)
    {
        int b = v.Count;
        float half = len * 0.5f;

        for (int i = 0; i < seg; i++)
        {
            float a = (Mathf.PI * 2f * i) / seg;
            float x = Mathf.Cos(a) * r;
            float y = Mathf.Sin(a) * r;
            v.Add(c + new Vector3(x, y, -half));
            v.Add(c + new Vector3(x, y, half));
        }

        for (int i = 0; i < seg; i++)
        {
            int n = (i + 1) % seg;
            int a0 = b + i * 2;
            int a1 = b + n * 2;
            t.Add(a0); t.Add(a1); t.Add(a1 + 1);
            t.Add(a0); t.Add(a1 + 1); t.Add(a0 + 1);
        }

        if (!caps) return;

        int cb = v.Count;
        v.Add(c - new Vector3(0f, 0f, half));
        v.Add(c + new Vector3(0f, 0f, half));

        for (int i = 0; i < seg; i++)
        {
            int n = (i + 1) % seg;
            t.Add(cb); t.Add(b + n * 2); t.Add(b + i * 2);
            t.Add(cb + 1); t.Add(b + i * 2 + 1); t.Add(b + n * 2 + 1);
        }
    }

    // ---------------------------------------------------------------- 材质

    private static Material MakeMaterial(Color color)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");

        Material m = new Material(sh);
        m.name = "M_KeyDrop";

        Color gold = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", gold);
        if (m.HasProperty("_Color")) m.SetColor("_Color", gold);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.85f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.6f);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", gold * 0.25f);
        }

        return m;
    }
}
