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

    public void OnEnter()
    {
        Debug.Log("BossAttack");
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

    // attack1初始化
    private void StartAttack1()
    {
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
    }

    // attack2初始化
    private void StartAttack2()
    {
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
    }

    // attack3初始化
    private void StartAttack3()
    {
        chance = 3; // 攻击次数
        followTime = 3; // 跟踪时间
        timer3 = 1; // 攻击前摇
        keep3 = 1; // 持续时间
        
    }

    public void OnExit()
    {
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

        attackWarning = ShowCube(attackWarning, "BossAttackWarning", center, size, new Color(1f, 0f, 0f, 0.28f));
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

        // 进入攻击：移除预警
        if (attackWarning != null)
        {
            UnityEngine.Object.DestroyImmediate(attackWarning);
            attackWarning = null;
        }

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

        // 判定框保留到 keep 结束
        attackEffect = ShowCube(attackEffect, "BossAttackEffect", center, size, new Color(1f, 0f, 0f, 0.55f));
    }

    // 清除预警和判定（keep 结束 / OnExit 调用）
    private void ClearAttack()
    {
        ClearVisuals();

        // 复位，下一次攻击重新判定
        effectDone = false;
        hasHit = false;
    }

    // 只销毁预警/判定框，不动标记
    private void ClearVisuals()
    {
        if (attackWarning != null)
        {
            UnityEngine.Object.DestroyImmediate(attackWarning);
            attackWarning = null;
        }

        if (attackEffect != null)
        {
            UnityEngine.Object.DestroyImmediate(attackEffect);
            attackEffect = null;
        }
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