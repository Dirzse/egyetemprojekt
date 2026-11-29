using UnityEngine;

// Knife: LMB = slash (alternating left/right swings, like the sword),
// hold RMB = aim, LMB while aiming = throw (releasing RMB cancels). Both only work while you have knives.
// Thrown knives can be picked back up with PlayerInteract (F).
public class ThrowingKnife : Weapon
{
    [Header("References")]
    [SerializeField] Camera playerCamera;          // aiming (crosshair) and slash direction
    [SerializeField] Transform throwPoint;         // empty object in the hand, the knife starts here
    [SerializeField] ThrownKnife knifePrefab;      // Rigidbody + Collider + ThrownKnife script
    [SerializeField] GameObject knifeInHand;       // the knife model in the hand, hidden when out of knives
    [SerializeField] Animator animator;            // optional: KnifeSlash, SlashSide, KnifeAim, Throw

    // Falls back to the player's model Animator (also after the character swap)
    Animator Anim => animator && animator.isActiveAndEnabled ? animator : CharacterAnimator;
    [Tooltip("Optional: knives on the body (thigh strap). The one in the hand is not counted in it.")]
    [SerializeField] KnifeHolster holster;

    [Header("Knives (overwritten by the selected character through PlayerStats)")]
    [SerializeField] int knifeCount = 3;
    [SerializeField] int maxKnives = 5;

    [Header("Slash - LMB (cooldown = time between slashes)")]
    [SerializeField] float slashDamage = 15f;
    [SerializeField] float slashRange = 1.6f;
    [SerializeField] float slashRadius = 0.4f;
    [Tooltip("Hit moment inside the slash animation.")]
    [SerializeField] float slashHitDelay = 0.12f;
    [SerializeField] LayerMask hitMask = ~0;

    [Header("Throw - hold RMB to aim, LMB to throw")]
    [SerializeField] float throwSpeed = 25f;
    [SerializeField] float throwDamage = 40f;
    [Tooltip("Turns the flying knife (degrees), e.g. 0, 90, 0 or 0, 0, 90 if it flies sideways or handle first.")]
    [SerializeField] Vector3 thrownRotation;
    [Tooltip("Time from the start of the throw animation to the moment the knife leaves the hand.")]
    [SerializeField] float releaseDelay = 0.25f;
    [SerializeField] float throwCooldown = 0.6f;
    [SerializeField] LayerMask aimMask = ~0;

    [Header("Throw distance - mouse wheel while aiming")]
    [Tooltip("Speed of the shortest throw (the knife drops close to the player).")]
    [SerializeField] float minThrowSpeed = 6f;
    [Tooltip("How much one wheel step changes the throw (0-1 of the whole range).")]
    [SerializeField] float scrollStep = 0.1f;
    [Tooltip("Shows the flight arc while aiming.")]
    [SerializeField] bool showTrajectory = true;
    [Tooltip("Optional. Empty = a line is made automatically, looking like the grenade's arc.")]
    [SerializeField] LineRenderer trajectory;

    [Header("Aim zoom (optional, 0 = off)")]
    [SerializeField] float throwZoomFov = 0f;
    [SerializeField] float zoomSpeed = 10f;

    static readonly int KnifeSlashHash = Animator.StringToHash("KnifeSlash");
    static readonly int SlashSideHash = Animator.StringToHash("SlashSide");
    static readonly int KnifeAimHash = Animator.StringToHash("KnifeAim");
    static readonly int ThrowHash = Animator.StringToHash("Throw");

    bool isAiming;
    int slashSide;          // 0 = right to left, 1 = left to right
    float defaultFov;
    float power = 1f;       // 0 = shortest, 1 = longest throw

    public int KnifeCount => Knives;
    public bool IsAimingThrow => isAiming;   // for the crosshair

    // With an AmmoInventory on the player the knives come from it (HUD, ammo boxes), otherwise from knifeCount
    int Knives => Inventory != null ? Inventory.Get(AmmoType.Knife) : knifeCount;

