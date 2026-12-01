using System.Collections;
using Unity.VisualScripting;
using UnityEngine;

public class BossAttack : I_State
{
    MonsterBlackboard blackboard;
    public BossAttack(Blackboard blackboard)
    {
        this.blackboard = blackboard as MonsterBlackboard;
    }
    // 当前释放的攻击
    private int nowSkill; // skill = 1-3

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
        // 预警

        // 敌人蓄力
        timer1 -= Time.deltaTime;
        if (timer1 <= 0)
        {
            // 发动攻击

            // 攻击结束
            keep1 -= Time.deltaTime;
            if (keep1 <= 0)
            {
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
        // 预警

        // 敌人蓄力
        timer2 -= Time.deltaTime;
        if (timer2 <= 0)
        {
            // 发动攻击

            // 攻击结束
            keep2 -= Time.deltaTime;
            if (keep2 <= 0)
            {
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
            // 位置锁定，预警

            // 敌人蓄力
            timer3 -= Time.deltaTime;
            if (timer3 <= 0)
            {
                // 发动攻击
                Debug.Log("!!!!!!!!!!!!!");
                // 攻击结束准备下次攻击
                keep3 -= Time.deltaTime;
                if (keep3 <= 0)
                {
                    chance--;
                    timer3 = 1; // 攻击前摇
                    keep3 = 1; // 持续时间
                    followTime = 3; // 跟踪时间
                }
            }
        }
    }
}
