using UnityEditor;

/// <summary>
/// Automatic import settings for everything in Assets/Audience/
///  - Characters/  : rig = Humanoid, so any Mixamo animation can play on any character
///  - Animations/  : rig = Humanoid, clips loop, root motion baked into the pose
///                   (the person stays in the chair and does not slide away)
/// You only drop the FBX files into the folders; no manual Inspector work.
/// </summary>
public class AudienceImportSettings : AssetPostprocessor
{
    const string Root = "Assets/Audience/";
    const string AnimFolder = "Assets/Audience/Animations/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root)) return;
        var mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(AnimFolder)) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = true;
            c.lockRootRotation = true;        // Root Transform Rotation: Bake Into Pose
            c.lockRootHeightY = true;         // Root Transform Position (Y): Bake Into Pose
            c.lockRootPositionXZ = true;      // Root Transform Position (XZ): Bake Into Pose
            c.keepOriginalOrientation = true; // Based Upon: Original
            c.keepOriginalPositionY = true;   // keeps the seated height of the clip
            c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }
}
