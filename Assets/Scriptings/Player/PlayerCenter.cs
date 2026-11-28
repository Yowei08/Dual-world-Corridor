using UnityEngine;

//3D进入2D需要读取2D玩家脚下的位置是否存在地面
//2D进入3D需要读取3D玩家脚下的位置是否存在地面，且读取2D脚下地面指向3D的地面对象，额外判断是否存在

/// <summary>
/// 2D玩家与3D玩家转换的控制中心
/// </summary>
public class PlayerCenter : MonoBehaviour
{
    public static PlayerCenter Instance { get; private set; }

    public GameObject player2D;
    public GameObject player3D;

    private LayerMask groundMask;
    private LayerMask wallMask;

    private const float SourceGroundTolerance = 0.16f;
    private const float DestinationGroundTolerance = 0.45f;
    private const float DestinationSkin = 0.025f;
    private PlayerBlackboard capsule;

    // 针对2D转换到3D的z轴判断额外内容
    // 存储切换前地面
    private GameObject lastGround;
    // 转换前z坐标
    private float lastPosZ = 0;

    // false = 2D true = 3D
    private bool nowWorld;

    private void Awake()
    {
        Instance = this;

        EventManage.Instance.AddCheckEvent(GroundCheck);
        EventManage.Instance.AddSwitchEvent(SwitchWorld);

        groundMask = LayerMask.GetMask("Ground");
        wallMask = LayerMask.GetMask("Wall");
    }

    private void Start()
    {
        nowWorld = WorldSwitchManage.Instance.nowWorld;

        if (player2D == null)
        {
            player2D = FindFirstObjectByType<PlayerController2D>().gameObject;
        }
        if (player3D == null)
        {
            player3D = FindFirstObjectByType<PlayerController3D>().gameObject;
        }

        UpdateWorld();
    }

    private void Update()
    {

    }

    // 更新玩家显示
    private void UpdateWorld()
    {
        if (player2D != null)
        {
            player2D.SetActive(!nowWorld);
        }
        if (player3D != null)
        {
            player3D.SetActive(nowWorld);
        }
    }

    // 地面检测
    private bool GroundCheck()
    {
        // 2D->3D，检测3D是否有地面
        if (nowWorld == false)
        {
            if (!TryFindRealityLanding(out Vector3 landing))
                return false;

            PlayerPositionManage.playerPosition.WritePosition(landing.x, landing.y);
            PlayerPositionManage.playerPosition.WritePosition(landing.z);
            return true;
        }
        // 3D->2D，检查2D是否有地面
        if (nowWorld == true)
        {
            // 当前坐标直接打入2D平面内向下发射射线寻找平台
            Vector2 pos = PlayerPositionManage.playerPosition.GetPosition2D();
            RaycastHit2D hit = Physics2D.Raycast(new Vector3(pos.x, pos.y, player2D.transform.position.z), Vector3.down, Mathf.Infinity, groundMask);
            if (hit.collider != null)
            {
                // 墙面检测
                if (!IsPastLandingClear(pos))
                {
                    return false;
                }
                // 记录当前3D地面和3D玩家z坐标
                lastGround = WriteLastGround() != null ? WriteLastGround() : lastGround;
                return true;
            }
            return false;
        }
        return false;
    }

    internal bool TryFindRealityLanding(out Vector3 landing)
    {
        capsule ??= new PlayerBlackboard();
        landing = default;
        Vector2 feet = player2D.transform.position;
        feet.y -= capsule.capsuleHeight * 0.5f;
        Vector2 probe = feet + Vector2.up * SourceGroundTolerance;
        var hit = Physics2D.Raycast(probe, Vector2.down, SourceGroundTolerance * 2f, groundMask);
        if (!hit.collider || hit.collider.isTrigger ||
            Vector2.Angle(hit.normal, Vector2.up) > capsule.slopeLimit ||
            !hit.collider.TryGetComponent<Import3D>(out var link))
            return false;

        if (lastGround && (link.object3D == lastGround ||
            (link.additionalPlatforms != null && System.Array.IndexOf(link.additionalPlatforms, lastGround) >= 0)) &&
            TryPlatformLanding(lastGround, hit.point, lastPosZ, out landing))
            return true;

        if (link.object3D && TryPlatformLanding(link.object3D, hit.point, link.object3D.transform.position.z, out landing))
            return true;

        if (link.additionalPlatforms != null)
        {
            foreach (var platform in link.additionalPlatforms)
            {
                if (platform && TryPlatformLanding(platform, hit.point, platform.transform.position.z, out landing))
                    return true;
            }
        }
        return false;
    }

    private bool TryPlatformLanding(GameObject platform, Vector2 pastSurface, float z, out Vector3 landing)
    {
        landing = default;
        var probe = new Vector3(pastSurface.x, pastSurface.y + DestinationGroundTolerance, z);
        if (!Physics.Raycast(probe, Vector3.down, out var hit, DestinationGroundTolerance * 2f,
                groundMask, QueryTriggerInteraction.Ignore) ||
            (hit.collider.gameObject != platform && !hit.collider.transform.IsChildOf(platform.transform)) ||
            Vector3.Angle(hit.normal, Vector3.up) > capsule.slopeLimit)
            return false;

        float halfHeight = capsule.capsuleHeight * 0.5f;
        float radius = capsule.capsuleRadius;
        var center = new Vector3(pastSurface.x, hit.point.y + halfHeight + DestinationSkin, z);
        var axis = Vector3.up * (halfHeight - radius);
        if (Physics.CheckCapsule(center - axis, center + axis, radius, wallMask, QueryTriggerInteraction.Ignore))
            return false;

        landing = center;
        return true;
    }

    // 进入2D前，记录当前3D中的地面
    private GameObject WriteLastGround()
    {
        RaycastHit hit;
        GameObject ground = null;
        if (Physics.Raycast(player3D.transform.position, Vector3.down, out hit, Mathf.Infinity, groundMask))
        {
            ground = hit.collider.gameObject;
        }
        lastPosZ = ground != null ? player3D.transform.position.z : lastPosZ;
        return ground;
    }

    // 从 3D 投影到 2D 时保留原本的阻挡判定。
    private bool IsPastLandingClear(Vector2 position)
    {
        return Physics2D.OverlapBox(position, new Vector2(0.2f, 0.2f), 0f, wallMask) == null;
    }

    // 世界切换逻辑
    private void SwitchWorld()
    {
        nowWorld = WorldSwitchManage.Instance.nowWorld;
        // 切换到2D
        if (nowWorld == false)
        {
            Vector2 target = PlayerPositionManage.playerPosition.GetPosition2D();
            player2D.transform.position = new Vector3(target.x, target.y, player2D.transform.position.z);
        }
        // 切换到3D
        else
        {
            Vector3 target = PlayerPositionManage.playerPosition.GetPosition3D();
            player3D.transform.position = target;
        }
        UpdateWorld();
    }
}
