// Act1Teleport.cs
// 第一幕验收用传送：1 = 树苗/树桥，2 = 拉杆/齿轮。两个世界的玩家一起挪。

using UnityEngine;

public class Act1Teleport : MonoBehaviour
{
    public Transform player3D;
    public Transform player2D;

    public Vector3 spotTree = Vector3.zero;
    public Vector3 spotLever = Vector3.zero;
    public float liftY = 2.0f;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) Go(spotTree, "1.03 树苗/树桥");
        if (Input.GetKeyDown(KeyCode.Alpha2)) Go(spotLever, "1.05 拉杆/齿轮");
    }

    private void Go(Vector3 spot, string label)
    {
        if (player3D != null) player3D.position = new Vector3(spot.x, spot.y + liftY, 0f);
        if (player2D != null) player2D.position = new Vector3(spot.x, spot.y + liftY, 200f);
        Debug.Log("[Act1Teleport] → " + label + " " + spot);
    }
}
