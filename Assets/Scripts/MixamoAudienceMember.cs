using System.Collections;
using UnityEngine;

// One Mixamo person in the audience, driven by AudienceManager.Engagement (0..1).
//  Idle (before the talk): about half the people chat (Talking), the rest wait (Attentive).
//  Listening: every person has a personal "patience". If the crowd's engagement falls below it,
//    the person gets Bored and looks away; when engagement recovers, they become Attentive again.
//    When engagement is very low, AudienceManager calls Murmur() -> short Talking to a neighbour.
//  Applause: AudienceManager calls Applaud(delay) -> staggered Clapping, then calm Attentive.
// Attentive people turn their head to the speaker with Animator IK (enable "IK Pass" on the layer).
[RequireComponent(typeof(Animator))]
public class MixamoAudienceMember : MonoBehaviour, IAudienceMember
{
    [Header("Personality (random per person)")]
    [SerializeField] Vector2 patienceRange = new Vector2(0.35f, 0.65f);
    [SerializeField] float hysteresis = 0.08f;   // stops flickering between Bored and Attentive

    [Header("Timing (seconds)")]
    [SerializeField] float murmurSeconds = 2.5f;
    [SerializeField] float clapSeconds = 5f;
    [SerializeField] float blend = 0.4f;

    [Header("Looking at the speaker")]
    [SerializeField, Range(0f, 1f)] float maxLookWeight = 0.7f;

    [Header("Optional sounds")]
    [SerializeField] AudioSource voice;
    [SerializeField] AudioClip[] murmurClips;
    [SerializeField] AudioClip[] clapClips;

    Animator anim;
    AudienceManager audience;
    Transform speaker;
    float patience, offset, sensitivity, lookWeight;
    float murmurUntil, clapUntil;
    bool bored, chatsBeforeTalk;
    string current;

    // read by AudienceBodyLanguage
    public bool IsBored => bored && current == "Bored";
    public bool IsClapping => Time.time < clapUntil;
    public bool IsTalking => Time.time < murmurUntil || current == "Talking";
    public float Engagement01 => audience == null ? 0.7f : Mathf.Clamp01((audience.EngagementFor(this) + offset) * sensitivity);

    void Awake()
    {
        anim = GetComponent<Animator>();
        anim.applyRootMotion = false;
        anim.speed = Random.Range(0.9f, 1.1f);                 // not in sync
        patience = Random.Range(patienceRange.x, patienceRange.y);
        sensitivity = Random.Range(0.85f, 1.15f);
        offset = Random.Range(-0.08f, 0.08f);
        chatsBeforeTalk = Random.value < 0.5f;
        anim.Play("Attentive", 0, Random.value);               // random start frame

        // extra moves (nod, lean, phone, hand raise...) and a unique look per seat
        if (GetComponent<AudienceBodyLanguage>() == null) gameObject.AddComponent<AudienceBodyLanguage>();
        if (GetComponent<AudienceLooks>() == null) gameObject.AddComponent<AudienceLooks>();
    }

    void Start()
    {
        audience = FindFirstObjectByType<AudienceManager>();
        if (audience != null) audience.Register(this);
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
        if (audience != null) audience.Unregister(this);
    }

        void Update()
    {
        if (speaker == null && Camera.main != null) speaker = Camera.main.transform;

        // turn the whole body to face the speaker (the old capsule seats point the other way)
        if (speaker != null)
        {
            Vector3 dir = speaker.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation,
                    Quaternion.LookRotation(dir), 2f * Time.deltaTime);
        }

        string target = ChooseAnimation();
        if (target != current)
        {
            anim.CrossFadeInFixedTime(target, blend);
            current = target;
        }
    }

    string ChooseAnimation()
    {
        if (audience == null) return "Attentive";
        if (Time.time < clapUntil) return "Clapping";

        switch (audience.Current)
        {
            case AudienceManager.State.Idle:
                return chatsBeforeTalk ? "Talking" : "Attentive";
                

            case AudienceManager.State.Applause:
                return "Attentive";                             // after clapping

            default: // Listening
                if (Time.time < murmurUntil) return "Talking";
                float e = Mathf.Clamp01((audience.EngagementFor(this) + offset) * sensitivity);
                if (bored && e > patience + hysteresis) bored = false;
                else if (!bored && e < patience - hysteresis) bored = true;
                return bored ? "Bored" : "Attentive";
        }
    }

    // Called by AudienceManager when engagement is low
    public void Murmur()
    {
        murmurUntil = Time.time + murmurSeconds * Random.Range(0.7f, 1.3f);
        PlayRandom(murmurClips);
    }

    // Called by AudienceManager when the talk ends
    public void Applaud(float delay) => StartCoroutine(ApplaudRoutine(delay));

    IEnumerator ApplaudRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        clapUntil = Time.time + clapSeconds * Random.Range(0.8f, 1.2f);
        PlayRandom(clapClips);
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (speaker == null || !anim.isHuman) return;
        float target = current == "Attentive" ? 1f : current == "Clapping" ? 0.6f : 0.15f;
        lookWeight = Mathf.MoveTowards(lookWeight, target * maxLookWeight, Time.deltaTime);
        anim.SetLookAtWeight(lookWeight, 0.15f, 1f, 0.5f, 0.6f);   // body, head, eyes
        anim.SetLookAtPosition(speaker.position);
    }

    void PlayRandom(AudioClip[] clips)
    {
        if (voice == null || clips == null || clips.Length == 0) return;
        voice.PlayOneShot(clips[Random.Range(0, clips.Length)]);
    }
}