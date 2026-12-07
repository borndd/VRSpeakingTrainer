#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: VR Trainer > Rebuild Mixamo Audience
// 1) removes EVERY old Mixamo person and every "Mixamo Audience" object (no duplicates left)
// 2) places one fresh Mixamo character on every old capsule seat, with Animator + script + AutoChair.
// Ctrl+Z undoes it.
public static class MixamoAudienceBuilder
{
    const string CharacterFolder = "Assets/Audience/Characters";
    const string ControllerPath  = "Assets/Audience/AudienceController.controller";

    [MenuItem("VR Trainer/Rebuild Mixamo Audience")]
    static void Rebuild()
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        GameObject[] models = AssetDatabase.FindAssets("t:Model", new[] { CharacterFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(m => m != null).ToArray();
        var seats = Object.FindObjectsByType<ProceduralAudienceMember>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderBy(s => s.name).ToArray();

        if (controller == null || models.Length == 0 || seats.Length == 0)
        {
            EditorUtility.DisplayDialog("Mixamo audience",
                $"Controller found: {controller != null}\nCharacters: {models.Length}\nSeats: {seats.Length}", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Rebuild Mixamo audience");
        int group = Undo.GetCurrentGroup();

        // ---- 1. clean up: every old person, every old "Mixamo Audience" parent ----
        int removed = 0;
        foreach (var m in Object.FindObjectsByType<MixamoAudienceMember>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (m == null) continue;
            Undo.DestroyObjectImmediate(m.gameObject);
            removed++;
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.name == "Mixamo Audience")
                Undo.DestroyObjectImmediate(t.gameObject);

        // ---- 2. one fresh person per seat ----
        var parent = new GameObject("Mixamo Audience");
        Undo.RegisterCreatedObjectUndo(parent, "Mixamo Audience");

        for (int i = 0; i < seats.Length; i++)
        {
            Transform seat = seats[i].transform;
            GameObject model = models[i % models.Length];
            var person = (GameObject)PrefabUtility.InstantiatePrefab(model, parent.transform);
            person.name = $"Person_{i + 1:00}_{model.name}";
            person.transform.SetPositionAndRotation(seat.position, seat.rotation);

            Animator anim = person.GetComponent<Animator>();
            if (anim == null) anim = person.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var smr in person.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;

            person.AddComponent<MixamoAudienceMember>();
            person.AddComponent<AutoChair>();          // every person gets exactly one seat

            Undo.RecordObject(seats[i].gameObject, "Hide capsule");
            seats[i].gameObject.SetActive(false);
        }

        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = parent;
        EditorSceneManager.MarkSceneDirty(parent.scene);
        Debug.Log($"Mixamo audience rebuilt: removed {removed} old people, placed {seats.Length} new ones.");
    }
}
#endif