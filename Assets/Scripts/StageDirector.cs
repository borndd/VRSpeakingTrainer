using UnityEngine;

/// <summary>
/// Atmosphere of the hall:
///   - quiet room tone all the time (a real hall is never fully silent)
///   - during the talk, now and then someone in the audience coughs (more often when they're bored)
///   - a warm spotlight fades in on the speaker when the talk starts and fades out at the end
///   - distractions (exposure training): a phone rings in the audience, a door bangs, people whisper.
///     How often depends on the audience mood: none for Friendly, sometimes for Normal, often for Strict.
///     A distraction counts as "handled" if the speaker keeps talking (speaks again within 4 s).
/// Setup: none, it creates itself when the scene has an AudienceManager (like StartMenu).
/// </summary>
public class StageDirector : MonoBehaviour
{
    [SerializeField] AudienceManager audience;

    [Header("Room")]
    [SerializeField, Range(0f, 1f)] float roomToneVolume = 0.12f;
    [SerializeField] Vector2 coughEverySeconds = new Vector2(9f, 25f);

    [Header("Spotlight")]
    [SerializeField] bool spotlight = true;
    [SerializeField] float spotIntensity = 4f;
    [SerializeField] Color spotColor = new Color(1f, 0.93f, 0.82f);
    [SerializeField] float spotHeight = 3.2f;

    [Header("Distractions")]
    [SerializeField] Vector2 normalEverySeconds = new Vector2(60f, 110f);
    [SerializeField] Vector2 strictEverySeconds = new Vector2(30f, 55f);

    public static int DistractionsTotal { get; private set; }
    public static int DistractionsHandled { get; private set; }
    public static event System.Action<string> DistractionHappened;   // for the live coach

    /// <summary>Per-room settings, set by PracticeRooms.</summary>
    public float SpotIntensity { get => spotIntensity; set => spotIntensity = value; }
    public void SetRoomTone(float volume) { if (room != null) room.volume = volume; }

