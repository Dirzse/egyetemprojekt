using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Sword : Weapon
{
    [SerializeField] Camera playerCamera;
    [SerializeField] Animator animator;          // opcionális: "Swing" trigger, ha van saját animációd

    // Falls back to the player's model Animator (also after the character swap)
    Animator Anim => animator && animator.isActiveAndEnabled ? animator : CharacterAnimator;
    public override int AnimationType => 2;

    [Header("Ütés")]
    [SerializeField] float range = 2.2f;
    [SerializeField] float radius = 0.5f;
    [SerializeField] float damage = 30f;
    [SerializeField] LayerMask hitMask = ~0;

    [Header("Combo (attack states in the player's Animator Controller)")]
    [Tooltip("States on the Upper Body layer, one per attack animation (no transitions needed). Missing ones are skipped; " +
             "with none of them the old Swing trigger is used.")]
    [SerializeField] string[] attackStates = { "Sword Attack 1", "Sword Attack 2", "Sword Attack 3", "Sword Attack 4" };
    [SerializeField] string attackLayer = "Upper Body";
    [Tooltip("State the upper body goes back to when the combo ends.")]
    [SerializeField] string idleState = "Sword Idle";
    [Tooltip("Part of the attack animation (0-1) where the hit happens.")]
    [Range(0f, 1f)]
    [SerializeField] float hitPoint = 0.4f;
    [Tooltip("Part of the attack animation (0-1) where the next attack starts, if the button was clicked during this one (one click = one more attack).")]
    [Range(0f, 1f)]
    [SerializeField] float chainPoint = 0.75f;
    [SerializeField] float attackFade = 0.1f;

    [Header("Lengés (kódból, animáció nélkül)")]
    [SerializeField] Transform swingTarget;      // amit mozgatunk (üresen: maga a kard objektum)
    [SerializeField] Vector3 windupEuler  = new Vector3(-15f, 20f, 35f);    // ráfeszülés: forgatás
    [SerializeField] Vector3 windupOffset = new Vector3(0.05f, 0.05f, -0.05f);
    [SerializeField] Vector3 slashEuler   = new Vector3(35f, -45f, -50f);   // csapás: forgatás
    [SerializeField] Vector3 slashOffset  = new Vector3(-0.15f, -0.1f, 0.15f);
    [SerializeField] float windupTime  = 0.12f;
    [SerializeField] float slashTime   = 0.10f;
    [SerializeField] float recoverTime = 0.25f;

    [Header("Effekt")]
    [SerializeField] GameObject hitEffect;       // particle prefab a találat helyén
    [SerializeField] AudioClip hitSound;

    Vector3 restPos;
    Quaternion restRot;
    bool restCaptured;

    readonly List<string> availableAttacks = new List<string>();
    readonly List<int> attackOrder = new List<int>();   // shuffled attack numbers still to come
    bool comboRunning;
    bool comboQueued;
    Coroutine swingRoutine;
    WeaponGrip grip;
    bool warnedNoAttacks;

    void Awake()
    {
        if (!swingTarget) swingTarget = transform;
        restPos = swingTarget.localPosition;
        restRot = swingTarget.localRotation;
        restCaptured = true;
    }

    public override void OnEquip()
    {
        base.OnEquip();
        ApplyRest();
    }

    public override void OnUnequip()
    {
        StopAllCoroutines();
        if (comboRunning && Anim) Anim.CrossFadeInFixedTime(idleState, attackFade, Anim.GetLayerIndex(attackLayer));
        comboRunning = false;
        comboQueued = false;
        swingRoutine = null;
        ApplyRest();
        base.OnUnequip();
    }

    // A sword picked up from the world: its rest pose is the pose in the hand
    public override void OnPickedUp(Transform socket)
    {
        base.OnPickedUp(socket);
        restPos = swingTarget.localPosition;
        restRot = swingTarget.localRotation;
    }

    void ApplyRest()
    {
        if (!restCaptured) return;
        swingTarget.localPosition = restPos;
        swingTarget.localRotation = restRot;
    }

    public override void HandleInput()
    {
        // During a combo a click is remembered for the next attack
        if (comboRunning)
        {
            if (Input.GetMouseButtonDown(0)) comboQueued = true;
            return;
        }
        if (!Input.GetMouseButtonDown(0) || !CanUse) return;

        Animator anim = Anim;
        int layer = anim != null ? anim.GetLayerIndex(attackLayer) : -1;
        if (layer >= 0 && FindAttacks(anim, layer) > 0)
        {
            StartCoroutine(Combo(anim, layer));
            return;
        }

        if (!warnedNoAttacks)
        {
            warnedNoAttacks = true;
            Debug.LogWarning("Sword: none of the Attack States (" + string.Join(", ", attackStates) + ") is on the '" + attackLayer +
                             "' layer of the Animator, so the old Swing trigger is used. Check the state names (spaces too).", this);
        }
        nextUseTime = Time.time + Mathf.Max(cooldown, windupTime + slashTime + recoverTime);
        if (Anim) Anim.SetTrigger("Swing");
        StartSwing(true);
    }

    int FindAttacks(Animator anim, int layer)
    {
        availableAttacks.Clear();
        if (attackStates != null)
        {
            foreach (string state in attackStates)
            {
                if (string.IsNullOrEmpty(state)) continue;
                if (anim.HasState(layer, Animator.StringToHash(state)) || anim.HasState(layer, Animator.StringToHash(attackLayer + "." + state)))
                    availableAttacks.Add(state);
            }
        }
        return availableAttacks.Count;
    }

    // Random order of the attacks. When only one is left, the next round is shuffled already, and it never
    // starts with the attack that ends this round (no attack twice in a row). The order is kept between combos.
    int NextAttack()
    {
        int count = availableAttacks.Count;
        attackOrder.RemoveAll(i => i >= count);
        if (attackOrder.Count == 0) AddShuffledRound(-1);

        int attack = attackOrder[0];
        attackOrder.RemoveAt(0);
        if (attackOrder.Count <= 1) AddShuffledRound(attackOrder.Count == 1 ? attackOrder[0] : attack);
        return attack;
    }

    void AddShuffledRound(int notFirst)
    {
        int count = availableAttacks.Count;
        int[] round = new int[count];
        for (int i = 0; i < count; i++) round[i] = i;
        for (int i = count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (round[i], round[j]) = (round[j], round[i]);
        }
        if (count > 1 && round[0] == notFirst)
        {
            int j = Random.Range(1, count);
            (round[0], round[j]) = (round[j], round[0]);
        }
        attackOrder.AddRange(round);
    }

    // One click = one attack. A click during an attack (only one is counted) plays the next one right after it,
    // without going back to idle in between
    IEnumerator Combo(Animator anim, int layer)
    {
        comboRunning = true;
        comboQueued = false;

        while (anim != null)
        {
            string state = availableAttacks[NextAttack()];
            anim.CrossFadeInFixedTime(state, attackFade, layer, 0f);
            if (grip == null) grip = GetComponent<WeaponGrip>();
            if (grip == null || !grip.InHand) StartSwing(false);   // first person: the sword model is not in the animated hand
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

            if (!next || anim == null)
            {
                if (anim != null) anim.CrossFadeInFixedTime(idleState, attackFade, layer);
                break;
            }
        }

        comboRunning = false;
        nextUseTime = Time.time;
    }

    // Length of the attack state (seconds); it is the state the Animator goes to after the CrossFade
    static float StateLength(Animator anim, int layer, string state)
    {
        int hash = Animator.StringToHash(state);
        AnimatorStateInfo info = anim.IsInTransition(layer) ? anim.GetNextAnimatorStateInfo(layer) : anim.GetCurrentAnimatorStateInfo(layer);
        if (info.shortNameHash != hash) info = anim.GetCurrentAnimatorStateInfo(layer);
        float length = info.shortNameHash == hash ? info.length : 0f;
        return length > 0.05f && !float.IsInfinity(length) ? length : 0.8f;
    }

    void StartSwing(bool dealDamage)
    {
        if (swingRoutine != null) StopCoroutine(swingRoutine);
        ApplyRest();
        swingRoutine = StartCoroutine(Swing(dealDamage));
    }

    IEnumerator Swing(bool dealDamage)
    {
        Vector3 windPos = restPos + windupOffset;
        Quaternion windRot = restRot * Quaternion.Euler(windupEuler);
        Vector3 slashPos = restPos + slashOffset;
        Quaternion slashRot = restRot * Quaternion.Euler(slashEuler);

        yield return Blend(restPos, restRot, windPos, windRot, windupTime);
        if (dealDamage) DoHit();   // a csapás kezdetén sebez
        yield return Blend(windPos, windRot, slashPos, slashRot, slashTime);
        yield return Blend(slashPos, slashRot, restPos, restRot, recoverTime);
    }

    IEnumerator Blend(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float time)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(time, 0.001f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            swingTarget.localPosition = Vector3.Lerp(fromPos, toPos, k);
            swingTarget.localRotation = Quaternion.Slerp(fromRot, toRot, k);
            yield return null;
        }
    }

    void DoHit()
    {
        Camera view = playerCamera != null ? playerCamera : PlayerCamera;   // a spawned prefab has no camera reference
        if (view == null) return;
        // From the eyes forward (in third person the camera is behind the player)
        Vector3 origin = AimUtil.Origin(view);
        Vector3 direction = AimUtil.MeleeDirection(view);
        // Skips the player's own body and weapons (the sword model has colliders too)
        if (DamageUtil.SphereCastIgnoring(origin, radius, direction, range, hitMask, transform.root, out RaycastHit hit))
        {
            DamageUtil.Apply(hit.collider, damage * DamageMultiplier);

            if (hitEffect)
            {
                GameObject fx = Instantiate(hitEffect, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(fx, 3f);
            }
            if (hitSound) AudioSource.PlayClipAtPoint(hitSound, hit.point);
        }
    }
}