using UnityEngine;

namespace Timeworn.Art.Act2D
{
    /// <summary>
    /// Non-invasive companion component attached to Camera2D (does not touch Camera2D.cs).
    /// Smoothly shifts Camera2D's background sky tint across the 4 Acts in 2DWorld
    /// and displays a brief, refined chapter title banner when crossing into a new Act in 2D.
    /// </summary>
    [ExecuteAlways]
    public sealed class Camera2DActTheme : MonoBehaviour
    {
        [Header("Act X Boundaries (Matches 3D World & RoomPartitions)")]
        public float act2StartX = 228f;
        public float act3StartX = 540f;
        public float act4StartX = 660.5f;
        [Tooltip("Half-width in meters over which the 2D sky color smoothly crossfades at Act borders.")]
        public float blendHalfWidth = 10f;

        [Header("Per-Act 2D Past Sky Colors")]
        public Color act1Sky = new Color(0.92f, 0.85f, 0.78f, 1f); // 晨曦蜜桃柔雾 (Warm Apricot-Mist)
        public Color act2Sky = new Color(0.72f, 0.86f, 0.84f, 1f); // 青瓷薄荷工坊 (Celadon-Mint Mist)
        public Color act3Sky = new Color(0.75f, 0.65f, 0.81f, 1f); // 暮光薰衣草秘境 (Twilight Lavender)
        public Color act4Sky = new Color(0.56f, 0.67f, 0.86f, 1f); // 星穹流金圣殿 (Celestial Starlight)

        [Header("Chapter Banner (2D Play Mode Only)")]
        public bool showChapterToast = true;
        public float toastDuration = 3.0f;

        private static readonly string[] ActTitles =
        {
            "第一幕 · 迎宾画廊",
            "第二幕 · 精密工坊",
            "第三幕 · 天钟秘档",
            "第四幕 · 云端星坛"
        };

        private static readonly string[] ActSubtitles =
        {
            "ACT I  ·  SUNLIT GALLERY",
            "ACT II  ·  VERDIGRIS WORKSHOP",
            "ACT III  ·  TWILIGHT ARCHIVES",
            "ACT IV  ·  CELESTIAL SANCTUARY"
        };

        private static readonly Color[] ActAccentColors =
        {
            new Color(0.95f, 0.64f, 0.48f, 1f),
            new Color(0.42f, 0.80f, 0.72f, 1f),
            new Color(0.86f, 0.56f, 0.72f, 1f),
            new Color(0.98f, 0.82f, 0.38f, 1f)
        };

        private Camera targetCam;
        private int lastActIndex = -1;
        private float toastTimer;
        private int toastActIndex = -1;
        private GUIStyle titleStyle;
        private GUIStyle subStyle;
        private Texture2D whiteTex;
        private Font uiFont;

        private void OnEnable()
        {
            ResolveCamera();
            ApplySkyImmediate();
        }

        private void OnDisable()
        {
            if (whiteTex != null)
            {
                if (Application.isPlaying) Destroy(whiteTex);
                else DestroyImmediate(whiteTex);
                whiteTex = null;
            }
        }

        private void ResolveCamera()
        {
            targetCam = GetComponent<Camera>();
            if (targetCam == null)
            {
                targetCam = GetComponentInChildren<Camera>();
            }
        }

        private void LateUpdate()
        {
            if (targetCam == null)
            {
                ResolveCamera();
                if (targetCam == null) return;
            }

            float x = targetCam.transform.position.x;
            Color desired = EvaluateSkyColor(x);

            if (Application.isPlaying)
            {
                targetCam.backgroundColor = Color.Lerp(targetCam.backgroundColor, desired, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));
            }
            else
            {
                targetCam.backgroundColor = desired;
            }

            if (!Application.isPlaying || !showChapterToast) return;

            int act = GetActIndex(x);
            bool is2DVisible = targetCam.enabled && targetCam.gameObject.activeInHierarchy;

            if (lastActIndex < 0)
            {
                lastActIndex = act;
            }
            else if (act != lastActIndex)
            {
                lastActIndex = act;
                if (is2DVisible)
                {
                    toastActIndex = act;
                    toastTimer = toastDuration;
                }
            }

            if (toastTimer > 0f)
            {
                toastTimer = Mathf.Max(0f, toastTimer - Time.unscaledDeltaTime);
            }
        }

        private void ApplySkyImmediate()
        {
            if (targetCam == null) return;
            targetCam.backgroundColor = EvaluateSkyColor(targetCam.transform.position.x);
        }

        public int GetActIndex(float x)
        {
            if (x < act2StartX) return 0;
            if (x < act3StartX) return 1;
            if (x < act4StartX) return 2;
            return 3;
        }

        public Color EvaluateSkyColor(float x)
        {
            float w = Mathf.Max(0.5f, blendHalfWidth);

            // Smoothstep transitions across Act 1 -> 2 -> 3 -> 4
            float t12 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(act2StartX - w, act2StartX + w, x));
            float t23 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(act3StartX - w, act3StartX + w, x));
            float t34 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(act4StartX - w, act4StartX + w, x));

            Color c = Color.Lerp(act1Sky, act2Sky, t12);
            c = Color.Lerp(c, act3Sky, t23);
            c = Color.Lerp(c, act4Sky, t34);
            c.a = 1f;
            return c;
        }

        private void OnGUI()
        {
            if (!Application.isPlaying || !showChapterToast || toastTimer <= 0f || toastActIndex < 0) return;
            if (targetCam == null || !targetCam.enabled || !targetCam.gameObject.activeInHierarchy) return;

            EnsureGuiResources();

            float elapsed = toastDuration - toastTimer;
            float alpha;
            if (elapsed < 0.45f)
                alpha = Mathf.SmoothStep(0f, 1f, elapsed / 0.45f);
            else if (toastTimer < 0.75f)
                alpha = Mathf.SmoothStep(0f, 1f, toastTimer / 0.75f);
            else
                alpha = 1f;

            float w = 360f;
            float h = 68f;
            float x = (Screen.width - w) * 0.5f;
            float y = 26f;

            Color prev = GUI.color;

            // Soft translucent dark parchment pill
            GUI.color = new Color(0.10f, 0.11f, 0.15f, 0.56f * alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);

            // Top & bottom Act accent hairlines
            Color accent = ActAccentColors[toastActIndex];
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.92f * alpha);
            GUI.DrawTexture(new Rect(x + 28f, y + 2f, w - 56f, 2f), whiteTex);
            GUI.DrawTexture(new Rect(x + 56f, y + h - 4f, w - 112f, 1.5f), whiteTex);

            // Title & subtitle
            titleStyle.normal.textColor = new Color(1f, 0.98f, 0.94f, alpha);
            subStyle.normal.textColor = new Color(accent.r, accent.g, accent.b, 0.95f * alpha);

            GUI.color = Color.white;
            GUI.Label(new Rect(x, y + 9f, w, 34f), ActTitles[toastActIndex], titleStyle);
            GUI.Label(new Rect(x, y + 41f, w, 20f), ActSubtitles[toastActIndex], subStyle);

            GUI.color = prev;
        }

        private void EnsureGuiResources()
        {
            if (whiteTex == null)
            {
                whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                whiteTex.SetPixel(0, 0, Color.white);
                whiteTex.Apply();
            }

            if (uiFont == null)
            {
                try
                {
                    uiFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 24);
                }
                catch
                {
                    uiFont = null;
                }
            }

            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 23,
                    fontStyle = FontStyle.Bold,
                    font = uiFont
                };
            }

            if (subStyle == null)
            {
                subStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    font = uiFont
                };
            }
        }
    }
}
