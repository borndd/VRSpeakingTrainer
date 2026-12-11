using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Visual feedback you can see at a glance (and that looks great in a video):
///   Mood rings  - a glowing ring on the floor under every person: green = engaged, yellow = drifting, red = bored
///   Reactions   - little signs floating up above heads: "!" after a good pause, "?" after a long silence,
///                 "Zzz" over bored people
///   Confetti    - a burst of confetti for grade A, a personal best or a new badge (Celebrate())
/// Mood rings and reactions follow the "Live tips" setting (CoachToasts.Enabled).
/// Setup: none, it creates itself when the scene has an AudienceManager.
/// </summary>
public class AudienceFX : MonoBehaviour
{
    static AudienceFX instance;

    [SerializeField] AudienceManager audience;
    [SerializeField] float ringSize = 0.75f;
    [SerializeField] float zzzBelow = 0.3f;          // engagement below this can show "Zzz"

    static readonly Color Red = new Color(0.95f, 0.30f, 0.30f);
    static readonly Color Yellow = new Color(1f, 0.80f, 0.25f);
    static readonly Color Green = new Color(0.30f, 0.90f, 0.55f);
    static readonly Color Blue = new Color(0.55f, 0.75f, 1f);

    class Ring { public Component member; public Transform ring; public float shown; }
    class Floater { public Transform t; public float age, life, rise; public Vector3 baseScale; }
    class Piece { public Transform t; public Vector3 v, spin; public float age; }

