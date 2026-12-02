using UnityEngine;

/// <summary>
/// 开始界面的摄像机移动脚本
/// </summary>
public class CameraMovement : MonoBehaviour
{
    // 起始点
    public Transform start;
    public Transform end;
    private Vector3 startPos;
    private Vector3 endPos;
    // 移动速度
    private float speed = 50f;

    private void Awake()
    {
        startPos = start.position;
        startPos.y = 0;
        endPos = end.position;
        endPos.y = 0;
    }
    private void Start()
    {
        gameObject.transform.position = startPos;
    }

    private void Update()
    {
        if (gameObject.transform.position.z < endPos.z)
        {
            gameObject.transform.position += new Vector3(0, 0, speed * Time.deltaTime);
        }
        else
        {
            gameObject.transform.position = startPos;
        }
    }
}
