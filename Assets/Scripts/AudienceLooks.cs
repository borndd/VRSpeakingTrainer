using UnityEngine;

/// <summary>
/// Makes the same few character models look like many different people:
///   - slightly different heights (95-105 %)
///   - different hair colour (darker / warmer tints of the original texture)
///   - accessories built from simple shapes: glasses, a cap or a beanie
/// The choice is random but stable per seat (seeded by the object's name), so a person
/// looks the same every time you start the app. MixamoAudienceMember adds this automatically.
/// </summary>
[RequireComponent(typeof(Animator))]
public class AudienceLooks : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] float glassesChance = 0.35f;
    [SerializeField, Range(0f, 1f)] float hatChance = 0.3f;

    static readonly Color[] HairTints =
    {
        Color.white,                          // original
        new Color(0.55f, 0.42f, 0.32f),       // brown
        new Color(0.28f, 0.24f, 0.22f),       // almost black
        new Color(0.85f, 0.55f, 0.35f),       // auburn
        new Color(0.75f, 0.72f, 0.70f),       // a bit grey
    };

    static readonly Color[] HatColors =
    {
        new Color(0.12f, 0.16f, 0.30f), new Color(0.55f, 0.12f, 0.14f), new Color(0.18f, 0.35f, 0.22f),
        new Color(0.85f, 0.75f, 0.55f), new Color(0.15f, 0.15f, 0.16f), new Color(0.90f, 0.55f, 0.15f),
    };

    void Start()
    {
        int seed = 17;
        foreach (char ch in name) seed = seed * 31 + ch;          // same seat name -> same look every time
        var rnd = new System.Random(seed);
        float R() => (float)rnd.NextDouble();

        // height
        transform.localScale *= Mathf.Lerp(0.95f, 1.05f, R());

        // hair colour (only materials with "hair" in the name; skin and clothes stay as they are)
        Color hair = HairTints[rnd.Next(HairTints.Length)];
        var block = new MaterialPropertyBlock();
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var mats = smr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.ToLower().Contains("hair")) continue;
                smr.GetPropertyBlock(block, i);
                block.SetColor("_BaseColor", hair);
                smr.SetPropertyBlock(block, i);
            }
        }

        var anim = GetComponent<Animator>();
        if (!anim.isHuman) return;
        Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
        if (head == null) return;
        Transform top = FindChild(head, "HeadTop_End");
        float size = top != null ? Vector3.Distance(head.position, top.position) : 0.2f * transform.lossyScale.y;
        Vector3 headTop = top != null ? top.position : head.position + transform.up * size;

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");

        // Built in the bind pose (before the first animation frame), using the body's axes,
        // then parented to the head bone so everything follows the head.
        if (R() < glassesChance) Glasses(head, headTop, size, sh, rnd);
        float hat = R();
        if (hat < hatChance * 0.5f) Cap(head, headTop, size, sh, HatColors[rnd.Next(HatColors.Length)]);
        else if (hat < hatChance) Beanie(head, headTop, size, sh, HatColors[rnd.Next(HatColors.Length)]);
    }

    void Glasses(Transform head, Vector3 headTop, float s, Shader sh, System.Random rnd)
    {
        Vector3 up = transform.up, fwd = transform.forward, right = transform.right;
        var anim = GetComponent<Animator>();
        Transform le = anim.GetBoneTransform(HumanBodyBones.LeftEye), re = anim.GetBoneTransform(HumanBodyBones.RightEye);
        Vector3 eyes = le != null && re != null ? (le.position + re.position) / 2f
                                                : Vector3.Lerp(head.position, headTop, 0.42f) + fwd * s * 0.42f;
        Vector3 centre = eyes + fwd * s * 0.12f;
        var mat = Mat(sh, rnd.NextDouble() < 0.5 ? new Color(0.08f, 0.08f, 0.09f) : new Color(0.45f, 0.30f, 0.18f));
        float lens = s * 0.26f, bar = s * 0.025f, gap = s * 0.17f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 c = centre + right * side * gap;
            Part(head, mat, c + up * lens / 2f, new Vector3(lens, bar, bar));     // top of the frame
            Part(head, mat, c - up * lens * 0.4f, new Vector3(lens, bar, bar));   // bottom
            Part(head, mat, c + right * lens / 2f + up * lens * 0.05f, new Vector3(bar, lens * 0.9f, bar));
            Part(head, mat, c - right * lens / 2f + up * lens * 0.05f, new Vector3(bar, lens * 0.9f, bar));
            Part(head, mat, c + right * side * (lens / 2f + s * 0.06f) - fwd * s * 0.2f + up * lens * 0.45f,
                 new Vector3(bar, bar, s * 0.45f));                              // arm towards the ear
        }
        Part(head, mat, centre + up * lens * 0.3f, new Vector3(gap * 2f - lens, bar, bar));   // bridge
    }

    void Cap(Transform head, Vector3 headTop, float s, Shader sh, Color color)
    {
        var mat = Mat(sh, color);
        Vector3 up = transform.up, fwd = transform.forward;
        Part(head, mat, headTop - up * s * 0.22f, new Vector3(s * 1.0f, s * 0.5f, s * 1.08f), PrimitiveType.Sphere);
        Part(head, mat, headTop - up * s * 0.3f + fwd * s * 0.55f, new Vector3(s * 0.75f, s * 0.05f, s * 0.5f));   // brim
    }

    void Beanie(Transform head, Vector3 headTop, float s, Shader sh, Color color)
    {
        var mat = Mat(sh, color);
        Vector3 up = transform.up;
        Part(head, mat, headTop - up * s * 0.18f, new Vector3(s * 1.04f, s * 0.7f, s * 1.08f), PrimitiveType.Sphere);
        Part(head, mat, headTop - up * s * 0.42f, new Vector3(s * 1.08f, s * 0.14f, s * 1.1f), PrimitiveType.Cylinder);   // folded edge
    }

    Transform Part(Transform head, Material m, Vector3 pos, Vector3 size, PrimitiveType type = PrimitiveType.Cube)
    {
        var t = GameObject.CreatePrimitive(type).transform;
        t.name = "Accessory";
        Destroy(t.GetComponent<Collider>());
        t.SetPositionAndRotation(pos, transform.rotation);
        t.localScale = size;
        t.SetParent(head, true);              // keeps the world size and follows the head from now on
        var r = t.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }

    static Material Mat(Shader sh, Color c)
    {
        var m = new Material(sh);
        m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        return m;
    }

    static Transform FindChild(Transform root, string contains)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>())
            if (t.name.Contains(contains)) return t;
        return null;
    }
}
