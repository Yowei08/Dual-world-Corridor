// SolvedBeacon.cs
// 状态可视化：
//   - 挂在接收水晶上：导通后水晶点亮（发光球体常驻显示）
//   - 挂在碎片占位符上：生成时在碎片位置立一根高 8 m 的光柱，隔着半个地图都能看见
// 都用自建 GameObject，不依赖材质资源。

using UnityEngine;
using UnityEngine.Events;

public class SolvedBeacon : MonoBehaviour
{
    [Header("模式")]
    public bool asFragmentBeacon = false;

    [Header("引用")]
    public MirrorSliderMechanism prism;
    [Tooltip("碎片被捡走（该 PickupItem 销毁）后，光柱自动消失")]
    public PickupItem watchPickup;

    [Header("表现")]
    public Color alignedColor = new Color(0.98f, 0.83f, 0.35f);
    public Color solvedColor = new Color(0.35f, 0.95f, 0.55f);

    [Tooltip("碎片光柱总高（米）。以碎片中心为轴，上下各一半")]
    public float pillarHeight = 16f;
    [Tooltip("碎片光柱粗细（米）")]
    public float pillarWidth = 0.5f;

    private GameObject glow;
    private GameObject pillar;

    // 只有"绑了 watchPickup"的光柱才自动跟随拾取消失；
    // 碎片一的几根光柱是用 ActivateOnEvent 连线隐藏的（watchPickup 为空），不能被这条逻辑误删。
    private bool watchesPickup;

    private void Start()
    {
        // ★ 光柱以碎片中心为轴 ★
        // 以前光柱位置是建的时候写死的坐标，碎片后来被挪动（或压根没对齐）就会偏开，
        // 实测碎片一偏 1.5 m、碎片二偏 24 m。这里开局直接吸附到碎片身上，谁挪碎片都不会再错。
        if (asFragmentBeacon && watchPickup != null)
        {
            Vector3 c = watchPickup.transform.position;
            transform.position = new Vector3(c.x, c.y, c.z);
        }

        if (asFragmentBeacon) BuildPillar();
        else BuildGlow();

        watchesPickup = watchPickup != null;

        if (prism != null)
        {
            if (prism.onSolved == null) prism.onSolved = new UnityEvent();
            prism.onSolved.AddListener(OnSolved);
        }
        else if (!asFragmentBeacon)
        {
            Debug.LogWarning("[Beacon] " + name + " 没接 prism 引用");
        }
    }

    private void Update()
    {
        // 碎片被捡走后自动消失（拾取物销毁 → 引用变 null）
        // ★ 判断写反过一次：原来是 watchPickup == null 就 return，等于"碎片还在时把光柱删掉"，
        //   光柱第一帧就自毁，被藏起来的时候没人发现。现在用 watchesPickup 兜住两种接线方式。
        if (!watchesPickup) return;
        if (watchPickup != null) return;

        Debug.Log("[Beacon] " + name + " 碎片已被拾取，光柱消失");
        Destroy(gameObject);
    }

    private void OnSolved()
    {
        if (glow != null)
        {
            Renderer r = glow.GetComponent<Renderer>();
            if (r != null)
            {
                Shader shader = Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    Material m = new Material(shader);
                    m.color = solvedColor;
                    r.material = m;
                }
                else r.material.color = solvedColor;
            }
        }
        Debug.Log("[Beacon] " + name + " 收到导通信号，点亮");
    }

    private void BuildGlow()
    {
        glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        glow.name = "Crystal_Glow";
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.zero;
        glow.transform.localScale = new Vector3(0.6f, 0.6f, 0.6f);
        SetEmissive(glow, alignedColor, 0.6f);
        Collider c = glow.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
    }

    private void BuildPillar()
    {
        pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pillar.name = "Fragment_Beacon_Pillar";
        pillar.transform.SetParent(transform, false);

        // ★ 轴向居中 ★ 圆柱原始高 2 m、原点在几何中心，
        // 所以"本地原点 = 碎片中心、scale.y = 总高/2"就是一束穿过碎片中心的对称光柱。
        // 旧版是 localPosition=(0,4,0) + scale.y=8 → 光柱中心在碎片上方 4 m，底部埋到地下 4 m。
        pillar.transform.localPosition = Vector3.zero;
        pillar.transform.localScale = new Vector3(pillarWidth, Mathf.Max(0.1f, pillarHeight) * 0.5f, pillarWidth);

        SetEmissive(pillar, alignedColor, 1.2f);
        Collider c = pillar.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
    }

    private static void SetEmissive(GameObject go, Color c, float intensity)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;

        Shader shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            Material m = new Material(shader);
            m.color = Color.Lerp(c, Color.white, 0.35f) * 1f;
            r.material = m;
        }
        else
        {
            r.material.color = c;
        }
    }
}
