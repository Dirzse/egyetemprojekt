using UnityEngine;

// Idle and emote clips of a character while it holds a kind of weapon (character select screen)
[System.Serializable]
public class WeaponAnimation
{
    public WeaponCategory category = WeaponCategory.Sword;
    [Tooltip("Idle loop while holding this kind of weapon. Empty = the character's normal idle.")]
    public AnimationClip idle;
    [Tooltip("Played once every few seconds, then back to idle.")]
    public AnimationClip emote;
    [Tooltip("On: the idle clip plays again while it waits for the emote. Off: the idle plays only once (e.g. Standing Draw Arrow). The round idle, emote, pause always starts over.")]
    public bool repeat = true;
    [Tooltip("On: the whole round (idle, emote, pause) starts over by itself. Off: it runs once and stops.")]
    public bool fullCircleEmote = true;
    [Tooltip("Seconds to wait between the idle clip ending and the emote starting.")]
    [Min(0f)] public float waitBeforeEmote = 0f;
    [Tooltip("Seconds to stand still after the emote, before the round starts again.")]
    [Min(0f)] public float waitAfterEmote = 0f;
}

// One playable character's stats. Create with: right click > Create > Game > Character Data
[CreateAssetMenu(fileName = "NewCharacter", menuName = "Game/Character Data")]
public class CharacterData : ScriptableObject
{
    [Header("Info")]
    public string characterName = "New Character";
    [TextArea] public string description;
    public Sprite portrait;
    [Tooltip("Model shown on the character select screen (just the model, e.g. the FBX, not the Player prefab).")]
    public GameObject previewModel;

    [Header("Select screen animations (Humanoid clips, e.g. from Mixamo)")]
    [Tooltip("Idle loop without a weapon. Empty = the idle clip set on the Character Preview Stage.")]
    public AnimationClip idleClip;
    [Tooltip("Played once every few seconds without a weapon (fists), e.g. a somersault.")]
    public AnimationClip unarmedEmote;
    [Tooltip("On: the fists idle repeats while it waits for the emote. Off: it plays only once.")]
    public bool unarmedRepeat = true;
    [Tooltip("On: the fists round (idle, emote) starts over by itself. Off: it runs once and stops.")]
    public bool unarmedFullCircleEmote = true;
    [Tooltip("Seconds from the start of the idle until the fists emote starts.")]
    [Min(0f)] public float unarmedWaitBeforeEmote = 0f;
    [Tooltip("Seconds to stand still after the fists emote, before the round starts again.")]
    [Min(0f)] public float unarmedWaitAfterEmote = 0f;
    [Tooltip("Idle and emote per kind of weapon (sword, bow ...), used when the character starts with that weapon.")]
    public WeaponAnimation[] weaponAnimations;

    [Header("In-game model")]
    [Tooltip("Model the player uses in the game. Empty = the preview model is used. " +
             "Use a Humanoid rig, so the player's Animator Controller works on every character.")]
    public GameObject gameModel;
    [Tooltip("Extra scale on top of the default model's scale (for models exported at a different size).")]
    public float modelScale = 1f;

    [Header("Outfit")]
    [Tooltip("Skinned clothing parts (prefabs with a SkinnedMeshRenderer) put on this character, in the game and on the select screen. " +
             "They must use the same skeleton (bone names) as the model.")]
    public GameObject[] outfitParts;
    [Tooltip("Renderers of the model hidden while the outfit is on (matched by object name), e.g. the bare body parts the clothes cover.")]
    public string[] hideRenderers;

    [Header("Hand sockets (where weapons are held)")]
    [Tooltip("On: the RightHandSocket (sword, knife ...) is put at the position / rotation below, relative to the right hand bone. " +
             "It is made when the model has none, and moved when it has one.")]
    public bool overrideRightHandSocket;
    public Vector3 rightHandSocketPosition;
    public Vector3 rightHandSocketRotation;
    [Tooltip("On: the LeftHandSocket (bow) is put at the position / rotation below, relative to the left hand bone.")]
    public bool overrideLeftHandSocket;
    public Vector3 leftHandSocketPosition;
    public Vector3 leftHandSocketRotation;

    [Header("Speed")]
    public float walkSpeed = 5f;
    public float runSpeed = 12f;
    public float jumpHeight = 1.5f;

