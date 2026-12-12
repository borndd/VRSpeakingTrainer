using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Live coaching: short tips that pop up in front of the speaker during the talk, like a coach
/// whispering from the side, then shrink away.
///   "Nice pause!"          after a well-timed pause
///   "Keep going"           when a silence gets too long
///   "Look left" / ...      when one side of the audience has been ignored
///   "30 seconds left" / "Time is up"   when a talk length is set
///   "Slow down a little"   when the live pace stays above ~185 words/min
/// Can be turned off in the menu (Settings > Live tips).
/// Setup: none, it creates itself when the scene has an AudienceManager.
/// </summary>
public class CoachToasts : MonoBehaviour
{
    public static bool Enabled = true;

    [SerializeField] AudienceManager audience;
    [SerializeField] float distance = 1.25f;
    [SerializeField] float belowEyes = 0.32f;
    [SerializeField] float showSeconds = 1.8f;

    static readonly Color Green = new Color(0.30f, 0.90f, 0.55f);
    static readonly Color Yellow = new Color(1f, 0.80f, 0.25f);
    static readonly Color Blue = new Color(0.45f, 0.75f, 1f);
    static readonly Color Red = new Color(0.95f, 0.30f, 0.30f);

    class Toast { public Transform root; public float age; }
    readonly List<Toast> toasts = new List<Toast>();
    readonly float[] zoneCooldown = new float[3];
    float pauseCooldown, paceCooldown, fastSeconds;
    bool warned30, warnedOver;
    Material plateMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<CoachToasts>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        if (manager == null) return;
        new GameObject("Coach Toasts").AddComponent<CoachToasts>().audience = manager;
    }

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        if (audience == null) { enabled = false; return; }
        Enabled = PlayerPrefs.GetInt("pst.tips", 1) == 1;
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        plateMat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Lit"));
        plateMat.SetColor("_BaseColor", new Color(0.05f, 0.07f, 0.12f));

        audience.GoodPauseMade += OnGoodPause;
        audience.LongSilenceStarted += OnLongSilence;
        audience.StateChanged += OnState;
        StageDirector.DistractionHappened += OnDistraction;
    }

    void OnDistraction(string tip) => Show(tip, Yellow);

    void OnDestroy()
    {
        if (audience == null) return;
        audience.GoodPauseMade -= OnGoodPause;
        audience.LongSilenceStarted -= OnLongSilence;
        audience.StateChanged -= OnState;
        StageDirector.DistractionHappened -= OnDistraction;
    }

    void OnState(AudienceManager.State s)
    {
        warned30 = warnedOver = false;
        pauseCooldown = 0f;
        paceCooldown = 20f;
        fastSeconds = 0f;
        for (int i = 0; i < 3; i++) zoneCooldown[i] = 12f;   // no eye tips in the first seconds
        if (s != AudienceManager.State.Listening) ClearAll();
    }

    void OnGoodPause()
    {
        if (pauseCooldown > 0f) return;
        pauseCooldown = 6f;
        Show("Nice pause!", Green);
    }

    void OnLongSilence() => Show("Keep going - check your notes", Yellow);

    void Update()
    {
        float dt = Time.deltaTime;
        if (audience.Current == AudienceManager.State.Listening)
        {
            pauseCooldown -= dt;
            CheckEyeContact(dt);
            CheckTime();
            CheckPace(dt);
        }
        Animate(dt);
    }

    void CheckEyeContact(float dt)
    {
        var gaze = audience.Gaze;
        for (int z = 0; z < 3; z++)
        {
            zoneCooldown[z] -= dt;
            if (zoneCooldown[z] > 0f || gaze.SecondsSinceLook((GazeTracker.Zone)z) < gaze.NeglectAfter + 1f) continue;
            zoneCooldown[z] = 15f;
            string where = z == 0 ? "Look left" : z == 1 ? "Look at the middle" : "Look right";
            Show(where + " - they feel ignored", Blue);
            return;                                  // one tip at a time
        }
    }

    // rushing for more than 6 seconds in a row -> "slow down"
    void CheckPace(float dt)
    {
        paceCooldown -= dt;
        float wpm = audience.LiveWordsPerMinute;
        fastSeconds = wpm > 185f ? fastSeconds + dt : 0f;
        if (fastSeconds > 6f && paceCooldown <= 0f)
        {
            paceCooldown = 25f;
            fastSeconds = 0f;
            Show($"Slow down a little (~{wpm:0} words/min)", Yellow);
        }
    }

    void CheckTime()
    {
        float goal = audience.TargetSeconds;
        if (goal <= 0f) return;
        float t = audience.SessionSeconds;
        if (!warned30 && goal > 45f && t > goal - 30f) { warned30 = true; Show("30 seconds left", Yellow); }
        if (!warnedOver && t > goal) { warnedOver = true; Show("Time is up - finish your point", Red); }
    }

    // ---------- showing toasts ----------

    void Show(string text, Color color)
    {
        if (!Enabled || Camera.main == null) return;

        // only one toast on screen: an older one is pushed out quickly
        foreach (var old in toasts) old.age = Mathf.Max(old.age, showSeconds - 0.15f);

        Transform cam = Camera.main.transform;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();

        var root = new GameObject("Toast").transform;
        root.SetParent(transform, false);
        root.position = cam.position + fwd * distance - Vector3.up * belowEyes;
        root.rotation = Quaternion.LookRotation(fwd);

        var tmpGo = new GameObject("Text");
        tmpGo.transform.SetParent(root, false);
        tmpGo.transform.localPosition = new Vector3(0f, 0f, -0.006f);
        var tmp = tmpGo.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = 0.55f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.enableWordWrapping = false;
        tmp.rectTransform.sizeDelta = new Vector2(1.2f, 0.1f);
        tmp.ForceMeshUpdate();
        float width = Mathf.Max(0.2f, tmp.preferredWidth + 0.08f);

        var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(plate.GetComponent<Collider>());
        plate.transform.SetParent(root, false);
        plate.transform.localScale = new Vector3(width, 0.075f, 0.004f);
        plate.GetComponent<Renderer>().sharedMaterial = plateMat;
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);      // coloured edge on the left
        Destroy(bar.GetComponent<Collider>());
        bar.transform.SetParent(root, false);
        bar.transform.localPosition = new Vector3(-width / 2f + 0.005f, 0f, -0.003f);
        bar.transform.localScale = new Vector3(0.01f, 0.075f, 0.002f);
        var barMat = new Material(plateMat);
        barMat.SetColor("_BaseColor", color);
        bar.GetComponent<Renderer>().sharedMaterial = barMat;

        root.localScale = Vector3.zero;
        toasts.Add(new Toast { root = root });
    }

    void Animate(float dt)
    {
        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            var t = toasts[i];
            t.age += dt;
            float a = t.age, life = showSeconds;
            // pop in with a small overshoot, float up slowly, shrink away
            float scale = a < 0.25f ? EaseOutBack(a / 0.25f) : a > life - 0.25f ? Mathf.Clamp01((life - a) / 0.25f) : 1f;
            t.root.localScale = Vector3.one * scale;
            t.root.position += Vector3.up * 0.025f * dt;
            if (a >= life) { Destroy(t.root.gameObject); toasts.RemoveAt(i); }
        }
    }

    void ClearAll()
    {
        foreach (var t in toasts) Destroy(t.root.gameObject);
        toasts.Clear();
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        x = Mathf.Clamp01(x);
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
