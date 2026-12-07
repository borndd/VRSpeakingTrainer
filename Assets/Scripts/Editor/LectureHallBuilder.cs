using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: VR Trainer > Build Lecture Hall
/// Builds the whole scene in one click: floor, stage, lectern, stepped seating,
/// audience, managers, HUD, teleprompter, and places the XR Origin on the stage.
/// Template demo objects are hidden (not deleted). Run it again to rebuild.
///
/// Realistic audience: if Assets/Audience/Characters contains rigged character models
/// (e.g. from Mixamo) and Assets/Audience/Animations contains the seated clips,
/// every seat gets a random real character with AudienceMember.cs.
/// Otherwise the old primitive figures (ProceduralAudienceMember) are built.
/// </summary>
public static class LectureHallBuilder
{
    const string RootName = "Lecture Hall";
    const string MatFolder = "Assets/Materials/Generated";
    const string CharactersFolder = "Assets/Audience/Characters";

    // Where a character stands relative to its seat (seat local space, +Z = towards the stage).
    // If the people float above or sink into the chairs, change Y; if they sit too far forward/back, change Z.
    static readonly Vector3 CharacterOffset = new Vector3(0f, 0f, 0f);

    static readonly Color[] Shirts =
    {
        new Color(0.85f, 0.33f, 0.31f), new Color(0.27f, 0.51f, 0.71f), new Color(0.36f, 0.62f, 0.42f),
        new Color(0.93f, 0.69f, 0.25f), new Color(0.55f, 0.42f, 0.70f), new Color(0.20f, 0.60f, 0.62f),
        new Color(0.80f, 0.80f, 0.82f), new Color(0.30f, 0.32f, 0.36f),
    };
    static readonly Color[] Skins =
    {
        new Color(0.96f, 0.80f, 0.69f), new Color(0.87f, 0.67f, 0.52f), new Color(0.72f, 0.52f, 0.38f), new Color(0.48f, 0.33f, 0.23f),
    };

    [MenuItem("VR Trainer/Build Lecture Hall")]
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();

