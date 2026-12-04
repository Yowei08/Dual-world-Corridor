using UnityEngine;

// boss虚弱状态
public class BossWeak : I_State
{
    MonsterBlackboard blackboard;
    public BossWeak(Blackboard blackboard)
    {
        this.blackboard = blackboard as MonsterBlackboard;
    }

    public void OnEnter()
    {
        Debug.Log("Weak");
        // 虚弱动画：boss 短暂倒下
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Weak);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Weak);
        blackboard.weakTime = 10f;
    }

    public void OnExit()
    {
        // 虚弱结束回到 Idle 动画
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Idle);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Idle);
    }

    public void OnUpdate()
    {
        blackboard.weakTime -= Time.deltaTime;
    }
}
