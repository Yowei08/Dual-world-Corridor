// DoorPanelAnimation.cs —— 门板升降动画（被掉落物/机关调用）
// 把要移动的门板放进 panels，调 Open() 升起、Close() 落下。

using UnityEngine;

public class DoorPanelAnimation : MonoBehaviour
{
    [Header("门板")]
    public Transform[] panels;

    [Header("动画")]
    [Tooltip("开启位移（本地坐标，默认向上）")]
    public Vector3 openOffset = new Vector3(0f, 6f, 0f);
    [Tooltip("移动速度（米/秒）")]
    public float speed = 4f;
    [Tooltip("是否开局就升起")]
    public bool openOnStart = false;

    public bool IsOpen { get; private set; }

    private Vector3[] closedPos;
    private bool moving;

    private void Awake()
    {
        CacheClosed();
        if (openOnStart) Open();
    }

    private void CacheClosed()
    {
        if (panels == null) { closedPos = null; return; }

        closedPos = new Vector3[panels.Length];

        for (int i = 0; i < panels.Length; i++)
            closedPos[i] = panels[i] != null ? panels[i].localPosition : Vector3.zero;
    }

    public void Open()
    {
        if (closedPos == null) CacheClosed();
        IsOpen = true;
        moving = true;
    }

    public void Close()
    {
        if (closedPos == null) CacheClosed();
        IsOpen = false;
        moving = true;
    }

    public void Toggle()
    {
        if (IsOpen) Close(); else Open();
    }

    private void Update()
    {
        if (!moving || panels == null || closedPos == null) return;

        float step = speed * (Time.deltaTime > 0.0001f ? Time.deltaTime : Time.unscaledDeltaTime);
        bool allDone = true;

        for (int i = 0; i < panels.Length; i++)
        {
            Transform t = panels[i];

            if (t == null) continue;

            Vector3 want = closedPos[i] + (IsOpen ? openOffset : Vector3.zero);

            t.localPosition = Vector3.MoveTowards(t.localPosition, want, step);

            if ((t.localPosition - want).sqrMagnitude > 0.0004f) allDone = false;
        }

        if (allDone) moving = false;
    }
}
