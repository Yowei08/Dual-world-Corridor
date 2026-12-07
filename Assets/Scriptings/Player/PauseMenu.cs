using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 暂停菜单：Esc 打开/关闭，打开时暂停游戏（timeScale=0）并锁住玩家输入。
/// 「继续游戏」关闭菜单恢复游戏；「退出游戏」回到 Startup 场景。
/// 按钮有悬停高亮（冷/暖两套皮肤，跟随当前世界）+ 按下缩放反馈。
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private static PauseMenu instance;

    // 面板图是 1024×1024
    private const float SrcSize = 1024f;

    // 两个按钮在图片里的区域（图片像素，左上原点）：x, y, w, h
    private static readonly Vector4 ResumeRect = new Vector4(215f, 175f, 595f, 295f);
    private static readonly Vector4 QuitRect = new Vector4(215f, 555f, 595f, 295f);

    [Tooltip("面板显示宽度（像素）")]
    [SerializeField] private float panelWidth = 640f;

    private GameObject root;
    private RectTransform panelRt;
    private Image panelImage;

    private Sprite coldDefault, coldResume, coldQuit;
    private Sprite warmDefault, warmResume, warmQuit;

    private bool isOpen;
    private int hover = -1;      // -1 无, 0 继续, 1 退出
    private float pressScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("PauseMenu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        BuildUI();
        root.SetActive(false);
    }

    private void Update()
    {
        // 开始界面不响应 Esc：避免弹出暂停菜单（只在游戏场景生效）
        if (SceneManager.GetActiveScene().name == "Startup")
        {
            if (isOpen) Close();
            return;
        }

        // Esc 开关（timeScale=0 时输入仍然有效）
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isOpen) Close();
            else Open();
            return;
        }

        if (!isOpen)
        {
            return;
        }

        HandleKeyboard();
        UpdateHover();
        UpdatePressFeedback();

        if (Input.GetMouseButtonUp(0) && hover >= 0)
        {
            if (hover == 0) Close();
            else QuitToStartup();
        }
    }

    private void Open()
    {
        isOpen = true;
        root.SetActive(true);
        Time.timeScale = 0f;
        InputCenter.Instance.inputEnabled = false;

        // 暂停时必须放开鼠标，否则菜单点不了
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        hover = -1;
        pressScale = 1f;
        panelRt.localScale = Vector3.one;
        RefreshSprite();
    }

    private void Close()
    {
        isOpen = false;
        root.SetActive(false);
        Time.timeScale = 1f;
        InputCenter.Instance.inputEnabled = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void QuitToStartup()
    {
        // 先把界面关掉：PauseMenu 是 DontDestroyOnLoad，不关的话会跟着带进 Startup 场景
        isOpen = false;
        root.SetActive(false);

        // 恢复时间和输入，否则新场景还是暂停/锁输入状态
        Time.timeScale = 1f;
        InputCenter.Instance.inputEnabled = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene("Startup");
    }

    private void HandleKeyboard()
    {
        // 上下键 / W S 切换选中项
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            if (hover != 0) { hover = 0; RefreshSprite(); }
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            if (hover != 1) { hover = 1; RefreshSprite(); }
        }

        // 回车确认：没选中时默认按「继续」
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (hover == 1) QuitToStartup();
            else Close();
        }
    }

    private Vector2 lastMousePos;

    private void UpdateHover()
    {
        Vector2 mp = Input.mousePosition;

        // 只有鼠标真的移动了才更新，避免键盘选完被鼠标位置清掉
        if (mp == lastMousePos)
        {
            return;
        }
        lastMousePos = mp;

        int newHover = -1;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                panelRt, mp, null, out Vector2 local))
        {
            float w = panelRt.rect.width;
            float h = panelRt.rect.height;

            // 转成图片像素坐标（左上原点）
            float px = (local.x + w * 0.5f) / w * SrcSize;
            float py = (h * 0.5f - local.y) / h * SrcSize;

            if (InRect(px, py, ResumeRect)) newHover = 0;
            else if (InRect(px, py, QuitRect)) newHover = 1;
        }

        if (newHover != hover)
        {
            hover = newHover;
            RefreshSprite();
        }
    }

    private static bool InRect(float px, float py, Vector4 r)
    {
        return px >= r.x && px <= r.x + r.z && py >= r.y && py <= r.y + r.w;
    }

    private void RefreshSprite()
    {
        bool is3D = WorldSwitchManage.Instance.nowWorld;
        Sprite sprite;

        if (is3D)
        {
            sprite = hover == 0 ? coldResume : hover == 1 ? coldQuit : coldDefault;
        }
        else
        {
            sprite = hover == 0 ? warmResume : hover == 1 ? warmQuit : warmDefault;
        }

        panelImage.sprite = sprite;
    }

    private void UpdatePressFeedback()
    {
        // 按在按钮上时整体轻微缩小，作为按下反馈
        float target = (Input.GetMouseButton(0) && hover >= 0) ? 0.96f : 1f;
        pressScale = Mathf.Lerp(pressScale, target, Time.unscaledDeltaTime * 20f);
        panelRt.localScale = Vector3.one * pressScale;
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;

        // 根容器
        root = new GameObject("PauseRoot");
        root.transform.SetParent(canvasGo.transform, false);
        RectTransform rootRt = root.AddComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = Vector2.zero;
        rootRt.offsetMax = Vector2.zero;

        // 半透明黑底，压暗游戏画面
        GameObject dim = new GameObject("Dimmer");
        dim.transform.SetParent(root.transform, false);
        Image dimImage = dim.AddComponent<Image>();
        dimImage.color = new Color(0f, 0f, 0f, 0.55f);
        dimImage.raycastTarget = false;
        RectTransform dimRt = dim.GetComponent<RectTransform>();
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;

        // 面板
        GameObject panel = new GameObject("Panel");
        panel.transform.SetParent(root.transform, false);
        panelImage = panel.AddComponent<Image>();
        panelImage.raycastTarget = false;

        panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(panelWidth, panelWidth);
        panelRt.anchoredPosition = Vector2.zero;

        // 加载六张状态图
        coldDefault = Resources.Load<Sprite>("UI/PauseMenuColdDefault");
        coldResume = Resources.Load<Sprite>("UI/PauseMenuColdResume");
        coldQuit = Resources.Load<Sprite>("UI/PauseMenuColdQuit");
        warmDefault = Resources.Load<Sprite>("UI/PauseMenuWarmDefault");
        warmResume = Resources.Load<Sprite>("UI/PauseMenuWarmResume");
        warmQuit = Resources.Load<Sprite>("UI/PauseMenuWarmQuit");

        if (coldDefault == null)
        {
            Debug.LogWarning("[PauseMenu] 找不到暂停菜单图（Assets/Resources/UI/PauseMenu*）");
        }
    }
}
