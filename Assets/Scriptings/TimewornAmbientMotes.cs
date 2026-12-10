using UnityEngine;

/// <summary>
/// Lightweight camera-following floating dust motes / luminous spores across all 4 Acts.
/// Automatically adapts tint between 2D Past (warm sunlit gold) and 3D Reality Acts 1-4.
/// </summary>
[ExecuteAlways]
public class TimewornAmbientMotes : MonoBehaviour
{
    [Header("Mote Look")]
    public Material moteMaterial;
    [Range(20, 200)] public int maxParticles = 95;
    [Range(4f, 35f)] public float emitRate = 18f;
    public Vector3 volumeSize = new Vector3(26f, 10f, 18f);

    [Header("Per-Act Tints")]
    public Color past2DColor = new Color(1.00f, 0.89f, 0.62f, 0.55f);
    public Color act1Color = new Color(1.00f, 0.91f, 0.72f, 0.62f);
    public Color act2Color = new Color(1.00f, 0.80f, 0.48f, 0.65f);
    public Color act3Color = new Color(0.55f, 0.92f, 0.98f, 0.68f);
    public Color act4Color = new Color(0.76f, 0.94f, 1.00f, 0.70f);

    private ParticleSystem ps;
    private Color currentColor;

    private void OnEnable()
    {
        EnsureParticleSystem();
    }

    private void EnsureParticleSystem()
    {
        ps = GetComponent<ParticleSystem>();
        if (ps == null)
        {
            ps = gameObject.AddComponent<ParticleSystem>();
        }

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.gravityModifier = -0.015f;
        currentColor = act1Color;
        main.startColor = currentColor;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = emitRate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = volumeSize;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.22f),
                new GradientAlphaKey(0.85f, 0.78f),
                new GradientAlphaKey(0f, 1f)
            });
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.28f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.12f;
        noise.damping = true;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (moteMaterial != null)
            {
                renderer.sharedMaterial = moteMaterial;
            }
            else
            {
                Shader sh = Shader.Find("Timeworn/Floating Dust Mote");
                if (sh != null)
                {
                    renderer.sharedMaterial = new Material(sh);
                }
            }
        }

        if (!ps.isPlaying)
        {
            ps.Play();
        }
    }

    private void LateUpdate()
    {
        if (ps == null) EnsureParticleSystem();
        Camera cam = FindActiveCamera();
        if (cam == null) return;

        Vector3 targetPos = cam.orthographic
            ? new Vector3(cam.transform.position.x, cam.transform.position.y, 200f)
            : cam.transform.position + cam.transform.forward * 11f + Vector3.up * 1.5f;

        transform.position = targetPos;

        Color desired = GetTargetColor(targetPos);
        currentColor = Color.Lerp(currentColor, desired, Application.isPlaying ? Time.deltaTime * 2.5f : 1f);
        var main = ps.main;
        main.startColor = currentColor;
    }

    private Color GetTargetColor(Vector3 pos)
    {
        if (pos.z > 100f) return past2DColor;
        if (pos.x < 228f) return act1Color;
        if (pos.x < 540f) return act2Color;
        if (pos.x < 678f) return act3Color;
        return act4Color;
    }

    private static Camera FindActiveCamera()
    {
        if (Camera.main != null && Camera.main.isActiveAndEnabled) return Camera.main;
        Camera[] all = Camera.allCameras;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].isActiveAndEnabled && all[i].cameraType == CameraType.Game)
            {
                return all[i];
            }
        }
        return all.Length > 0 ? all[0] : null;
    }
}
