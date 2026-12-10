using UnityEngine;

/// <summary>
/// 用于存储Player的共享数据
/// 2D与3D共用同一份数值与同一套检测口径，改一处两边同时生效，保证手感严格一致
/// </summary>
public class PlayerBlackboard : Blackboard
{
    // 共享组件
    public GameObject player2D;
    public GameObject player3D;
    public CharacterController controller3D; // 3D玩家身上的胶囊控制器，移动全靠它
    public Transform camera3D; // 3D世界用的摄像机，移动方向以它的前/右为准
    public InputCenter input;

    // 玩家数值
    public float moveSpeed = 0;// 玩家当前移动速度
    public float maxSpeed = 5.5f; // 移动速度上限（米/秒），2D与3D共用
    public float turnSpeed = 720f; // 转身速度（度/秒），玩家正面转向移动方向

    // 跳跃与重力：2D与3D都用这两项推起跳速度，所以跳跃高度一定是同一个数
    public float jumpHeight = 1.6f; // 跳跃高度（米），2D与3D共用
    public float gravity = 25f; // 重力加速度（正数，方向向下）
    public float jumpMinTime = 0.1f; // 起跳后的锁定期，没过完不允许判定掉落

    // 2段跳：开关就这一个，关掉只有1段
    public bool doubleJump = false; // 2段跳开关（现在关着）
    public int jumpCount = 0; // 这次离地后用掉了几段跳
    public bool jumpConsumed = false; // 这一帧的跳跃输入是否已经被用掉

    // 胶囊体尺寸：2D与3D的身体用同一份尺寸，判定口径才对得上
    public float capsuleRadius = 0.3f; // 胶囊半径
    public float capsuleHeight = 1.8f; // 胶囊总高
    public float groundCheckGap = 0.08f; // 脚底胶囊向下检测的距离（要比胶囊控制器停在地面时留的间隙大，否则永远判不到地面）
    public float groundEdgeForgive = 0.10f; // 边缘宽容（米）：正下方探不到地面时，向四周外扩这么多再探一次（0.10 实测能把边缘卡死点清零，且不会多出"悬空判成有地面"）
    public float wallCheckSkin = 0.02f; // 墙体检测时胶囊的膨胀量
    public float slopeLimit = 46f; // 可走坡度的最大角度，超过就算墙
    // 地面/撞墙检测层：默认覆盖【所有层】，只排除内置的"忽略射线"层。
    //
    // 以前锁死成 Ground(6) / Wall(8)：场景 6833 个对象里有 5320 个在 Default(0) 层，
    // 它们对脚底检测和撞墙检测都是隐形的 ——
    //   站在 Default 层的地板上 → 判不到地面 → 跳不起来、误进掉落态，
    //   撞 Default 层的墙 → 判不到墙 → CharacterController 被挡住而状态机还在推，
    // 表现出来就是"偶尔被墙卡住、跳跃也怪"。
    //
    // 现在"能不能站 / 能不能撞"完全由几何规则决定（slopeLimit、命中法线朝向、IsSelf 排除自己），
    // 层只用来排除明确不该参与检测的东西（忽略射线层、触发器）。
    public LayerMask groundLayer = SolidMask();
    public LayerMask wallLayer = SolidMask();

    // 运行时状态：由探针和状态机共同维护
    public float deltaTime = 0.02f; // 本帧步长，状态统一用它，方便按固定步长回放
    public bool onGround = false; // 脚底胶囊是否踩到地面，跳跃/移动/掉落的唯一依据
    public float verticalSpeed = 0; // 竖直速度，向上为正
    public float jumpTimer = 0; // 起跳后经过的时间，配合jumpMinTime挡住"刚起跳就掉落"
    public Vector3 horizontalVelocity = Vector3.zero; // 水平速度：地面上就是当前移动速度，起跳后继承下来
    public float airControl = 1f; // 空中转向倍率：1=和地面一样快，0=空中完全不能转向；跳跃中拐弯的灵敏度就是它
    public Vector2 groundNormal = Vector2.up; // 2D脚下的地面法线，斜坡移动要用
    public int moveDir2D = 0; // 2D水平输入方向 -1/0/1
    public bool facingRight = true; // 2D玩家当前朝向，true=朝右（翻转用）
    public int moveDirX = 0; // 3D左右输入方向 -1/0/1
    public int moveDirZ = 0; // 3D前后输入方向 -1/0/1

