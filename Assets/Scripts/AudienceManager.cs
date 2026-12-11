using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns the speaker's pacing and pauses into a single "Engagement" value (0..1)
/// that drives every audience member.
///  - Well-timed pauses (0.6–2.5 s) raise engagement.
///  - Long silences (> 4 s) lower it (audience fidgets, murmurs).
///  - Talking non-stop for too long ("rushing") slowly lowers it.
/// The Intensity setting is the comfort control: it caps how negative the audience can get,
/// so beginners can start with a friendly crowd (Week 13 comfort).
/// It also collects simple session statistics for the end-of-talk feedback.
/// </summary>
public class AudienceManager : MonoBehaviour
{
    public enum State { Idle, Listening, Questions, Applause }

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

    [Header("Eye contact")]
    [SerializeField] bool eyeContact = true;
    [Tooltip("Overall engagement lost per second when the whole audience is ignored")]
    [SerializeField] float neglectDrop = 0.03f;

    public float Engagement { get; private set; } = 0.7f;
    public State Current { get; private set; } = State.Idle;
    public float Intensity { get => intensity; set => intensity = Mathf.Clamp01(value); }
    public MicInput Mic => mic;

    // session statistics (shown on the HUD after the talk)
    public float SessionSeconds { get; private set; }
    public int GoodPauses { get; private set; }
    public int LongPauses { get; private set; }
    public float CurrentSilence => silenceTimer;
    public float AverageEngagement => SessionSeconds > 0f ? engagementSum / SessionSeconds : Engagement;

    // engagement once per second (for the graph on the report page) and when long silences happened
    public List<float> Timeline { get; } = new List<float>();
    public List<float> LongPauseTimes { get; } = new List<float>();
    float sampleTimer;

    // talk length goal set in the start menu (0 = no limit). The stage monitor shows "1:23 / 5:00".
    public float TargetSeconds { get; set; }

    public event Action<State> StateChanged;
    public event Action GoodPauseMade;          // for live coaching tips
    public event Action LongSilenceStarted;

    public IReadOnlyList<IAudienceMember> Members => members;

    // ---- voice feedback (from MicInput.Voice) ----
    public VoiceAnalyzer Voice => mic != null ? mic.Voice : null;
    public float WordsPerMinute => Voice != null ? Voice.WordsPerMinute(SessionSeconds) : 0f;
    public string PaceLabel => WordsPerMinute <= 0f ? "-" : WordsPerMinute < 105f ? "Slow" : WordsPerMinute > 175f ? "Fast" : "Good";
    public string VarietyLabel => Voice == null || Voice.PitchSamples < 30 ? "-" : Voice.PitchVariety < 1.8f ? "Flat" : "Lively";
    public string VolumeLabel => Voice == null || Voice.VoicedSeconds < 3f || mic == null ? "-"
        : Voice.SpeakingLevel < mic.SpeakThreshold * 2f ? "Quiet" : "Good";

    /// <summary>Where the speaker looks (Left / Center / Right / Notes / Away) and the eye contact score.</summary>
    public GazeTracker Gaze { get; } = new GazeTracker();

    /// <summary>
    /// Engagement for one audience member: the shared value minus a penalty if the speaker
    /// has ignored that member's side of the room. Audience members call this instead of Engagement.
    /// </summary>
    public float EngagementFor(Component member)
    {
        if (!eyeContact || Current != State.Listening) return Engagement;
        float strength = 0.4f + 0.6f * intensity;      // friendly audience forgives more
        return Mathf.Clamp01(Engagement - Gaze.PenaltyFor(member) * strength);
    }

    readonly List<IAudienceMember> members = new List<IAudienceMember>();
    float target = 0.7f;
    float silenceTimer, speakTimer, engagementSum;
    bool wasSpeaking, longCounted;

    static readonly float[] IntensityLevels = { 0.25f, 0.5f, 0.85f };
    public static readonly string[] IntensityNames = { "Friendly", "Normal", "Strict" };

    public string IntensityLabel
    {
        get
        {
            int best = 0;
            for (int i = 1; i < IntensityLevels.Length; i++)
                if (Mathf.Abs(IntensityLevels[i] - intensity) < Mathf.Abs(IntensityLevels[best] - intensity)) best = i;
            return IntensityNames[best];
        }
    }

    public int IntensityIndex => Array.IndexOf(IntensityNames, IntensityLabel);

    public void SetIntensityIndex(int i) => intensity = IntensityLevels[Mathf.Clamp(i, 0, IntensityLevels.Length - 1)];

    public void CycleIntensity() => SetIntensityIndex((IntensityIndex + 1) % IntensityLevels.Length);

    /// <summary>
    /// Shows only part of the audience (0..1). The people closest to the speaker stay,
    /// so a "small" audience fills the front rows instead of random empty seats.
    /// </summary>
    public void SetAudienceSize(float fraction)
    {
        Vector3 from = Camera.main != null ? Camera.main.transform.position : transform.position;
        var sorted = new List<IAudienceMember>(members);
        sorted.RemoveAll(m => !(m is Component c) || c == null || !InRoom(m));   // only people in this room
        sorted.Sort((a, b) => Dist(a, from).CompareTo(Dist(b, from)));
        int keep = Mathf.CeilToInt(sorted.Count * Mathf.Clamp01(fraction));
        keep = Mathf.Max(keep, Mathf.Min(3, sorted.Count));     // never fewer than 3 (a whole interview panel)
        for (int i = 0; i < sorted.Count; i++)
            ((Component)sorted[i]).gameObject.SetActive(i < keep);
    }

