using UnityEngine;

/// <summary>
/// 加农炮开关，用于控制加农炮在2D的克隆
/// </summary>
public class CannonSwitch : MonoBehaviour, GetUse
{
    public Cannon cannon; // 加农炮对象
    private bool button; // 开关，false-关， true-开
    public GameObject lever; // 开关拉杆

    private void Awake()
    {
        EventManage.Instance.AddDieEvent(Reset);
    }

    private void Start()
    {
        button = false;
    }

    private void Update()
    {

    }

    public void Use()
    {
        if (button == true)
        {
            return;
        }
        // 旋转拉杆
        Vector3 localEulerAngles = lever.transform.localEulerAngles;
        localEulerAngles.z = -20f;
        lever.transform.localEulerAngles = localEulerAngles;
        // 操控加农炮，克隆到2D
        if (cannon != null)
        {
            cannon.Clone();
        }
    }

    private void Reset()
    {
        button = false;
        Vector3 localEulerAngles = lever.transform.localEulerAngles;
        localEulerAngles.z = 0f;
        lever.transform.localEulerAngles = localEulerAngles;
    }
}
