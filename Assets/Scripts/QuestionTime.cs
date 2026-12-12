using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Q&A practice after the talk (real talks end with questions, and they are often the scariest part).
/// When the speaker presses B, AudienceManager switches to the Questions state instead of applause:
///   1. someone near the front "raises a hand": a glowing "?" bubble above their head, and a murmur
///   2. a question card appears in front of the speaker. Questions come, in this order, from:
///        - your own questions: lines starting with "?" in the speech file (e.g. "? Why VR?")
///        - your talk's sections: "You talked about 'Main idea'. Can you give an example?"
///        - general questions that fit any talk
///   3. we measure how long the speaker thinks before answering and how long the answer is
///   4. B (or F2) = done, next question. After the last one the audience applauds.
/// The number of questions is set in the menu (Settings > Questions). Setup: none (creates itself).
/// </summary>
public class QuestionTime : MonoBehaviour
{
    public class Answer
    {
        public string question;
        public float thinkSeconds;     // from the question until the speaker started talking
        public float answerSeconds;    // time spent speaking
    }

    /// <summary>Answers from the last Q&A (empty if there was none).</summary>
    public static readonly List<Answer> LastAnswers = new List<Answer>();

    [SerializeField] AudienceManager audience;
    [SerializeField] float maxAnswerSeconds = 120f;
    [SerializeField] List<string> questions = new List<string>
    {
        "Can you give a real-life example of that?",
        "What is the single most important point of your talk?",
        "How would you explain this to someone with no background?",
        "What are the weaknesses or limits of your idea?",
        "Why did you choose this topic?",
        "What would be the next step after this?",
        "How is this different from what already exists?",
        "Who benefits the most from this?",
        "What surprised you most while preparing?",
        "If you had more time, what would you add?",
        "Can you say more about your last point?",
        "How do you know this actually works?",
    };

    static readonly Color Panel = new Color(0.05f, 0.07f, 0.12f);
    static readonly Color Yellow = new Color(1f, 0.80f, 0.25f);
    static readonly Color Grey = new Color(0.60f, 0.63f, 0.70f);

