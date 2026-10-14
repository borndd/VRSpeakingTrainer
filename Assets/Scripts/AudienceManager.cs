using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the speaker's pacing and pauses into a single "Engagement" value (0..1)
/// that drives every audience member.
///  - Well-timed pauses (0.6–2.5 s) raise engagement.
///  - Long silences (> 4 s) lower it (audience fidgets, murmurs).
///  - Talking non-stop for too long ("rushing") slowly lowers it.
/// The Intensity slider is the comfort control: it caps how negative the audience can get,
/// so beginners can start with a friendly crowd.
/// </summary>
public class AudienceManager : MonoBehaviour
{
    public enum State { Idle, Listening, Applause }

    [SerializeField] MicInput mic;

    [Header("Comfort")]
    [Tooltip("0 = always friendly audience, 1 = full negative reactions")]
    [SerializeField, Range(0f, 1f)] float intensity = 0.5f;

    [Header("Pacing rules (seconds)")]
    [SerializeField] float goodPauseMin = 0.6f;
    [SerializeField] float goodPauseMax = 2.5f;
    [SerializeField] float longPause = 4f;
    [SerializeField] float rushingTime = 30f;

    [Header("Response")]
    [SerializeField] float goodPauseBonus = 0.08f;
    [SerializeField] float longPauseDrop = 0.06f;  // per second
    [SerializeField] float rushingDrop = 0.02f;    // per second
    [SerializeField] float smoothing = 0.4f;       // how fast Engagement follows target
    [SerializeField] float murmurBelow = 0.4f;

    public float Engagement { get; private set; } = 0.7f;
    public State Current { get; private set; } = State.Idle;
    public float Intensity { get => intensity; set => intensity = Mathf.Clamp01(value); }

    public event Action<State> StateChanged;

    readonly List<AudienceMember> members = new List<AudienceMember>();
    float target = 0.7f;
    float silenceTimer, speakTimer;
    bool wasSpeaking;

    public void Register(AudienceMember m) { if (!members.Contains(m)) members.Add(m); }
    public void Unregister(AudienceMember m) => members.Remove(m);

    public void StartSession()
    {
        Engagement = target = 0.7f;
        silenceTimer = speakTimer = 0f;
        SetState(State.Listening);
    }

    public void EndSession()
    {
        SetState(State.Applause);
        foreach (var m in members) m.Applaud(UnityEngine.Random.Range(0f, 0.6f));
    }

    void Update()
    {
        if (Current != State.Listening || mic == null) return;

        float dt = Time.deltaTime;
        bool speaking = mic.IsSpeaking;

        if (speaking)
        {
            if (!wasSpeaking && silenceTimer >= goodPauseMin)
            {
                // a pause just ended
                if (silenceTimer <= goodPauseMax) target += goodPauseBonus;
                speakTimer = 0f; // any real pause resets the "rushing" timer
            }
            speakTimer += dt;
            silenceTimer = 0f;
            if (speakTimer > rushingTime) target -= rushingDrop * dt;
        }
        else
        {
            silenceTimer += dt;
            if (silenceTimer > longPause) target -= longPauseDrop * dt;
        }

        // comfort floor: lower intensity -> audience never drops too low
        target = Mathf.Clamp(target, 1f - intensity, 1f);
        Engagement = Mathf.MoveTowards(Engagement, target, smoothing * dt);
        wasSpeaking = speaking;

        TryMurmur(dt);
    }

    void TryMurmur(float dt)
    {
        if (Engagement >= murmurBelow || members.Count == 0) return;
        float chancePerSecond = (murmurBelow - Engagement) * 2f * intensity;
        if (UnityEngine.Random.value < chancePerSecond * dt)
            members[UnityEngine.Random.Range(0, members.Count)].Murmur();
    }

    void SetState(State s)
    {
        Current = s;
        StateChanged?.Invoke(s);
    }
}
