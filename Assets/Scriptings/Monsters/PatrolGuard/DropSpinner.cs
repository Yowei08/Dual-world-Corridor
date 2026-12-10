// DropSpinner.cs —— 掉落物缓慢自转 + 上下浮动，便于被玩家注意到

using UnityEngine;

public class DropSpinner : MonoBehaviour
{
    public float spinSpeed = 90f;       // 度/秒
    public float bobAmplitude = 0.08f;  // 浮动幅度（米）
    public float bobSpeed = 2f;

    private Vector3 basePos;
    private float phase;

    private void Awake()
    {
        basePos = transform.position;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

        float bob = Mathf.Sin(Time.time * bobSpeed + phase) * bobAmplitude;
        transform.position = basePos + new Vector3(0f, bob, 0f);
    }
}
