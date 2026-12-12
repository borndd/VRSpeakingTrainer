using TMPro;
using UnityEngine;

// Stage "confidence monitor": a TV on a stand in front of the speaker, angled up towards them.
//  READY : how to start, comfort level, microphone status
//  LIVE  : big timer, engagement gauge (red -> yellow -> green), mic indicator, current pause
//  RESULTS (after the talk): cards for time, engagement, good pauses, long silences + grade A-D + one tip
// Setup: empty GameObject on the stage floor where the monitor should stand -> add this script. Built from code.
public class StageMonitor : MonoBehaviour
{
    [SerializeField] AudienceManager audience;

    [Header("Look")]
    [SerializeField] Vector2 screenSize = new Vector2(0.9f, 0.55f);
    [SerializeField] float standHeight = 0.55f;
    [SerializeField] float tiltDegrees = 35f;
    [SerializeField] Color screenColor = new Color(0.04f, 0.06f, 0.10f);

    static readonly Color Red = new Color(0.95f, 0.30f, 0.30f);
    static readonly Color Yellow = new Color(1f, 0.80f, 0.25f);
    static readonly Color Green = new Color(0.30f, 0.90f, 0.55f);
    static readonly Color Grey = new Color(0.60f, 0.63f, 0.70f);
    static readonly Color Accent = new Color(0.45f, 0.75f, 1f);

    const float ZDisplay = -0.021f, ZBack = -0.023f, ZFill = -0.0245f, ZText = -0.026f;

