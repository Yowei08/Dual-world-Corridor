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

    // 攻击3：锁定时的发射方向（跟随玩家）
    private Vector3 lockForward;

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
        // 预警（从 boss 位置沿朝向前方发射 10x10x200）
        AttackWarning(BossPos(), new Vector3(10f, 10f, 200f), BossForward());

        // 敌人蓄力
        timer1 -= Time.deltaTime;
        if (timer1 <= 0)
        {
            // 发动攻击
            AttackEffect(BossPos(), new Vector3(10f, 10f, 200f), BossForward());

            // 攻击结束
            keep1 -= Time.deltaTime;
            if (keep1 <= 0)
            {
                ClearAttackVisual();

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
        // 预警（boss y-10 位置生成 20x20x30）
        AttackWarning(BossPos() + new Vector3(0f, -10f, 0f), new Vector3(20f, 20f, 30f));

        // 敌人蓄力
        timer2 -= Time.deltaTime;
        if (timer2 <= 0)
        {
            // 发动攻击
            AttackEffect(BossPos() + new Vector3(0f, -10f, 0f), new Vector3(20f, 20f, 30f));

            // 攻击结束
            keep2 -= Time.deltaTime;
            if (keep2 <= 0)
            {
                ClearAttackVisual();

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
            // 位置锁定，预警（从 boss 位置向前发射 5x5x50）
            if (chance > 0 && timer3 >= 1)
            {
                lockForward = BossForward();
            }

            AttackWarning(BossPos(), new Vector3(5f, 5f, 50f), lockForward);

            // 敌人蓄力
            timer3 -= Time.deltaTime;
            if (timer3 <= 0)
            {
                // 发动攻击
                AttackEffect(BossPos(), new Vector3(5f, 5f, 50f), lockForward);
                
                // 攻击结束准备下次攻击
                keep3 -= Time.deltaTime;
                if (keep3 <= 0)
                {
                    // 每次攻击结束都清一次预警/判定
                    ClearAttackVisual();

                    chance--;
                    timer3 = 1; // 攻击前摇
                    keep3 = 1; // 持续时间
                    followTime = 3; // 跟踪时间
                }
            }
        }
    }

    // ==================== 下面是我新增的实现部分 ====================

    // 预警（以 center 为中心的三维盒子）
    private void AttackWarning(Vector3 center, Vector3 size)
    {
        ShowWarning(center, size, Vector3.zero, false);
    }

    // 预警（从 origin 沿 forward 向前发射，length 为 size.z）
    private void AttackWarning(Vector3 origin, Vector3 size, Vector3 forward)
    {
        ShowWarning(origin, size, forward, true);
    }

    // 攻击判定（以 center 为中心的三维盒子）
    private void AttackEffect(Vector3 center, Vector3 size)
    {
        DoEffect(center, size, Vector3.zero, false);
    }

    // 攻击判定（从 origin 沿 forward 射出的长条）
    private void AttackEffect(Vector3 origin, Vector3 size, Vector3 forward)
    {
        DoEffect(origin, size, forward, true);
    }

    // 预警的实际实现
    private void ShowWarning(Vector3 origin, Vector3 size, Vector3 forward, bool isBeam)
    {
        ComputeBox(origin, size, forward, isBeam, out Vector3 center, out Vector3 scale, out Quaternion rot);

        // 清掉场景里残留的预警（OnExit 只置空字段，物体会留下）
        ClearStaleWarning();

        if (attackWarning == null)
        {
            attackWarning = CreateRangeCube("BossAttackWarning", new Color(1f, 0f, 0f, 0.28f));
        }

        attackWarning.transform.position = center;
        attackWarning.transform.rotation = rot;
        attackWarning.transform.localScale = scale;
        attackWarning.SetActive(true);
    }

    // 判定的实际实现
    private void DoEffect(Vector3 origin, Vector3 size, Vector3 forward, bool isBeam)
    {
        // keep 期间只生成一次；结束时 ClearAttackVisual 会把 attackEffect 置空
        if (attackEffect != null)
        {
            return;
        }

        ComputeBox(origin, size, forward, isBeam, out Vector3 center, out Vector3 scale, out Quaternion rot);

        // 先把攻击警告清空
        if (attackWarning != null)
        {
            UnityEngine.Object.DestroyImmediate(attackWarning);
            attackWarning = null;
        }

        ClearStaleWarning();

        // 范围内检测玩家：同一次判定里每个 PlayerHealth 只打一次（玩家身上可能有多个碰撞体）
        PlayerHealth damaged = null;

        if (Is3D())
        {
            Collider[] hits = Physics.OverlapBox(center, scale * 0.5f, rot, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                PlayerHealth health = hits[i].GetComponentInParent<PlayerHealth>();

                if (health == null || health == damaged)
                {
                    continue;
                }

                damaged = health;
                health.TakeDamage(damage);
            }
        }
        else
        {
            float angle2D = rot.eulerAngles.z;
            Vector2 size2D = new Vector2(scale.x, scale.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size2D, angle2D);

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null)
                {
                    continue;
                }

                PlayerHealth health = hits[i].GetComponentInParent<PlayerHealth>();

                if (health == null || health == damaged)
                {
                    continue;
                }

                damaged = health;
                health.TakeDamage(damage);
            }
        }

        // 攻击本体也做成可视范围，0.6 秒后自动销毁
        DestroyStale("BossAttackEffect");
        attackEffect = CreateRangeCube("BossAttackEffect", new Color(1f, 0f, 0f, 0.55f));
        attackEffect.transform.position = center;
        attackEffect.transform.rotation = rot;
        attackEffect.transform.localScale = scale;
        UnityEngine.Object.Destroy(attackEffect, 0.6f);
    }

    /// <summary>
    /// 统一算位置/尺寸/旋转
    /// isBeam = true：从 origin 沿 forward 延伸 size.z，截面 size.x × size.y
    /// isBeam = false：origin 就是中心，尺寸 size
    /// 2D 时：只用 xy，z 用 2D 平面位置，长条沿 XY 内的方向旋转
    /// </summary>
    private void ComputeBox(Vector3 origin, Vector3 size, Vector3 forward, bool isBeam,
        out Vector3 center, out Vector3 scale, out Quaternion rot)
    {
        if (!isBeam || forward.sqrMagnitude < 0.0001f)
        {
            // 中心式
            if (Is3D())
            {
                center = origin;
                scale = size;
                rot = Quaternion.identity;
            }
            else
            {
                center = WorldCenter(origin);
                scale = new Vector3(size.x, size.y, 2f);
                rot = Quaternion.identity;
            }

            return;
        }

        Vector3 dir = forward.normalized;

        if (Is3D())
        {
            center = origin + dir * (size.z * 0.5f);
            scale = size;
            rot = Quaternion.LookRotation(dir, Vector3.up);
            return;
        }

        // 2D：方向压到 XY 平面，长边用 local X
        Vector2 dir2 = new Vector2(dir.x, dir.y);

        if (dir2.sqrMagnitude < 0.0001f)
        {
            dir2 = Vector2.right;
        }

        dir2.Normalize();

        Vector3 flat = new Vector3(dir2.x, dir2.y, 0f);
        float angle = Mathf.Atan2(dir2.y, dir2.x) * Mathf.Rad2Deg;

        center = WorldCenter(origin + flat * (size.z * 0.5f));
        scale = new Vector3(size.z, size.y, 2f);
        rot = Quaternion.Euler(0f, 0f, angle);
    }

    // 清掉预警和判定（keep 结束时调用；OnExit 里字段会被置空，这里同时把物体销毁）
    private void ClearAttackVisual()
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

        DestroyStale("BossAttackWarning");
        DestroyStale("BossAttackEffect");
    }

    // 场景里残留的预警物体
    private void ClearStaleWarning()
    {
        GameObject[] all = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);

        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null)
            {
                continue;
            }

            if (all[i].name != "BossAttackWarning")
            {
                continue;
            }

            if (all[i] == attackWarning)
            {
                continue;
            }

            UnityEngine.Object.DestroyImmediate(all[i]);
        }
    }

    // 清掉同名残留物体
    private void DestroyStale(string objectName)
    {
        GameObject[] all = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);

        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == objectName)
            {
                UnityEngine.Object.DestroyImmediate(all[i]);
            }
        }
    }

    // 生成一个纯视觉的范围立方体（去掉碰撞体，不影响物理）
    private GameObject CreateRangeCube(string cubeName, Color color)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = cubeName;

        // 立刻禁用碰撞体再销毁，避免这一帧里挡住玩家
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

        return cube;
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

    // 当前世界的 boss 位置
    private Vector3 BossPos()
    {
        Transform boss = Is3D() ? blackboard.monster3D.transform : blackboard.monster2D.transform;
        return boss.position;
    }

    // 当前世界的发射朝向：3D 用 boss 正面；2D 用 boss 指向玩家（2D 没有 Z 朝向可用）
    private Vector3 BossForward()
    {
        if (Is3D())
        {
            return blackboard.monster3D.transform.forward;
        }

        Vector3 dir = blackboard.player2DTransform.position - blackboard.monster2D.transform.position;
        dir.z = 0f;

        if (dir.sqrMagnitude < 0.0001f)
        {
            return Vector3.right;
        }

        return dir.normalized;
    }

    // 2D 只用 xy，z 用 2D 实际平面的位置；3D 原样
    private Vector3 WorldCenter(Vector3 center)
    {
        if (Is3D())
        {
            return center;
        }

        return new Vector3(center.x, center.y, blackboard.monster2D.transform.position.z);
    }

    private bool Is3D()
    {
        return WorldSwitchManage.Instance.nowWorld;
    }
}