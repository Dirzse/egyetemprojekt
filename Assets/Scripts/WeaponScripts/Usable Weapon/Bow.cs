using UnityEngine;

[DefaultExecutionOrder(210)]   // the arrow on the string follows the hands after AimPose and WeaponGrip
public class Bow : Weapon
{
    [Header("Referenciák")]
    [SerializeField] Transform muzzle;          // üres GameObject az íj "csöve" (Z tengely = lövés iránya)
    [SerializeField] Arrow arrowPrefab;         // Rigidbody + Collider + Arrow script
    [SerializeField] Camera playerCamera;       // csak az opcionális célzáshoz kell

    [Header("Lövés")]
    [SerializeField] float minSpeed = 15f;
    [SerializeField] float maxSpeed = 45f;
    [SerializeField] float maxChargeTime = 1.0f;

    [Header("Weak shots (short draw)")]
    [Tooltip("Speed of an arrow shot with no draw at all, as a part of Min Speed (0.3 = 30%). Weak arrows drop quickly.")]
    [Range(0f, 1f)]
    [SerializeField] float noDrawSpeed = 0.3f;
    [Tooltip("Damage of an arrow shot with no draw at all (0.2 = 20%). A full draw does full damage.")]
    [Range(0f, 1f)]
    [SerializeField] float noDrawDamage = 0.2f;
    [Tooltip("Releasing sooner than this (seconds) does not shoot and keeps the arrow, so clicking fast does nothing.")]
    [SerializeField] float minDrawTime = 0.2f;

    [Header("Opcionális")]
    [Tooltip("Ha be van kapcsolva, a nyíl a crosshair felé száll (a csőből indulva). Ki = pontosan a cső irányába.")]
    [SerializeField] bool aimAtCrosshair = false;
    [SerializeField] LayerMask aimMask = ~0;

    [Header("Arrow on the string")]
    [Tooltip("Shows an arrow on the bow while the string is pulled (a copy of the Arrow Prefab, without physics).")]
    [SerializeField] bool showNockedArrow = true;
    [Tooltip("Third person: moves the nocked arrow up (+) or down (-) from the string hand, in meters.")]
    [SerializeField] float nockedArrowHeight = -0.2f;
    [Tooltip("First person: how far the arrow is pulled back at full draw (meters).")]
    [SerializeField] float pullBack = 0.25f;

    [Header("Animation")]
    [Tooltip("The character's Animator (Survival_Character). Optional: if empty, no animation is played.")]
    [SerializeField] Animator animator;

    // Falls back to the player's model Animator (also after the character swap)
    Animator Anim => animator && animator.isActiveAndEnabled ? animator : CharacterAnimator;

    static readonly int BowDrawHash = Animator.StringToHash("BowDraw");
    static readonly int BowFireHash = Animator.StringToHash("BowFire");

    float chargeStart = -1f;

    GameObject nockedArrow;
    float nockZ, tipZ;   // the arrow model's back and front end along its Z axis
    WeaponGrip grip;

    public override bool TryGetAmmoType(out AmmoType type) { type = AmmoType.Arrow; return true; }

    public override int AnimationType => 1;

    // For the crosshair: is the string being pulled, and how far (0-1)
    public bool IsDrawing => chargeStart >= 0f;
    public float Charge => IsDrawing ? Mathf.Clamp01((Time.time - chargeStart) / maxChargeTime) : 0f;

    public override void HandleInput()
    {
        // Csak akkor kezd tölteni, ha van nyíl
        if (Input.GetMouseButtonDown(0) && CanUse && HasAmmo(AmmoType.Arrow))
        {
            chargeStart = Time.time;
            if (Anim) Anim.SetBool(BowDrawHash, true);
        }

        // Let go too early: no shot, the arrow stays
        if (Input.GetMouseButtonUp(0) && chargeStart >= 0f && Time.time - chargeStart < minDrawTime)
        {
            if (Anim) Anim.SetBool(BowDrawHash, false);
            chargeStart = -1f;
            return;
        }

        if (Input.GetMouseButtonUp(0) && chargeStart >= 0f)
        {
            float charge = Mathf.Clamp01((Time.time - chargeStart) / maxChargeTime);
            if (Anim)
            {
                Anim.SetBool(BowDrawHash, false);
                Anim.SetTrigger(BowFireHash);
            }
            if (ConsumeAmmo(AmmoType.Arrow) > 0) Fire(charge);
            chargeStart = -1f;
            nextUseTime = Time.time + cooldown;
        }

        // Right click (aiming) also raises the bow: the character holds it drawn, ready to shoot
        if (Anim) Anim.SetBool(BowDrawHash, IsAiming || IsDrawing);
    }