    Shader shader;
    Transform barFill;
    Material fillMat, micMat;
    TextMeshPro header, timer, engagement, micText, pauseText, footer, gradeText, tipText;
    readonly TextMeshPro[] cardValues = new TextMeshPro[5];
    GameObject liveGroup, resultGroup;
    float barWidth, barHeight;

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        FaceSpeaker();
        Build();
    }

    // turn the monitor so its screen faces the speaker (the VR camera)
    void FaceSpeaker()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 dir = transform.position - cam.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
    }

    void Build()
    {
        float w = screenSize.x, h = screenSize.y;
        Material dark = Mat(new Color(0.06f, 0.06f, 0.07f));

        // stand
        Box("Base", transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.45f, 0.03f, 0.28f), dark);
        Box("Stand", transform, new Vector3(0f, standHeight / 2f, 0f), new Vector3(0.06f, standHeight, 0.06f), dark);

        // screen, tilted up towards the speaker around its bottom edge
        Transform hinge = new GameObject("Screen").transform;
        hinge.SetParent(transform, false);
        hinge.localPosition = new Vector3(0f, standHeight, 0f);
        hinge.localRotation = Quaternion.Euler(tiltDegrees, 0f, 0f);
        Transform face = new GameObject("Face").transform;
        face.SetParent(hinge, false);
        face.localPosition = new Vector3(0f, h / 2f + 0.02f, 0f);

        Box("Bezel", face, Vector3.zero, new Vector3(w + 0.05f, h + 0.05f, 0.04f), dark);
        Box("Display", face, new Vector3(0f, 0f, ZDisplay), new Vector3(w, h, 0.002f), Mat(screenColor));

        // header row (always visible)
        header = Txt("Header", face, new Vector3(-w * 0.24f, h * 0.38f), new Vector2(w * 0.44f, h * 0.11f), TextAlignmentOptions.Left);
        timer  = Txt("Timer",  face, new Vector3( w * 0.24f, h * 0.36f), new Vector2(w * 0.44f, h * 0.17f), TextAlignmentOptions.Right);
        footer = Txt("Footer", face, new Vector3(0f, -h * 0.40f), new Vector2(w * 0.90f, h * 0.07f), TextAlignmentOptions.Center);

        // LIVE / READY group
        liveGroup = new GameObject("Live");
        liveGroup.transform.SetParent(face, false);
        Transform live = liveGroup.transform;
        engagement = Txt("Engagement", live, new Vector3(0f, h * 0.14f), new Vector2(w * 0.90f, h * 0.15f), TextAlignmentOptions.Center);
        barWidth = w * 0.86f; barHeight = h * 0.07f;
        Box("BarBack", live, new Vector3(0f, -h * 0.03f, ZBack), new Vector3(barWidth, barHeight, 0.002f), Mat(new Color(0.15f, 0.17f, 0.22f)));
        fillMat = Mat(Green);
        barFill = Box("BarFill", live, new Vector3(0f, -h * 0.03f, ZFill), new Vector3(barWidth, barHeight, 0.002f), fillMat).transform;
        micMat = Mat(Grey);
        Box("MicDot", live, new Vector3(-w * 0.41f, -h * 0.21f, ZFill), new Vector3(h * 0.06f, h * 0.06f, 0.002f), micMat);
        micText   = Txt("Mic",   live, new Vector3(-w * 0.21f, -h * 0.21f), new Vector2(w * 0.32f, h * 0.08f), TextAlignmentOptions.Left);
        pauseText = Txt("Pause", live, new Vector3( w * 0.22f, -h * 0.21f), new Vector2(w * 0.40f, h * 0.08f), TextAlignmentOptions.Right);

        // RESULTS group
        resultGroup = new GameObject("Results");
        resultGroup.transform.SetParent(face, false);
        Transform res = resultGroup.transform;
        string[] labels = { "Time", "Engagement", "Good pauses", "Long silences", "Eye contact" };
        float cw = w * 0.168f;
        for (int i = 0; i < labels.Length; i++)
        {
            float x = -w * 0.368f + i * w * 0.184f;
            Box("Card" + i, res, new Vector3(x, h * 0.08f, ZBack), new Vector3(cw, h * 0.30f, 0.002f), Mat(new Color(0.10f, 0.13f, 0.20f)));
            cardValues[i] = Txt("Value" + i, res, new Vector3(x, h * 0.13f), new Vector2(cw * 0.9f, h * 0.14f), TextAlignmentOptions.Center);
            TextMeshPro label = Txt("Label" + i, res, new Vector3(x, 0f), new Vector2(cw * 0.9f, h * 0.06f), TextAlignmentOptions.Center);
            label.text = labels[i];
            label.color = Grey;
        }
        gradeText = Txt("Grade", res, new Vector3(-w * 0.36f, -h * 0.20f), new Vector2(w * 0.16f, h * 0.20f), TextAlignmentOptions.Center);
        tipText   = Txt("Tip",   res, new Vector3( w * 0.10f, -h * 0.20f), new Vector2(w * 0.68f, h * 0.13f), TextAlignmentOptions.Left);
    }

    void Update()
    {
        if (audience == null || header == null) return;

        AudienceManager.State state = audience.Current;
        bool results = state == AudienceManager.State.Applause;
        liveGroup.SetActive(!results);
        resultGroup.SetActive(results);
        float goal = audience.TargetSeconds;
        timer.text = goal > 0f ? $"{FormatTime(audience.SessionSeconds)} <size=60%><color=#9AA1B3>/ {FormatTime(goal)}</color></size>"
                               : FormatTime(audience.SessionSeconds);

        if (state == AudienceManager.State.Idle)
        {
            header.text = "READY"; header.color = Accent;
            timer.color = Grey;
            engagement.text = "Choose Start in the menu"; engagement.color = Color.white;
            SetBar(0f);
            footer.text = $"Comfort: {audience.IntensityLabel}   X (F3) to change";
        }
        else if (state == AudienceManager.State.Listening)
        {
            float e = audience.Engagement;
            header.text = "<color=#F24D4D>●</color> LIVE"; header.color = Color.white;
            timer.color = TimeColor(audience.SessionSeconds, goal, Color.white);
            engagement.text = $"Engagement {Mathf.RoundToInt(e * 100f)}%";
            engagement.color = Gauge(e);
            SetBar(e);
            footer.text = $"Looking: {LookName(audience.Gaze.Current)}    Comfort: {audience.IntensityLabel}    B (F2) to end";
        }
        else if (state == AudienceManager.State.Questions)
        {
            header.text = "Q & A"; header.color = Yellow;
            timer.color = Grey;
            engagement.text = "Answer the question"; engagement.color = Color.white;
            SetBar(audience.Engagement);
            footer.text = "B (F2) = next question";
        }
        else // results
        {
            float avg = audience.AverageEngagement;
            header.text = "RESULTS"; header.color = Yellow;
            timer.color = Grey;
            cardValues[0].text = FormatTime(audience.SessionSeconds);
            cardValues[0].color = TimeColor(audience.SessionSeconds, goal, Color.white);
            cardValues[1].text = $"{Mathf.RoundToInt(avg * 100f)}%";
            cardValues[1].color = Gauge(avg);
            cardValues[2].text = audience.GoodPauses.ToString();
            cardValues[2].color = Green;
            cardValues[3].text = audience.LongPauses.ToString();
            cardValues[3].color = audience.LongPauses > 2 ? Red : Color.white;
            float eye = audience.Gaze.Score;
            cardValues[4].text = $"{Mathf.RoundToInt(eye * 100f)}%";
            cardValues[4].color = Gauge(eye);
            string grade = avg >= 0.8f ? "A" : avg >= 0.65f ? "B" : avg >= 0.5f ? "C" : "D";
            gradeText.text = grade;
            gradeText.color = grade == "A" ? Green : grade == "B" ? Accent : grade == "C" ? Yellow : Red;
            tipText.text = Tip(avg);
            footer.text = "Press A (F1) to try again";
        }

        // microphone and pause (live and ready screens)
        MicInput mic = audience.Mic;
        bool hasMic = mic != null && mic.HasDevice;
        bool speaking = hasMic && mic.IsSpeaking;
        micMat.SetColor("_BaseColor", !hasMic ? Red : speaking ? Green : Grey);
        micText.text = !hasMic ? "No microphone" : speaking ? "Speaking" : "Silent";
        micText.color = speaking ? Green : Grey;
        float pause = audience.CurrentSilence;
        float liveWpm = audience.LiveWordsPerMinute;
        string pace = liveWpm > 0f ? $"   {liveWpm:0} wpm" : "";
        pauseText.text = state == AudienceManager.State.Listening ? $"Pause {pause:0.0} s{pace}" : "";
        pauseText.color = pause > 4f ? Red : pause > 2.5f ? Yellow : Grey;
    }

    string Tip(float avg)
    {
        float minutes = Mathf.Max(audience.SessionSeconds / 60f, 0.5f);
        float goal = audience.TargetSeconds;
        if (goal > 0f && audience.SessionSeconds > goal + 15f) return $"Tip: you went over your {FormatTime(goal)} goal. Cut one point.";
        if (goal > 0f && audience.SessionSeconds < goal * 0.6f) return "Tip: the talk was short for your goal. Add an example.";
        var gaze = audience.Gaze;
        if (gaze.LookingAtAudience < 0.5f)
            return $"Tip: look up more. You looked at the audience only {Mathf.RoundToInt(gaze.LookingAtAudience * 100f)}% of the time.";
        if (gaze.AudienceShare(gaze.Weakest) < 0.15f)
            return $"Tip: look at the {LookName(gaze.Weakest).ToLower()} side more. It got only {Mathf.RoundToInt(gaze.AudienceShare(gaze.Weakest) * 100f)}% of your eye contact.";
        float wpm = audience.WordsPerMinute;
        if (audience.PaceLabel == "Fast") return $"Tip: slow down a little (~{wpm:0} words/min). Aim for 120-160.";
        if (audience.PaceLabel == "Slow") return $"Tip: speed up a little (~{wpm:0} words/min). Aim for 120-160.";
        if (audience.VarietyLabel == "Flat") return "Tip: your voice sounded flat. Go up and down in tone on key words.";
        if (audience.VolumeLabel == "Quiet") return "Tip: speak louder, so the back row can hear you.";
        if (audience.LongPauses > 2) return "Tip: avoid long silences. Keep a note ready for the next point.";
        if (audience.GoodPauses / minutes < 2f) return "Tip: use more short pauses (1-2 s) after key points.";
        if (avg < 0.6f) return "Tip: vary your pace and pause between ideas.";
        return "Great talk! Your pauses kept the audience with you.";
    }

    void SetBar(float value)
    {
        value = Mathf.Clamp01(value);
        barFill.localScale = new Vector3(Mathf.Max(0.001f, barWidth * value), barHeight, 0.002f);
        Vector3 p = barFill.localPosition;
        barFill.localPosition = new Vector3(-barWidth / 2f + barWidth * value / 2f, p.y, p.z);
        fillMat.SetColor("_BaseColor", Gauge(value));
    }

    static string LookName(GazeTracker.Zone z) => z switch
    {
        GazeTracker.Zone.Left => "Left",
        GazeTracker.Zone.Center => "Center",
        GazeTracker.Zone.Right => "Right",
        GazeTracker.Zone.Notes => "Notes",
        _ => "Away",
    };

    // talk length vs. goal: normal -> yellow in the last 30 s -> red when over time
    static Color TimeColor(float t, float goal, Color normal)
    {
        if (goal <= 0f) return normal;
        if (t > goal) return Red;
        return t > goal - 30f ? Yellow : normal;
    }

    static Color Gauge(float v) => v < 0.5f ? Color.Lerp(Red, Yellow, v * 2f) : Color.Lerp(Yellow, Green, (v - 0.5f) * 2f);

    static string FormatTime(float s) => $"{(int)(s / 60f)}:{(int)s % 60:00}";

    Material Mat(Color c)
    {
        var m = new Material(shader);
        m.SetColor("_BaseColor", c);
        return m;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // TextMeshPro that automatically fits its box (size = width x height in metres)
    static TextMeshPro Txt(string name, Transform parent, Vector3 pos, Vector2 size, TextAlignmentOptions align)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, ZText);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 20f;
        tmp.alignment = align;
        tmp.enableWordWrapping = true;
        tmp.color = Color.white;
        return tmp;
    }
}