        // remove previous build
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == RootName || go.name == "Managers" || go.name == "Speaker HUD" || go.name == "Teleprompter")
                Undo.DestroyObjectImmediate(go);

        // hide template demo content
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == "Environment" || go.name == "Interactables" || go.name == "UI" || go.name == "Teleport Area Setup")
            {
                Undo.RecordObject(go, "Hide template object");
                go.SetActive(false);
            }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Lecture Hall");

        // ---------------------------------------------------------------- room
        Box(root.transform, "Floor", new Vector3(0f, -0.05f, 3f), new Vector3(14f, 0.1f, 14f), Mat("Floor", new Color(0.36f, 0.33f, 0.31f)));
        Box(root.transform, "Stage", new Vector3(0f, 0.15f, 0f), new Vector3(6f, 0.3f, 3f), Mat("Stage", new Color(0.45f, 0.30f, 0.20f)));
        Box(root.transform, "Back Wall", new Vector3(0f, 2f, -1.6f), new Vector3(14f, 4f, 0.2f), Mat("Wall", new Color(0.78f, 0.76f, 0.72f)));
        Box(root.transform, "Screen", new Vector3(0f, 2.3f, -1.48f), new Vector3(3.2f, 1.8f, 0.04f), Mat("Screen", new Color(0.12f, 0.16f, 0.22f)));
        Box(root.transform, "Lectern", new Vector3(1.1f, 0.85f, 0.2f), new Vector3(0.6f, 1.1f, 0.45f), Mat("Wood", new Color(0.38f, 0.25f, 0.16f)));
        Box(root.transform, "Left Wall", new Vector3(-7f, 2f, 3f), new Vector3(0.2f, 4f, 14f), Mat("Wall", new Color(0.78f, 0.76f, 0.72f)));
        Box(root.transform, "Right Wall", new Vector3(7f, 2f, 3f), new Vector3(0.2f, 4f, 14f), Mat("Wall", new Color(0.78f, 0.76f, 0.72f)));

        // ---------------------------------------------------------------- realistic characters?
        List<GameObject> characters = LoadCharacters();
        RuntimeAnimatorController audienceController = null;
        if (characters.Count > 0)
        {
            audienceController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AudienceAnimatorBuilder.ControllerPath);
            if (audienceController == null) audienceController = AudienceAnimatorBuilder.Build();
        }
        bool realistic = characters.Count > 0 && audienceController != null;

        // ---------------------------------------------------------------- seating
        var seating = new GameObject("Audience").transform;
        seating.SetParent(root.transform, false);
        Material chairMat = Mat("Chair", new Color(0.18f, 0.20f, 0.24f));
        Material riserMat = Mat("Riser", new Color(0.30f, 0.28f, 0.27f));
        Material legsMat = Mat("Trousers", new Color(0.17f, 0.19f, 0.25f));
        Material eyesMat = Mat("Eyes", new Color(0.08f, 0.08f, 0.1f));

        const int rows = 3, perRow = 5;
        const float seatGap = 0.95f, rowGap = 1.2f, firstRowZ = 3.2f, riserStep = 0.3f;
        var rng = new System.Random(7);
        int count = 0;
        for (int r = 0; r < rows; r++)
        {
            float y = r * riserStep;
            float z = firstRowZ + r * rowGap;
            if (r > 0)
                Box(seating, "Riser " + (r + 1), new Vector3(0f, y / 2f, z), new Vector3(perRow * seatGap + 0.6f, y, rowGap), riserMat);

            for (int c = 0; c < perRow; c++)
            {
                float x = (c - (perRow - 1) / 2f) * seatGap;
                var seat = new GameObject("Seat R" + (r + 1) + "C" + (c + 1)).transform;
                seat.SetParent(seating, false);
                seat.localPosition = new Vector3(x, y, z);
                seat.localRotation = Quaternion.Euler(0f, 180f, 0f); // face the stage
                BuildChair(seat, chairMat);

                // leave a few seats empty so it looks natural
                if (rng.NextDouble() < 0.18) continue;
                if (realistic)
                {
                    BuildCharacter(seat, characters[rng.Next(characters.Count)], audienceController);
                    count++;
                    continue;
                }
                int shirtIdx = rng.Next(Shirts.Length);
                Material shirt = Mat("Shirt " + shirtIdx, Shirts[shirtIdx]);
                int skinIdx = rng.Next(Skins.Length);
                Material skin = Mat("Skin " + skinIdx, Skins[skinIdx]);
                BuildPerson(seat, shirt, skin, legsMat, eyesMat);
                count++;
            }
        }

        // ---------------------------------------------------------------- managers
        var managers = new GameObject("Managers");
        Undo.RegisterCreatedObjectUndo(managers, "Build Lecture Hall");
        var mic = managers.AddComponent<MicInput>();
        var audience = managers.AddComponent<AudienceManager>();
        var input = managers.AddComponent<SessionInput>();
        SetRef(audience, "mic", mic);
        SetRef(input, "audience", audience);

        // ---------------------------------------------------------------- HUD (confidence monitor)
        var hudGo = new GameObject("Speaker HUD");
        Undo.RegisterCreatedObjectUndo(hudGo, "Build Lecture Hall");
        hudGo.transform.position = new Vector3(0f, 0.75f, 1.3f);
        hudGo.transform.rotation = Quaternion.Euler(30f, 0f, 0f); // floor monitor tilted up towards the speaker
        Box(hudGo.transform, "Panel", new Vector3(0f, 0.05f, 0.02f), new Vector3(1.35f, 0.55f, 0.02f), Mat("HUD Panel", new Color(0.06f, 0.09f, 0.14f)));
        var hud = hudGo.AddComponent<StatusHUD>();
        SetRef(hud, "audience", audience);
        SetRef(hud, "barMaterial", Mat("HUD Bar", new Color(0.18f, 0.83f, 0.75f)));
        SetRef(hud, "barBackMaterial", Mat("HUD Bar Back", new Color(0.35f, 0.40f, 0.50f)));

        // ---------------------------------------------------------------- teleprompter (talk titles + notes)
        var prompter = new GameObject("Teleprompter");
        Undo.RegisterCreatedObjectUndo(prompter, "Build Lecture Hall");
        prompter.transform.position = new Vector3(-1.35f, 0.8f, 1.15f);   // floor monitor left of the HUD
        var board = prompter.AddComponent<TeleprompterBoard>();
        SetRef(board, "audience", audience);

        // ---------------------------------------------------------------- speaker position
        GameObject origin = null;
        foreach (var go in scene.GetRootGameObjects())
            if (go.name.Contains("XR Origin")) { origin = go; break; }
        if (origin != null)
        {
            Undo.RecordObject(origin.transform, "Place XR Origin");
            origin.transform.position = new Vector3(0f, 0.3f, -0.4f);
            origin.transform.rotation = Quaternion.identity; // looking towards +Z = audience
        }
        else Debug.LogWarning("LectureHallBuilder: XR Origin not found, place it on the stage manually.");

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        Debug.Log("Lecture Hall built: " + count + (realistic ? " realistic" : " procedural") + " audience members.");
    }

    // ------------------------------------------------------------------ realistic characters
    static List<GameObject> LoadCharacters()
    {
        var list = new List<GameObject>();
        if (!AssetDatabase.IsValidFolder(CharactersFolder)) return list;
        foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { CharactersFolder }))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var anim = go != null ? go.GetComponent<Animator>() : null;
            if (anim != null && anim.avatar != null && anim.avatar.isHuman) list.Add(go);
            else if (go != null) Debug.LogWarning("Skipped " + go.name + ": not a Humanoid character.");
        }
        return list;
    }

    static void BuildCharacter(Transform seat, GameObject model, RuntimeAnimatorController controller)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.name = "Person (" + model.name + ")";
        go.transform.SetParent(seat, false);
        go.transform.localPosition = CharacterOffset;
        go.transform.localRotation = Quaternion.identity;   // seat already faces the stage

        var anim = go.GetComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;                      // stay in the chair
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // cheaper when out of view (Quest)

        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f; // 3D sound: murmurs and claps come from where the person sits
        var member = go.AddComponent<AudienceMember>();
        SetRef(member, "voice", src);
    }

    // ------------------------------------------------------------------ helpers
    static void BuildChair(Transform seat, Material m)
    {
        Box(seat, "Chair Seat", new Vector3(0f, 0.42f, 0f), new Vector3(0.5f, 0.06f, 0.48f), m);
        Box(seat, "Chair Back", new Vector3(0f, 0.75f, -0.24f), new Vector3(0.5f, 0.6f, 0.05f), m);
        Box(seat, "Chair Base", new Vector3(0f, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.08f), m);
    }

    static void BuildPerson(Transform seat, Material shirt, Material skin, Material legs, Material eyes)
    {
        var person = new GameObject("Person").transform;
        person.SetParent(seat, false);

        // legs (seated)
        Shape(person, PrimitiveType.Cube, "Thighs", new Vector3(0f, 0.5f, 0.18f), new Vector3(0.32f, 0.13f, 0.4f), legs);
        Shape(person, PrimitiveType.Cube, "Shins", new Vector3(0f, 0.24f, 0.36f), new Vector3(0.3f, 0.45f, 0.11f), legs);

        // torso pivot at the hips so leaning rotates naturally
        var torso = new GameObject("Torso").transform;
        torso.SetParent(person, false);
        torso.localPosition = new Vector3(0f, 0.5f, -0.05f);
        Shape(torso, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.3f, 0f), new Vector3(0.4f, 0.3f, 0.26f), shirt);

        var head = new GameObject("Head").transform;
        head.SetParent(torso, false);
        head.localPosition = new Vector3(0f, 0.66f, 0f);
        Shape(head, PrimitiveType.Sphere, "Skull", new Vector3(0f, 0.11f, 0f), new Vector3(0.23f, 0.25f, 0.23f), skin);
        Shape(head, PrimitiveType.Cube, "Eyes", new Vector3(0f, 0.13f, 0.105f), new Vector3(0.13f, 0.035f, 0.02f), eyes);

        var lh = Shape(torso, PrimitiveType.Sphere, "Left Hand", new Vector3(-0.17f, 0.12f, 0.2f), Vector3.one * 0.09f, skin);
        var rh = Shape(torso, PrimitiveType.Sphere, "Right Hand", new Vector3(0.17f, 0.12f, 0.2f), Vector3.one * 0.09f, skin);

        var member = person.gameObject.AddComponent<ProceduralAudienceMember>();
        member.torso = torso;
        member.head = head;
        member.leftHand = lh;
        member.rightHand = rh;
        var src = person.gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f; // 3D sound: murmurs come from where the person sits
        member.voice = src;
    }

    static Transform Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material m)
        => Shape(parent, PrimitiveType.Cube, name, pos, scale, m, keepCollider: true);

    static Transform Shape(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static Material Mat(string name, Color color)
    {
        string path = MatFolder + "/" + name + ".mat";
        if (cache.TryGetValue(path, out var cached) && cached != null) return cached;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            EnsureFolder();
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
        EditorUtility.SetDirty(mat);
        cache[path] = mat;
        return mat;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Generated");
    }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(field);
        if (prop == null) { Debug.LogWarning("Field not found: " + field + " on " + target); return; }
        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