    /// <summary>
    /// 固体检测层：**所有层**，只去掉内置的"忽略射线"层（那是给装饰/命中体用的）。
    /// 玩家自己身上的碰撞体不靠层排除 —— 由 PlayerProbe 的 IsSelf() 按层级关系排除，
    /// 因为玩家本身在 Default 层，按层排除会把整整 78% 的关卡几何一起排掉。
    /// </summary>
    private static LayerMask SolidMask()
    {
        int all = Physics.AllLayers;
        int ignore = LayerMask.GetMask("Ignore Raycast");
        return all & ~ignore;
    }

    /// <summary>
    /// 起跳速度：由跳跃高度和重力反推（v = √(2gh)）
    /// 2D与3D都取这个值，所以两边跳得一样高
    /// </summary>
    public float JumpSpeed
    {
        get { return Mathf.Sqrt(2f * gravity * jumpHeight); }
    }

    /// <summary>
    /// 离地后一共能用几段跳：2段跳开着是2，关着是1
    /// </summary>
    public int JumpMax
    {
        get { return doubleJump ? 2 : 1; }
    }

    /// <summary>
    /// 空中还能不能再跳一段：2段跳开着、段数没用完、这一帧的跳跃输入还在
    /// </summary>
    public bool CanAirJump()
    {
        return doubleJump
            && jumpCount < JumpMax
            && input != null
            && input.jump
            && !jumpConsumed;
    }

    /// <summary>
    /// 真的跳一次：给竖直速度、清锁定时间、记一段跳、把这一帧的跳跃输入用掉
    /// </summary>
    public void TakeJump()
    {
        verticalSpeed = JumpSpeed;
        jumpTimer = 0f;
        jumpCount += 1;
        jumpConsumed = true;
    }

    /// <summary>
    /// 从地面走出去（不是跳出去的）：这段算把地面那一跳用掉了，空中只剩2段跳那一下
    /// </summary>
    public void MarkFell()
    {
        if (jumpCount == 0)
        {
            jumpCount = 1;
        }
    }

    /// <summary>
    /// 空中的水平速度：有输入就立刻改成输入方向的速度（和地面移动一样灵敏，跳起来能自由选方向）；
    /// 没有输入就保持原来的水平惯性，完全不做衰减（跳跃不再有速度递减）
    /// 2D与3D共用这一个公式，所以两边跳起来的手感一致
    /// </summary>
    public void ApplyAirVelocity(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            // 没有输入：保持惯性，不衰减
            return;
        }

        float control = Mathf.Clamp01(airControl);

        if (control <= 0f)
        {
            // 空中完全不能转向：同样保持惯性
            return;
        }

        horizontalVelocity = direction.normalized * (maxSpeed * control);
    }

    /// <summary>
    /// 读输入并按摄像机的前/右算出水平移动方向（3D用；摄像机没传就退回世界坐标轴）
    /// 地面移动和空中转向共用它，方向口径只有一份
    /// </summary>
    public Vector3 MoveInputDirection3D()
    {
        int x = 0;
        int z = 0;

        if (input != null)
        {
            if (input.moveRight)
            {
                x = 1;
            }
            else if (input.moveLeft)
            {
                x = -1;
            }

            if (input.moveForward)
            {
                z = 1;
            }
            else if (input.moveBack)
            {
                z = -1;
            }
        }

        // 顺手记进黑板，其它系统（动画/调试）可以直接读
        moveDirX = x;
        moveDirZ = z;

        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (camera3D != null)
        {
            forward = camera3D.forward;
            right = camera3D.right;
        }

        // 摄像机俯视时前/右会带竖直分量，压平再用
        forward.y = 0f;
        right.y = 0f;

        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = Vector3.forward;
            right = Vector3.right;
        }

        forward.Normalize();
        right.Normalize();
        return forward * z + right * x;
    }

    /// <summary>
    /// 每帧开头调用：落地就把段数清零，跳跃输入松开了就解锁
    /// </summary>
    public void RefreshJumpState()
    {
        // 只有"真的踩在地上、而且不是往上走"才算落地。
        //
        // 之前只判 onGround：贴着台阶/斜面起跳时，脚底胶囊会擦到面判定闪成 true，
        // jumpCount 被清零 —— 于是空中又多出一次可跳机会，表现为"能三段跳"。
        // 上升阶段（verticalSpeed > 0）一律不清零，段数就只能靠真正落地来恢复。
        if (onGround && verticalSpeed <= 0f)
        {
            jumpCount = 0;
        }

        if (input == null || !input.jump)
        {
            jumpConsumed = false;
        }
    }
}