using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 开始界面（Startup）的 EXIT 按钮：在 START 下方生成 EXIT 图，点击结束游戏进程。
/// 只在 Startup 场景生效，游戏内不出现。
/// 注意：GameStart 的「任意键/点击即进入游戏」会抢鼠标，这里提前拦截，避免点 EXIT 反而进游戏。
/// </summary>
[DefaultExecutionOrder(-100)]   // 比 GameStart 先跑，才能拦住它的点击
public class GAMEEND : MonoBehaviour
{
    // EXIT 显示宽度（像素），高度按图片比例
    private const float ExitWidth = 315f;
    // 图是 1297 × 490（纵向压缩 70% 版）
    private const float SpriteAspect = 490f / 1297f;

    private static bool subscribed;
    private RectTransform exitRt;

    // 用 SubsystemRegistration：每次进 Play 都会跑（AfterSceneLoad 在这个项目里没触发）
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        if (subscribed)
        {
            return;
        }

        subscribed = true;
        SceneManager.sceneLoaded += OnSceneLoaded;

        // 初始场景可能已经加载完（Play 直接进 Startup），这里兜一次
        if (SceneManager.GetActiveScene().name == "Startup")
        {
            CreateExit();
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Startup")
        {
            CreateExit();
        }
    }

    private static void CreateExit()
    {
        // Logo（拾光回廊）与 START 一起整体下移，保持相对间距
        GameObject logo = GameObject.Find("ImageText");
        if (logo != null && logo.TryGetComponent(out RectTransform logoRt))
        {
            logoRt.anchoredPosition = new Vector2(logoRt.anchoredPosition.x, 190f);
        }

        if (GameObject.Find("ExitButton") != null)
        {
            return;
        }

        GameObject startBtn = GameObject.Find("StartButton");
        if (startBtn == null)
        {
            Debug.LogWarning("[GAMEEND] 找不到 StartButton，EXIT 未创建");
            return;
        }

        RectTransform srcRt = startBtn.GetComponent<RectTransform>();
        if (srcRt == null)
        {
            Debug.LogWarning("[GAMEEND] StartButton 没有 RectTransform");
            return;
        }

        // START 缩到 75%：场景没重载时也能生效（已经缩过就不再动）
        if (Mathf.Abs(srcRt.sizeDelta.x - 860f) < 1f)
        {
            srcRt.sizeDelta = new Vector2(645f, 432.75f);
        }

        // START 整体下移一点（EXIT 会跟着往下走）
        srcRt.anchoredPosition = new Vector2(srcRt.anchoredPosition.x, -80f);

        GameObject exitGo = new GameObject("ExitButton");
        exitGo.transform.SetParent(srcRt.parent, false);

        float w = ExitWidth;
        float h = w * SpriteAspect;

        RectTransform rt = exitGo.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);

        // START 图（1200×805）的可见内容只到 637/805 = 79%，下方是透明边；
        // 用视觉底部来放 EXIT，才不会离得太远
        float startCenterY = srcRt.anchoredPosition.y;
        float startH = srcRt.sizeDelta.y;
        float visualBottomFromCenter = startH * 0.5f - startH * (168f / 805f);
        rt.anchoredPosition = new Vector2(0f, startCenterY - visualBottomFromCenter - 18f - h * 0.5f);

        Image img = exitGo.AddComponent<Image>();
        Sprite exitSprite = Resources.Load<Sprite>("UI/StartupExit");
        img.sprite = exitSprite;
        img.raycastTarget = true;

        if (exitSprite == null)
        {
            // 没图时先给个显眼色，至少能看到按钮位置
            img.color = new Color(1f, 0.3f, 0.3f, 0.6f);
            Debug.LogWarning("[GAMEEND] 找不到 StartupExit.png Sprite，先用红色占位");
        }
        else
        {
            Debug.Log("[GAMEEND] EXIT 已创建 position=" + rt.anchoredPosition + " size=" + rt.sizeDelta);
        }

        Button btn = exitGo.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(ExitGame);

        GAMEEND self = exitGo.AddComponent<GAMEEND>();
        self.exitRt = rt;
    }

    private void Start()
    {
        // 挂在场景里时的兜底（比自动初始化更可靠）
        CreateExit();
    }

    private void Update()
    {
        // 挂在 Canvas 上的实例（exitRt 为空）
        if (exitRt == null)
        {
            // 开始界面按 Esc 什么都不做；但 GameStart 的「任意键进入」会把 Esc 当开始键，
            // 这里先禁它一帧拦下来，下一帧自动恢复，不影响正常点 START
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                GameStart start = FindFirstObjectByType<GameStart>();
                if (start != null && start.enabled)
                {
                    start.enabled = false;
                    StartCoroutine(ReEnableNextFrame(start));
                }
            }
            return;
        }

        // 挂在 ExitButton 上的实例：点 EXIT 时先拦住 GameStart
        if (!Input.GetMouseButtonDown(0))
        {
            return;
        }

        // 否则会同时加载游戏场景
        if (RectTransformUtility.RectangleContainsScreenPoint(exitRt, Input.mousePosition, null))
        {
            GameStart start = FindFirstObjectByType<GameStart>();
            if (start != null)
            {
                start.enabled = false;
            }
        }
    }

    private System.Collections.IEnumerator ReEnableNextFrame(GameStart start)
    {
        yield return null;

        if (start != null)
        {
            start.enabled = true;
        }
    }

    private static void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
