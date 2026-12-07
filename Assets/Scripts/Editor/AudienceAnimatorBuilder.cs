using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Menu: VR Trainer > Build Audience Animator
/// Creates Assets/Audience/AudienceAnimator.controller from the Mixamo clips in
/// Assets/Audience/Animations. Clips are found by FILE NAME:
///   *Attentive*  (or *Idle*)  -> engaged, looking at the speaker   (Engagement = 1)
///   *Bored*                   -> slouching / phone / looking away  (Engagement = 0)
///   *Talk*                    -> "Murmur" trigger (talks to neighbour)
///   *Clap*                    -> "Applaud" trigger
/// Parameters match AudienceMember.cs: float Engagement, triggers Murmur and Applaud.
/// IK Pass is switched on so heads can turn to the speaker (OnAnimatorIK).
/// </summary>
public static class AudienceAnimatorBuilder
{
    public const string ControllerPath = "Assets/Audience/AudienceAnimator.controller";
    const string AnimFolder = "Assets/Audience/Animations";

    [MenuItem("VR Trainer/Build Audience Animator")]
    public static void BuildFromMenu()
    {
        if (Build() != null) Debug.Log("Audience Animator created: " + ControllerPath);
    }

    public static AnimatorController Build()
    {
        if (!AssetDatabase.IsValidFolder(AnimFolder))
        {
            EditorUtility.DisplayDialog("Audience Animator", "Folder " + AnimFolder + " not found.", "OK");
            return null;
        }
        AnimationClip attentive = FindClip("attentive") ?? FindClip("idle");
        if (attentive == null)
        {
            EditorUtility.DisplayDialog("Audience Animator",
                "No clip named *Attentive* or *Idle* in " + AnimFolder + ".", "OK");
            return null;
        }
        AnimationClip bored = FindClip("bored") ?? attentive;
        AnimationClip talk = FindClip("talk") ?? attentive;
        AnimationClip clap = FindClip("clap") ?? attentive;

        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Engagement", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Murmur", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Applaud", AnimatorControllerParameterType.Trigger);

        var layers = ctrl.layers;
        layers[0].iKPass = true;
        ctrl.layers = layers;
        var sm = ctrl.layers[0].stateMachine;

        // Seated = blend between bored (0) and attentive (1) by Engagement
        AnimatorState seated = ctrl.CreateBlendTreeInController("Seated", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Engagement";
        tree.useAutomaticThresholds = false;
        tree.AddChild(bored, 0f);
        tree.AddChild(attentive, 1f);
        sm.defaultState = seated;

        AnimatorState murmur = sm.AddState("Murmur");
        murmur.motion = talk;
        AnimatorState applaud = sm.AddState("Applaud");
        applaud.motion = clap;

        var toMurmur = seated.AddTransition(murmur);
        toMurmur.AddCondition(AnimatorConditionMode.If, 0f, "Murmur");
        toMurmur.hasExitTime = false;
        toMurmur.duration = 0.3f;

        var backFromMurmur = murmur.AddTransition(seated);
        backFromMurmur.hasExitTime = true;
        backFromMurmur.exitTime = 1f;          // one loop of talking
        backFromMurmur.duration = 0.4f;

        var toApplaud = sm.AddAnyStateTransition(applaud);
        toApplaud.AddCondition(AnimatorConditionMode.If, 0f, "Applaud");
        toApplaud.hasExitTime = false;
        toApplaud.duration = 0.25f;
        toApplaud.canTransitionToSelf = false;

        var backFromApplaud = applaud.AddTransition(seated);
        backFromApplaud.hasExitTime = true;
        backFromApplaud.exitTime = 3f;         // clap for three loops, then sit normally
        backFromApplaud.duration = 0.5f;

        AssetDatabase.SaveAssets();
        return ctrl;
    }

    static AnimationClip FindClip(string keyword)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { AnimFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileNameWithoutExtension(path).ToLower().Contains(keyword)) continue;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
        }
        return null;
    }
}
