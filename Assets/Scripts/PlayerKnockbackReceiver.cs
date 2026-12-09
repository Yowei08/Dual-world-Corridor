using UnityEngine;

[DisallowMultipleComponent]

[DefaultExecutionOrder(-20)]
public sealed class PlayerKnockbackReceiver : MonoBehaviour
{
    [SerializeField] private CharacterController cc;
    private Vector3 impactVelocity;
    private bool planar;
    private int planarSolidMask;

    private void Awake()
    {
        if (!cc) cc = GetComponentInChildren<CharacterController>(true);
        planar = TryGetComponent<PlayerController2D>(out _);
        // 击退阻挡检测也覆盖全层：以前只认 Ground/Wall，撞 Default 层的墙会直接穿过去
        planarSolidMask = Physics2D.AllLayers & ~LayerMask.GetMask("Ignore Raycast");
    }

    public void ApplyKnockback(Vector3 forceVelocity)
    {
        if (planar) forceVelocity.z = 0f;
        impactVelocity = forceVelocity;
        if (TryGetComponent(out Rigidbody body) && !body.isKinematic)
            body.linearVelocity = forceVelocity;
    }

    private void Update()
    {
        if (impactVelocity.sqrMagnitude < 0.0004f || !cc || !cc.enabled) return;
        if (planar)
        {
            // The past world's walls and platforms use Physics2D.
            Vector2 motion = impactVelocity * Time.deltaTime;
            float distance = motion.magnitude;
            if (distance > 0f)
            {
                Bounds bounds = cc.bounds;
                Vector2 size = new Vector2(bounds.size.x, bounds.size.y);
                var hit = Physics2D.CapsuleCast(bounds.center, size, CapsuleDirection2D.Vertical,
                    0f, motion / distance, distance, planarSolidMask);
                if (hit && !hit.collider.isTrigger && Vector2.Dot(motion, hit.normal) < 0f && hit.distance > 0f)
                    impactVelocity *= Mathf.Clamp01((hit.distance - 0.01f) / distance);
            }
        }
        Vector3 before = cc.transform.position;
        cc.Move(impactVelocity * Time.deltaTime);
        if (planar && cc.transform != transform)
        {
            Vector3 displacement = cc.transform.position - before;
            cc.transform.localPosition = Vector3.zero;
            displacement.z = 0f;
            transform.position += displacement;
        }
        impactVelocity = Vector3.Lerp(impactVelocity, Vector3.zero, 5f * Time.deltaTime);
    }

    private void OnDisable() => impactVelocity = Vector3.zero;
}
