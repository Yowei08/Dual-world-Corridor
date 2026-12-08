using UnityEngine;

/// <summary>Moves a workshop platform across the 3D route and carries a standing player with it.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class WorkshopMovingPlatform : MonoBehaviour
{
    [SerializeField, Min(0f)] private float amplitude = 2.6f;
    [SerializeField, Min(0.1f)] private float period = 5.5f;
    [SerializeField] private bool startTowardsLeft;
    [SerializeField] private PlayerController3D player;
    private CharacterController rider;

    private Rigidbody body;
    private BoxCollider surface;
    private Vector3 origin;
    private float timeInCycle;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        surface = GetComponent<BoxCollider>();
        origin = body.position;
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void FixedUpdate()
    {
        float duration = Mathf.Max(0.1f, period);
        timeInCycle = Mathf.Repeat(timeInCycle + Time.fixedDeltaTime, duration);
        float offset = amplitude * Mathf.Sin(2f * Mathf.PI * timeInCycle / duration);
        Vector3 next = origin + Vector3.forward * (startTowardsLeft ? -offset : offset);
        Vector3 delta = next - body.position;
        bool carry = IsStandingOnSurface();
        body.MovePosition(next);
        if (carry)
            rider.Move(delta);
    }

    private bool IsStandingOnSurface()
    {
        if (!rider && player && player.isActiveAndEnabled)
            rider = player.GetComponent<CharacterController>();
        if (!rider || !rider.enabled || !rider.gameObject.activeInHierarchy || rider.velocity.y > 0.1f)
            return false;

        Bounds platform = surface.bounds;
        Bounds playerBounds = rider.bounds;
        float clearance = playerBounds.min.y - platform.max.y;
        if (clearance < -rider.skinWidth || clearance > 0.08f)
            return false;

        Vector3 foot = new Vector3(playerBounds.center.x, platform.max.y, playerBounds.center.z);
        float margin = Mathf.Min(playerBounds.extents.x, playerBounds.extents.z) * 0.5f;
        return platform.SqrDistance(foot) <= margin * margin;
    }
}
