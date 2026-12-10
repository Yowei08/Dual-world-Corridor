using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class BossAttack : I_State
{
    MonsterBlackboard blackboard;
    public BossAttack(Blackboard blackboard, int damage)
    {
        this.blackboard = blackboard as MonsterBlackboard;
        this.damage = damage;
    }
    // 攻击力
    private int damage;
    // 当前释放的攻击
    private int nowSkill; // skill = 1-3
    private GameObject attackWarning; // 预警
    private GameObject attackEffect; // 实际攻击

    // 攻击1
    private Vector3 attack2D1Pos;
    private Vector3[] attack3D1Pos;
    private Vector3 targetPos;
    private float timer1; // 攻击前摇
    private float keep1; // 持续时间

    // 攻击2
    private Vector3[] attack2D2Pos;
    private Vector3[] attack3D2Pos;
    private float indexTime; // 时间指标（决定boss点位）
    private int index;
    private float timer2; // 攻击前摇
    private float keep2; // 持续时间s

    // 攻击3
    private float chance; // 攻击次数
    private float followTime; // 跟踪时间
    private float timer3; // 攻击前摇
    private float keep3; // 持续时间

    // ==================== 攻击特效（新增，不影响原有逻辑） ====================
    // 6 个 prefab（3 技能 × 3D/2D）放在 Resources/BossVfxConfig.asset 里，
    // 攻击实际发动时按当前世界取用，攻击结束 / 离开时销毁
    private static BossVfxConfig vfxConfig;
    private static bool vfxConfigLoaded;

    private GameObject vfxInstance;

    /// <summary>
    /// 当前还活着的攻击状态实例。
    /// FSM 每个怪只持有一个 BossAttack 实例，死亡时状态机被冻结，
    /// 必须靠这个静态引用才能从 Boss.Die() 里把残留特效清掉。
    /// </summary>
    private static BossAttack active;

    // ==================== 残留清理（静态登记表） ====================
    // ★ 为什么不能只靠 active ★
    //   攻击特效是 Instantiate 到**场景根**的，而 BossWorld 关闭只是 SetActive(false)，
    //   对根物体毫无影响 —— 于是"世界关了、特效还在原地循环播放"。
    //   而 active 只在 OnEnter 赋值、OnExit 置空：只要那条状态机路径没走到
    //   （状态机被冻结 / 直接调 BossWorld.Remove / active 被提前置空），
    //   特效就再没人认领，prefab 里 loop=true 的粒子会永远播下去。
    //   所以这里把每一个生成出来的残留物登记下来，清理时按登记表扫，不依赖谁还记着它。
    private static readonly List<GameObject> debris = new List<GameObject>();

    /// <summary>特效/预警框的硬上限寿命（秒）。兜底：任何漏网的实例也不会无限循环下去。</summary>
    private const float DebrisHardLifetime = 30f;

    /// <summary>残留物挂载的容器：挂在 BossWorld 下，世界关闭时它们跟着一起消失。</summary>
    private static Transform debrisRoot;

    private static void RegisterDebris(GameObject go)
    {
        if (go == null)
        {
            return;
        }

        for (int i = debris.Count - 1; i >= 0; i--)
        {
            if (debris[i] == null)
            {
                debris.RemoveAt(i);
            }
        }

        if (!debris.Contains(go))
        {
            debris.Add(go);
        }

        AttachToWorld(go);
    }

    private static void UnregisterDebris(GameObject go)
    {
        if (go != null)
        {
            debris.Remove(go);
        }
    }

    /// <summary>
    /// 把特效挂到 BossWorld 下（保持世界坐标不变）。
    /// 这样即使将来有人新增了一条生成路径忘了登记，世界一关它也照样跟着消失，
    /// 不会变成"留在原地持续播放"的孤儿。
    /// 注意：容器本身只创建、不销毁（清场后留着复用），避免"父物体排队销毁、
    /// 同一帧新特效挂上去又被带走"的坑。
    /// </summary>
    private static void AttachToWorld(GameObject go)
    {
        if (go == null)
        {
            return;
        }

        if (debrisRoot == null)
        {
            BossWorld world = BossWorld.Instance;

            // Instance 由 BossWorld.Awake 赋值：世界在场景里是"未激活"状态（战斗开始才 Build）时
            // 可能还没醒来，这时退回场景查找，尽量让特效仍然挂到世界名下。
            if (world == null)
            {
                world = UnityEngine.Object.FindFirstObjectByType<BossWorld>(UnityEngine.FindObjectsInactive.Include);
            }

            if (world == null)
            {
                return;
            }

            Transform existing = world.transform.Find("BossAttackDebris");

            if (existing != null)
            {
                debrisRoot = existing;
            }
            else
            {
                debrisRoot = new GameObject("BossAttackDebris").transform;
                debrisRoot.SetParent(world.transform, false);
            }
        }

        go.transform.SetParent(debrisRoot, true);
    }

    private BossVfxConfig Config
    {
        get
        {
            if (!vfxConfigLoaded)
            {
                vfxConfigLoaded = true;
                vfxConfig = BossVfxConfig.Get();
            }

            return vfxConfig;
        }
    }

    // 原来的红色判定框：默认关闭（特效已严格对齐判定框）
    private bool ShowJudgeBox
    {
        get { return Config != null && Config.showJudgeBox; }
    }

    // 原来的红色预警框：默认保留做前摇提示
    private bool ShowWarningBox
    {
        get { return Config == null || Config.showWarningBox; }
    }

    private float VfxScale
    {
        get { return Mathf.Max(0.01f, Config != null ? Config.vfxScale : 1f); }
    }

    public void OnEnter()
    {
        Debug.Log("BossAttack");
        active = this;
        blackboard.attackEnd = false;
        nowSkill = Random.Range(1, 4);
        // 根据当前抽到技能选择性初始化
        switch (nowSkill)
        {
            case 1:
                StartAttack1();
                break;
            case 2:
                StartAttack2();
                break;
            case 3:
                StartAttack3();
                break;
        }
    }

    /// <summary>
    /// 清掉所有攻击残留：预警框 / 判定框 / 特效实例 / 攻击音。
    ///
    /// 为什么需要静态入口：boss 死亡时 Boss.Update 直接 return，状态机被冻结，
    /// 走不到 BossAttack.OnExit —— 残留的特效和音就会一直留在场上。
    /// 玩家死亡走 Reset→SwitchState(Patrol) 本来会进 OnExit，这里再兜一次底。
    /// </summary>
    public static void ClearAll()
    {
        BossBattleAudio.StopAttackSfx();

        // ① 按登记表清：不依赖 active 是否还在、也不依赖状态机有没有走到 OnExit。
        //    这一步是"世界关了特效还在"的正面解药。
        for (int i = debris.Count - 1; i >= 0; i--)
        {
            GameObject go = debris[i];

            if (go != null)
            {
                UnityEngine.Object.Destroy(go);
            }
        }

        debris.Clear();
        debrisRoot = null;

        // ② 再复位当前实例的判定标记，让下一次攻击重新判定
        if (active == null)
        {
            return;
        }

        active.attackWarning = null;
        active.attackEffect = null;
        active.vfxInstance = null;
        active.effectDone = false;
        active.hasHit = false;
    }

    // attack1初始化
    private void StartAttack1()
    {
        // 进入攻击立刻起播：音频里自带 3s 蓄力 + 3s 激光，和前摇严格对齐
        BossBattleAudio.PlayAttack1();

        // 初始化坐标数据
        attack2D1Pos = BossWorld.Instance.attack2D1.position;
        attack3D1Pos = new Vector3[] 
        {BossWorld.Instance.attack3D1_1.position,
         BossWorld.Instance.attack3D1_2.position,
         BossWorld.Instance.attack3D1_3.position
        };
        // 1到3抽选一个点位进行攻击
        targetPos = attack3D1Pos[Random.Range(0, 3)];
        // 召唤敌人到目标地点
        blackboard.monster2D.transform.position = attack2D1Pos;
        blackboard.monster3D.transform.position = targetPos;
        // 敌人旋转角度
        blackboard.monster3D.transform.rotation = Quaternion.Euler(
            blackboard.monster3D.transform.eulerAngles.x,
            90f,
            blackboard.monster3D.transform.eulerAngles.z);
        // 初始化前摇
        timer1 = 3;
        // 初始化持续时间
        keep1 = 3;
        // 攻击1 动画：双手向前伸直、背后圈快速转动
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Attack1);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Attack1);
    }

    // attack2初始化
    private void StartAttack2()
    {
        // 进入攻击立刻起播：音频里自带 4s 蓄能 + 2s 爆发
        BossBattleAudio.PlayAttack2();

        // 初始化坐标数据
        attack2D2Pos = new Vector3[]
        {
            BossWorld.Instance.attack2D2_1.position,
            BossWorld.Instance.attack2D2_2.position,
            BossWorld.Instance.attack2D2_3.position,
            BossWorld.Instance.attack2D2_4.position
        };
        attack3D2Pos = new Vector3[]
        {
            BossWorld.Instance.attack3D2_1.position,
            BossWorld.Instance.attack3D2_2.position,
            BossWorld.Instance.attack3D2_3.position,
            BossWorld.Instance.attack3D2_4.position
        };
        indexTime = 0;
        index = 0;
        // 初始化前摇
        timer2 = 4;
        // 初始化持续时间
        keep2 = 2;
        // 攻击2 动画：双手举起蓄力、背后圈移到手指着的地方快速转动
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Attack2);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Attack2);
    }

    // attack3初始化
    private void StartAttack3()
    {
        // 第一轮：跟踪蓄力 3s → 蓄满 1s → 激光发射 1s，全部在音频里
        BossBattleAudio.PlayAttack3Cycle();

        chance = 3; // 攻击次数
        followTime = 3; // 跟踪时间
        timer3 = 1; // 攻击前摇
        keep3 = 1; // 持续时间
        // 攻击3 动画：单手伸直、背后圈快速转动
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Attack3);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Attack3);
    }

    public void OnExit()
    {
        if (active == this)
        {
            active = null;
        }

        // 清除攻击
        ClearAttack();
        attackWarning = null;
        attackEffect = null;
        // 回调boss位置
        blackboard.monster2D.transform.position = BossWorld.Instance.boss2DPoint.position;
        blackboard.monster3D.transform.position = BossWorld.Instance.boss3DPoint.position;
        // 敌人旋转角度
        blackboard.monster3D.transform.rotation = Quaternion.Euler(
            blackboard.monster3D.transform.eulerAngles.x,
            0f,
            blackboard.monster3D.transform.eulerAngles.z);
        // 设置CD
        blackboard.CD = 8;
    }

    public void OnUpdate()
    {
        Attack1();
        Attack2();
        Attack3();
    }

    // 攻击1（侧面激光）
    private void Attack1()
    {
        if (nowSkill != 1)
        {
            return;
        }
        // 预警（以 boss 位置为起点，向 -X 延伸 200：中心 = 起点 - 100）
        AttackWarning(BossPos() + Vector3.left * 100f, new Vector3(200f, 10f, 10f));

        // 敌人蓄力
        timer1 -= Time.deltaTime;
        if (timer1 <= 0)
        {
            // 发动攻击
            AttackEffect(BossPos() + Vector3.left * 100f, new Vector3(200f, 10f, 10f));

            // 攻击结束
            keep1 -= Time.deltaTime;
            if (keep1 <= 0)
            {
                ClearAttack();

                blackboard.attackEnd = true;
            }
        }
    }

    // 攻击2（中场攻击）
    private void Attack2()
    {
        if (nowSkill != 2)
        {
            return;
        }
        // boss点位渐变
        indexTime += Time.deltaTime;
        if (indexTime >= 0.2f && index < attack2D2Pos.Length)
        {
            blackboard.monster2D.transform.position = attack2D2Pos[index];
            blackboard.monster3D.transform.position = attack3D2Pos[index];
            index++;
            indexTime = 0;
        }
        // 预警（场景正中心，范围 30x30x30）
        AttackWarning(ArenaCenter(), new Vector3(30f, 30f, 30f));

        // 敌人蓄力
        timer2 -= Time.deltaTime;
        if (timer2 <= 0)
        {
            // 发动攻击
            AttackEffect(ArenaCenter(), new Vector3(30f, 30f, 30f));

            // 攻击结束
            keep2 -= Time.deltaTime;
            if (keep2 <= 0)
            {
                ClearAttack();

                blackboard.attackEnd = true;
            }
        }
    }

    // 攻击3（锁定玩家攻击）
    private void Attack3()
    {
        if (nowSkill != 3)
        {
            return;
        }
        // 次数用完自动结束攻击
        if (chance <= 0)
        {
            blackboard.attackEnd = true;
        }
        // 跟踪玩家坐标
        if  (followTime > 0)
        {
            followTime -= Time.deltaTime;
            if (blackboard.player2DTransform.gameObject.activeSelf == true)
            {
                blackboard.monster2D.transform.position = new Vector3
                    (blackboard.player2DTransform.position.x, blackboard.player2DTransform.position.y, blackboard.monster2D.transform.position.z);
                blackboard.monster3D.transform.position = new Vector3
                                (blackboard.player2DTransform.position.x, blackboard.player2DTransform.position.y, blackboard.monster3D.transform.position.z);
            }
            else
            {
                blackboard.monster2D.transform.position = new Vector3
                  (blackboard.player3DTransform.position.x, blackboard.player3DTransform.position.y, blackboard.monster2D.transform.position.z);
                blackboard.monster3D.transform.position = new Vector3
                                (blackboard.player3DTransform.position.x, blackboard.player3DTransform.position.y, blackboard.monster3D.transform.position.z);
            }
        }
        if (followTime <= 0)
        {
            // 位置锁定，预警（以 boss 位置为起点，沿长边（Z）向 -Z 延伸 50：中心 = 起点 - 25）
            AttackWarning(BossPos() + Vector3.back * 25f, new Vector3(5f, 5f, 50f));

            // 敌人蓄力
            timer3 -= Time.deltaTime;
            if (timer3 <= 0)
            {
                // 发动攻击
                AttackEffect(BossPos() + Vector3.back * 25f, new Vector3(5f, 5f, 50f));
                
                // 攻击结束准备下次攻击
                keep3 -= Time.deltaTime;
                if (keep3 <= 0)
                {
                    ClearAttack();

                    chance--;
                    timer3 = 1; // 攻击前摇
                    keep3 = 1; // 持续时间
                    followTime = 3; // 跟踪时间

                    // 新一轮跟踪开始：再播一次完整一轮的攻击音（跟踪蓄力 → 发射）
                    if (chance > 0)
                    {
                        BossBattleAudio.PlayAttack3Cycle();
                    }
                }
            }
        }
    }

    // ========================================

    /// <summary>
    /// 生成预警（3 个攻击通用）：只传坐标和大小
    /// 2D 用 size 的 xy（z 固定 1、位置用 2D 平面），3D 用 size 的 xyz
    /// </summary>
    private void AttackWarning(Vector3 center, Vector3 size)
    {
        SyncWorld();

        if (!ShowWarningBox)
        {
            return;
        }

        // 判定已经产出：不再重建预警
        // （Attack1/2/3 每帧都会先调一次 AttackWarning，如果这里不拦，keep 期间预警会被反复重建）
        if (effectDone)
        {
            ClearWarning();
            return;
        }

        attackWarning = ShowCube(attackWarning, "BossAttackWarning", center, size, new Color(1f, 0f, 0f, 0.28f));
    }

    // 销毁预警框
    private void ClearWarning()
    {
        if (attackWarning != null)
        {
            UnregisterDebris(attackWarning);
            UnityEngine.Object.DestroyImmediate(attackWarning);
            attackWarning = null;
        }
    }

    /// <summary>
    /// 生成攻击判定：进入时移除预警，按同样范围检测 PlayerHealth 并扣血
    /// 注意：hasHit 只影响"伤害逻辑"，预警/判定框的表现照常
    /// </summary>
    private void AttackEffect(Vector3 center, Vector3 size)
    {
        // 世界切换过：清掉旧世界的框并复位判定框标记，保证新世界还能判定
        SyncWorld();

        // 每次攻击只生成一次判定框
        if (effectDone)
        {
            return;
        }

        effectDone = true;


        // 进入攻击：立刻移除预警
        ClearWarning();

        // 只有还没命中过才处理伤害（视觉效果不受影响）
        if (!hasHit)
        {
            Vector3 c = WorldCenter(center);
            Vector3 s = WorldSize(size);
            PlayerHealth damaged = null;

            if (Is3D())
            {
                Collider[] hits = Physics.OverlapBox(c, s * 0.5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

                for (int i = 0; i < hits.Length; i++)
                {
                    PlayerHealth health = hits[i].GetComponentInParent<PlayerHealth>();

                    if (health == null || health == damaged || !health.is3D)
                    {
                        continue;
                    }

                    damaged = health;
                    hasHit = true;
                    health.TakeDamage(damage);
                }
            }
            else
            {
                Collider2D[] hits = Physics2D.OverlapBoxAll(c, new Vector2(s.x, s.y), 0f);

                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i] == null)
                    {
                        continue;
                    }

                    PlayerHealth health = hits[i].GetComponentInParent<PlayerHealth>();

                    if (health == null || health == damaged || health.is3D)
                    {
                        continue;
                    }

                    damaged = health;
                    hasHit = true;
                    health.TakeDamage(damage);
                }
            }
        }

        // 攻击实际发动：播放对应世界的特效（尺寸严格等于判定框）
        SpawnVfx(center, size);

        if (ShowJudgeBox)
        {
            attackEffect = ShowCube(attackEffect, "BossAttackEffect", center, size, new Color(1f, 0f, 0f, 0.55f));
        }
    }

    // ==================== 特效播放（新增） ====================

    /// <summary>
    /// 生成特效：按技能 + 当前世界取 prefab，摆在判定框中心。
    /// 美术资源本身就是按判定框尺寸 1:1 做的（2D 用 PPU 对齐，3D 用体积铺满），所以不用缩放。
    /// 只有 3D 攻击3 需要转 90°：它的判定框长边在 Z 上（5x5x50），特效是沿本地 +X 做的。
    /// </summary>
    private void SpawnVfx(Vector3 center, Vector3 size)
    {
        if (Config == null)
        {
            return;
        }

        bool is3D = Is3D();
        GameObject prefab = Config.GetVfx(nowSkill, is3D);

        if (prefab == null)
        {
            return;
        }

        // 先清掉上一次的，避免叠加
        DestroyVfx();

        Vector3 position = WorldCenter(center);
        Quaternion rotation = Quaternion.identity;

        // 3D 特效的流动方向是本地 -X（从 boss 端往外射）：
        // 攻击1 判定框沿世界 -X，正好不用转；攻击3 判定框沿世界 -Z，把 -X 转到 -Z
        if (nowSkill == 3 && is3D)
        {
            rotation = Quaternion.FromToRotation(Vector3.left, Vector3.back);
        }

        vfxInstance = UnityEngine.Object.Instantiate(prefab, position, rotation);
        vfxInstance.name = prefab.name + "_VFX";
        vfxInstance.transform.localScale = Vector3.one * VfxScale;

        // 登记 + 硬上限寿命：prefab 里的粒子是 loop=true，没人销毁就会一直播
        RegisterDebris(vfxInstance);
        UnityEngine.Object.Destroy(vfxInstance, DebrisHardLifetime);
    }

    // 销毁特效实例（攻击结束 / 离开 / 切世界）
    private void DestroyVfx()
    {
        if (vfxInstance != null)
        {
            UnregisterDebris(vfxInstance);
            UnityEngine.Object.Destroy(vfxInstance);
            vfxInstance = null;
        }
    }

    // 清除预警和判定（keep 结束 / OnExit 调用）
    private void ClearAttack()
    {
        ClearVisuals();

        // 复位，下一次攻击重新判定
        effectDone = false;
        hasHit = false;
    }

    // 只销毁预警/判定框/特效，不动标记
    private void ClearVisuals()
    {
        if (attackWarning != null)
        {
            UnregisterDebris(attackWarning);
            UnityEngine.Object.DestroyImmediate(attackWarning);
            attackWarning = null;
        }

        if (attackEffect != null)
        {
            UnregisterDebris(attackEffect);
            UnityEngine.Object.DestroyImmediate(attackEffect);
            attackEffect = null;
        }

        DestroyVfx();
    }

    /// <summary>
    /// 世界切换检测：从 3D 切到 2D（或反向）时，把上一个世界的预警/判定框清掉，
    /// 并复位 effectDone，否则新世界这一轮攻击就不会再生成判定框。
    /// 注意：hasHit 不在这里复位 —— 本次攻击已经命中过，切世界也不该再受伤。
    /// </summary>
    private void SyncWorld()
    {
        bool world3D = Is3D();

        if (worldChecked && world3D == lastWorld3D)
        {
            return;
        }

        worldChecked = true;
        lastWorld3D = world3D;

        ClearVisuals();
        effectDone = false;
    }

    // 摆一个半透明立方体（去掉碰撞体），2D/3D 各自取自己那套坐标
    private GameObject ShowCube(GameObject cube, string cubeName, Vector3 center, Vector3 size, Color color)
    {
        if (cube == null)
        {
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = cubeName;

            Collider col = cube.GetComponent<Collider>();

            if (col != null)
            {
                col.enabled = false;
                UnityEngine.Object.Destroy(col);
            }

            MeshRenderer renderer = cube.GetComponent<MeshRenderer>();

            if (renderer != null)
            {
                renderer.material = GetAlphaMaterial();
                renderer.material.color = color;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // 预警 / 判定框同样是根物体，同样要登记：世界关闭时一起清
            RegisterDebris(cube);
        }

        cube.transform.position = WorldCenter(center);
        cube.transform.rotation = Quaternion.identity;
        cube.transform.localScale = WorldSize(size);
        return cube;
    }

    // 2D：z 用 2D 平面位置；3D 原样
    private Vector3 WorldCenter(Vector3 center)
    {
        if (Is3D())
        {
            return center;
        }

        return new Vector3(center.x, center.y, blackboard.monster2D.transform.position.z);
    }

    // 2D：只用 xy、厚度 1；3D 用 xyz
    private Vector3 WorldSize(Vector3 size)
    {
        return Is3D() ? size : new Vector3(size.x, size.y, 1f);
    }

    // 场景中心（3D / 2D 用同一套 xy）
    private Vector3 ArenaCenter()
    {
        BossWorld world = BossWorld.Instance;

        if (world == null || world.boss3DPoint == null)
        {
            return BossPos();
        }

        Vector3 p = world.boss3DPoint.position;
        return new Vector3(p.x, p.y, 0f);
    }

    // 当前世界的 boss 位置
    private Vector3 BossPos()
    {
        Transform boss = Is3D() ? blackboard.monster3D.transform : blackboard.monster2D.transform;
        return boss.position;
    }

    private bool Is3D()
    {
        return WorldSwitchManage.Instance.nowWorld;
    }

    // 半透明材质（只建一次）
    private static Material alphaMaterial;

    private static Material GetAlphaMaterial()
    {
        if (alphaMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");

            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            alphaMaterial = new Material(shader);
            alphaMaterial.name = "BossAttackRange";
        }

        return alphaMaterial;
    }

    // 本次攻击是否已经判定过
    private bool effectDone;

    // 本次攻击是否已经真正命中（默认 false；命中后 true → 本次攻击 2D/3D 都不再判定，切世界也不重置）
    private bool hasHit;

    // 世界切换检测用
    private bool lastWorld3D;
    private bool worldChecked;
}