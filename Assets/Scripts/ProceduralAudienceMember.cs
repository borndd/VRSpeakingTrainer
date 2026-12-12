using System.Collections;
using UnityEngine;

/// <summary>
/// A simple seated audience figure built from primitives and animated in code.
/// Body language follows AudienceManager.Engagement:
///  - engaged: leans forward, looks at the speaker
///  - bored: slouches, sways, glances away or looks down at a "phone"
///  - Murmur(): turns to a neighbour and "talks"
///  - Applaud(): claps
/// Each figure has its own random timing so the crowd never moves in sync
/// (believable behaviour, Week 3 perception).
/// </summary>
public class ProceduralAudienceMember : MonoBehaviour, IAudienceMember
{
    public Transform torso;
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;
    public AudioSource voice;
    public AudioClip[] murmurClips;
    public AudioClip[] clapClips;

    AudienceManager manager;
    Transform speaker;

    float sensitivity, offset, phase;
    float engagement = 0.7f;
    float nextGlance, glanceUntil, murmurUntil, clapUntil;
    bool phoneCheck;
    int murmurSide;
    Vector3 glanceDir, lRest, rRest;
    Quaternion torsoRest, headRest;

    void Awake()
    {
        sensitivity = Random.Range(0.8f, 1.2f);
        offset = Random.Range(-0.12f, 0.12f);
        phase = Random.value * 20f;
        murmurSide = Random.value < 0.5f ? -1 : 1;
        if (torso) torsoRest = torso.localRotation;
        if (head) headRest = head.localRotation;
        if (leftHand) lRest = leftHand.localPosition;
        if (rightHand) rRest = rightHand.localPosition;
        nextGlance = Time.time + Random.Range(1f, 5f);
    }

    void Start()
    {
        manager = FindFirstObjectByType<AudienceManager>();
        if (manager != null) manager.Register(this);
        // no sound files assigned? use the sounds generated in code
        if (murmurClips == null || murmurClips.Length == 0) murmurClips = SoundBank.Murmurs;
        if (clapClips == null || clapClips.Length == 0) clapClips = SoundBank.Claps;
        if (voice == null)
        {
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;            // 3D: the sound comes from this seat
            voice.minDistance = 1.5f;
            voice.maxDistance = 25f;
            voice.rolloffMode = AudioRolloffMode.Linear;
        }
    }

    void OnDestroy()
    {
        if (manager != null) manager.Unregister(this);
    }

    void Update()
    {
        if (torso == null || head == null) return;
        if (speaker == null && Camera.main != null) speaker = Camera.main.transform; // XR camera = user's head

        float target = manager != null ? Mathf.Clamp01((manager.EngagementFor(this) + offset) * sensitivity) : 0.7f;
        engagement = Mathf.Lerp(engagement, target, Time.deltaTime * 1.5f);
        float e = engagement;
        float t = Time.time + phase;
        float now = Time.time;

        // decide on a new glance away (more likely when bored)
        if (now > nextGlance)
        {
            if (Random.value > e)
            {
                glanceUntil = now + Random.Range(1.5f, 4f);
                phoneCheck = Random.value < 0.5f;
                glanceDir = phoneCheck
                    ? new Vector3(0f, -1f, 0.7f)
                    : new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 0.3f), 0.4f);
            }
            nextGlance = now + Random.Range(2f, 6f) * (0.5f + e);
        }
        bool glancing = now < glanceUntil;
        bool murmuring = now < murmurUntil;
        bool clapping = now < clapUntil;

        // torso: lean forward when engaged, slouch back when bored, plus breathing and fidget sway
        float lean = Mathf.Lerp(-10f, 7f, e) + Mathf.Sin(t * 1.3f) * 1.2f;
        float sway = (1f - e) * Mathf.Sin(t * 0.7f) * 7f;
        torso.localRotation = Quaternion.Slerp(torso.localRotation, torsoRest * Quaternion.Euler(lean, 0f, sway), Time.deltaTime * 3f);

        // head
        Quaternion look = headRest;
        if (murmuring)
            look = headRest * Quaternion.Euler(Mathf.Sin(t * 9f) * 5f, 65f * murmurSide, 0f);
        else if (glancing)
            look = Quaternion.LookRotation(glanceDir.normalized, Vector3.up);
        else if (speaker != null && head.parent != null)
        {
            Vector3 dir = speaker.position - head.position;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion toSpeaker = Quaternion.Inverse(head.parent.rotation) * Quaternion.LookRotation(dir, Vector3.up);
                look = Quaternion.Slerp(headRest, toSpeaker, Mathf.Lerp(0.3f, 1f, e));
            }
        }
        head.localRotation = Quaternion.Slerp(head.localRotation, look, Time.deltaTime * 4f);

        // hands
        if (leftHand != null && rightHand != null)
        {
            Vector3 l = lRest, r = rRest;
            if (clapping)
            {
                float c = Mathf.Abs(Mathf.Sin(t * 12f));
                Vector3 mid = (lRest + rRest) * 0.5f + new Vector3(0f, 0.22f, 0.15f);
                l = Vector3.Lerp(mid + new Vector3(-0.03f, 0f, 0f), mid + new Vector3(-0.15f, 0f, 0f), c);
                r = Vector3.Lerp(mid + new Vector3(0.03f, 0f, 0f), mid + new Vector3(0.15f, 0f, 0f), c);
            }
            else if (glancing && phoneCheck)
            {
                l = lRest + new Vector3(0.1f, 0.2f, 0.18f);
                r = rRest + new Vector3(-0.1f, 0.22f, 0.18f);
            }
            float k = clapping ? 30f : 8f;
            leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, l, Time.deltaTime * k);
            rightHand.localPosition = Vector3.Lerp(rightHand.localPosition, r, Time.deltaTime * k);
        }
    }

    public void Murmur()
    {
        murmurUntil = Time.time + Random.Range(1.5f, 2.5f);
        PlayRandom(murmurClips);
    }

    public void Applaud(float delay) => StartCoroutine(ApplaudRoutine(delay));

    IEnumerator ApplaudRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        clapUntil = Time.time + Random.Range(2.5f, 4f);
        engagement = 1f;
        PlayRandom(clapClips);
    }

    void PlayRandom(AudioClip[] clips)
    {
        if (voice == null || clips == null || clips.Length == 0) return;
        voice.PlayOneShot(clips[Random.Range(0, clips.Length)]);
    }
}
