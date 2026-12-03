using UnityEngine;

/// <summary>
/// player2D掉落状态
/// 下落前先探脚下，碰到面就停在面上，不会穿地也不会漏掉落地判定
/// </summary>
public class FallState2D : I_State
{
    PlayerBlackboard blackboard;

    public FallState2D(Blackboard blackboard)
    {
        this.blackboard = blackboard as PlayerBlackboard;
    }

    public void OnEnter()
    {
        blackboard.moveSpeed = 0;
        // 是走下来的不是跳下来的：这段算把地面那一跳用掉了
        blackboard.MarkFell();
    }

    public void OnExit()
    {

    }

    public void OnUpdate()
    {
        blackboard.verticalSpeed -= blackboard.gravity * blackboard.deltaTime;

        // 掉落时也能自由转向：和跳跃用同一套空中逻辑（有输入按输入走，没输入保持惯性、不衰减）
        PlayerProbe2D.MoveAir(blackboard);
        blackboard.moveSpeed = Mathf.Abs(blackboard.horizontalVelocity.x);
        PlayerProbe2D.MoveDown(blackboard, -blackboard.verticalSpeed * blackboard.deltaTime);
    }
}