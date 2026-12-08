using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class RotatingSweeperHazard : MonoBehaviour
{
    public float rotateSpeed = 95f;
    public float knockbackForce = 13.5f;
    public float knockupForce = 5.8f;
    [Min(0f)] public float hitCooldown = 0.7f;

    // Each paper arm is a unit-length horizontal bar. Its visible mesh and trigger share a transform.
    [SerializeField] private Transform[] projectedArms;
    [SerializeField] private float armLength;
    [SerializeField] private float initialAngle;
    private float angle;
    private readonly Dictionary<PlayerKnockbackReceiver, float> nextHit = new();

    private bool IsPaper => projectedArms != null && projectedArms.Length > 0;

    private void Awake()
    {
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        angle = initialAngle;
        if (IsPaper) ProjectArms();
    }

    private void Update()
    {
        if (!IsPaper)
        {
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.Self);
            return;
        }
        angle = Mathf.Repeat(angle + rotateSpeed * Time.deltaTime, 360f);
        ProjectArms();
    }

    private void ProjectArms()
    {
        for (int i = 0; i < projectedArms.Length; i++)
        {
            float cos = Mathf.Cos((angle + 90f * i) * Mathf.Deg2Rad);
            Transform arm = projectedArms[i];
            Vector3 scale = arm.localScale;
            scale.x = Mathf.Max(0.32f, armLength * Mathf.Abs(cos));
            arm.localScale = scale;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerKnockbackReceiver player = other.GetComponentInParent<PlayerKnockbackReceiver>();
        if (!player || !player.isActiveAndEnabled ||
            !(player.CompareTag("Player") || player.name.Contains("Player"))) return;
        if (nextHit.TryGetValue(player, out float until) && Time.time < until) return;

        Vector3 radial = player.transform.position - transform.position;
        radial.y = 0f;
        if (IsPaper) radial.z = 0f;
        radial = radial.sqrMagnitude > 0.0001f ? radial.normalized : transform.right;
        Vector3 tangent = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(rotateSpeed);
        Vector3 horizontal = (tangent * 0.78f + radial * 0.42f).normalized;
        if (IsPaper) horizontal = radial.x >= 0f ? Vector3.right : Vector3.left;
        player.ApplyKnockback(horizontal * knockbackForce + Vector3.up * knockupForce);
        nextHit[player] = Time.time + hitCooldown;
    }

    private void OnDisable() => nextHit.Clear();
}
