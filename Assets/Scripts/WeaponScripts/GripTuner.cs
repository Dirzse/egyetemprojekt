using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Finding a weapon's grip: put this on the weapon model under a character's root_weapon (in Edit mode, in Play mode or
// while paused), move / rotate the model, then right click this component > "Save Grip To Weapon Prefab".
// The values go into the WeaponGrip of the weapon prefab, so they stay after Play mode too.
public class GripTuner : MonoBehaviour
{
    [Tooltip("The weapon prefab whose WeaponGrip gets the values (e.g. the Sword prefab in the Project window).")]
    [SerializeField] GameObject weaponPrefab;

    public void SetWeaponPrefab(GameObject prefab) => weaponPrefab = prefab;

#if UNITY_EDITOR
    [ContextMenu("Save Grip To Weapon Prefab")]
    void SaveGrip()
    {
        if (weaponPrefab == null)
        {
            Debug.LogWarning("GripTuner: drag the weapon prefab into Weapon Prefab first.", this);
            return;
        }
        WeaponGrip grip = weaponPrefab.GetComponentInChildren<WeaponGrip>(true);
        if (grip == null)
        {
            Debug.LogWarning("GripTuner: '" + weaponPrefab.name + "' has no WeaponGrip component.", this);
            return;
        }

        SerializedObject serialized = new SerializedObject(grip);
        serialized.FindProperty("position").vector3Value = transform.localPosition;
        serialized.FindProperty("rotation").vector3Value = transform.localEulerAngles;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(grip);
        if (PrefabUtility.IsPartOfPrefabAsset(weaponPrefab))
            PrefabUtility.SavePrefabAsset(weaponPrefab.transform.root.gameObject);
        AssetDatabase.SaveAssets();

        Debug.Log("GripTuner: saved into " + weaponPrefab.name + " > WeaponGrip: position " + transform.localPosition.ToString("F4") +
                  ", rotation " + transform.localEulerAngles.ToString("F2"), this);
    }
#endif
}
