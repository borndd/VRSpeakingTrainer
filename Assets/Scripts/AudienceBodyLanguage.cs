using UnityEngine;

/// <summary>
/// Extra body language on top of the Mixamo clips, added in code (works with any humanoid character):
///   lean in      - engaged people lean forward a little; bored people slump back
///   nod          - engaged people nod now and then, and often right after a good pause
///   look around  - bored people turn their head away
///   yawn         - bored people tip their head back
///   phone        - bored people (and some people before the talk) check a phone, with a glowing screen
///   raise hand   - used by the Q&A: the asking person lifts their right arm
/// How it works: after the Animator has posed the body (LateUpdate), we rotate a few bones a bit more.
/// Arms are "aimed": we turn the upper arm and forearm so they point in a wanted direction,
/// which works for any humanoid rig without knowing its bone axes.
/// MixamoAudienceMember adds this component automatically.
/// </summary>
[RequireComponent(typeof(Animator))]
public class AudienceBodyLanguage : MonoBehaviour
{
    enum Gesture { None, Nod, LookAround, Yawn, Phone }

    [SerializeField] float leanDegrees = 9f;
    [SerializeField] float nodDegrees = 11f;
    [SerializeField] Vector2 boredGestureEvery = new Vector2(4f, 9f);
    [SerializeField] Vector2 nodEvery = new Vector2(7f, 15f);

    Animator anim;
    MixamoAudienceMember member;
    AudienceManager audience;
    Transform head, neck, chest, rUpper, rLower, rHand;

    Gesture gesture;
    float gestureTime, gestureLength, gestureWeight, nextGesture, lookYaw;
    float lean, raise;
    bool raiseHand;
    Transform phone;

    public void RaiseHand(bool up) => raiseHand = up;

    void Awake()
    {
        anim = GetComponent<Animator>();
        member = GetComponent<MixamoAudienceMember>();
        nextGesture = Time.time + Random.Range(1f, 6f);
    }