    static float Dist(IAudienceMember m, Vector3 p) => (((Component)m).transform.position - p).sqrMagnitude;

    // hidden members (small audience) must not murmur or clap
    static bool IsVisible(IAudienceMember m) => m is Component c && c != null && c.gameObject.activeInHierarchy;

    /// <summary>Which members belong to the current room (set by PracticeRooms). Null = everyone.</summary>
    public Func<Component, bool> MemberFilter { get; set; }

    /// <summary>True while the player is outside (campus): talks can't start.</summary>
    public bool Locked { get; set; }

    bool InRoom(IAudienceMember m) => MemberFilter == null || (m is Component c && c != null && MemberFilter(c));

    public void Register(IAudienceMember m) { if (m != null && !members.Contains(m)) members.Add(m); }
    public void Unregister(IAudienceMember m) => members.Remove(m);

    public void StartSession()
    {
        if (Locked) return;
        Engagement = target = 0.7f;
        silenceTimer = speakTimer = 0f;
        SessionSeconds = engagementSum = 0f;
        GoodPauses = LongPauses = 0;
        Timeline.Clear();
        LongPauseTimes.Clear();
        sampleTimer = 0f;
        wasSpeaking = longCounted = false;

        var visible = new List<Component>();
        foreach (var m in members) if (IsVisible(m)) visible.Add((Component)m);
        Vector3 head = Camera.main != null ? Camera.main.transform.position : transform.position;
        Gaze.Begin(head, visible);
        if (mic != null) mic.BeginAnalysis();

        SetState(State.Listening);
    }

    /// <summary>How many audience questions follow the talk (0 = straight to applause). Set in the menu.</summary>
    public int QuestionCount { get; set; }

    public void EndSession()
    {
        if (Current != State.Listening) return;
        if (mic != null) mic.EndAnalysis();
        if (QuestionCount > 0) SetState(State.Questions);   // QuestionTime runs the Q&A, then calls FinishQuestions
        else BeginApplause();
    }

    public void FinishQuestions()
    {
        if (Current == State.Questions) BeginApplause();
    }

    void BeginApplause()
    {
        SetState(State.Applause);
        foreach (var m in members)
            if (IsVisible(m)) m.Applaud(UnityEngine.Random.Range(0f, 0.6f));
    }

    /// <summary>Live words per minute over the last 15 s (0 = not enough speech yet).</summary>
    public float LiveWordsPerMinute => Voice != null ? Voice.RecentWordsPerMinute() : 0f;

    void Update()
    {
        if (Current != State.Listening || mic == null) return;

        float dt = Time.deltaTime;
        bool speaking = mic.IsSpeaking;
        SessionSeconds += dt;

        if (speaking)
        {
            if (!wasSpeaking && silenceTimer >= goodPauseMin)
            {
                // a pause just ended
                if (silenceTimer <= goodPauseMax) { target += goodPauseBonus; GoodPauses++; GoodPauseMade?.Invoke(); }
                speakTimer = 0f; // any real pause resets the "rushing" timer
            }
            speakTimer += dt;
            silenceTimer = 0f;
            longCounted = false;
            if (speakTimer > rushingTime) target -= rushingDrop * dt;
        }
        else
        {
            silenceTimer += dt;
            if (silenceTimer > longPause)
            {
                target -= longPauseDrop * dt;
                if (!longCounted) { LongPauses++; longCounted = true; LongPauseTimes.Add(SessionSeconds); LongSilenceStarted?.Invoke(); }
            }
        }

        // eye contact: track where the head points; ignored parts of the room lower engagement
        if (eyeContact && Camera.main != null)
        {
            Gaze.Tick(Camera.main.transform.forward, dt);
            target -= neglectDrop * Gaze.NeglectedShare * dt;
        }

        // comfort floor: lower intensity -> audience never drops too low
        target = Mathf.Clamp(target, 1f - intensity, 1f);
        Engagement = Mathf.MoveTowards(Engagement, target, smoothing * dt);
        engagementSum += Engagement * dt;
        sampleTimer += dt;
        if (sampleTimer >= 1f) { sampleTimer -= 1f; Timeline.Add(Engagement); }
        wasSpeaking = speaking;

        TryMurmur(dt);
    }

    void TryMurmur(float dt)
    {
        if (Engagement >= murmurBelow || members.Count == 0) return;
        float chancePerSecond = (murmurBelow - Engagement) * 2f * intensity;
        if (UnityEngine.Random.value < chancePerSecond * dt)
        {
            var m = members[UnityEngine.Random.Range(0, members.Count)];
            if (IsVisible(m)) m.Murmur();
        }
    }

    void SetState(State s)
    {
        Current = s;
        StateChanged?.Invoke(s);
    }
}
