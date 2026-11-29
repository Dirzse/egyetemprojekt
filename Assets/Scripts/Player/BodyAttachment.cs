using UnityEngine;

// Puts an item (quiver, sword sheath, backpack...) on a bone of the player's Humanoid model, and moves it to the
// new model when the character is swapped. Add one component per item to the player root.
[DefaultExecutionOrder(250)]
public class BodyAttachment : MonoBehaviour
{
    [Tooltip("The model of the item (prefab).")]
    [SerializeField] GameObject itemPrefab;
    [Tooltip("Quiver: Chest or UpperChest. Sword sheath: Hips.")]
    [SerializeField] HumanBodyBones bone = HumanBodyBones.Chest;
    [Tooltip("Position / rotation / scale of the item relative to the bone.")]
    [SerializeField] Vector3 localPosition;
    [SerializeField] Vector3 localEuler;
    [SerializeField] Vector3 localScale = Vector3.one;
    [Tooltip("Colliders of the item are removed, so it does not push the player or catch hits.")]
    [SerializeField] bool removeColliders = true;

    Animator current;
    GameObject instance;

    void LateUpdate()
    {
        Animator animator = FindModelAnimator();
        if (animator == current && (instance != null || animator == null)) return;

        if (instance != null) Destroy(instance);
        instance = null;
        current = animator;
        if (animator == null || itemPrefab == null) return;

        Transform target = animator.GetBoneTransform(bone);
        if (target == null && bone == HumanBodyBones.Chest) target = animator.GetBoneTransform(HumanBodyBones.UpperChest);
        if (target == null)
        {
            Debug.LogWarning("BodyAttachment: the model '" + animator.name + "' has no " + bone + " bone.", this);
            return;
        }

        instance = Instantiate(itemPrefab, target);
        instance.transform.localPosition = localPosition;
        instance.transform.localRotation = Quaternion.Euler(localEuler);
        instance.transform.localScale = localScale;

        if (removeColliders)
            foreach (Collider col in instance.GetComponentsInChildren<Collider>(true)) Destroy(col);
    }

    // The Humanoid Animator of the current character model (skips the item itself)
    Animator FindModelAnimator()
    {
        foreach (Animator animator in GetComponentsInChildren<Animator>())
        {
            if (animator.isHuman && (instance == null || !animator.transform.IsChildOf(instance.transform)))
                return animator;
        }
        return null;
    }
}
