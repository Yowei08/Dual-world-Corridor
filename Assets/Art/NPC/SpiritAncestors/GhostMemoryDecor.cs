using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 《光遇》先祖风幽灵残影装饰物：双世界（3D现实/2D往昔）头顶意境短句漂浮 + 灵体悬浮呼吸。
/// 纯距离触发，不依赖 Player Tag、不干扰任何碰撞体与战斗判定；自动使用系统清晰中文字体。
/// </summary>
public class GhostMemoryDecor : MonoBehaviour
{
    [Header("=== 1. 触发方式（装饰向推荐勾选自动触发） ===")]
    [Tooltip("勾选：玩家走近自动头顶飘字；不勾选：靠近按交互键触发")]
    public bool autoTriggerOnApproach = true;
    public KeyCode interactKey = KeyCode.E;
    [Tooltip("玩家靠近到多少米以内触发残响")]
    public float triggerRadius = 4.2f;
    public GameObject interactHintBadge;

    [Header("=== 2. 头顶漂浮文字设置 ===")]
    public Transform textSpawnPoint;
    [Tooltip("留空时自动生成高清中文字体 WorldSpace 飘字面板")]
    public GameObject floatingTextPrefab;

    [Header("=== 3. 单句意境叙事文案（非对话，纯时间残响） ===")]
    [TextArea(2, 3)]
    public string memoryText3D = "时针停在 23:59 已经十年，连尘埃都忘了如何下落。";

    public bool useDifferentTextIn2D = true;
    [TextArea(2, 3)]
    public string memoryText2D = "红毯刚刚铺展到尽头，整座圣殿正屏息等待明早九点的钟声。";

    [Header("=== 4. 漂浮动画、悬浮呼吸与音效 ===")]
    public float floatDistance = 0.95f;
    public float floatDuration = 4.8f;
    public float retriggerCooldown = 4.0f;
    public float spiritBobAmplitude = 0.08f;
    public float spiritBobSpeed = 1.6f;
    [Tooltip("勾选后此幽灵属于 2D 世界（只在 2D 显示并播放 2D 文案）；不勾选为 3D 世界幽灵")]
    public bool is2DSpirit = false;
    public AudioClip chimeSfx;

    private static Font s_chineseFont;
    private static PlayerController3D s_player3D;
    private static PlayerController2D s_player2D;

    private bool _playerInRange;
    private float _lastTriggerTime = -20f;
    private Vector3 _baseLocalPos;
    private float _bobPhase;

    private void Awake()
    {
        _baseLocalPos = transform.localPosition;
        _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        if (interactHintBadge != null)
        {
            interactHintBadge.SetActive(false);
        }
    }

    private void Update()
    {
        // Gentle Sky-style levitation hover
        _bobPhase += Time.deltaTime * spiritBobSpeed;
        transform.localPosition = _baseLocalPos + new Vector3(0f, Mathf.Sin(_bobPhase) * spiritBobAmplitude, 0f);

        if (interactHintBadge != null && interactHintBadge.activeSelf)
        {
            Camera cam = GetActiveCamera();
            if (cam != null)
            {
                interactHintBadge.transform.rotation = cam.transform.rotation;
            }
        }

        bool isNow2D = WorldSwitchManage.Instance != null && !WorldSwitchManage.Instance.nowWorld;
        // Only check proximity when the player is in the same world as this spirit
        if (is2DSpirit != isNow2D)
        {
            _playerInRange = false;
            return;
        }

        Transform playerTf = GetActivePlayerTransform(isNow2D);
        if (playerTf == null)
        {
            return;
        }

        float dist = isNow2D
            ? Vector2.Distance(new Vector2(playerTf.position.x, playerTf.position.y), new Vector2(transform.position.x, transform.position.y))
            : Vector3.Distance(playerTf.position, transform.position);

        bool nowInRange = dist <= triggerRadius;
        if (nowInRange && !_playerInRange)
        {
            _playerInRange = true;
            if (autoTriggerOnApproach)
            {
                SpawnFloatingMemory();
            }
            else if (interactHintBadge != null)
            {
                interactHintBadge.SetActive(true);
            }
        }
        else if (!nowInRange && _playerInRange)
        {
            _playerInRange = false;
            if (interactHintBadge != null)
            {
                interactHintBadge.SetActive(false);
            }
        }

        if (_playerInRange && !autoTriggerOnApproach && Input.GetKeyDown(interactKey))
        {
            SpawnFloatingMemory();
        }
    }

    public void SpawnFloatingMemory()
    {
        if (Time.time - _lastTriggerTime < retriggerCooldown)
        {
            return;
        }
        _lastTriggerTime = Time.time;

        bool is2D = is2DSpirit || (WorldSwitchManage.Instance != null && !WorldSwitchManage.Instance.nowWorld);
        string content = (is2D && useDifferentTextIn2D && !string.IsNullOrEmpty(memoryText2D))
            ? memoryText2D
            : memoryText3D;

        if (string.IsNullOrEmpty(content))
        {
            return;
        }

        if (chimeSfx != null)
        {
            AudioSource.PlayClipAtPoint(chimeSfx, transform.position, 0.55f);
        }

        Vector3 spawnPos = textSpawnPoint != null
            ? textSpawnPoint.position
            : transform.position + new Vector3(0f, 2.35f, is2D ? -0.4f : 0f);

        GameObject instance = floatingTextPrefab != null
            ? Instantiate(floatingTextPrefab, spawnPos, Quaternion.identity)
            : CreateRuntimeFloatingTextCanvas(spawnPos, content, is2D);

        StartCoroutine(FloatAndFadeRoutine(instance, content, is2D));
    }