    [Header("Strength")]
    [Tooltip("Multiplies the damage of every weapon (1 = normal, 1.5 = +50%).")]
    public float damageMultiplier = 1f;
    public float maxHealth = 100f;
    [Tooltip("How hard the bow string / the arm throws: multiplies arrow and thrown knife speed (1 = normal).")]
    public float throwPowerMultiplier = 1f;

    [Header("Dexterity")]
    [Tooltip("Reload speed (1 = normal, 2 = twice as fast).")]
    public float reloadSpeedMultiplier = 1f;
    [Tooltip("How fast weapons are drawn (1 = normal, 2 = twice as fast). Also the draw animation speed.")]
    public float drawSpeedMultiplier = 1f;

    [Header("Primary weapons")]
    [Tooltip("One element per primary weapon the character carries (slot 2, 3 ...). Each element = the kinds allowed in that slot, " +
             "e.g. Jason: [Sword], Hal: [Sword, Bow] (he chooses one), a later character: [Gun], [Sword]. Empty = fists only.")]
    public WeaponCategory[] primarySlots;
    [Tooltip("Weapon per slot when nothing was chosen (game scene started directly) and the first pick on the select screen.")]
    public PrimaryWeaponData[] defaultWeapons;

    [Header("Knives")]
    [Tooltip("Knives the character starts with.")]
    public int startingKnives = 3;
    [Tooltip("Most knives the character can carry (picking thrown knives back up stops here).")]
    public int maxKnives = 5;

    // WeaponCategory.None = no weapon (fists)
    public AnimationClip GetIdle(WeaponCategory category)
    {
        WeaponAnimation entry = Find(category);
        return entry != null && entry.idle != null ? entry.idle : idleClip;
    }

    public AnimationClip GetEmote(WeaponCategory category)
    {
        if (category == WeaponCategory.None) return unarmedEmote;
        WeaponAnimation entry = Find(category);
        return entry != null ? entry.emote : null;
    }

    public bool GetRepeat(WeaponCategory category)
    {
        if (category == WeaponCategory.None) return unarmedRepeat;
        WeaponAnimation entry = Find(category);
        return entry == null || entry.repeat;
    }

    public bool GetFullCircle(WeaponCategory category)
    {
        if (category == WeaponCategory.None) return unarmedFullCircleEmote;
        WeaponAnimation entry = Find(category);
        return entry == null || entry.fullCircleEmote;
    }

    public float GetWaitBeforeEmote(WeaponCategory category)
    {
        if (category == WeaponCategory.None) return unarmedWaitBeforeEmote;
        WeaponAnimation entry = Find(category);
        return entry != null ? entry.waitBeforeEmote : 0f;
    }

    public float GetWaitAfterEmote(WeaponCategory category)
    {
        if (category == WeaponCategory.None) return unarmedWaitAfterEmote;
        WeaponAnimation entry = Find(category);
        return entry != null ? entry.waitAfterEmote : 0f;
    }

    // Puts the hand sockets of the given character model where this data says (only the ones turned on)
    public void ApplyHandSockets(Animator animator)
    {
        if (animator == null || !animator.isHuman) return;
        if (overrideRightHandSocket)
            PlaceSocket(animator.GetBoneTransform(HumanBodyBones.RightHand), "RightHandSocket", rightHandSocketPosition, rightHandSocketRotation);
        if (overrideLeftHandSocket)
            PlaceSocket(animator.GetBoneTransform(HumanBodyBones.LeftHand), "LeftHandSocket", leftHandSocketPosition, leftHandSocketRotation);
    }

    static void PlaceSocket(Transform hand, string socketName, Vector3 position, Vector3 rotation)
    {
        if (hand == null) return;
        Transform socket = null;
        foreach (Transform child in hand.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == socketName)
            {
                socket = child;
                break;
            }
        }
        if (socket == null)
        {
            socket = new GameObject(socketName).transform;
            socket.SetParent(hand, false);
        }
        else if (socket.parent != hand)
        {
            socket.SetParent(hand, false);
        }
        socket.localPosition = position;
        socket.localRotation = Quaternion.Euler(rotation);
        socket.localScale = Vector3.one;
    }

    WeaponAnimation Find(WeaponCategory category)
    {
        if (category == WeaponCategory.None || weaponAnimations == null) return null;
        foreach (WeaponAnimation entry in weaponAnimations)
            if (entry != null && (entry.category & category) != 0) return entry;
        return null;
    }
}