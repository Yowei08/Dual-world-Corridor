using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 开始页逻辑：按开始按钮（或任意键/鼠标）进入第一关
/// </summary>
public class GameStart : MonoBehaviour
{
    // 进入的场景名（Build Settings 里的场景文件名）
    [SerializeField] private string nextSceneName = "Map1_Whitebox_Flow_v2";

    // 防止重复进入
    private bool started;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        // 开始按钮之外，按任意键 / 点鼠标也能进入
        if (started)
        {
            return;
        }

        if (Input.anyKeyDown || Input.GetMouseButtonDown(0))
        {
            OnStartClicked();
        }
    }

    // 开始按钮点击
    public void OnStartClicked()
    {
        UiSounds.PlayClick();
        if (started)
        {
            return;
        }

        started = true;

        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogError("GameStart: nextSceneName 为空，无法进入关卡");
            return;
        }

        SceneManager.LoadScene(nextSceneName);
    }
}