    AudioSource room;
    Light spot;
    float nextCough, nextDistraction, distractionAt = -1f;
    bool distractionResolved = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<StageDirector>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        if (manager == null) return;
        new GameObject("Stage Director").AddComponent<StageDirector>().audience = manager;
    }

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        if (audience == null) { enabled = false; return; }

        room = gameObject.AddComponent<AudioSource>();
        room.clip = SoundBank.RoomTone;
        room.loop = true;
        room.volume = roomToneVolume;
        room.spatialBlend = 0f;
        room.Play();

        // make the clips now, not in the middle of the talk
        _ = SoundBank.Coughs;
        _ = SoundBank.Claps;
        _ = SoundBank.Murmurs;
        _ = SoundBank.Ringtone;
        _ = SoundBank.DoorBang;

        if (spotlight)
        {
            spot = new GameObject("Speaker Spotlight").AddComponent<Light>();
            spot.transform.SetParent(transform, false);
            spot.type = LightType.Spot;
            spot.color = spotColor;
            spot.range = spotHeight + 3f;
            spot.spotAngle = 50f;
            spot.innerSpotAngle = 25f;
            spot.shadows = LightShadows.None;
            spot.intensity = 0f;
            spot.enabled = false;
        }
        audience.StateChanged += OnState;
    }

    void OnDestroy()
    {
        if (audience != null) audience.StateChanged -= OnState;
    }

    void OnState(AudienceManager.State s)
    {
        if (s == AudienceManager.State.Listening)
        {
            nextCough = Time.time + Random.Range(coughEverySeconds.x, coughEverySeconds.y);
            DistractionsTotal = DistractionsHandled = 0;
            distractionResolved = true;
            ScheduleDistraction(first: true);
            // hang the light above the speaker, pointing at their feet
            if (spot != null && Camera.main != null)
            {
                Vector3 head = Camera.main.transform.position;
                spot.transform.position = head + Vector3.up * (spotHeight - 1.6f) - Camera.main.transform.forward * 0.5f;
                spot.transform.LookAt(head - Vector3.up * 1.6f);
            }
        }
    }

    void Update()
    {
        bool live = audience.Current == AudienceManager.State.Listening;
        if (live) UpdateDistractions();

        if (spot != null)
        {
            float target = live ? spotIntensity : 0f;
            spot.intensity = Mathf.MoveTowards(spot.intensity, target, spotIntensity * Time.deltaTime / 1.2f);
            spot.enabled = spot.intensity > 0.01f;
        }

        if (live && Time.time > nextCough)
        {
            Cough();
            // bored audiences cough more
            float boredom = 1f - audience.Engagement;
            nextCough = Time.time + Random.Range(coughEverySeconds.x, coughEverySeconds.y) * Mathf.Lerp(1f, 0.4f, boredom);
        }
    }

    // ---------- distractions ----------

    void ScheduleDistraction(bool first = false)
    {
        int mood = audience.IntensityIndex;          // 0 Friendly, 1 Normal, 2 Strict
        if (mood == 0) { nextDistraction = float.MaxValue; return; }
        Vector2 range = mood == 2 ? strictEverySeconds : normalEverySeconds;
        float wait = Random.Range(range.x, range.y);
        nextDistraction = Time.time + (first ? Mathf.Max(20f, wait * 0.6f) : wait);   // never in the first 20 s
    }

    void UpdateDistractions()
    {
        // was the last one handled? The speaker must speak again soon after it
        if (!distractionResolved)
        {
            float since = Time.time - distractionAt;
            MicInput mic = audience.Mic;
            if (since > 0.6f && mic != null && mic.IsSpeaking && since < 4f) { distractionResolved = true; DistractionsHandled++; }
            else if (since >= 4f) { distractionResolved = true; DistractionHappened?.Invoke("Stay calm and continue"); }
        }

        if (Time.time < nextDistraction) return;
        ScheduleDistraction();
        Component m = RandomVisibleMember();
        if (m == null) return;

        int kind = Random.Range(0, 3);
        Vector3 pos = m.transform.position + Vector3.up * 1.0f;
        if (kind == 0)
            AudioSource.PlayClipAtPoint(SoundBank.Ringtone, pos, 0.55f);                 // phone in the audience
        else if (kind == 1)
        {
            // door somewhere at the side of the hall
            Transform head = Camera.main != null ? Camera.main.transform : transform;
            Vector3 side = Vector3.Cross(Vector3.up, head.forward).normalized * (Random.value < 0.5f ? -1f : 1f);
            AudioSource.PlayClipAtPoint(SoundBank.DoorBang, head.position + side * 6f + head.forward * 4f, 0.8f);
        }
        else
        {
            // two neighbours whispering
            var clips = SoundBank.Murmurs;
            AudioSource.PlayClipAtPoint(clips[Random.Range(0, clips.Length)], pos, 0.7f);
            AudioSource.PlayClipAtPoint(clips[Random.Range(0, clips.Length)], pos + Vector3.right * 0.6f, 0.6f);
        }
        DistractionsTotal++;
        distractionAt = Time.time;
        distractionResolved = false;
    }

    Component RandomVisibleMember()
    {
        var members = audience.Members;
        for (int tries = 0; tries < 8 && members.Count > 0; tries++)
        {
            var c = members[Random.Range(0, members.Count)] as Component;
            if (c != null && c.gameObject.activeInHierarchy) return c;
        }
        return null;
    }

    void Cough()
    {
        var members = audience.Members;
        if (members.Count == 0) return;
        var m = members[Random.Range(0, members.Count)] as Component;
        if (m == null || !m.gameObject.activeInHierarchy) return;
        var clips = SoundBank.Coughs;
        AudioSource.PlayClipAtPoint(clips[Random.Range(0, clips.Length)], m.transform.position + Vector3.up * 1.1f, 0.45f);
    }
}
