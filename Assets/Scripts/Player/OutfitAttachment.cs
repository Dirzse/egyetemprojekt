using System.Collections.Generic;
using UnityEngine;

// Puts the selected character's outfit (CharacterData.outfitParts) on the player's Humanoid model by binding the
// skinned clothing parts to the model's bones by name, and does it again when the character is swapped.
// Works when the outfit and the character share the same skeleton (bone names). Add it to the player root.
[DefaultExecutionOrder(250)]
public class OutfitAttachment : MonoBehaviour
{
    PlayerStats stats;
    Animator current;
    readonly List<GameObject> instances = new List<GameObject>();
    readonly List<Renderer> hidden = new List<Renderer>();

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
    }

    void LateUpdate()
    {
        Animator animator = FindModelAnimator();
        if (animator == current && (instances.Count > 0 || animator == null)) return;

        Clear();
        current = animator;
        if (animator == null || stats == null) return;
        Dress(animator, stats.Data, instances, hidden);
    }

    // Puts the outfit of the character on the model. The lists (optional) collect what was added, so it can be removed later.
    public static void Dress(Animator animator, CharacterData data, List<GameObject> spawned, List<Renderer> hiddenRenderers)
    {
        if (animator == null || data == null || data.outfitParts == null || data.outfitParts.Length == 0) return;

        Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            bones[t.name] = t;

        List<GameObject> added = new List<GameObject>();
        foreach (GameObject part in data.outfitParts)
        {
            if (part == null) continue;
            GameObject instance = Instantiate(part, animator.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            added.Add(instance);

            foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Rebind(smr, bones);
        }
        if (spawned != null) spawned.AddRange(added);

        if (data.hideRenderers == null) return;
        foreach (Renderer renderer in animator.GetComponentsInChildren<Renderer>(true))
        {
            if (System.Array.IndexOf(data.hideRenderers, renderer.name) < 0) continue;
            bool isOutfit = false;
            foreach (GameObject instance in added)
                if (renderer.transform.IsChildOf(instance.transform)) { isOutfit = true; break; }
            if (isOutfit) continue;
            renderer.enabled = false;
            if (hiddenRenderers != null) hiddenRenderers.Add(renderer);
        }
    }

    static void Rebind(SkinnedMeshRenderer smr, Dictionary<string, Transform> bones)
    {
        Transform[] source = smr.bones;
        Transform[] target = new Transform[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] != null && bones.TryGetValue(source[i].name, out Transform bone))
                target[i] = bone;
            else
                Debug.LogWarning("OutfitAttachment: bone '" + (source[i] != null ? source[i].name : "null") + "' of '" + smr.name + "' is not on the character.");
        }
        smr.bones = target;
        if (smr.rootBone != null && bones.TryGetValue(smr.rootBone.name, out Transform root)) smr.rootBone = root;
    }

    bool IsOutfit(Transform t)
    {
        foreach (GameObject instance in instances)
            if (instance != null && t.IsChildOf(instance.transform)) return true;
        return false;
    }

    void Clear()
    {
        foreach (GameObject instance in instances)
            if (instance != null) Destroy(instance);
        instances.Clear();
        foreach (Renderer renderer in hidden)
            if (renderer != null) renderer.enabled = true;
        hidden.Clear();
    }

    Animator FindModelAnimator()
    {
        foreach (Animator animator in GetComponentsInChildren<Animator>())
            if (animator.isHuman && !IsOutfit(animator.transform)) return animator;
        return null;
    }
}
