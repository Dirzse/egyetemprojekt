using UnityEngine;

// Third person: while aiming (bow drawn, right mouse button with a weapon) the upper body bends up / down to where
// the camera looks, so the bow and the arrow point at the crosshair. Added to the WeaponHolder automatically.
[DefaultExecutionOrder(150)]   // after the Animator and the camera, before WeaponGrip and the bow's arrow
public class AimPose : MonoBehaviour
{
    [Tooltip("How much of the camera's up / down angle the upper body follows (1 = all of it).")]
    [Range(0f, 1f)]
    [SerializeField] float amount = 1f;
    [SerializeField] float maxAngle = 70f;
    [Tooltip("How fast the bend comes and goes (per second).")]
    [SerializeField] float blendSpeed = 6f;

    [Header("Bow")]
    [Tooltip("Bow draw clips often turn the body sideways (e.g. Mixamo): the model is turned so the arrow points where the camera looks.")]
    [SerializeField] bool alignBowToView = true;
    [Tooltip("How fast the body turns to line the arrow up (degrees per second).")]
    [SerializeField] float alignSpeed = 540f;

    static readonly HumanBodyBones[] spineBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
    static readonly float[] spineShare = { 0.3f, 0.3f, 0.4f };

    WeaponHolder holder;
    Transform player;
    Camera view;
    float weight;
    Transform yawModel;
    Quaternion yawBase;
    float yaw;

    void Awake()
    {
        holder = GetComponent<WeaponHolder>();
        PlayerMovement movement = GetComponentInParent<PlayerMovement>();
        player = movement != null ? movement.transform : transform.root;
    }

    void LateUpdate()
    {
        if (holder == null) return;
        if (view == null) view = player.GetComponentInChildren<Camera>();

        Weapon weapon = holder.Current;
        bool active = view != null && weapon != null && weapon.WantsAimPose && AimUtil.IsThirdPerson(view);
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, blendSpeed * Time.deltaTime);

        Animator animator = holder.CharacterAnimator;
        AlignBow(animator, active ? weapon : null);
        if (weight <= 0f) return;

        if (animator == null || !animator.isHuman) return;

        // Up / down angle of the view compared to the player's forward (positive = looking down)
        Vector3 forward = view.transform.forward;
        Vector3 flat = Vector3.ProjectOnPlane(forward, player.up);
        if (flat.sqrMagnitude < 0.0001f) return;
        float pitch = Mathf.Clamp(Vector3.SignedAngle(flat, forward, player.right), -maxAngle, maxAngle) * amount * weight;

        float total = 0f;
        for (int i = 0; i < spineBones.Length; i++)
            if (animator.GetBoneTransform(spineBones[i]) != null) total += spineShare[i];
        if (total <= 0f) return;

        // Each bone turns its share around the player's right axis (the shares add up to the whole angle)
        for (int i = 0; i < spineBones.Length; i++)
        {
            Transform bone = animator.GetBoneTransform(spineBones[i]);
            if (bone == null) continue;
            bone.rotation = Quaternion.AngleAxis(pitch * spineShare[i] / total, player.right) * bone.rotation;
        }
    }

    // Turns the character model around the up axis until the arrow (string hand -> bow hand) points where the camera looks
    void AlignBow(Animator animator, Weapon weapon)
    {
        Transform model = animator != null ? animator.transform : null;
        if (model != yawModel)
        {
            if (yawModel != null) yawModel.localRotation = yawBase;
            yawModel = model;
            yaw = 0f;
            if (model != null) yawBase = model.localRotation;
        }
        if (model == null) return;

        float target = 0f;
        Bow bow = weapon as Bow;
        if (alignBowToView && bow != null && animator.isHuman && view != null)
        {
            model.localRotation = yawBase;   // measure the pose the animation made, without the turn of the last frame
            WeaponGrip grip = bow.GetComponent<WeaponGrip>();
            bool bowInLeft = grip == null || grip.Hand == HumanBodyBones.LeftHand;
            Transform bowHand = animator.GetBoneTransform(bowInLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform stringHand = animator.GetBoneTransform(bowInLeft ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            target = yaw;
            if (bowHand != null && stringHand != null)
            {
                Vector3 arrow = Vector3.ProjectOnPlane(bowHand.position - stringHand.position, player.up);
                Vector3 look = Vector3.ProjectOnPlane(view.transform.forward, player.up);
                // Only once the bow is raised (hands apart), otherwise the direction means nothing
                if (arrow.sqrMagnitude > 0.01f && look.sqrMagnitude > 0.0001f)
                    target = Vector3.SignedAngle(arrow, look, player.up);
            }
        }

        yaw = Mathf.MoveTowardsAngle(yaw, target, alignSpeed * Time.deltaTime);
        Vector3 localUp = model.parent != null ? model.parent.InverseTransformDirection(player.up) : Vector3.up;
        model.localRotation = Quaternion.AngleAxis(yaw, localUp) * yawBase;
    }
}