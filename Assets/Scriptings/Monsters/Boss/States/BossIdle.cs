using UnityEngine;

public class BossIdle : I_State
{
    MonsterBlackboard blackboard;

    public BossIdle(Blackboard blackboard)
    {
        this.blackboard = blackboard as MonsterBlackboard;
    }

    // 呼吸参数
    private float posY2D;
    private float posY3D;
    private float space = 2; // 浮动距离
    private float max; // 最高点
    private float mini; // 最低点


    public void OnEnter()
    {
        Debug.Log("BossIdle");
        // Idle 动画：背后圈转动
        BossAnimations.Play(blackboard.monster3D.transform, BossAnimations.BossAnim.Idle);
        BossAnimations.Play(blackboard.monster2D.transform, BossAnimations.BossAnim.Idle);
        posY2D = blackboard.monster2D.transform.position.y;
        posY3D = blackboard.monster3D.transform.position.y;
        max = posY3D + space;
        mini = posY3D - space;
    }

    public void OnExit()
    {
        
    }

    public void OnUpdate()
    {
        // 攻击CD计时
        if (blackboard.CD > 0)
        {
            blackboard.CD -= Time.deltaTime;
        }

        Breath();
    }

    // 模拟呼吸感
    private void Breath()
    {
        float progress = (Mathf.Sin(Time.time) + 1f) * 0.5f;

        Vector3 position2D = blackboard.monster2D.transform.position;
        position2D.y = Mathf.Lerp(posY2D - space, posY2D + space, progress);
        blackboard.monster2D.transform.position = position2D;

        Vector3 position3D = blackboard.monster3D.transform.position;
        position3D.y = Mathf.Lerp(mini, max, progress);
        blackboard.monster3D.transform.position = position3D;
    }
}
