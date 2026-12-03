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
        if (FSM != null)
        {
            FSM.OnUpdate();
        }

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
        if (health > 1)
        {
            // 阶段时间归0
            phaseTime = 0;

            health -= damage;
            canBeAttack = false;
        }
        else
        {
            // 播放死亡动画

            // 敌人生命值为0执行死亡
            canBeAttack = false;
            Invoke("Die", 5f);
        }
    }

    // 敌人死亡方法
    public override void Die()
    {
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
        FSM.SwitchState(E_MonsterStateType.Patrol);
        boss2D.SetActive(true);
        boss3D.SetActive(true);
        // 关闭bossworld（重置）
        BossWorld.Instance.Remove(true);
    }
}