    void Fire(float charge)
    {
        Vector3 dir = muzzle.forward;   // alapból mindig a cső irányába
        // The arrow leaves from where it is seen on the string (third person: in the hands)
        Vector3 start = nockedArrow != null && nockedArrow.activeSelf ? nockedArrow.transform.position : muzzle.position;

        Camera view = playerCamera != null ? playerCamera : PlayerCamera;   // a spawned prefab has no camera reference
        if (view != null)
        {
            // In third person always towards the crosshair: the bow is not where the camera looks from
            if (aimAtCrosshair || AimUtil.IsThirdPerson(view))
            {
                Vector3 target = AimUtil.AimPoint(view, transform.root, aimMask, 200f);
                dir = (target - start).normalized;
            }
            else
            {
                // The bow only turns left / right with the body, the camera also looks up / down
                dir = view.transform.forward;
            }
        }

        Arrow arrow = Instantiate(arrowPrefab, start, Quaternion.LookRotation(dir));
        // ThrowPowerMultiplier = how strong the character's bow string is
        // A short draw is slow (drops quickly) and weak, a full draw is fast and does full damage
        float speed = Mathf.Lerp(minSpeed * noDrawSpeed, maxSpeed, charge);
        arrow.Launch(dir * speed * ThrowPowerMultiplier, DamageMultiplier * Mathf.Lerp(noDrawDamage, 1f, charge), transform.root);
    }

    public override bool WantsAimPose => IsAiming || IsDrawing;

    void LateUpdate()
    {
        bool show = showNockedArrow && IsDrawing && arrowPrefab != null && HasAmmo(AmmoType.Arrow);
        if (!show)
        {
            if (nockedArrow) nockedArrow.SetActive(false);
            return;
        }
        if (nockedArrow == null) CreateNockedArrow();
        nockedArrow.SetActive(true);
        Transform arrowTransform = nockedArrow.transform;

        if (grip == null) grip = GetComponent<WeaponGrip>();
        Animator anim = Anim;
        if (grip != null && grip.InHand && anim != null && anim.isHuman)
        {
            // Third person: from the string hand's fingers over the bow hand's knuckles
            bool bowInLeft = grip.Hand == HumanBodyBones.LeftHand;
            Transform stringHand = Bone(anim, bowInLeft ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal,
                                             bowInLeft ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform bowHand = Bone(anim, bowInLeft ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal, grip.Hand);
            if (stringHand == null || bowHand == null) return;

            Vector3 dir = bowHand.position - stringHand.position;
            if (dir.sqrMagnitude < 0.0001f) return;
            arrowTransform.rotation = Quaternion.LookRotation(dir, transform.root.up);
            arrowTransform.position = stringHand.position - arrowTransform.TransformVector(0f, 0f, nockZ)
                                      + transform.root.up * nockedArrowHeight;
        }
        else
        {
            // First person: lies along the muzzle, pulled back while charging
            arrowTransform.rotation = muzzle.rotation;
            Vector3 tip = muzzle.position - muzzle.forward * pullBack * Charge;
            arrowTransform.position = tip - arrowTransform.TransformVector(0f, 0f, tipZ);
        }
    }

    static Transform Bone(Animator anim, HumanBodyBones bone, HumanBodyBones fallback)
    {
        Transform t = anim.GetBoneTransform(bone);
        return t != null ? t : anim.GetBoneTransform(fallback);
    }

    // A copy of the arrow prefab that is only a model
    void CreateNockedArrow()
    {
        nockedArrow = Instantiate(arrowPrefab.gameObject);
        nockedArrow.name = "Nocked Arrow";
        foreach (MonoBehaviour behaviour in nockedArrow.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (Collider c in nockedArrow.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (Rigidbody body in nockedArrow.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;

        // Length of the model along its Z axis (the flight direction), in the arrow's own space
        Transform root = nockedArrow.transform;
        nockZ = 0f;
        tipZ = 0f;
        bool found = false;
        foreach (MeshFilter filter in nockedArrow.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                float z = root.InverseTransformPoint(filter.transform.TransformPoint(corner)).z;
                if (!found) { nockZ = z; tipZ = z; found = true; }
                nockZ = Mathf.Min(nockZ, z);
                tipZ = Mathf.Max(tipZ, z);
            }
        }
        nockedArrow.SetActive(false);
    }

    void OnDisable()
    {
        if (nockedArrow) nockedArrow.SetActive(false);
    }

    void OnDestroy()
    {
        if (nockedArrow) Destroy(nockedArrow);
    }

    public override void OnUnequip()
    {
        chargeStart = -1f;
        if (Anim)
        {
            // Cancel a draw in progress when switching weapons
            Anim.SetBool(BowDrawHash, false);
            Anim.ResetTrigger(BowFireHash);
        }
        base.OnUnequip();
    }
}