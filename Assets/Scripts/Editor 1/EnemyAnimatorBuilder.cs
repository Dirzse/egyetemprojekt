using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Tools > Enemy Animator Builder: makes an Animator Controller for an enemy from its clips.
// Base layer: Locomotion (Idle / Walk / Run by Speed), Fuse (Fusing bool), Die (trigger).
// "Upper Body" layer: Empty (= the locomotion shows through) or Attack / Shoot / Hit (triggers), then back to Empty.
// The parameter names match EnemyAI (Speed, Attack, Shoot, Hit, Die, Fusing). Empty clip fields are left out.
public class EnemyAnimatorBuilder : EditorWindow
{
    AnimationClip idle, walk, run, attack, shoot, hit, die, fuse;
    float walkSpeed = 2f;
    float runSpeed = 5f;
    float walkAsRunSpeedUp = 1.5f;
    bool upperBodyMask = true;

    [MenuItem("Tools/Enemy Animator Builder")]
    static void Open() => GetWindow<EnemyAnimatorBuilder>("Enemy Animator");

    void OnGUI()
    {
        EditorGUILayout.LabelField("Locomotion (base layer)", EditorStyles.boldLabel);
        idle = Clip("Idle", idle);
        walk = Clip("Walk", walk);
        walkSpeed = EditorGUILayout.FloatField("Walk speed (m/s)", walkSpeed);
        run = Clip("Run (optional)", run);
        runSpeed = EditorGUILayout.FloatField("Run speed (m/s)", runSpeed);
        if (run == null)
            walkAsRunSpeedUp = EditorGUILayout.FloatField(new GUIContent("No run: walk played x",
                "Without a run clip, the walk clip is played this much faster at the run speed."), walkAsRunSpeedUp);
        fuse = Clip("Fuse (creeper, optional)", fuse);
        die = Clip("Die (optional)", die);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Upper Body layer", EditorStyles.boldLabel);
        attack = Clip("Attack (optional)", attack);
        shoot = Clip("Shoot (optional)", shoot);
        hit = Clip("Hit (optional)", hit);
        upperBodyMask = EditorGUILayout.Toggle(new GUIContent("Upper body only",
            "Humanoid rig only: the legs keep the locomotion while attacking. Off (or a Generic rig): the attack plays on the whole body."),
            upperBodyMask);

        EditorGUILayout.Space();
        if (GUILayout.Button("Create Animator Controller", GUILayout.Height(30))) Build();
    }

    static AnimationClip Clip(string label, AnimationClip clip) =>
        (AnimationClip)EditorGUILayout.ObjectField(label, clip, typeof(AnimationClip), false);

    void Build()
    {
        if (idle == null && walk == null)
        {
            EditorUtility.DisplayDialog("Enemy Animator Builder", "Set at least an Idle or a Walk clip.", "OK");
            return;
        }
        string path = EditorUtility.SaveFilePanelInProject("Save Animator Controller", "EnemyAnimator", "controller", "");
        if (string.IsNullOrEmpty(path)) return;

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        if (attack != null) controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        if (shoot != null) controller.AddParameter("Shoot", AnimatorControllerParameterType.Trigger);
        if (hit != null) controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
        if (die != null) controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
        if (fuse != null) controller.AddParameter("Fusing", AnimatorControllerParameterType.Bool);

        // ---- Base layer
        AnimatorStateMachine baseMachine = controller.layers[0].stateMachine;
        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        if (idle != null) tree.AddChild(idle, 0f);
        if (walk != null) tree.AddChild(walk, idle != null ? walkSpeed : 0f);
        if (run != null)
        {
            tree.AddChild(run, runSpeed);
        }
        else if (walk != null && walkAsRunSpeedUp > 0f)
        {
            // No run clip: the walk clip, sped up
            tree.AddChild(walk, runSpeed);
            ChildMotion[] children = tree.children;
            children[children.Length - 1].timeScale = walkAsRunSpeedUp;
            tree.children = children;
        }
        baseMachine.defaultState = locomotion;

        if (fuse != null)
        {
            AnimatorState fuseState = baseMachine.AddState("Fuse");
            fuseState.motion = fuse;
            AnimatorStateTransition toFuse = locomotion.AddTransition(fuseState);
            toFuse.AddCondition(AnimatorConditionMode.If, 0f, "Fusing");
            toFuse.hasExitTime = false;
            toFuse.duration = 0.15f;
            AnimatorStateTransition back = fuseState.AddTransition(locomotion);
            back.AddCondition(AnimatorConditionMode.IfNot, 0f, "Fusing");
            back.hasExitTime = false;
            back.duration = 0.2f;
        }

        if (die != null)
        {
            AnimatorState dieState = baseMachine.AddState("Die");
            dieState.motion = die;
            AnimatorStateTransition toDie = baseMachine.AddAnyStateTransition(dieState);
            toDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            toDie.hasExitTime = false;
            toDie.duration = 0.1f;
            toDie.canTransitionToSelf = false;
        }

        // ---- Upper Body layer
        if (attack != null || shoot != null || hit != null)
        {
            controller.AddLayer("Upper Body");
            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].defaultWeight = 1f;
            if (upperBodyMask) layers[1].avatarMask = CreateUpperBodyMask(path);
            controller.layers = layers;

            AnimatorStateMachine upper = controller.layers[1].stateMachine;
            AnimatorState empty = upper.AddState("Empty");   // no clip: the locomotion of the base layer shows through
            upper.defaultState = empty;
            AddUpperAction(upper, empty, "Attack", attack);
            AddUpperAction(upper, empty, "Shoot", shoot);
            AddUpperAction(upper, empty, "Hit", hit);
        }

        AssetDatabase.SaveAssets();
        Selection.activeObject = controller;
        Debug.Log("Enemy Animator Builder: created " + path, controller);
    }

    static void AddUpperAction(AnimatorStateMachine machine, AnimatorState empty, string trigger, AnimationClip clip)
    {
        if (clip == null) return;
        AnimatorState state = machine.AddState(trigger);
        state.motion = clip;
        AnimatorStateTransition to = machine.AddAnyStateTransition(state);
        to.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        to.hasExitTime = false;
        to.duration = 0.1f;
        to.canTransitionToSelf = false;
        AnimatorStateTransition back = state.AddTransition(empty);
        back.hasExitTime = true;
        back.exitTime = 0.9f;
        back.duration = 0.15f;
    }

    static AvatarMask CreateUpperBodyMask(string controllerPath)
    {
        AvatarMask mask = new AvatarMask();
        for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
        {
            bool legs = part == AvatarMaskBodyPart.Root || part == AvatarMaskBodyPart.LeftLeg || part == AvatarMaskBodyPart.RightLeg ||
                        part == AvatarMaskBodyPart.LeftFootIK || part == AvatarMaskBodyPart.RightFootIK;
            mask.SetHumanoidBodyPartActive(part, !legs);
        }
        string maskPath = controllerPath.Substring(0, controllerPath.Length - ".controller".Length) + "_UpperBody.mask";
        AssetDatabase.CreateAsset(mask, maskPath);
        return mask;
    }
}
