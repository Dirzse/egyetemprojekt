using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Fist attacks while no weapon is in the hand. The WeaponHolder adds and calls it automatically.
// Left click = punch. With the punch states below: a random punch every time (the same can come twice),
// a click during a punch plays the next one right after it (one click = one punch).
// Without them: right and left hand in turn while clicking quickly.
// The button is an Input Action like the movement (e.g. Player/Attack); left mouse button if it is not set.
public class UnarmedCombat : MonoBehaviour
{
    [SerializeField] Camera playerCamera;

    [Tooltip("Punch button, e.g. Player/Attack. Empty = left mouse button.")]
    [SerializeField] InputActionReference attackAction;

    [Header("Punch")]
    [SerializeField] float damage = 20f;
    [SerializeField] float range = 1.6f;
    [SerializeField] float radius = 0.35f;
    [Tooltip("Time from the click to the hit (the fist reaching forward in the animation).")]
    [SerializeField] float hitDelay = 0.15f;
    [Tooltip("Minimum time between two punches.")]
    [SerializeField] float punchInterval = 0.45f;
    [Tooltip("Clicking again within this time punches with the other hand, otherwise the combo starts with the right hand.")]
    [SerializeField] float comboTime = 0.9f;
    [SerializeField] LayerMask hitMask = ~0;

    [Header("Combo (states on the Upper Body layer)")]
    [Tooltip("Punch states in the player's Animator Controller; each punch picks one at random. " +
             "Missing ones are skipped; with none of them the Punch trigger is used (as before).")]
    [SerializeField] string[] punchStates = { "Punch Right", "Punch Left" };
    [SerializeField] string punchLayer = "Upper Body";
    [Tooltip("Part of the punch animation (0-1) where the hit happens.")]
    [Range(0f, 1f)]
    [SerializeField] float hitPoint = 0.35f;
    [Tooltip("Part of the punch animation (0-1) where the next punch starts, if the button was clicked during this one.")]
    [Range(0f, 1f)]
    [SerializeField] float chainPoint = 0.7f;
    [SerializeField] float punchFade = 0.08f;

    [Header("Effect")]
    [SerializeField] GameObject hitEffect;
    [SerializeField] AudioClip hitSound;

    static readonly int PunchHash = Animator.StringToHash("Punch");
    static readonly int PunchSideHash = Animator.StringToHash("PunchSide");

    WeaponHolder holder;
    float nextPunchTime;
    float lastPunchTime = -10f;
    int side;   // 0 = right hand, 1 = left hand

    readonly List<string> availablePunches = new List<string>();
    bool comboRunning;
    bool comboQueued;

    void Awake()
    {
        holder = GetComponent<WeaponHolder>();
    }

    bool HasAction => attackAction != null && attackAction.action != null;

    void OnEnable()  { if (HasAction) attackAction.action.Enable(); }
    void OnDisable() { if (HasAction) attackAction.action.Disable(); }

    bool AttackPressed => HasAction ? attackAction.action.WasPressedThisFrame() : Input.GetMouseButtonDown(0);

    public void HandleInput()
    {
        // During a punch combo a click is remembered for the next punch
        if (comboRunning)
        {
            if (AttackPressed) comboQueued = true;
            return;
        }
        if (!AttackPressed || Time.time < nextPunchTime) return;

        Animator combo = holder != null ? holder.CharacterAnimator : null;
        int layer = combo != null ? combo.GetLayerIndex(punchLayer) : -1;
        if (layer >= 0 && FindPunches(combo, layer) > 0)
        {
            StartCoroutine(Combo(combo, layer));
            return;
        }

        side = Time.time - lastPunchTime <= comboTime ? 1 - side : 0;
        lastPunchTime = Time.time;
        nextPunchTime = Time.time + punchInterval;

        Animator anim = holder != null ? holder.CharacterAnimator : null;
        if (anim)
        {
            anim.SetInteger(PunchSideHash, side);
            anim.SetTrigger(PunchHash);
        }
        Invoke(nameof(DoHit), hitDelay);
    }

    int FindPunches(Animator anim, int layer)
    {
        availablePunches.Clear();
        if (punchStates != null)
        {
            foreach (string state in punchStates)
            {
                if (string.IsNullOrEmpty(state)) continue;
                if (anim.HasState(layer, Animator.StringToHash(state)) || anim.HasState(layer, Animator.StringToHash(punchLayer + "." + state)))
                    availablePunches.Add(state);
            }
        }
        return availablePunches.Count;
    }

    IEnumerator Combo(Animator anim, int layer)
    {
        comboRunning = true;
        comboQueued = false;

        while (anim != null)
        {
            string state = availablePunches[Random.Range(0, availablePunches.Count)];   // random, the same can come again
            anim.CrossFadeInFixedTime(state, punchFade, layer, 0f);
            yield return null;

            float length = StateLength(anim, layer, state);
            float time = 0f;
            bool hit = false;
            bool next = false;
            while (time < length && anim != null)
            {
                time += Time.deltaTime;
                if (!hit && time >= length * hitPoint)
                {
                    hit = true;
                    DoHit();
                }
                if (time >= length * chainPoint && comboQueued)
                {
                    next = true;
                    break;
                }
                yield return null;
            }
            if (!hit) DoHit();
            comboQueued = false;
            if (!next) break;   // the punch states go back to the empty state by their own transitions
        }

        comboRunning = false;
        nextPunchTime = Time.time;
    }

    static float StateLength(Animator anim, int layer, string state)
    {
        int hash = Animator.StringToHash(state);
        AnimatorStateInfo info = anim.IsInTransition(layer) ? anim.GetNextAnimatorStateInfo(layer) : anim.GetCurrentAnimatorStateInfo(layer);
        if (info.shortNameHash != hash) info = anim.GetCurrentAnimatorStateInfo(layer);
        float length = info.shortNameHash == hash ? info.length : 0f;
        return length > 0.05f && !float.IsInfinity(length) ? length : 0.6f;
    }

    // A weapon was drawn before the punch landed
    public void Cancel()
    {
        StopAllCoroutines();
        comboRunning = false;
        comboQueued = false;
        CancelInvoke(nameof(DoHit));
        Animator anim = holder != null ? holder.CharacterAnimator : null;
        if (anim) anim.ResetTrigger(PunchHash);
    }

    void DoHit()
    {
        Camera cam = playerCamera != null ? playerCamera : Camera.main;
        if (cam == null) return;

        PlayerStats stats = GetComponentInParent<PlayerStats>();
        float multiplier = stats != null ? stats.DamageMultiplier : 1f;

        PlayerMovement player = GetComponentInParent<PlayerMovement>();
        Transform owner = player != null ? player.transform : transform.root;   // skips the player's own colliders

        // From the eyes forward (in third person the camera is behind the player)
        Vector3 origin = AimUtil.Origin(cam);
        Vector3 direction = AimUtil.MeleeDirection(cam);
        if (DamageUtil.SphereCastIgnoring(origin, radius, direction, range, hitMask, owner, out RaycastHit hit))
        {
            DamageUtil.Apply(hit.collider, damage * multiplier);

            if (hitEffect)
            {
                GameObject fx = Instantiate(hitEffect, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(fx, 3f);
            }
            if (hitSound) AudioSource.PlayClipAtPoint(hitSound, hit.point);
        }
    }
}