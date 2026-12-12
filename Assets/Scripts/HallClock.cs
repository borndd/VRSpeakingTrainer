using TMPro;
using UnityEngine;

// Wall clock in the hall: shows the real time, and the talk timer (red) while you speak.
// The hall builder creates the clock with an old TextMesh. Its font material ignores depth,
// so the time showed through objects in front of it (like the start menu). At start we hide
// that TextMesh and draw the same text with TextMeshPro, which is hidden correctly.
public class HallClock : MonoBehaviour
{
    [SerializeField] AudienceManager audience;
    [SerializeField] Vector2 textArea = new Vector2(1.2f, 0.42f);   // metres, fits the black clock panel

    TextMeshPro text;

    void Awake()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();

        var legacy = GetComponent<TextMesh>();
        if (legacy != null) GetComponent<MeshRenderer>().enabled = false;

        var go = new GameObject("Clock Text (TMP)");
        go.transform.SetParent(transform, false);
        Vector3 s = transform.lossyScale;                 // undo any scale on the old object
        go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        text = go.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = textArea;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.1f;
        text.fontSizeMax = 20f;
        text.fontStyle = FontStyles.Bold;
    }

    void Update()
    {
        if (audience != null && audience.Current == AudienceManager.State.Listening)
        {
            int s = (int)audience.SessionSeconds;
            text.text = $"{s / 60}:{s % 60:00}";
            text.color = new Color(1f, 0.35f, 0.3f);
        }
        else
        {
            text.text = System.DateTime.Now.ToString("HH:mm");
            text.color = Color.white;
        }
    }
}
