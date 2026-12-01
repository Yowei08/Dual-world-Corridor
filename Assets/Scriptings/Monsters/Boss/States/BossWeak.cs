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
        blackboard.weakTime = 10f;
    }

    public void OnExit()
    {
    }

    public void OnUpdate()
    {
        blackboard.weakTime -= Time.deltaTime;
    }
}
