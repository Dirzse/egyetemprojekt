using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

// 3D preview of the selected character (ARK-like): the model stands on a pedestal,
// drag with the left mouse button to rotate it, scroll to zoom. Models are spawned once and cached.
// Every model is scaled to the same height, and the camera is placed so the character stands at the
// chosen point of the screen (between the side panels, above the bottom buttons) at any resolution.
public class CharacterPreviewStage : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Spawned models go here; this object is rotated.")]
    [SerializeField] Transform modelRoot;
    [SerializeField] Camera previewCamera;
    [Tooltip("Optional idle animation for the previews (used when the model has an Animator without a controller).")]
    [SerializeField] RuntimeAnimatorController previewAnimator;
    [Tooltip("Humanoid idle clip used when a character has no idle clip of its own (e.g. Breathing Idle). Without any idle the model stands in a T-pose.")]
    [SerializeField] AnimationClip defaultIdle;
    [SerializeField] float animationFade = 0.25f;

    [Header("Framing")]
    [Tooltip("Every model is scaled to this height (meters), so different models look the same size. 0 = keep the model's own size.")]
    [SerializeField] float targetHeight = 1.8f;
    [Tooltip("How much of the screen height the character fills when fully zoomed out (0..1).")]
    [Range(0.2f, 1f)]
    [SerializeField] float screenFill = 0.62f;
    [Tooltip("Where the middle of the character sits on the screen (0..1). x: 0.5 = center, y: higher = the character stands higher.")]
    [SerializeField] Vector2 screenCenter = new Vector2(0.48f, 0.56f);
    [Tooltip("How much the camera looks down at the model.")]
    [SerializeField] float cameraTilt = 0.12f;

    [Header("Rotate")]
    [SerializeField] float dragSpeed = 0.4f;        // degrees per pixel
    [SerializeField] float rotateDamping = 10f;
    [SerializeField] float idleSpinSpeed = 10f;     // degrees per second when untouched, 0 = off
    [SerializeField] float idleSpinDelay = 4f;      // seconds after the last input

    [Header("Zoom")]
    [Tooltip("Largest zoom (1 = whole body, 2.5 = upper body / face).")]
    [SerializeField] float maxZoom = 2.5f;
    [SerializeField] float zoomStep = 0.25f;
    [SerializeField] float zoomDamping = 8f;
    [Tooltip("Height looked at when fully zoomed in, as a part of the character's height (0.85 = chest / face).")]
    [Range(0.5f, 1f)]
    [SerializeField] float zoomFocus = 0.85f;

    [Header("Switch effect")]
    [SerializeField] float popDuration = 0.3f;

    readonly Dictionary<CharacterData, GameObject> cache = new Dictionary<CharacterData, GameObject>();
    readonly Dictionary<GameObject, Vector3> baseScales = new Dictionary<GameObject, Vector3>();
    readonly Dictionary<GameObject, GameObject> heldWeapons = new Dictionary<GameObject, GameObject>();
    PrimaryWeaponData lastWeapon;

    GameObject currentModel;
    CharacterData currentData;
    float yaw, targetYaw;
    float zoom = 1f, targetZoom = 1f;
    float lastInputTime;
    bool dragging;
    Vector3 lastMousePosition;
    float popTime = 1f;

    void Awake()
    {
        if (modelRoot == null) modelRoot = transform;
        if (previewCamera == null) previewCamera = Camera.main;
        lastInputTime = Time.time;
        UpdateCamera();
    }

    void Update()
    {
        HandleMouse();

        // Slow turntable spin when nobody touches it
        if (idleSpinSpeed > 0f && !dragging && Time.time - lastInputTime > idleSpinDelay)
            targetYaw += idleSpinSpeed * Time.deltaTime;

        yaw = Mathf.Lerp(yaw, targetYaw, rotateDamping * Time.deltaTime);
        modelRoot.localRotation = Quaternion.Euler(0f, yaw, 0f);

        zoom = Mathf.Lerp(zoom, targetZoom, zoomDamping * Time.deltaTime);
        UpdateCamera();
        UpdatePop();
    }

    void HandleMouse()
    {
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (Input.GetMouseButtonDown(0) && !overUI)
        {
            dragging = true;
            lastMousePosition = Input.mousePosition;
        }
        if (Input.GetMouseButtonUp(0)) dragging = false;

        if (dragging)
        {
            Vector3 delta = Input.mousePosition - lastMousePosition;
            lastMousePosition = Input.mousePosition;
            targetYaw -= delta.x * dragSpeed;
            lastInputTime = Time.time;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f && !overUI)
        {
            targetZoom = Mathf.Clamp(targetZoom + scroll * zoomStep, 1f, Mathf.Max(1f, maxZoom));
            lastInputTime = Time.time;
        }
    }

    void UpdateCamera()
    {
        if (previewCamera == null) return;

        float height = targetHeight > 0f ? targetHeight : 1.8f;
        float halfTan = Mathf.Tan(previewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);

        // Distance where the whole character fills screenFill of the screen, then closer when zoomed
        float distance = height / Mathf.Max(0.05f, screenFill) / (2f * halfTan) / Mathf.Max(1f, zoom);
        float visibleHeight = 2f * distance * halfTan;
        float visibleWidth = visibleHeight * previewCamera.aspect;

        // 0 = fully zoomed out, 1 = fully zoomed in: closer = look higher (chest / face), and centered
        float t = maxZoom > 1f ? Mathf.InverseLerp(1f, maxZoom, zoom) : 0f;
        float focusHeight = Mathf.Lerp(height * 0.5f, height * zoomFocus, t);
        Vector2 offset = Vector2.Lerp(screenCenter - new Vector2(0.5f, 0.5f), Vector2.zero, t);

        // Moving the look point the opposite way moves the character to the wanted screen position
        // (the camera faces the stage from the front, so its right is the stage's left)
        Vector3 lookPoint = transform.position
                          + Vector3.up * (focusHeight - offset.y * visibleHeight)
                          + transform.right * (offset.x * visibleWidth);
        Vector3 direction = (transform.forward + Vector3.up * cameraTilt).normalized;

        previewCamera.transform.position = lookPoint + direction * distance;
        previewCamera.transform.rotation = Quaternion.LookRotation(lookPoint - previewCamera.transform.position);
    }

    // Shows the model of the given character (spawns it the first time)
    public void Show(CharacterData data)
    {
        if (currentModel) currentModel.SetActive(false);
        currentModel = null;
        currentData = data;
        if (data == null || data.previewModel == null) return;

        if (!cache.TryGetValue(data, out GameObject model) || model == null)
        {
            model = Instantiate(data.previewModel, modelRoot);
            model.name = "Preview_" + data.characterName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;   // faces the camera (+Z)
            PreparePreview(model);
            data.ApplyHandSockets(model.GetComponentInChildren<Animator>());
            OutfitAttachment.Dress(model.GetComponentInChildren<Animator>(), data, null, null);
            FitHeight(model);
            cache[data] = model;
            baseScales[model] = model.transform.localScale;
            if (!TryGetBounds(model, out _)) StartCoroutine(FitWhenBuilt(model));   // e.g. a UMA character builds itself after spawning
        }

        model.SetActive(true);
        currentModel = model;

        // Turn back to the front and play a small "pop" scale
        targetYaw = Mathf.Round(yaw / 360f) * 360f;
        lastInputTime = Time.time;
        popTime = 0f;
        UpdatePop();
    }

    // Puts the weapon into the right hand of the shown character (using the weapon's WeaponGrip) and starts the matching
    // idle / emote animation. null = fists.
    public void SetWeapon(PrimaryWeaponData weapon)
    {
        lastWeapon = weapon;
        if (currentModel == null || currentData == null) return;
        Animator animator = currentModel.GetComponentInChildren<Animator>();
        if (animator == null) return;

        if (heldWeapons.TryGetValue(currentModel, out GameObject old) && old != null)
        {
            old.SetActive(false);
            Destroy(old);
        }
        heldWeapons.Remove(currentModel);

        if (weapon != null && animator.isHuman)
        {
            // The pop effect scales the model, the grip needs the full size
            Transform root = currentModel.transform;
            Vector3 savedScale = root.localScale;
            root.localScale = baseScales[currentModel];
            GameObject held = AttachWeapon(animator, weapon);
            root.localScale = savedScale;
            if (held != null) heldWeapons[currentModel] = held;
        }

        WeaponCategory category = weapon != null ? weapon.category : WeaponCategory.None;
        AnimationClip idle = currentData.GetIdle(category);
        if (idle == null) idle = defaultIdle;

        CharacterPreviewAnimator player = animator.GetComponent<CharacterPreviewAnimator>();
        if (player == null) player = animator.gameObject.AddComponent<CharacterPreviewAnimator>();
        AnimationClip emote = currentData.GetEmote(category);
        Debug.Log("CharacterPreviewStage: " + currentData.characterName + " / " + (weapon != null ? weapon.displayName : "Fists") +
                  " | idle = " + (idle != null ? idle.name : "none") + " | emote = " + (emote != null ? emote.name : "none"), this);
        player.Play(idle, emote, currentData.GetWaitBeforeEmote(category), animationFade, weapon != null, currentData.GetRepeat(category),
                    currentData.GetFullCircle(category), currentData.GetWaitAfterEmote(category));
    }

    GameObject AttachWeapon(Animator animator, PrimaryWeaponData weapon)
    {
        // The game prefab carries the grip, the select screen model may be a separate one without it
        GameObject source = weapon.weaponPrefab != null && weapon.weaponPrefab.GetComponentInChildren<WeaponGrip>(true) != null
            ? weapon.weaponPrefab
            : weapon.PreviewModel;
        if (source == null) return null;

        GameObject instance = Instantiate(source);
        foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
            col.enabled = false;
        foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true))
            body.isKinematic = true;
        foreach (BowString bowString in instance.GetComponentsInChildren<BowString>(true))
            bowString.enabled = true;   // the string follows the drawing hand on the select screen too
        foreach (Animator modelAnimator in instance.GetComponentsInChildren<Animator>(true))
        {
            modelAnimator.enabled = false;   // a rigged weapon model's own Animator would move it out of the hand
            Destroy(modelAnimator);
        }

        WeaponGrip grip = instance.GetComponentInChildren<WeaponGrip>(true);
        Transform part = grip != null && grip.Model != null ? grip.Model : instance.transform;
        Transform bone = WeaponGrip.FindAttachPoint(animator, grip != null ? grip.Hand : HumanBodyBones.RightHand);
        if (bone == null)
        {
            Destroy(instance);
            return null;
        }
        bone = WeaponGrip.WeaponRoot(bone);
        WeaponGrip.MakeRigid(part);

        Vector3 worldSize = part.lossyScale;
        part.SetParent(bone, false);
        if (grip != null)
        {
            grip.ApplyGrip(part, bone, worldSize);
        }
        else
        {
            part.localPosition = Vector3.zero;
            part.localRotation = Quaternion.identity;
            Vector3 boneScale = bone.lossyScale;
            part.localScale = new Vector3(worldSize.x / boneScale.x, worldSize.y / boneScale.y, worldSize.z / boneScale.z);
        }

        if (part != instance.transform) Destroy(instance);
        return part.gameObject;
    }

    // The preview is only a model: turn off any gameplay scripts, colliders and physics on it
    void PreparePreview(GameObject model)
    {
        foreach (MonoBehaviour behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
        {
            string scriptNamespace = behaviour.GetType().Namespace;
            if (scriptNamespace != null && scriptNamespace.StartsWith("UMA")) continue;   // UMA scripts build the character
            behaviour.enabled = false;
        }
        foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
            col.enabled = false;
        foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true))
            body.isKinematic = true;

        Animator animator = model.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (animator.runtimeAnimatorController == null && previewAnimator != null && defaultIdle == null)
                animator.runtimeAnimatorController = previewAnimator;
        }
    }

    // Scales the model to targetHeight and puts its feet on the pedestal
    void FitHeight(GameObject model)
    {
        if (targetHeight <= 0f) return;
        if (!TryGetBounds(model, out Bounds bounds) || bounds.size.y < 0.001f) return;

        model.transform.localScale *= targetHeight / bounds.size.y;

        TryGetBounds(model, out bounds);
        model.transform.position += Vector3.up * (modelRoot.position.y - bounds.min.y);
    }

    // A model that builds itself after spawning: waits until it has meshes, then scales it, puts it on the pedestal
    // and gives it the weapon and the animation again
    IEnumerator FitWhenBuilt(GameObject model)
    {
        float timeout = 10f;
        while (model != null && timeout > 0f && !TryGetBounds(model, out _))
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (model == null || !TryGetBounds(model, out _)) yield break;
        yield return null;   // the skeleton and the Animator avatar are ready one frame later

        model.transform.localScale = baseScales[model];
        FitHeight(model);
        baseScales[model] = model.transform.localScale;

        if (model == currentModel)
        {
            popTime = 0f;
            UpdatePop();
            SetWeapon(lastWeapon);
        }
    }

    static bool TryGetBounds(GameObject model, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    void UpdatePop()
    {
        if (currentModel == null || popTime >= 1f) return;
        popTime = Mathf.Min(1f, popTime + Time.deltaTime / Mathf.Max(0.01f, popDuration));
        currentModel.transform.localScale = baseScales[currentModel] * EaseOutBack(popTime);
    }

    static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
    }
}