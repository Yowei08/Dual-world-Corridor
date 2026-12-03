using UnityEngine;

/// <summary>
/// player3D掉落状态
/// 从跳跃最高点下来、或者从地面上走出去都会进这里，竖直方向只受重力
/// 水平方向同样可以自由转向（和跳跃中一致），没有输入时保持惯性、不做衰减
/// </summary>
public class FallState3D : I_State
{
    PlayerBlackboard blackboard;

    public FallState3D(Blackboard blackboard)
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

        // 掉落时也能自由转向：和跳跃用同一套空中逻辑，落地判定只看 onGround
        Vector3 direction = blackboard.MoveInputDirection3D();
        PlayerProbe3D.AirMove(blackboard, direction, blackboard.verticalSpeed);

        blackboard.moveSpeed = blackboard.horizontalVelocity.magnitude;
    }
}