    void Start()
    {
        audience = FindFirstObjectByType<AudienceManager>();
        if (audience != null) audience.GoodPauseMade += OnGoodPause;
        if (anim.isHuman)
        {
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Spine);
            rUpper = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rLower = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        }
        if (rHand != null) phone = MakePhone();
    }

    void OnDestroy()
    {
        if (audience != null) audience.GoodPauseMade -= OnGoodPause;
    }

    void OnGoodPause()
    {
        if (member != null && !member.IsBored && gesture == Gesture.None && Random.value < 0.5f)
            Begin(Gesture.Nod, 1.3f);
    }

    void Begin(Gesture g, float seconds)
    {
        gesture = g;
        gestureTime = 0f;
        gestureLength = seconds;
        if (g == Gesture.LookAround) lookYaw = Random.Range(25f, 45f) * (Random.value < 0.5f ? -1f : 1f);
    }

    void Update()
    {
        if (audience == null || member == null) return;
        float dt = Time.deltaTime;
        var state = audience.Current;
        bool listening = state == AudienceManager.State.Listening || state == AudienceManager.State.Questions;
        bool busy = member.IsClapping || member.IsTalking || raiseHand;

        // lean: forward when interested, back when bored (only while someone is speaking)
        float e = member.Engagement01;
        float targetLean = !listening || busy ? 0f : member.IsBored ? -0.25f : Mathf.Clamp01((e - 0.55f) / 0.45f);
        lean = Mathf.MoveTowards(lean, targetLean, dt * 0.8f);
        raise = Mathf.MoveTowards(raise, raiseHand ? 1f : 0f, dt * 2.5f);

        // gestures
        if (gesture != Gesture.None)
        {
            gestureTime += dt;
            if (gestureTime >= gestureLength || busy) gesture = Gesture.None;
        }
        else if (!busy && Time.time > nextGesture)
        {
            if (state == AudienceManager.State.Idle)
            {
                // waiting for the talk: phones and looking around
                if (Random.value < 0.45f) Begin(Random.value < 0.6f ? Gesture.Phone : Gesture.LookAround, Random.Range(3f, 7f));
                nextGesture = Time.time + Random.Range(4f, 10f);
            }
            else if (listening && member.IsBored)
            {
                float r = Random.value;
                Begin(r < 0.45f ? Gesture.LookAround : r < 0.8f ? Gesture.Phone : Gesture.Yawn,
                      r < 0.45f ? Random.Range(1.5f, 3f) : r < 0.8f ? Random.Range(3.5f, 7f) : 2.2f);
                nextGesture = Time.time + Random.Range(boredGestureEvery.x, boredGestureEvery.y);
            }
            else if (listening && e > 0.7f)
            {
                Begin(Gesture.Nod, 1.3f);
                nextGesture = Time.time + Random.Range(nodEvery.x, nodEvery.y);
            }
            else nextGesture = Time.time + 2f;
        }

        // smooth in / out
        float fade = gesture == Gesture.None ? 0f : Mathf.Min(1f, Mathf.Min(gestureTime, gestureLength - gestureTime) / 0.4f);
        gestureWeight = Mathf.MoveTowards(gestureWeight, fade, dt * 3f);
    }

    void LateUpdate()
    {
        if (head == null) return;
        Vector3 up = transform.up, fwd = transform.forward, right = transform.right;

        // lean / slump
        if (chest != null && Mathf.Abs(lean) > 0.001f)
            chest.rotation = Quaternion.AngleAxis(leanDegrees * lean, right) * chest.rotation;

        float w = gestureWeight;
        switch (gesture)
        {
            case Gesture.Nod:
                float nod = Mathf.Sin(gestureTime * Mathf.PI * 2f * 1.6f) * 0.5f + 0.5f;   // down - up, twice
                head.rotation = Quaternion.AngleAxis(nodDegrees * nod * w, right) * head.rotation;
                break;
            case Gesture.LookAround:
                head.rotation = Quaternion.AngleAxis(lookYaw * w, up) * head.rotation;
                break;
            case Gesture.Yawn:
                head.rotation = Quaternion.AngleAxis(-20f * w, right) * head.rotation;
                if (neck != null) neck.rotation = Quaternion.AngleAxis(-6f * w, right) * neck.rotation;
                break;
            case Gesture.Phone:
                // hand in front of the chest, head down to look at it
                Aim(rUpper, rLower, -up * 0.8f + fwd * 0.45f + right * 0.1f, w * 0.9f);
                Aim(rLower, rHand, fwd * 0.65f + up * 0.6f - right * 0.5f, w);
                head.rotation = Quaternion.AngleAxis(28f * w, right) * head.rotation;
                break;
        }

        // raised hand for the Q&A (wins over everything on the right arm)
        if (raise > 0.001f)
        {
            Aim(rUpper, rLower, up + right * 0.3f + fwd * 0.15f, raise);
            Aim(rLower, rHand, up + fwd * 0.05f, raise);
        }

        UpdatePhone(gesture == Gesture.Phone ? w : 0f);
    }

    // turn "bone" so that the direction bone -> child points along "direction" (blended by weight)
    static void Aim(Transform bone, Transform child, Vector3 direction, float weight)
    {
        if (bone == null || child == null || weight <= 0.001f) return;
        Vector3 current = child.position - bone.position;
        if (current.sqrMagnitude < 1e-6f) return;
        Quaternion turn = Quaternion.FromToRotation(current, direction);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
    }

    Transform MakePhone()
    {
        var root = new GameObject("Phone").transform;
        root.SetParent(transform, false);
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        Destroy(body.GetComponent<Collider>());
        body.SetParent(root, false);
        body.localScale = new Vector3(0.07f, 0.14f, 0.009f);
        var bodyMat = new Material(sh); bodyMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.06f));
        body.GetComponent<Renderer>().sharedMaterial = bodyMat;
        var screen = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        Destroy(screen.GetComponent<Collider>());
        screen.SetParent(root, false);
        screen.localPosition = new Vector3(0f, 0f, -0.0055f);
        screen.localScale = new Vector3(0.062f, 0.125f, 0.002f);
        var screenMat = new Material(sh); screenMat.SetColor("_BaseColor", new Color(0.55f, 0.8f, 1f));   // glowing screen
        screen.GetComponent<Renderer>().sharedMaterial = screenMat;
        root.gameObject.SetActive(false);
        return root;
    }

    void UpdatePhone(float weight)
    {
        if (phone == null) return;
        bool show = weight > 0.6f;
        phone.gameObject.SetActive(show);
        if (!show) return;
        Vector3 toHead = head.position - rHand.position;
        phone.position = rHand.position + toHead.normalized * 0.06f + transform.up * 0.02f;
        phone.rotation = Quaternion.LookRotation(-toHead.normalized, transform.up);   // screen faces the eyes
        phone.localScale = Vector3.one * Mathf.InverseLerp(0.6f, 1f, weight);
    }
}
