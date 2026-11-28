using UnityEngine;

public class Import3D : MonoBehaviour
{
    public GameObject object3D;
    [Tooltip("同一块 2D 桥面横跨多块 3D 平台时，填写其余可落脚的平台。")]
    public GameObject[] additionalPlatforms;
}
