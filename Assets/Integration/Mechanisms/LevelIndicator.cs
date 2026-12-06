// LevelIndicator.cs —— 本关指示灯：3 个格子，3D/2D 各一组
// 由 LevelMechanismGate 的三个条件驱动：满足亮、取消灭；三个全亮 → 门才开。
// 格子由脚本自己在运行时生成（无需手动摆），挂在总门或任意常驻物体上。

using UnityEngine;

[DefaultExecutionOrder(700)]
public class LevelIndicator : MonoBehaviour
{
    [Header("数据源")]
    public LevelMechanismGate gateLogic;

    [Header("摆放")]
    public Vector3 size = new Vector3(0.45f, 0.45f, 0.08f);
    public float gap = 0.55f;
    public Vector3 offsetFromGate = new Vector3(0f, 4.0f, 0f);
    public float plane2DZ = 200.58f;

    [Header("颜色")]
    public Color onColor = new Color(1f, 0.83f, 0.25f);
    public Color offColor = new Color(0.12f, 0.12f, 0.14f);

    private Renderer[] cells3D = new Renderer[3];
    private Renderer[] cells2D = new Renderer[3];
    private MaterialPropertyBlock mpb;
    private Texture2D texOn;
    private Texture2D texOff;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        mpb = new MaterialPropertyBlock();
        Build(transform.position + offsetFromGate, transform.position.z, cells3D);
        Build(new Vector3(transform.position.x + offsetFromGate.x, transform.position.y + offsetFromGate.y, plane2DZ), plane2DZ, cells2D);
    }

    private void Build(Vector3 center, float z, Renderer[] target)
    {
        for (int i = 0; i < 3; i++)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "IndicatorCell_" + (i + 1);
            go.transform.SetParent(transform, true);
            go.transform.position = new Vector3(center.x + (i - 1) * gap, center.y, z);
            go.transform.localScale = size;

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            target[i] = go.GetComponent<Renderer>();
            Paint(target[i], offColor);
        }
    }

    private void Update()
    {
        if (gateLogic == null) return;

        bool[] state = { gateLogic.GearDone, gateLogic.PrismDone, gateLogic.PlateDone };

        for (int i = 0; i < 3; i++)
        {
            Paint(cells3D[i], state[i] ? onColor : offColor);
            Paint(cells2D[i], state[i] ? onColor : offColor);
        }
    }

    // 屏幕左上角常驻状态面板：3 个方块 + 文字，任何视角都能看到
    private void OnGUI()
    {
        if (gateLogic == null) return;

        string[] names = { "齿轮", "棱镜", "压力板" };
        bool[] state = { gateLogic.GearDone, gateLogic.PrismDone, gateLogic.PlateDone };

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 18;
        style.normal.textColor = Color.white;

        float x = 20f, y = 20f;

        GUI.Box(new Rect(x - 8f, y - 8f, 260f, 110f), "");

        if (texOn == null) texOn = MakeTex(onColor);
        if (texOff == null) texOff = MakeTex(offColor);

        for (int i = 0; i < 3; i++)
        {
            Rect box = new Rect(x, y + i * 32f, 26f, 26f);
            GUI.DrawTexture(box, state[i] ? texOn : texOff);

            style.normal.textColor = state[i] ? onColor : new Color(0.7f, 0.7f, 0.7f);
            GUI.Label(new Rect(x + 36f, y + i * 32f, 200f, 26f), names[i] + " : " + (state[i] ? "已激活" : "未激活"), style);
        }
    }

    private static Texture2D MakeTex(Color color)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, color);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    private void OnDestroy()
    {
        if (texOn != null) Destroy(texOn);
        if (texOff != null) Destroy(texOff);
    }

    private void Paint(Renderer rd, Color c)
    {
        if (rd == null) return;
        rd.GetPropertyBlock(mpb);
        if (rd.sharedMaterial != null && rd.sharedMaterial.HasProperty(BaseColorId)) mpb.SetColor(BaseColorId, c);
        else mpb.SetColor(ColorId, c);
        rd.SetPropertyBlock(mpb);
    }
}
