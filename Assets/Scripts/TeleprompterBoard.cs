using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Speaker "confidence monitor": a board in front of the speaker that shows the
// title and short notes of the current slide/point of the talk, plus a preview
// of the next one. Like the monitors real speakers have on stage.
//
// Setup: VR Trainer > Build Lecture Hall creates it automatically (floor monitor to the
// left of the Speaker HUD). Or: empty GameObject where the board should stand -> add this script.
//  1. (Optional) Put your talk in a .txt file and drag it into "Speech File".
//     Format: every line starting with "#" is a new title, lines under it are notes:
//         # Introduction
//         Hello, my name is ...
//         # Problem
//         Many students are afraid of ...
//  2. Play. Right thumbstick right/left (or keyboard -> / <-) = next / previous.
public class TeleprompterBoard : MonoBehaviour
{
    [System.Serializable]
    public class Card
    {
        public string title;
        [TextArea(2, 6)] public string notes;
    }

    [Header("Content")]
    [SerializeField] TextAsset speechFile;                 // optional: overrides the list below
    [SerializeField] List<Card> cards = new List<Card>
    {
        new Card { title = "Introduction", notes = "Greet the audience. Say your name and topic." },
        new Card { title = "Main point", notes = "Explain your idea in two or three sentences." },
        new Card { title = "Conclusion", notes = "Summarise and thank the audience." },
    };

    [Header("Q&A")]
    [Tooltip("Questions the audience asks after your talk (Q&A practice). Edit them to match your talk. " +
             "Lines starting with '?' in the Speech File are added too.")]
    [SerializeField] List<string> audienceQuestions = new List<string>
    {
        "How does the app know when you pause?",
        "Why is VR better than practising in front of a mirror?",
        "Can it help people with a strong fear of speaking?",
        "How does the audience decide when to get bored?",
        "What would you add in the next version?",
    };

    [Header("Placement")]
    [Tooltip("Where the speaker's eyes are (stage spot of the XR Origin + eye height). The board turns to face it.")]
    [SerializeField] Vector3 speakerEyes = new Vector3(0f, 1.9f, -0.4f);
    [SerializeField] float tiltDegrees = 30f;              // tilted up towards the speaker, like the HUD
    [SerializeField] Vector2 boardSize = new Vector2(1.0f, 0.6f);

    [Header("Optional")]
    [SerializeField] AudienceManager audience;             // shows talk time if assigned

    InputAction stick, nextKey, prevKey;
    TextMeshPro titleText, notesText, footerText;
    int index;
    bool stickReleased = true;

    void Awake()
    {
        if (speechFile != null) cards = Parse(speechFile.text);
        if (cards.Count == 0) cards.Add(new Card { title = "No cards", notes = "Add cards in the Inspector." });

        stick = new InputAction(binding: "<XRController>{RightHand}/thumbstick");
        nextKey = new InputAction(binding: "<Keyboard>/rightArrow");
        prevKey = new InputAction(binding: "<Keyboard>/leftArrow");
        nextKey.performed += _ => Show(index + 1);
        prevKey.performed += _ => Show(index - 1);

        BuildBoard();
    }

    void OnEnable()  { stick.Enable(); nextKey.Enable(); prevKey.Enable(); }
    void OnDisable() { stick.Disable(); nextKey.Disable(); prevKey.Disable(); }

    void Start()
    {
        FaceSpeaker();
        Show(0);
    }

    void Update()
    {
        // Thumbstick: one flick = one card. Must return to the centre before the next flick.
        float x = stick.ReadValue<Vector2>().x;
        if (stickReleased && x > 0.7f) { Show(index + 1); stickReleased = false; }
        else if (stickReleased && x < -0.7f) { Show(index - 1); stickReleased = false; }
        else if (Mathf.Abs(x) < 0.3f) stickReleased = true;

        if (audience != null && audience.Current == AudienceManager.State.Listening)
        {
            int s = Mathf.FloorToInt(audience.SessionSeconds);
            footerText.text = $"{index + 1} / {cards.Count}    {s / 60}:{s % 60:00}";
        }
    }

    void Show(int i)
    {
        index = Mathf.Clamp(i, 0, cards.Count - 1);
        titleText.text = cards[index].title;
        string next = index + 1 < cards.Count ? $"\n\n<color=#8FA3BF>Next: {cards[index + 1].title}</color>" : "";
        notesText.text = cards[index].notes + next;
        footerText.text = $"{index + 1} / {cards.Count}";
    }

    // Turns the board (it stays where it was placed) so its screen faces the speaker.
    void FaceSpeaker()
    {
        Vector3 away = Vector3.ProjectOnPlane(transform.position - speakerEyes, Vector3.up);
        if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
        transform.rotation = Quaternion.LookRotation(away.normalized) * Quaternion.Euler(tiltDegrees, 0f, 0f);
    }

    // Builds the board from code: a dark panel + three TextMeshPro texts.
    // The board's +Z points away from the speaker, so the quad and the texts face the speaker.
    void BuildBoard()
    {
        var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name = "Panel";
        Destroy(panel.GetComponent<Collider>());
        panel.transform.SetParent(transform, false);
        panel.transform.localScale = new Vector3(boardSize.x, boardSize.y, 1f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        mat.color = new Color(0.06f, 0.09f, 0.14f);                          // same dark as the HUD panel
        panel.GetComponent<Renderer>().material = mat;

        titleText = MakeText("Title", new Vector3(0f, 0.21f, -0.005f), 0.6f, FontStyles.Bold, new Color(1f, 0.85f, 0.3f));
        notesText = MakeText("Notes", new Vector3(0f, -0.03f, -0.005f), 0.42f, FontStyles.Normal, Color.white);
        footerText = MakeText("Footer", new Vector3(0f, -0.25f, -0.005f), 0.28f, FontStyles.Normal, new Color(0.6f, 0.9f, 1f));
        notesText.rectTransform.sizeDelta = new Vector2(boardSize.x - 0.08f, 0.32f);
        notesText.overflowMode = TextOverflowModes.Ellipsis;   // long notes end with "..." instead of spilling off the board
    }

    TextMeshPro MakeText(string name, Vector3 localPos, float size, FontStyles style, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        var t = go.AddComponent<TextMeshPro>();
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.sizeDelta = new Vector2(boardSize.x - 0.08f, 0.12f);
        return t;
    }

    /// <summary>Titles of the sections of the talk (used by QuestionTime to ask about your topics).</summary>
    public List<string> SectionTitles()
    {
        var titles = new List<string>();
        foreach (var c in cards) if (!string.IsNullOrWhiteSpace(c.title)) titles.Add(c.title);
        return titles;
    }

    /// <summary>Your own expected questions: the Audience Questions list + lines starting with "?" in the speech file.</summary>
    public List<string> OwnQuestions()
    {
        var list = new List<string>();
        foreach (var q in audienceQuestions) if (!string.IsNullOrWhiteSpace(q)) list.Add(q.Trim());
        if (speechFile == null) return list;
        foreach (var raw in speechFile.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("?") && line.Length > 1) list.Add(line.TrimStart('?').Trim());
        }
        return list;
    }

    static List<Card> Parse(string text)
    {
        var list = new List<Card>();
        Card current = null;
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("?")) continue;               // audience questions (QuestionTime), not notes
            if (line.StartsWith("#"))
            {
                current = new Card { title = line.TrimStart('#').Trim(), notes = "" };
                list.Add(current);
            }
            else if (current != null && line.Length > 0)
            {
                current.notes += (current.notes.Length > 0 ? "\n" : "") + line;
            }
        }
        return list;
    }
}
