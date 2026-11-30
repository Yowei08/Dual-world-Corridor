// ActivationTeleport.cs（替代原来的 Act1Teleport）
// 调试用传送：数字键 1~9 直接跳到各个机关工位，3D / 2D 玩家一起挪。
// 站点列表由 V2Act1Setup 按场景锚点自动填，改关卡不用改代码。

using UnityEngine;

public class Act1Teleport : MonoBehaviour
{
    public Transform player3D;
    public Transform player2D;

    public string[] spotNames = new string[0];
    public Vector3[] spots = new Vector3[0];

    public float liftY = 1.8f;

    private void Update()
    {
        int n = Mathf.Min(spots.Length, 9);
        for (int i = 0; i < n; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                Go(i);
            }
        }
    }

    private void Go(int index)
    {
        Vector3 s = spots[index];
        string label = index < spotNames.Length ? spotNames[index] : ("工位" + (index + 1));

        if (player3D != null) player3D.position = new Vector3(s.x, s.y + liftY, s.z);
        if (player2D != null) player2D.position = new Vector3(s.x, s.y + liftY, 200f);

        Debug.Log("[Teleport] " + (index + 1) + " → " + label + " " + s.ToString("F1"));
    }
}
