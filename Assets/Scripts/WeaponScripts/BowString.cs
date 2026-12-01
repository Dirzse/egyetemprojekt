using UnityEngine;

// Put on the bow model (the object that goes into the hand, next to its mesh). The string bone follows the drawing
// hand while the hand is on the line of the arrow behind the string, like on a real bow; otherwise it snaps back.
// Needs a rigged bow: a bone in the middle of the string that the string mesh is skinned to.
[DefaultExecutionOrder(220)]   // after the Animator, the aim pose, the grip and the bow's nocked arrow
public class BowString : MonoBehaviour
{
    [Tooltip("The bone in the middle of the string (in the bow model's armature).")]
    [SerializeField] Transform stringBone;
    [Tooltip("How far the drawing hand may be from the line of the arrow and still hold the string (meters).")]
    [SerializeField] float grabDistance = 0.1f;
    [Tooltip("Longest draw (meters from the string's rest place).")]
    [SerializeField] float maxDraw = 0.8f;
    [Tooltip("How fast the string snaps back after the release (meters per second).")]
    [SerializeField] float snapSpeed = 12f;

    Vector3 restLocal;
    Animator character;
    Bow bow;
    bool searchedBow;
    bool held;

    void Awake()
    {
        if (stringBone != null) restLocal = stringBone.localPosition;
    }

    void LateUpdate()
    {
        if (stringBone == null) return;

        Transform drawHand = null;
        Transform bowHand = null;
        if (character == null || !transform.IsChildOf(character.transform))
            character = FindCharacter();
        if (character != null)
        {
            Transform leftHand = character.GetBoneTransform(HumanBodyBones.LeftHand);
            bool bowInLeft = leftHand != null && transform.IsChildOf(leftHand);
            drawHand = Bone(bowInLeft ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal,
                            bowInLeft ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            bowHand = Bone(bowInLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, HumanBodyBones.LastBone);
        }

        Vector3 rest = stringBone.parent != null ? stringBone.parent.TransformPoint(restLocal) : restLocal;
        held = drawHand != null && bowHand != null && OnArrowLine(rest, bowHand.position, drawHand.position) && BowAllows();

        if (held)
        {
            stringBone.position = drawHand.position;
        }
        else
        {
            stringBone.localPosition = Vector3.MoveTowards(stringBone.localPosition, restLocal,
                                                           snapSpeed * Time.deltaTime / Mathf.Max(LossyScale(), 0.0001f));
        }
    }

    // The arrow points from the string through the bow hand: the drawing hand holds the string while it is on that
    // line, behind the string and not further than a full draw
    bool OnArrowLine(Vector3 rest, Vector3 grip, Vector3 hand)
    {
        Vector3 back = rest - grip;
        if (back.sqrMagnitude < 0.0001f) return false;
        back.Normalize();
        Vector3 fromRest = hand - rest;
        float along = Vector3.Dot(fromRest, back);
        if (along < -0.03f || along > maxDraw) return false;
        return (fromRest - back * along).magnitude < grabDistance;
    }

    // In the game the bow script decides (only while drawing); on the character select screen there is none
    bool BowAllows()
    {
        if (!searchedBow)
        {
            searchedBow = true;
            foreach (WeaponGrip grip in transform.root.GetComponentsInChildren<WeaponGrip>(true))
            {
                if (grip.Model == transform)
                {
                    bow = grip.GetComponent<Bow>();
                    break;
                }
            }
        }
        return bow == null || !bow.isActiveAndEnabled || bow.IsDrawing;
    }

    Animator FindCharacter()
    {
        searchedBow = false;
        foreach (Animator animator in GetComponentsInParent<Animator>(true))
            if (animator.isHuman) return animator;
        return null;
    }

    Transform Bone(HumanBodyBones bone, HumanBodyBones fallback)
    {
        Transform t = character.GetBoneTransform(bone);
        if (t == null && fallback != HumanBodyBones.LastBone) t = character.GetBoneTransform(fallback);
        return t;
    }

    float LossyScale()
    {
        return stringBone.parent != null ? stringBone.parent.lossyScale.x : 1f;
    }
}