    private GameObject CreateRuntimeFloatingTextCanvas(Vector3 worldPos, string content, bool is2D)
    {
        GameObject root = new GameObject("GhostMemory_FloatingText");
        root.transform.position = worldPos;
        root.transform.localScale = Vector3.one * 0.0085f;

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 60;

        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.sizeDelta = new Vector2(760f, 120f);

        root.AddComponent<CanvasGroup>();

        // Soft translucent dark backing veil so poetic text reads clearly against bright clouds or stone
        GameObject bgObj = new GameObject("Backdrop");
        bgObj.transform.SetParent(root.transform, false);
        RectTransform bgRt = bgObj.AddComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = new Vector2(18f, 14f);
        bgRt.offsetMax = new Vector2(-18f, -14f);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = is2D
            ? new Color(0.16f, 0.11f, 0.09f, 0.42f)
            : new Color(0.06f, 0.11f, 0.18f, 0.46f);
        bgImg.raycastTarget = false;

        // Crisp Chinese UI Text
        GameObject textObj = new GameObject("MemoryText");
        textObj.transform.SetParent(root.transform, false);
        RectTransform textRt = textObj.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(36f, 18f);
        textRt.offsetMax = new Vector2(-36f, -18f);

        Text uiText = textObj.AddComponent<Text>();
        uiText.font = GetChineseFont();
        uiText.fontSize = 30;
        uiText.alignment = TextAnchor.MiddleCenter;
        uiText.horizontalOverflow = HorizontalWrapMode.Wrap;
        uiText.verticalOverflow = VerticalWrapMode.Overflow;
        uiText.lineSpacing = 1.15f;
        uiText.supportRichText = true;
        uiText.raycastTarget = false;
        uiText.text = content;

        Shadow shadow = textObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.78f);
        shadow.effectDistance = new Vector2(1.8f, -1.8f);

        return root;
    }

    private IEnumerator FloatAndFadeRoutine(GameObject textObj, string content, bool is2D)
    {
        Text uiText = textObj.GetComponentInChildren<Text>();
        CanvasGroup cg = textObj.GetComponent<CanvasGroup>();
        if (cg == null)
        {
            cg = textObj.AddComponent<CanvasGroup>();
        }

        if (uiText != null)
        {
            uiText.text = content;
            // 3D Reality: cool moonlight ice-blue; 2D Past: warm honey-amber gold
            uiText.color = is2D
                ? new Color(1.0f, 0.93f, 0.72f, 1f)
                : new Color(0.88f, 0.97f, 1.0f, 1f);
        }

        Vector3 startPos = textObj.transform.position;
        float elapsed = 0f;

        while (elapsed < floatDuration && textObj != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / floatDuration);

            // Soft incense-like upward drift
            float easeOut = 1f - Mathf.Pow(1f - t, 2.0f);
            textObj.transform.position = startPos + Vector3.up * (floatDistance * easeOut);

            Camera cam = GetActiveCamera();
            if (cam != null)
            {
                textObj.transform.rotation = cam.transform.rotation;
            }

            if (t < 0.16f)
            {
                cg.alpha = t / 0.16f;
            }
            else if (t > 0.74f)
            {
                cg.alpha = (1f - t) / 0.26f;
            }
            else
            {
                cg.alpha = 1f;
            }

            yield return null;
        }

        if (textObj != null)
        {
            Destroy(textObj);
        }
    }

    private static Font GetChineseFont()
    {
        if (s_chineseFont == null)
        {
            s_chineseFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "DengXian", "SimHei", "PingFang SC", "Arial" },
                32);
        }
        return s_chineseFont;
    }

    private static Transform GetActivePlayerTransform(bool is2D)
    {
        if (is2D)
        {
            if (s_player2D == null)
            {
                s_player2D = FindFirstObjectByType<PlayerController2D>();
            }
            return s_player2D != null && s_player2D.gameObject.activeInHierarchy ? s_player2D.transform : null;
        }
        else
        {
            if (s_player3D == null)
            {
                s_player3D = FindFirstObjectByType<PlayerController3D>();
            }
            return s_player3D != null && s_player3D.gameObject.activeInHierarchy ? s_player3D.transform : null;
        }
    }

    private static Camera GetActiveCamera()
    {
        if (Camera.main != null && Camera.main.isActiveAndEnabled)
        {
            return Camera.main;
        }
        foreach (Camera c in Camera.allCameras)
        {
            if (c != null && c.isActiveAndEnabled)
            {
                return c;
            }
        }
        return null;
    }
}
