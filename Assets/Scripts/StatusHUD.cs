using UnityEngine;

/// <summary>
/// World-space "confidence monitor" in front of the speaker (Week 5 spatial UI:
/// world-locked, about 1.5 m away, slightly below eye level).
/// Shows session state, engagement bar, mic status, current pause and comfort level,
/// and a short feedback summary after the talk.
/// </summary>
public class StatusHUD : MonoBehaviour
{
    [SerializeField] AudienceManager audience;
    [SerializeField] Material barMaterial;
    [SerializeField] Material barBackMaterial;

    TextMesh title, body;
    Transform bar;
    const float BarWidth = 0.8f;

    void Start()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        title = MakeText("Title", new Vector3(0f, 0.19f, 0f), 64, 0.009f, FontStyle.Bold, font);
        body = MakeText("Body", new Vector3(0f, -0.07f, 0f), 48, 0.0095f, FontStyle.Normal, font);

        var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
        back.name = "BarBack";
        Destroy(back.GetComponent<Collider>());
        back.transform.SetParent(transform, false);
        back.transform.localPosition = new Vector3(0f, 0.08f, 0.005f);
        back.transform.localScale = new Vector3(BarWidth, 0.03f, 0.005f);
        if (barBackMaterial) back.GetComponent<Renderer>().sharedMaterial = barBackMaterial;

        var fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fill.name = "BarFill";
        Destroy(fill.GetComponent<Collider>());
        fill.transform.SetParent(transform, false);
        if (barMaterial) fill.GetComponent<Renderer>().sharedMaterial = barMaterial;
        bar = fill.transform;
    }

    TextMesh MakeText(string name, Vector3 pos, int size, float charSize, FontStyle style, Font font)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = size;
        tm.characterSize = charSize;
        tm.fontStyle = style;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return tm;
    }

    void Update()
    {
        if (audience == null || title == null) return;

        float e = audience.Engagement;
        bar.localScale = new Vector3(Mathf.Max(0.001f, BarWidth * e), 0.032f, 0.006f);
        bar.localPosition = new Vector3(-BarWidth / 2f + BarWidth * e / 2f, 0.08f, 0f);

        MicInput mic = audience.Mic;
        string micText = mic == null ? "no mic" : (mic.HasDevice ? (mic.IsSpeaking ? "speaking" : "silent") : "no microphone found");

        switch (audience.Current)
        {
            case AudienceManager.State.Idle:
                title.text = "READY";
                title.color = new Color(0.6f, 0.9f, 1f);
                body.text = "Press A (or F1) to start your talk\n" +
                            "X (F3): comfort level = " + audience.IntensityLabel + "\n" +
                            "Mic: " + micText;
                break;

            case AudienceManager.State.Listening:
                title.text = "LISTENING   " + FormatTime(audience.SessionSeconds);
                title.color = Color.Lerp(new Color(1f, 0.45f, 0.45f), new Color(0.4f, 1f, 0.75f), e);
                body.text = "Engagement " + Mathf.RoundToInt(e * 100f) + "%\n" +
                            "Mic: " + micText + "   Pause: " + audience.CurrentSilence.ToString("0.0") + " s\n" +
                            "Comfort: " + audience.IntensityLabel + "   B (F2) = end";
                break;

            case AudienceManager.State.Applause:
                title.text = "WELL DONE!";
                title.color = new Color(1f, 0.85f, 0.3f);
                body.text = "Time " + FormatTime(audience.SessionSeconds) +
                            "   Avg engagement " + Mathf.RoundToInt(audience.AverageEngagement * 100f) + "%\n" +
                            "Good pauses: " + audience.GoodPauses + "   Long silences: " + audience.LongPauses + "\n" +
                            "Press A (F1) to try again";
                break;
        }
    }

    static string FormatTime(float s)
    {
        int m = (int)(s / 60f);
        return m + ":" + ((int)s % 60).ToString("00");
    }
}