    InputAction next;
    bool nextPressed;
    Material panelMat, accentMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<QuestionTime>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        if (manager == null) return;
        new GameObject("Question Time").AddComponent<QuestionTime>().audience = manager;
    }

    void Awake()
    {
        next = new InputAction("NextQuestion", InputActionType.Button);
        next.AddBinding("<XRController>{RightHand}/secondaryButton");   // B
        next.AddBinding("<Keyboard>/f2");
        next.performed += _ => nextPressed = true;
    }

    void OnEnable() => next.Enable();
    void OnDisable() => next.Disable();

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        if (audience == null) { enabled = false; return; }
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        panelMat = new Material(sh); panelMat.SetColor("_BaseColor", Panel);
        accentMat = new Material(sh); accentMat.SetColor("_BaseColor", Yellow);
        audience.StateChanged += OnState;
    }

    void OnDestroy()
    {
        if (audience != null) audience.StateChanged -= OnState;
    }

    void OnState(AudienceManager.State s)
    {
        if (s == AudienceManager.State.Listening) LastAnswers.Clear();
        if (s == AudienceManager.State.Questions) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        var pool = BuildQuestions();
        int count = Mathf.Min(audience.QuestionCount, pool.Count);
        yield return new WaitForSeconds(0.8f);   // nobody asks in the very same second

        for (int q = 0; q < count; q++)
        {
            Component asker = PickAsker();
            GameObject bubble = asker != null ? MakeBubble(asker) : null;
            var hand = asker != null ? asker.GetComponent<AudienceBodyLanguage>() : null;
            if (hand != null) hand.RaiseHand(true);                    // a real raised arm
            if (asker is IAudienceMember member) member.Murmur();     // the person "asks"
            yield return new WaitForSeconds(1.0f);

            GameObject card = MakeCard($"Question {q + 1} of {count}", pool[q]);
            var answer = new Answer { question = pool[q], thinkSeconds = -1f };
            float t = 0f;
            nextPressed = false;
            MicInput mic = audience.Mic;
            while (!nextPressed && t < maxAnswerSeconds && audience.Current == AudienceManager.State.Questions)
            {
                float dt = Time.deltaTime;
                t += dt;
                bool speaking = mic != null && mic.IsSpeaking;
                if (speaking && answer.thinkSeconds < 0f) answer.thinkSeconds = t;
                if (speaking) answer.answerSeconds += dt;
                Animate(card, t, 0f);
                if (bubble != null) Animate(bubble, t, 0.03f);
                yield return null;
            }
            if (answer.thinkSeconds < 0f) answer.thinkSeconds = t;   // never answered
            LastAnswers.Add(answer);

            // shrink away
            for (float k = 0f; k < 0.2f; k += Time.deltaTime)
            {
                float s = 1f - k / 0.2f;
                card.transform.localScale = Vector3.one * s;
                if (bubble != null) bubble.transform.localScale = Vector3.one * s;
                yield return null;
            }
            Destroy(card);
            if (bubble != null) Destroy(bubble);
            if (hand != null) hand.RaiseHand(false);
            if (audience.Current != AudienceManager.State.Questions) yield break;
            yield return new WaitForSeconds(0.6f);
        }
        audience.FinishQuestions();
    }

    // own questions first, then questions about the sections of the talk, then general ones
    List<string> BuildQuestions()
    {
        var own = new List<string>();
        var topical = new List<string>();
        var board = FindFirstObjectByType<TeleprompterBoard>(FindObjectsInactive.Include);
        if (board != null)
        {
            own.AddRange(board.OwnQuestions());
            string[] templates =
            {
                "You talked about '{0}'. Can you explain it in more detail?",
                "Can you give a concrete example for '{0}'?",
                "Why is '{0}' important for your audience?",
                "What is the hardest part of '{0}'?",
            };
            foreach (string title in board.SectionTitles())
            {
                string t = title.ToLower();
                if (t.Contains("intro") || t.Contains("conclusion") || t.Contains("thank") || t.Contains("summary")) continue;
                topical.Add(string.Format(templates[Random.Range(0, templates.Length)], title));
            }
        }
        Shuffle(own); Shuffle(topical);
        var general = new List<string>(questions);
        Shuffle(general);
        var all = new List<string>();
        all.AddRange(own);
        all.AddRange(topical);
        all.AddRange(general);
        return all;
    }

    static void Shuffle(List<string> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }

    /// <summary>One short tip about the Q&A for the report, or null.</summary>
    public static string Tip()
    {
        if (LastAnswers.Count == 0) return null;
        float think = 0f, talk = 0f;
        foreach (var a in LastAnswers) { think += a.thinkSeconds; talk += a.answerSeconds; }
        think /= LastAnswers.Count; talk /= LastAnswers.Count;
        if (think > 6f) return "Q&A tip: start answering sooner - repeat the question while you think.";
        if (talk < 8f) return "Q&A tip: your answers were short. Add a reason or an example.";
        if (talk > 90f) return "Q&A tip: keep answers under about a minute.";
        return "Q&A: confident answers - good length and a quick start.";
    }

    // someone in the front half of the visible audience
    Component PickAsker()
    {
        var head = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        var list = new List<Component>();
        foreach (var m in audience.Members)
            if (m is Component c && c != null && c.gameObject.activeInHierarchy) list.Add(c);
        if (list.Count == 0) return null;
        list.Sort((a, b) => (a.transform.position - head).sqrMagnitude.CompareTo((b.transform.position - head).sqrMagnitude));
        return list[Random.Range(0, Mathf.Max(1, Mathf.CeilToInt(list.Count * 0.6f)))];
    }

    // glowing "?" above the person's head, turned to the speaker
    GameObject MakeBubble(Component asker)
    {
        float top = asker.transform.position.y + 1.4f;
        foreach (var r in asker.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
        var root = new GameObject("Hand raised");
        root.transform.position = new Vector3(asker.transform.position.x, top + 0.35f, asker.transform.position.z);
        FaceSpeaker(root.transform);
        Plate(root.transform, new Vector3(0.24f, 0.24f, 0.01f), accentMat, 0f);
        Plate(root.transform, new Vector3(0.2f, 0.2f, 0.01f), panelMat, -0.006f);
        Text(root.transform, "?", new Vector2(0.18f, 0.18f), Yellow, -0.013f);
        return root;
    }

    GameObject MakeCard(string title, string question)
    {
        var cam = Camera.main != null ? Camera.main.transform : transform;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        var root = new GameObject("Question card");
        root.transform.position = cam.position + fwd * 1.4f + Vector3.up * 0.05f;
        root.transform.rotation = Quaternion.LookRotation(fwd);
        Plate(root.transform, new Vector3(0.95f, 0.36f, 0.02f), panelMat, 0f);
        var line = Plate(root.transform, new Vector3(0.95f, 0.01f, 0.002f), accentMat, -0.011f);
        line.localPosition = new Vector3(0f, 0.175f, -0.011f);
        Text(root.transform, title, new Vector2(0.85f, 0.05f), Yellow, -0.015f).transform.localPosition = new Vector3(0f, 0.12f, -0.015f);
        Text(root.transform, question, new Vector2(0.85f, 0.15f), Color.white, -0.015f).transform.localPosition = new Vector3(0f, 0.0f, -0.015f);
        Text(root.transform, "Take a breath, then answer.   B (F2) when you are done", new Vector2(0.85f, 0.04f), Grey, -0.015f).transform.localPosition = new Vector3(0f, -0.13f, -0.015f);
        root.transform.localScale = Vector3.zero;
        return root;
    }

    void Animate(GameObject go, float t, float bob)
    {
        float pop = Mathf.Clamp01(t / 0.3f);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float s = 1f + c3 * Mathf.Pow(pop - 1f, 3f) + c1 * Mathf.Pow(pop - 1f, 2f);   // ease out with a small overshoot
        go.transform.localScale = Vector3.one * s;
        if (bob > 0f) go.transform.position += Vector3.up * Mathf.Cos(t * 3f) * 3f * bob * Time.deltaTime;
    }

    static void FaceSpeaker(Transform t)
    {
        if (Camera.main == null) return;
        Vector3 dir = t.position - Camera.main.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) t.rotation = Quaternion.LookRotation(dir);
    }

    static Transform Plate(Transform parent, Vector3 size, Material m, float z)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
    }

    static TextMeshPro Text(Transform parent, string text, Vector2 size, Color color, float z)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 20f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.text = text;
        return tmp;
    }
}
