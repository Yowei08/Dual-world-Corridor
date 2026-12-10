// PrismPairLink.cs —— 3D/2D 棱镜配对：3D 滑块带动 2D 滑块，2D 激光打中水晶 → 开门
using UnityEngine;

[DefaultExecutionOrder(400)]
public class PrismPairLink : MonoBehaviour
{
    public Transform prism3D;
    public Transform prism2D;
    public Transform receiver2D;
    public Transform receiver3D;
    public MechanismGate gate;

    [Tooltip("2D 棱镜与 2D 水晶的 X 允许误差")]
    public float tolerance = 1.2f;

    [Tooltip("对准多久后开门")]
    public float holdTime = 1.5f;

    public bool latch = true;
    public bool logState = true;

    private float clock;
    private float logTimer;

    private void LateUpdate()
    {
        if (prism3D != null && prism2D != null)
        {
            Vector3 a = prism3D.position;
            Vector3 b = prism2D.position;
            prism2D.position = new Vector3(a.x, a.y, b.z);
        }

        bool hit = false;
        if (prism2D != null && receiver2D != null)
            hit = Mathf.Abs(prism2D.position.x - receiver2D.position.x) <= tolerance;

        if (hit) clock += Time.deltaTime; else clock = 0f;

        if (gate != null)
        {
            if (hit && clock >= holdTime && !gate.IsOpen) gate.Open();
            else if (!latch && !hit && gate.IsOpen) gate.Close();
        }

        if (logState && Time.time - logTimer > 1f)
        {
            logTimer = Time.time;
            if (hit || (gate != null && gate.IsOpen))
                Debug.Log("[Prism2DLink] hit=" + hit + " hold=" + clock.ToString("F1") + " gateOpen=" + (gate != null && gate.IsOpen));
        }
    }
}