    public override bool TryGetAmmoType(out AmmoType type) { type = AmmoType.Knife; return true; }

    public override int AnimationType => 3;

    public override bool UsesScrollWhileAiming => true;
    public override bool WantsAimPose => isAiming;

    // "Keep last knife" (settings / WeaponHolder): the last knife stays in the hand, it can still slash
    bool CanThrow => Knives > 1 || !KeepsLastKnife;

    bool KeepsLastKnife
    {
        get
        {
            WeaponHolder holder = GetComponentInParent<WeaponHolder>();
            return holder != null && holder.KeepLastKnife;
        }
    }

    void Awake()
    {
        if (playerCamera) defaultFov = playerCamera.fieldOfView;
    }

    public override void HandleInput()
    {
        UpdateZoom();
        UpdateHandVisual();   // ammo boxes can add knives at any time

        if (Knives <= 0)
        {
            StopAiming();
            return;
        }

        // Aiming: holding RMB starts it (also if it was held during the draw)
        if (!isAiming && Input.GetMouseButton(1) && CanUse && CanThrow) StartAiming();

        if (isAiming)
        {
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f) power = Mathf.Clamp01(power + Mathf.Sign(scroll) * scrollStep);
            if (Input.GetMouseButtonDown(0)) Throw();
            else if (!Input.GetMouseButton(1)) StopAiming();   // released without throwing: cancel
            return;   // no slashing while aiming
        }

