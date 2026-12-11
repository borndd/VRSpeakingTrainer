using UnityEngine;

/// <summary>
/// Atmosphere of the hall:
///   - quiet room tone all the time (a real hall is never fully silent)
///   - during the talk, now and then someone in the audience coughs (more often when they're bored)
///   - a warm spotlight fades in on the speaker when the talk starts and fades out at the end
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

    Light spot;
    float nextCough;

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

        var room = gameObject.AddComponent<AudioSource>();
        room.clip = SoundBank.RoomTone;
        room.loop = true;
        room.volume = roomToneVolume;
        room.spatialBlend = 0f;
        room.Play();

        // make the clips now, not in the middle of the talk
        _ = SoundBank.Coughs;
        _ = SoundBank.Claps;
        _ = SoundBank.Murmurs;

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
