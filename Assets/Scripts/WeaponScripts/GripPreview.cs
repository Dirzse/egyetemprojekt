using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Edit mode grip tuning (no Play needed): put this on any object in a scene, set a character from the scene (a Humanoid
// model, e.g. the prefab variant with the hand socket), a pose clip and a weapon prefab. The character takes the pose and
// holds the weapon like in the game; select "Grip Preview Weapon" in the Hierarchy, move / rotate it (you see it right
// away), then right click this component > "Save Grip To Weapon Prefab". Remove the component when done.
[ExecuteAlways]
public class GripPreview : MonoBehaviour
{
    [Tooltip("The character in the scene (the object with the Humanoid Animator).")]
    [SerializeField] Animator character;
    [Tooltip("Pose to hold the weapon in (e.g. the sword idle or the bow draw clip). Empty = the model's own pose.")]
    [SerializeField] AnimationClip pose;
    [Range(0f, 1f)]
    [SerializeField] float poseTime;
    [Tooltip("The weapon prefab with the WeaponGrip (e.g. the Sword prefab in the Project window).")]
    [SerializeField] GameObject weaponPrefab;

#if UNITY_EDITOR
    GameObject previewWeapon;
    GameObject createdRoot;
    GameObject shownPrefab;
    Animator shownCharacter;

    void OnEnable()
    {
        if (Application.isPlaying) return;
        EditorApplication.update += EditorTick;
    }

    void OnDisable()
    {
        EditorApplication.update -= EditorTick;
        Clear();
    }

    void EditorTick()
    {
        if (this == null || Application.isPlaying) return;
        if (character == null || !character.isHuman || weaponPrefab == null)
        {
            Clear();
            return;
        }

        SamplePose();

        if (previewWeapon == null || shownPrefab != weaponPrefab || shownCharacter != character)
            Spawn();
    }

    void SamplePose()
    {
        if (pose == null)
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            return;
        }
        if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(character.gameObject, pose, poseTime * pose.length);
        AnimationMode.EndSampling();
        SceneView.RepaintAll();
    }

    void Spawn()
    {
        Clear();
        WeaponGrip grip = weaponPrefab.GetComponentInChildren<WeaponGrip>(true);
        if (grip == null || grip.Model == null)
        {
            Debug.LogWarning("GripPreview: '" + weaponPrefab.name + "' has no WeaponGrip (or no model under it).", this);
            shownPrefab = weaponPrefab;
            shownCharacter = character;
            return;
        }

        Transform point = WeaponGrip.FindAttachPoint(character, grip.Hand);
        if (point == null) return;
        Transform root = point.Find(WeaponGrip.WeaponRootName);
        if (root == null)
        {
            root = WeaponGrip.WeaponRoot(point);
            createdRoot = root.gameObject;
            createdRoot.hideFlags = HideFlags.DontSave;
        }

        Vector3 worldSize = grip.Model.lossyScale;
        previewWeapon = Instantiate(grip.Model.gameObject, root);
        previewWeapon.name = "Grip Preview Weapon";
        previewWeapon.hideFlags = HideFlags.DontSave;
        foreach (MonoBehaviour behaviour in previewWeapon.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (Animator modelAnimator in previewWeapon.GetComponentsInChildren<Animator>(true)) modelAnimator.enabled = false;
        grip.ApplyGrip(previewWeapon.transform, root, worldSize);

        shownPrefab = weaponPrefab;
        shownCharacter = character;
        Selection.activeGameObject = previewWeapon;
    }

    void Clear()
    {
        if (previewWeapon != null) DestroyImmediate(previewWeapon);
        if (createdRoot != null) DestroyImmediate(createdRoot);
        previewWeapon = null;
        createdRoot = null;
        shownPrefab = null;
        shownCharacter = null;
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
    }

    [ContextMenu("Save Grip To Weapon Prefab")]
    void SaveGrip()
    {
        if (previewWeapon == null || weaponPrefab == null)
        {
            Debug.LogWarning("GripPreview: nothing to save (set the character and the weapon prefab first).", this);
            return;
        }
        WeaponGrip grip = weaponPrefab.GetComponentInChildren<WeaponGrip>(true);
        if (grip == null) return;

        Transform t = previewWeapon.transform;
        SerializedObject serialized = new SerializedObject(grip);
        serialized.FindProperty("position").vector3Value = t.localPosition;
        serialized.FindProperty("rotation").vector3Value = t.localEulerAngles;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(grip);
        if (PrefabUtility.IsPartOfPrefabAsset(weaponPrefab))
            PrefabUtility.SavePrefabAsset(weaponPrefab.transform.root.gameObject);
        AssetDatabase.SaveAssets();

        Debug.Log("GripPreview: saved into " + weaponPrefab.name + " > WeaponGrip: position " + t.localPosition.ToString("F4") +
                  ", rotation " + t.localEulerAngles.ToString("F2"), this);
    }

    [ContextMenu("Reload Weapon")]
    void Reload()
    {
        Clear();
    }
#endif
}