        if (Input.GetMouseButtonDown(0) && CanUse) Slash();
    }

    // ---------- Slash ----------

    void Slash()
    {
        nextUseTime = Time.time + cooldown;
        if (Anim)
        {
            Anim.SetInteger(SlashSideHash, slashSide);
            Anim.SetTrigger(KnifeSlashHash);
        }
        slashSide = 1 - slashSide;   // next swing goes the other way
        Invoke(nameof(DoSlashHit), slashHitDelay);
    }

    void DoSlashHit()
    {
        // Same as the sword: SphereCast forward from the camera
        // (from the eyes forward, so it also reaches in third person)
        Vector3 origin = AimUtil.Origin(playerCamera);
        Vector3 direction = AimUtil.MeleeDirection(playerCamera);
        if (DamageUtil.SphereCastIgnoring(origin, slashRadius, direction, slashRange, hitMask, transform.root, out RaycastHit hit))
        {
            DamageUtil.Apply(hit.collider, slashDamage * DamageMultiplier);
        }
    }

    // ---------- Aim + throw ----------

    void StartAiming()
    {
        isAiming = true;
        if (Anim) Anim.SetBool(KnifeAimHash, true);
    }

    void StopAiming()
    {
        if (!isAiming) return;
        isAiming = false;
        if (Anim) Anim.SetBool(KnifeAimHash, false);
    }

    void Throw()
    {
        StopAiming();
        nextUseTime = Time.time + Mathf.Max(throwCooldown, releaseDelay);
        if (Anim) Anim.SetTrigger(ThrowHash);
        Invoke(nameof(Release), releaseDelay);
    }

    void Release()
    {
        if (Knives <= 0 || !CanThrow) return;
        if (knifePrefab == null || throwPoint == null || playerCamera == null)
        {
            // Nothing would fly, so do not use up a knife either
            Debug.LogError("ThrowingKnife: set Knife Prefab, Throw Point and Player Camera in the Inspector.", this);
            return;
        }
        if (Inventory != null) ConsumeAmmo(AmmoType.Knife);
        else knifeCount--;

        Vector3 velocity = ThrowVelocity();
        ThrownKnife knife = Instantiate(knifePrefab, throwPoint.position, Quaternion.LookRotation(velocity) * Quaternion.Euler(thrownRotation));
        knife.Launch(velocity, throwDamage * DamageMultiplier, transform.root);

        UpdateHandVisual();
    }

    Vector3 ThrowVelocity()
    {
        // Aim at what is under the crosshair, but start from the hand
        // (the player's own colliders are skipped: in third person the ray starts behind them)
        Vector3 target = AimUtil.AimPoint(playerCamera, transform.root, aimMask, 100f);
        Vector3 dir = (target - throwPoint.position).normalized;
        return dir * Mathf.Lerp(minThrowSpeed, throwSpeed, power) * ThrowPowerMultiplier;
    }

    void LateUpdate()
    {
        bool show = showTrajectory && isAiming && throwPoint != null && playerCamera != null;
        if (show && trajectory == null) trajectory = CreateTrajectoryLine();
        if (trajectory == null) return;

        trajectory.enabled = show;
        if (show) TrajectoryLine.Draw(trajectory, throwPoint.position, ThrowVelocity(), aimMask, transform.root);
    }

    // Copies the look of the grenade's arc (any LineRenderer under the WeaponHolder)
    LineRenderer CreateTrajectoryLine()
    {
        GameObject go = new GameObject("Knife Trajectory");
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;

        WeaponHolder holder = GetComponentInParent<WeaponHolder>();
        LineRenderer template = null;
        if (holder != null)
            foreach (LineRenderer found in holder.GetComponentsInChildren<LineRenderer>(true))
                if (found != line) { template = found; break; }

        if (template != null)
        {
            line.sharedMaterial = template.sharedMaterial;
            line.widthCurve = template.widthCurve;
            line.widthMultiplier = template.widthMultiplier;
            line.colorGradient = template.colorGradient;
            line.numCapVertices = template.numCapVertices;
            line.shadowCastingMode = template.shadowCastingMode;
        }
        else
        {
            line.widthMultiplier = 0.03f;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) line.sharedMaterial = new Material(shader);
        }
        line.enabled = false;
        return line;
    }

    void UpdateZoom()
    {
        if (playerCamera == null || throwZoomFov <= 0f) return;
        float target = isAiming ? throwZoomFov : defaultFov;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, target, zoomSpeed * Time.deltaTime);
    }

    // ---------- Knife count ----------

    // Returns false if the player already carries the maximum
    public bool AddKnives(int amount)
    {
        bool added;
        if (Inventory != null)
        {
            added = Inventory.Add(AmmoType.Knife, amount) > 0;
        }
        else
        {
            added = knifeCount < maxKnives;
            knifeCount = Mathf.Min(knifeCount + amount, maxKnives);
        }
        UpdateHandVisual();
        return added;
    }

    // Called by PlayerStats with the selected character's values
    public void SetKnives(int count, int max)
    {
        maxKnives = Mathf.Max(0, max);
        knifeCount = Mathf.Clamp(count, 0, maxKnives);

        // Starting knives of the character go into the AmmoInventory (its own max stays)
        if (Inventory != null)
        {
            Inventory.Consume(AmmoType.Knife, Inventory.Get(AmmoType.Knife));
            Inventory.Add(AmmoType.Knife, knifeCount);
        }
        UpdateHandVisual();
    }

    void UpdateHandVisual()
    {
        bool inHand = gameObject.activeSelf && Knives > 0;   // active = equipped
        if (knifeInHand) knifeInHand.SetActive(inHand);
        // The strap shows the rest: every knife, minus the one in the hand
        if (holster) holster.Show(inHand ? Knives - 1 : Knives);
    }

    // ---------- Equip ----------

    public override void OnEquip()
    {
        base.OnEquip();
        UpdateHandVisual();
    }

    public override void OnUnequip()
    {
        // Switching away cancels a slash or a throw that has not happened yet (no knife is lost)
        CancelInvoke();
        StopAiming();
        if (trajectory) trajectory.enabled = false;
        if (playerCamera && throwZoomFov > 0f) playerCamera.fieldOfView = defaultFov;
        if (Anim)
        {
            Anim.ResetTrigger(KnifeSlashHash);
            Anim.ResetTrigger(ThrowHash);
        }
        base.OnUnequip();
        UpdateHandVisual();   // the knife from the hand goes back to the strap
    }
}