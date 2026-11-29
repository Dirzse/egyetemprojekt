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

    static readonly HumanBodyBones[] spineBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
    static readonly float[] spineShare = { 0.3f, 0.3f, 0.4f };

    WeaponHolder holder;
    Transform player;
    Camera view;
    float weight;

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
        if (weight <= 0f) return;

        Animator animator = holder.CharacterAnimator;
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
}
