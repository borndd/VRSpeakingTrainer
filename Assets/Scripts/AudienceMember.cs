using System.Collections;
using UnityEngine;

/// <summary>
/// One NPC in the audience. Reads AudienceManager.Engagement and drives its Animator.
/// Each member gets a random sensitivity and offset so the crowd does not move in sync
/// (believable behaviour - Week 3 perception).
///
/// Animator setup:
///   float   "Engagement" -> blend tree: 0 = bored/fidget idle, 1 = attentive idle
///   trigger "Murmur"     -> sitting talking clip
///   trigger "Applaud"    -> sitting clapping clip
/// (VR Trainer > Build Audience Animator creates this controller automatically.)
/// Humanoid characters turn their head to the speaker with Animator IK (OnAnimatorIK),
/// which works for any rig; other rigs fall back to rotating the head bone.
/// </summary>
[RequireComponent(typeof(Animator))]
public class AudienceMember : MonoBehaviour, IAudienceMember
{
    [SerializeField] Transform head;              // head bone, optional
    [SerializeField, Range(0f, 1f)] float maxLookWeight = 0.6f;
    [SerializeField] AudioSource voice;
    [SerializeField] AudioClip[] murmurClips;
    [SerializeField] AudioClip[] clapClips;

    static readonly int EngagementHash = Animator.StringToHash("Engagement");
    static readonly int MurmurHash = Animator.StringToHash("Murmur");
    static readonly int ApplaudHash = Animator.StringToHash("Applaud");

    Animator anim;
    AudienceManager manager;
    Transform speaker;
    float sensitivity, offset;
    bool useIK;

    void Awake()
    {
        anim = GetComponent<Animator>();
        sensitivity = Random.Range(0.8f, 1.2f);
        offset = Random.Range(-0.1f, 0.1f);
        anim.speed = Random.Range(0.9f, 1.1f);
        useIK = anim.isHuman;
        if (head == null && anim.isHuman) head = anim.GetBoneTransform(HumanBodyBones.Head);
    }

    void Start()
    {
        manager = FindFirstObjectByType<AudienceManager>();
        if (manager != null) manager.Register(this);
        anim.Play(0, 0, Random.value); // desync idle loops
    }

    void OnDestroy()
    {
        if (manager != null) manager.Unregister(this);
    }

    void Update()
    {
        if (speaker == null && Camera.main != null) speaker = Camera.main.transform; // XR camera = user's head
        if (manager == null) return;
        float e = Mathf.Clamp01((manager.EngagementFor(this) + offset) * sensitivity);
        anim.SetFloat(EngagementHash, e, 0.3f, Time.deltaTime);
    }

    void OnAnimatorIK(int layerIndex)
    {
        // attentive members turn their head (and a little of the body) toward the user
        if (!useIK || speaker == null || manager == null) return;
        float weight = Mathf.Clamp01((manager.Engagement + offset) * sensitivity) * maxLookWeight;
        anim.SetLookAtWeight(weight, 0.1f, 1f, 0.5f, 0.6f);
        anim.SetLookAtPosition(speaker.position);
    }

    void LateUpdate()
    {
        // non-humanoid rigs: rotate the head bone directly
        if (useIK || head == null || speaker == null || manager == null) return;
        Vector3 dir = speaker.position - head.position;
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion look = Quaternion.LookRotation(dir);
        head.rotation = Quaternion.Slerp(head.rotation, look, manager.Engagement * maxLookWeight);
    }

    public void Murmur()
    {
        anim.SetTrigger(MurmurHash);
        PlayRandom(murmurClips);
    }

    public void Applaud(float delay) => StartCoroutine(ApplaudRoutine(delay));

    IEnumerator ApplaudRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        anim.SetTrigger(ApplaudHash);
        PlayRandom(clapClips);
    }

    void PlayRandom(AudioClip[] clips)
    {
        if (voice == null || clips == null || clips.Length == 0) return;
        voice.PlayOneShot(clips[Random.Range(0, clips.Length)]);
    }
}
