using Unity.VisualScripting;
using UnityEngine;

// Boss巡查
public class BossPatrol : I_State
{
    MonsterBlackboard blackboard;
    public BossPatrol(Blackboard blackboard)
    {
        this.blackboard = blackboard as MonsterBlackboard;
    }
    private float distance = 40f;

    public void OnEnter()
    {
        Debug.Log("BossPatrol");
        // 巡逻动画
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Patrol);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Patrol);
        blackboard.start = false;
        blackboard.CD = int.MaxValue;
    }

    public void OnExit()
    {
        // 构建bossworld
        BossWorld.Instance.Build();
        // 设置CD为5秒
        blackboard.CD = 5;
    }

    public void OnUpdate()
    {
        // 计算玩家与boss距离
        float dis2D = (blackboard.player2DTransform.position - blackboard.monster2D.transform.position).magnitude;
        float dis3D = (blackboard.player3DTransform.position - blackboard.monster3D.transform.position).magnitude;

        // 开始战斗
        if (dis2D <= distance - 25 || dis3D <= distance)
        {
            blackboard.start = true;
        }
    }
}
