using UnityEngine;
using UnityEngine.Rendering;

namespace Timeworn.Art.Act2D
{
    /// <summary>
    /// Ensures WorldSpace Chinese chapter plaques on 2D Act Gateways always have a crisp
    /// OS font assigned in both Edit Mode and Play Mode (since OS dynamic fonts are not
    /// serialized into Unity scene files).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TextMesh))]
    public sealed class Act2DPlaqueLabel : MonoBehaviour
    {
        private static Font sharedChineseFont;

        private void OnEnable()
        {
            ApplyFont();
        }

        private void ApplyFont()
        {
            var tm = GetComponent<TextMesh>();
            if (tm == null) return;

            if (sharedChineseFont == null)
            {
                try
                {
                    sharedChineseFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 36);
                }
                catch
                {
                    sharedChineseFont = null;
                }
            }

            if (sharedChineseFont != null)
            {
                tm.font = sharedChineseFont;
                var mr = GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = sharedChineseFont.material;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }
    }
}
