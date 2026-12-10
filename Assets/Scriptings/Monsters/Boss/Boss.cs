using System;
using UnityEngine;

// boss战斗总逻辑：boss初始处于检测阶段，检测到玩家后进入boss空间，同时开始在idle与attack阶段来回切换
// 阶段时间达到45秒时，会召唤加农炮机关，玩家控制机关击碎boss护盾，boss被攻击开放，同时boss进入虚弱状态10秒，不会恢复护盾
// boss每次被攻击后，重置阶段时间，新的机关出现计时开始
// boss总共3生命值

/// <summary>
/// boss脚本
/// </summary>
public class Boss : Monster
{
    // boss对象
    public GameObject boss2D;
    public GameObject boss3D;

    // 玩家坐标
    public Transform player2DTransform;
    public Transform player3DTransform;

    private bool canBeAttack = false; //是否可被攻击

    // 战斗阶段时间
    private float phaseTime = 0;

    private void Awake()
    {
        EventManage.Instance.AddDieEvent(Reset);
    }

    private void Start()
    {
        health = 3; // boss生命值初始化
        damage = 1; // boss伤害初始化

        // 初始化状态机
        blackboard = new MonsterBlackboard();
        FSM = new FSM<E_MonsterStateType, MonsterBlackboard>(blackboard);
        // 初始化blackboard
        blackboard.monster2D = boss2D;
        blackboard.monster3D = boss3D;
        blackboard.player2DTransform = player2DTransform;
        blackboard.player3DTransform = player3DTransform;
        // 添加状态
        AddState();
        AddTransition();

        FSM.SwitchState(E_MonsterStateType.Patrol); // 初始巡逻状态
    }

    // 添加状态
    private void AddState()
    {
        FSM.AddState(E_MonsterStateType.Patrol, new BossPatrol(blackboard));
        FSM.AddState(E_MonsterStateType.Idle, new BossIdle(blackboard));
        FSM.AddState(E_MonsterStateType.Attack, new BossAttack(blackboard, damage));
        FSM.AddState(E_MonsterStateType.Weak, new BossWeak(blackboard));
    }

    // 添加转换规则
    private void AddTransition()
    {
        FSM.AddTransition(E_MonsterStateType.Patrol, E_MonsterStateType.Idle, () =>
        {
            return blackboard.start;
        });
        // CD小于等于0自动攻击
        FSM.AddTransition(E_MonsterStateType.Idle, E_MonsterStateType.Attack, () =>
        {
            return blackboard.CD <= 0;
        });
        // 攻击结束回到Idle
        FSM.AddTransition(E_MonsterStateType.Attack, E_MonsterStateType.Idle, () =>
        {
            return blackboard.attackEnd;
        });
        FSM.AddTransition(E_MonsterStateType.Weak, E_MonsterStateType.Idle, () =>
        {
            return blackboard.weakTime <= 0;
        });
    }

    private void Update()
    {
        // 死亡动画播放中：停掉状态机，让倒下动画完整播完（新增）
        if (dying)
        {
            return;
        }

        if (FSM != null)
        {
            FSM.OnUpdate();
        }

        // 护盾（新增，独立方法，只处理护盾表现）
        RefreshProtect();

        // boss阶段
        if (blackboard.start)
        {
            phaseTime += Time.deltaTime;
            if (phaseTime >= 45)
            {
                // 根据生命值判断阶段生成机关
                switch (health)
                {
                    case 3:
                        BossWorld.Instance.machine1.SetActive(true);
                        break;
                    case 2:
                        BossWorld.Instance.machine2.SetActive(true);
                        break;
                    case 1:
                        BossWorld.Instance.machine3.SetActive(true);
                        break;
                }
            }
        }
    }

    // 破除护盾
    public void CleanProtect()
    {
        BossBattleAudio.PlayShieldBreak();

        canBeAttack = true;
        FSM.SwitchState(E_MonsterStateType.Weak);
    }

    // 敌人受击方法
    public override void TakeDamage(int damage)
    {
        if (!canBeAttack)
        {
            return;
        }
        BossBattleAudio.PlayHurt();

        if (health > 1)
        {
            // 阶段时间归0
            phaseTime = 0;

            health -= damage;
            canBeAttack = false;
        }
        else
        {
            // 敌人生命值为0执行死亡
            Die();
        }
    }