    readonly List<Ring> rings = new List<Ring>();
    readonly List<Floater> floaters = new List<Floater>();
    readonly List<Piece> confetti = new List<Piece>();
    readonly Material[] moodMats = new Material[6];
    Material[] confettiMats;
    Shader shader;
    float zzzTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<AudienceFX>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        if (manager == null) return;
        new GameObject("Audience FX").AddComponent<AudienceFX>().audience = manager;
    }

    /// <summary>Confetti burst in front of the speaker.</summary>
    public static void Celebrate() { if (instance != null) instance.Burst(); }

    void Awake() => instance = this;

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        if (audience == null) { enabled = false; return; }
        shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i = 0; i < moodMats.Length; i++) moodMats[i] = Mat(Mood(i / (moodMats.Length - 1f)));
        Color[] party = { Red, Yellow, Green, Blue, new Color(0.85f, 0.45f, 1f), Color.white };
        confettiMats = new Material[party.Length];
        for (int i = 0; i < party.Length; i++) confettiMats[i] = Mat(party[i]);

        audience.StateChanged += OnState;
        audience.GoodPauseMade += OnGoodPause;
        audience.LongSilenceStarted += OnLongSilence;
    }

    void OnDestroy()
    {
        if (audience == null) return;
        audience.StateChanged -= OnState;
        audience.GoodPauseMade -= OnGoodPause;
        audience.LongSilenceStarted -= OnLongSilence;
    }

    void OnState(AudienceManager.State s)
    {
        if (s == AudienceManager.State.Listening) BuildRings();
    }

    // ---------- mood rings ----------

    void BuildRings()
    {
        foreach (var r in rings) if (r.ring != null) Destroy(r.ring.gameObject);
        rings.Clear();
        foreach (var m in audience.Members)
        {
            if (!(m is Component c) || c == null || !c.gameObject.activeInHierarchy) continue;
            float floor = c.transform.position.y;
            foreach (var rend in c.GetComponentsInChildren<Renderer>()) floor = Mathf.Min(floor, rend.bounds.min.y);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform;
            ring.name = "Mood ring";
            Destroy(ring.GetComponent<Collider>());
            ring.SetParent(transform, true);
            ring.position = new Vector3(c.transform.position.x, floor + 0.02f, c.transform.position.z);
            ring.localScale = Vector3.zero;
            var rr = ring.GetComponent<Renderer>();
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rr.sharedMaterial = moodMats[3];
            rings.Add(new Ring { member = c, ring = ring });
        }
    }

    void UpdateRings(float dt)
    {
        bool show = CoachToasts.Enabled && audience.Current == AudienceManager.State.Listening;
        float pulse = 1f + Mathf.Sin(Time.time * 2.5f) * 0.04f;
        foreach (var r in rings)
        {
            if (r.ring == null || r.member == null) continue;
            r.shown = Mathf.MoveTowards(r.shown, show ? 1f : 0f, dt * 2f);
            r.ring.gameObject.SetActive(r.shown > 0.001f);
            if (r.shown <= 0.001f) continue;
            float e = audience.EngagementFor(r.member);
            r.ring.GetComponent<Renderer>().sharedMaterial = moodMats[Mathf.RoundToInt(e * (moodMats.Length - 1))];
            float s = ringSize * r.shown * pulse;
            r.ring.localScale = new Vector3(s, 0.004f, s);
        }
    }

    // ---------- reactions ----------

    void OnGoodPause()
    {
        // a few attentive people in the front react
        int n = 0;
        foreach (var r in rings)
            if (n < 3 && r.member != null && Random.value < 0.35f && audience.EngagementFor(r.member) > 0.5f) { Pop(r.member, "!", Green); n++; }
    }

    void OnLongSilence()
    {
        int n = 0;
        foreach (var r in rings)
            if (n < 3 && r.member != null && Random.value < 0.3f) { Pop(r.member, "?", Yellow); n++; }
    }

    void UpdateZzz(float dt)
    {
        if (audience.Current != AudienceManager.State.Listening || rings.Count == 0) return;
        zzzTimer -= dt;
        if (zzzTimer > 0f) return;
        zzzTimer = Random.Range(2.5f, 5f);
        var r = rings[Random.Range(0, rings.Count)];
        if (r.member != null && audience.EngagementFor(r.member) < zzzBelow) Pop(r.member, "Zzz", Blue);
    }

    void Pop(Component member, string text, Color color)
    {
        if (!CoachToasts.Enabled || member == null) return;
        float top = member.transform.position.y + 1.3f;
        foreach (var rend in member.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, rend.bounds.max.y);
        var go = new GameObject("Reaction " + text);
        go.transform.SetParent(transform, true);
        go.transform.position = new Vector3(member.transform.position.x, top + 0.15f, member.transform.position.z);
        if (Camera.main != null)
        {
            Vector3 dir = go.transform.position - Camera.main.transform.position; dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(dir);
        }
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = text.Length > 1 ? 2.2f : 3f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = new Vector2(0.6f, 0.4f);
        floaters.Add(new Floater { t = go.transform, life = 1.8f, rise = 0.35f, baseScale = Vector3.one });
        go.transform.localScale = Vector3.zero;
    }

    void UpdateFloaters(float dt)
    {
        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var f = floaters[i];
            f.age += dt;
            float k = f.age / f.life;
            float scale = k < 0.15f ? k / 0.15f : k > 0.8f ? (1f - k) / 0.2f : 1f;
            f.t.localScale = f.baseScale * Mathf.Max(0f, scale);
            f.t.position += Vector3.up * f.rise / f.life * dt;
            if (f.age >= f.life) { Destroy(f.t.gameObject); floaters.RemoveAt(i); }
        }
    }

    // ---------- confetti ----------

    void Burst()
    {
        if (Camera.main == null) return;
        Transform cam = Camera.main.transform;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 origin = cam.position + fwd * 1.6f + Vector3.up * 0.9f;
        for (int i = 0; i < 140; i++)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            Destroy(t.GetComponent<Collider>());
            t.SetParent(transform, true);
            t.position = origin + Random.insideUnitSphere * 0.3f;
            t.localScale = new Vector3(0.025f, 0.04f, 1f);
            t.rotation = Random.rotation;
            var rend = t.GetComponent<Renderer>();
            rend.sharedMaterial = confettiMats[Random.Range(0, confettiMats.Length)];
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector3 v = Random.insideUnitSphere * 2.2f; v.y = Mathf.Abs(v.y) * 1.3f + 1.2f;
            confetti.Add(new Piece { t = t, v = v, spin = Random.insideUnitSphere * 540f });
        }
    }

    void UpdateConfetti(float dt)
    {
        for (int i = confetti.Count - 1; i >= 0; i--)
        {
            var p = confetti[i];
            p.age += dt;
            p.v += Vector3.down * 3.2f * dt;           // gentle gravity
            p.v *= 1f - 1.6f * dt;                      // air slows the paper down
            p.t.position += p.v * dt;
            p.t.Rotate(p.spin * dt, Space.Self);
            if (p.age > 3.5f) { Destroy(p.t.gameObject); confetti.RemoveAt(i); }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateRings(dt);
        UpdateZzz(dt);
        UpdateFloaters(dt);
        UpdateConfetti(dt);
    }

    static Color Mood(float v) => v < 0.5f ? Color.Lerp(Red, Yellow, v * 2f) : Color.Lerp(Yellow, Green, (v - 0.5f) * 2f);

    Material Mat(Color c)
    {
        var m = new Material(shader);
        m.SetColor("_BaseColor", c);
        if (shader.name.Contains("Unlit")) { m.SetFloat("_Cull", 0f); }   // confetti visible from both sides
        return m;
    }
}
