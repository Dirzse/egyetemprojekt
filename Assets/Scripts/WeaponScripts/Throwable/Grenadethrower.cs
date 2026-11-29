using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class GrenadeThrower : Weapon
{
    [SerializeField] Transform throwPoint;
    [SerializeField] Grenade grenadePrefab;
    [SerializeField] float throwSpeed = 15f;
    [SerializeField] float upwardAngle = 8f;

    [Header("Throw distance - mouse wheel while aiming (right mouse button)")]
    [Tooltip("Speed of the shortest throw (lands next to the player).")]
    [SerializeField] float minThrowSpeed = 3f;
    [Tooltip("How much one wheel step changes the throw (0-1 of the whole range).")]
    [SerializeField] float scrollStep = 0.1f;
    [Tooltip("The throw also goes up / down with the camera: looking down throws closer.")]
    [SerializeField] bool followCameraPitch = true;

    [Header("Ív")]
    [SerializeField] int maxPoints = 60;
    [SerializeField] float timeStep = 0.05f;
    [SerializeField] LayerMask hitMask = ~0;

    LineRenderer line;
    float power = 1f;   // 0 = shortest, 1 = longest throw

    public override bool UsesScrollWhileAiming => true;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.enabled = false;
    }

    protected override void OnAimChanged(bool aiming) => line.enabled = aiming;

    Vector3 ThrowVelocity()
    {
        Vector3 forward = throwPoint.forward;
        Vector3 right = throwPoint.right;
        Camera view = PlayerCamera;
        if (followCameraPitch && view != null)
        {
            forward = view.transform.forward;
            right = view.transform.right;
        }
        Vector3 dir = Quaternion.AngleAxis(-upwardAngle, right) * forward;
        return dir * Mathf.Lerp(minThrowSpeed, throwSpeed, power);
    }

    public override bool TryGetAmmoType(out AmmoType type) { type = AmmoType.Grenade; return true; }

    public override void HandleInput()
    {
        if (IsAiming)
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) power = Mathf.Clamp01(power + Mathf.Sign(scroll) * scrollStep);
        }

        if (Input.GetMouseButtonDown(0) && CanUse && HasAmmo(AmmoType.Grenade))
        {
            if (ConsumeAmmo(AmmoType.Grenade) <= 0) return;
            nextUseTime = Time.time + cooldown;

            Grenade g = Instantiate(grenadePrefab, throwPoint.position, Quaternion.identity);
            g.Launch(ThrowVelocity(), transform.root);
        }
    }

    void LateUpdate()
    {
        if (!IsAiming) return;

        bool hasGrenade = HasAmmo(AmmoType.Grenade);
        line.enabled = hasGrenade;
        if (hasGrenade) DrawTrajectory();
    }

    void DrawTrajectory()
    {
        TrajectoryLine.Draw(line, throwPoint.position, ThrowVelocity(), hitMask, transform.root, maxPoints, timeStep);
    }
}