    // 敌人死亡方法
    public override void Die()
    {
        BossBattleAudio.PlayDeath();

        if (dying)
        {
            return;
        }

        dying = true;

        // ★ 死亡瞬间清掉攻击残留 ★
        //   Update 在 dying 时直接 return，状态机被冻结，走不到 BossAttack.OnExit；
        //   不在这里清的话，倒下的 boss 身边会留着预警框/判定框/特效，激光音也会继续响。
        BossAttack.ClearAll();

        // 死亡动画：痛苦呻吟 → 最后倒下（播完再关闭 boss）
        BossAnimations.Play(boss3D.transform, BossAnimations.BossAnim.Die);
        BossAnimations.Play(boss2D.transform, BossAnimations.BossAnim.Die);
        StartCoroutine(DieAfterAnimation());
    }

    // 死亡动画播完后再关闭 boss（4 段合计 2.35s，留一点余量）
    private System.Collections.IEnumerator DieAfterAnimation()
    {
        yield return new WaitForSeconds(2.6f);

        boss2D.SetActive(false);
        boss3D.SetActive(false);
        // 关闭bossworld
        BossWorld.Instance.Remove(false);
    }

    // 重置
    public void Reset()
    {
        phaseTime = 0;
        health = 3;
        canBeAttack = false;
        dying = false;

        // ★ 玩家死亡也清攻击残留 ★
        //   走 SwitchState(Patrol) 时 BossAttack.OnExit 会清一次；这里再兜一次底，
        //   保证即使状态机不在 Attack（或 FSM 还没初始化），特效与攻击音也不残留。
        BossAttack.ClearAll();

        // FSM 为空说明 boss 还没 Start（世界未激活过）。
        // Boss.Reset 是死亡事件的第一个订阅者，这里抛异常会让整条复位链后面的
        // 加农炮 / 存档点 / 玩家复活全部被跳过，所以必须判空。
        if (FSM != null)
        {
            FSM.SwitchState(E_MonsterStateType.Patrol);
        }

        if (boss2D != null) boss2D.SetActive(true);
        if (boss3D != null) boss3D.SetActive(true);

        // 关闭bossworld（重置）
        if (BossWorld.Instance != null)
        {
            BossWorld.Instance.Remove(true);
        }
    }

    // 死亡动画进行中（新增）
    private bool dying;

    /// <summary>
    /// 兜底清场：boss 被隐藏 / 挂起（死亡倒下后 SetActive(false)、入场视频 PauseAllLogic 把
    /// Boss 组件 enabled=false）时，状态机不再推进，攻击特效就没人收了。
    /// 这里补一刀，保证"boss 不再更新"和"攻击残留消失"是同一件事。
    /// </summary>
    private void OnDisable()
    {
        BossAttack.ClearAll();
    }

    // ==================== 护盾（新增，独立方法，不改动上面任何战斗逻辑） ====================

    private GameObject protectInstance;   // 当前护盾实例
    private int protectHealth = -1;       // 当前显示的是哪一阶段（血量）
    private bool protectIs3D;             // 当前显示的是哪一套（3D / 2D）

    /// <summary>
    /// 护盾判断：
    /// canBeAttack == true（护盾被破）→ 立刻移除护盾；
    /// 否则按当前血量取对应颜色护盾（3 绿 / 2 黄 / 1 红），2D 与 3D 各一套，切世界自动换。
    /// </summary>
    private void RefreshProtect()
    {
        BossProtectConfig protect = BossProtectConfig.Get();

        // 1. 该不该有护盾
        bool needProtect = !canBeAttack
            && boss3D != null
            && boss3D.activeSelf
            && protect != null;

        if (!needProtect)
        {
            RemoveProtect();
            return;
        }

        // 2. 当前阶段 / 当前世界 / 挂在哪个 boss 身上
        int stageHealth = Mathf.Clamp(health, 1, 3);
        bool is3D = WorldSwitchManage.Instance.nowWorld;
        Transform host = is3D ? boss3D.transform : (boss2D != null ? boss2D.transform : boss3D.transform);

        if (host == null)
        {
            RemoveProtect();
            return;
        }

        // 3. 已经是对的那一套就不重建
        if (protectInstance != null && protectHealth == stageHealth && protectIs3D == is3D)
        {
            return;
        }

        // 4. 重建
        RemoveProtect();

        GameObject prefab = protect.GetShield(stageHealth, is3D);

        if (prefab == null)
        {
            return;
        }

        protectInstance = Instantiate(prefab, host);
        protectInstance.name = prefab.name + "_Protect";
        protectInstance.transform.localPosition = new Vector3(0f, protect.heightOffset, 0f);
        protectInstance.transform.localRotation = Quaternion.identity;
        protectInstance.transform.localScale = Vector3.one * Mathf.Max(0.01f, protect.scale);

        protectHealth = stageHealth;
        protectIs3D = is3D;
    }

    /// <summary>移除护盾</summary>
    private void RemoveProtect()
    {
        if (protectInstance != null)
        {
            Destroy(protectInstance);
            protectInstance = null;
        }

        protectHealth = -1;
    }
}