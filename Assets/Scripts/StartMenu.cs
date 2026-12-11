using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

// Floating menu panel in front of the speaker. Pages:
//   CAMPUS    : outside the building - choose a room (classroom, interview, lecture hall, main stage)
//   HOME      : what the app is + how it works in 3 steps + Start / Settings / Controls
//   SETTINGS  : audience mood, audience size, talk length, notes board (saved between launches)
//   CONTROLS  : controller buttons and two speaking tips
//   PROGRESS  : chart of your last 10 talks, best score and trend (saved by SessionHistory)
//   WARM UP   : guided box breathing (4 s in, hold, out, hold) with a breathing ring, to calm nerves
//   BADGES    : achievements unlocked by practising (see Achievements)
//   MAP       : top-down map of the audience, each person coloured by how much eye contact they got
//   COUNTDOWN : 3-2-1 before the talk starts
//   AFTER TALK: report - engagement graph over time, pace, voice, volume, eye contact + Practice again / Main menu
//
// How to use it:
//   Quest  : point the right controller at a button (laser + highlight), pull the trigger.
//   Editor : click with the mouse, or Up / Down arrows + Enter.
//   A / B / X still work as shortcuts (SessionInput).
//
// Premium touches: elements slide in one after another, controller vibration on hover/click,
// generated UI sounds, a countdown ring, an animated report (bars grow, numbers count up, the
// grade "stamps" in), the panel follows you if you turn away, and a personal-best badge.
//
// Setup: none. If the scene has an AudienceManager, this menu creates itself when Play starts
// (see AutoCreate). Everything is built from code like StageMonitor, so no prefabs are needed.
public class StartMenu : MonoBehaviour
{
    [SerializeField] AudienceManager audience;
    [SerializeField] float distance = 1.6f;                      // metres in front of the speaker
    [SerializeField] Vector2 panelSize = new Vector2(1.3f, 0.82f);

    enum Page { Hidden, Home, Settings, Help, Countdown, AfterTalk, Progress, WarmUp, Badges, Map, Campus }

    // look (same palette as StageMonitor)
    static readonly Color PanelColor = new Color(0.05f, 0.07f, 0.12f);
    static readonly Color CardColor = new Color(0.10f, 0.13f, 0.20f);
    static readonly Color ButtonColor = new Color(0.16f, 0.20f, 0.29f);
    static readonly Color Accent = new Color(0.45f, 0.75f, 1f);
    static readonly Color StartColor = new Color(0.25f, 0.75f, 0.50f);
    static readonly Color Grey = new Color(0.60f, 0.63f, 0.70f);
    static readonly Color Yellow = new Color(1f, 0.80f, 0.25f);

    // setting options
    static readonly string[] SizeNames = { "Small", "Medium", "Full" };
    static readonly float[] SizeValues = { 0.35f, 0.65f, 1f };
    static readonly string[] LengthNames = { "Free", "2 min", "5 min", "10 min" };
    static readonly float[] LengthValues = { 0f, 120f, 300f, 600f };
    static readonly string[] MoodHelp =
    {
        "Friendly: the audience never gets very bored, no distractions. Best for your first tries.",
        "Normal: a realistic audience, with an occasional distraction (a phone, a door).",
        "Strict: a tough crowd and frequent distractions. Stay calm and keep going!",
    };

    // z offsets in front of the panel (negative z faces the speaker)
    const float ZCard = -0.012f, ZButton = -0.02f, ZText = -0.034f;

    class MenuButton
    {
        public Page page;
        public Transform root;
        public Material mat;
        public TextMeshPro label;
        public Color baseColor;
        public Action onClick;
        public Func<bool> isSelected;   // for option buttons (Friendly / Normal / Strict ...)
        public float hover;             // 0..1, animated
    }

    readonly List<MenuButton> buttons = new List<MenuButton>();
    readonly Dictionary<Collider, MenuButton> byCollider = new Dictionary<Collider, MenuButton>();
    readonly Dictionary<Page, GameObject> pages = new Dictionary<Page, GameObject>();

    int comfort = 1, size = 2, length, questionCount = 2, keyIndex = -1;
    bool notes = true, tips = true, keyboardMode, controllerSearched;

    Page page = Page.Hidden;
    Transform panel;
    Shader shader;
    TextMeshPro summaryText, moodHelpText, countdownText;

    // report page
    TextMeshPro reportTitle, reportGrade, reportBadge, graphEndLabel, graphNote;
    Transform graphRoot, progressRoot;
    MenuButton listenButton;
    GameObject playhead;
    AudioSource replay;
    AudioClip replayClip;
    readonly GameObject[] progressBars = new GameObject[10];
    readonly TextMeshPro[] progressValues = new TextMeshPro[10];
    readonly TextMeshPro[] progressDates = new TextMeshPro[10];
    readonly float[] progressHeights = new float[10];
    TextMeshPro progressSummary;

    // warm-up
    readonly Transform[] breathSegments = new Transform[32];
    TextMeshPro breathPhase, breathCount, breathRound;
    float warmTime;
    int lastBreathPhase = -1;
    const float BreathPhase = 4f;
    const int BreathRounds = 3;

    // badges
    readonly GameObject[] badgeTiles = new GameObject[10];
    readonly TextMeshPro[] badgeTitles = new TextMeshPro[10];
    readonly TextMeshPro[] badgeTexts = new TextMeshPro[10];
    Material badgeOn, badgeOff;
    TextMeshPro badgesTitle;

    // attention map
    Transform mapRoot;
    readonly GameObject[] mapDots = new GameObject[80];
    TextMeshPro mapSummary;
    readonly float[] barHeights = new float[60];
    int barCount;
    bool sessionRecorded, celebrate;

    // animation state
    readonly Dictionary<Page, List<Transform>> pageItems = new Dictionary<Page, List<Transform>>();
    readonly Dictionary<Transform, Vector3> itemBase = new Dictionary<Transform, Vector3>();
    float entranceTime, numberPop = 1f, placeRaise;
    bool following;
    MenuButton lastHovered;
    readonly GameObject[] ringSegments = new GameObject[24];
    Material ringDim, ringLit;
    readonly TextMeshPro[] statValues = new TextMeshPro[5];
    readonly TextMeshPro[] statLabels = new TextMeshPro[5];
    readonly GameObject[] silenceMarks = new GameObject[12];
    readonly GameObject[] bars = new GameObject[60];
    readonly Material[] barColors = new Material[6];
    Vector2 graphMin, graphMax;
    TeleprompterBoard prompter;
    MenuButton hovered;
    LineRenderer laser;
    Transform cursor, rightController;
    AudioSource clickSound;
    Coroutine routine;
    float popTimer = 1f;

    InputAction select, upKey, downKey, enterKey, handPos, handRot;

    // ---------- automatic setup ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<StartMenu>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        if (manager == null) return;
        new GameObject("Start Menu").AddComponent<StartMenu>().audience = manager;
    }

    void Awake()
    {
        select = new InputAction("MenuSelect", InputActionType.Button);
        select.AddBinding("<XRController>{RightHand}/triggerPressed");
        select.AddBinding("<Mouse>/leftButton");
        upKey = new InputAction("MenuUp", InputActionType.Button, "<Keyboard>/upArrow");
        downKey = new InputAction("MenuDown", InputActionType.Button, "<Keyboard>/downArrow");
        enterKey = new InputAction("MenuEnter", InputActionType.Button, "<Keyboard>/enter");
        // fallback controller pose if no "Right Controller" object is found in the XR rig
        handPos = new InputAction("MenuHandPos", InputActionType.Value, "<XRController>{RightHand}/devicePosition");
        handRot = new InputAction("MenuHandRot", InputActionType.Value, "<XRController>{RightHand}/deviceRotation");

        select.performed += _ => { if (hovered != null) Press(hovered); };
        upKey.performed += _ => MoveKey(-1);
        downKey.performed += _ => MoveKey(+1);
        enterKey.performed += _ => { var list = PageButtons(); if (keyIndex >= 0 && keyIndex < list.Count) Press(list[keyIndex]); };
    }

    void OnEnable()
    {
        select.Enable(); upKey.Enable(); downKey.Enable(); enterKey.Enable(); handPos.Enable(); handRot.Enable();
    }

    void OnDisable()
    {
        select.Disable(); upKey.Disable(); downKey.Disable(); enterKey.Disable(); handPos.Disable(); handRot.Disable();
    }

    void Start()
    {
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
        if (audience == null) { enabled = false; return; }
        prompter = FindFirstObjectByType<TeleprompterBoard>(FindObjectsInactive.Include);

        shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        LoadSettings();
        BuildPanel();
        BuildLaser();
        clickSound = gameObject.AddComponent<AudioSource>();
        clickSound.playOnAwake = false;
        clickSound.spatialBlend = 0f;
        replay = gameObject.AddComponent<AudioSource>();
        replay.playOnAwake = false;
        replay.spatialBlend = 0f;
        _ = SoundBank.Click; _ = SoundBank.Tick; _ = SoundBank.Go; _ = SoundBank.Success;   // generate now, not on first click

        audience.StateChanged += OnSessionState;
        if (PracticeRooms.Instance != null) PracticeRooms.Instance.RoomChanged += OnRoomChanged;
        StartCoroutine(ShowFirstTime());
    }

    // arrived in another room: show the right page right in front of you
    void OnRoomChanged(PracticeRooms.Room room)
    {
        if (panel == null) return;
        ApplySettings();
        SetPage(Page.Hidden);
        SetPage(room == PracticeRooms.Room.Campus ? Page.Campus : Page.Home);
    }

    void OnDestroy()
    {
        if (PracticeRooms.Instance != null) PracticeRooms.Instance.RoomChanged -= OnRoomChanged;
        if (audience != null) audience.StateChanged -= OnSessionState;
    }

    // wait a moment so the headset has a real head position before placing the panel
    IEnumerator ShowFirstTime()
    {
        yield return new WaitForSeconds(0.6f);
        ApplySettings();                 // audience members have registered by now
        bool outside = PracticeRooms.Instance != null && PracticeRooms.Instance.Current == PracticeRooms.Room.Campus;
        SetPage(Page.Hidden);
        SetPage(outside ? Page.Campus : Page.Home);
    }

    // ---------- building the panel ----------

    void BuildPanel()
    {
        float w = panelSize.x, h = panelSize.y;
        panel = new GameObject("Panel").transform;
        panel.SetParent(transform, false);

        Box("Background", panel, Vector3.zero, new Vector3(w, h, 0.02f), Mat(PanelColor), false);
        Box("AccentLine", panel, new Vector3(0f, h / 2f - 0.006f, -0.011f), new Vector3(w, 0.012f, 0.002f), Mat(Accent), false);

        // HOME
        Transform home = NewPage(Page.Home);
        Txt(home, "Public Speak Trainer", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.11f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        Txt(home, "Practise your talk in front of a virtual audience that reacts to how you speak.",
            new Vector2(0f, h * 0.27f), new Vector2(w * 0.85f, h * 0.07f), TextAlignmentOptions.Center, Grey);
        string[] stepTitles = { "1  Speak", "2  Watch", "3  Improve" };
        string[] stepTexts =
        {
            "The app listens to your voice, your pauses and your pace.",
            "Short pauses keep people interested. Long silences bore them.",
            "After the talk you get a grade, your numbers and one tip.",
        };
        float cardW = w * 0.29f;
        var stepTextList = new List<TextMeshPro>();
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * (cardW + w * 0.025f);
            Box("Step" + i, home, new Vector3(x, h * 0.07f, ZCard), new Vector3(cardW, h * 0.25f, 0.004f), Mat(CardColor), false);
            Txt(home, stepTitles[i], new Vector2(x, h * 0.15f), new Vector2(cardW * 0.88f, h * 0.06f), TextAlignmentOptions.Center, Accent, FontStyles.Bold);
            stepTextList.Add(Txt(home, stepTexts[i], new Vector2(x, h * 0.04f), new Vector2(cardW * 0.86f, h * 0.12f), TextAlignmentOptions.Center, Color.white));
        }
        summaryText = Txt(home, "", new Vector2(0f, -h * 0.11f), new Vector2(w * 0.85f, h * 0.05f), TextAlignmentOptions.Center, Grey);
        AddButton(Page.Home, home, "Start practice", new Vector2(-w * 0.1f, -h * 0.22f), new Vector2(w * 0.38f, h * 0.11f), StartColor, () => SetPage(Page.Countdown));
        AddButton(Page.Home, home, "Warm up", new Vector2(w * 0.2f, -h * 0.22f), new Vector2(w * 0.18f, h * 0.11f), ButtonColor, () => SetPage(Page.WarmUp));
        AddButton(Page.Home, home, "Change room", new Vector2(-w * 0.33f, -h * 0.36f), new Vector2(w * 0.2f, h * 0.08f), ButtonColor, () =>
        {
            if (PracticeRooms.Instance != null) PracticeRooms.Instance.Enter(PracticeRooms.Room.Campus);
        });
        AddButton(Page.Home, home, "Settings", new Vector2(-w * 0.11f, -h * 0.36f), new Vector2(w * 0.2f, h * 0.08f), ButtonColor, () => SetPage(Page.Settings));
        AddButton(Page.Home, home, "Progress", new Vector2(w * 0.11f, -h * 0.36f), new Vector2(w * 0.2f, h * 0.08f), ButtonColor, () => SetPage(Page.Progress));
        AddButton(Page.Home, home, "Controls", new Vector2(w * 0.33f, -h * 0.36f), new Vector2(w * 0.2f, h * 0.08f), ButtonColor, () => SetPage(Page.Help));
        Txt(home, "by Diyorbek Ismoilov", new Vector2(w * 0.36f, -h * 0.455f), new Vector2(w * 0.25f, h * 0.035f), TextAlignmentOptions.Right, Grey);

        // SETTINGS
        Transform set = NewPage(Page.Settings);
        Txt(set, "Settings", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        OptionRow(set, "Audience mood", h * 0.27f, AudienceManager.IntensityNames, () => comfort, v => comfort = v);
        moodHelpText = Txt(set, "", new Vector2(w * 0.1f, h * 0.195f), new Vector2(w * 0.72f, h * 0.05f), TextAlignmentOptions.Left, Grey);
        OptionRow(set, "Audience size", h * 0.115f, SizeNames, () => size, v => size = v);
        OptionRow(set, "Talk length", h * 0.01f, LengthNames, () => length, v => length = v);
        OptionRow(set, "Questions after", -h * 0.095f, new[] { "Off", "1", "2", "3" }, () => questionCount, v => questionCount = v);
        OptionRow(set, "Notes board", -h * 0.20f, new[] { "On", "Off" }, () => notes ? 0 : 1, v => notes = v == 0);
        OptionRow(set, "Live tips", -h * 0.305f, new[] { "On", "Off" }, () => tips ? 0 : 1, v => tips = v == 0);
        AddButton(Page.Settings, set, "Back", new Vector2(0f, -h * 0.42f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Home));

        // CONTROLS
        Transform help = NewPage(Page.Help);
        Txt(help, "Controls", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        string[,] rows =
        {
            { "Trigger", "press a menu button" },
            { "A", "start the talk" },
            { "B", "finish the talk and see results" },
            { "X", "change audience mood" },
            { "Right stick", "next / previous note on the notes board" },
        };
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = h * (0.24f - i * 0.085f);
            Box("Key" + i, help, new Vector3(-w * 0.28f, y, ZCard), new Vector3(w * 0.18f, h * 0.065f, 0.004f), Mat(CardColor), false);
            Txt(help, rows[i, 0], new Vector2(-w * 0.28f, y), new Vector2(w * 0.16f, h * 0.05f), TextAlignmentOptions.Center, Accent, FontStyles.Bold);
            Txt(help, rows[i, 1], new Vector2(w * 0.12f, y), new Vector2(w * 0.55f, h * 0.05f), TextAlignmentOptions.Left, Color.white);
        }
        Txt(help, "Tip: pause 1-2 seconds after each key point. Silences longer than 4 seconds lose the audience.",
            new Vector2(0f, -h * 0.24f), new Vector2(w * 0.82f, h * 0.08f), TextAlignmentOptions.Center, Yellow);
        AddButton(Page.Help, help, "Back", new Vector2(0f, -h * 0.39f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Home));

        // COUNTDOWN
        Transform cd = NewPage(Page.Countdown);
        Txt(cd, "Get ready", new Vector2(0f, h * 0.25f), new Vector2(w * 0.8f, h * 0.1f), TextAlignmentOptions.Center, Grey);
        ringDim = Mat(new Color(0.16f, 0.20f, 0.29f));
        ringLit = Mat(StartColor);
        for (int i = 0; i < ringSegments.Length; i++)
        {
            float ang = i * 360f / ringSegments.Length;
            Vector3 dir = Quaternion.Euler(0f, 0f, -ang) * Vector3.up;
            ringSegments[i] = Box("Ring" + i, cd, new Vector3(0f, -h * 0.02f, ZCard) + dir * 0.17f, new Vector3(0.012f, 0.034f, 0.004f), ringDim, false);
            ringSegments[i].transform.localRotation = Quaternion.Euler(0f, 0f, -ang);
        }
        countdownText = Txt(cd, "3", new Vector2(0f, -h * 0.02f), new Vector2(w * 0.18f, h * 0.24f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);

        // AFTER TALK = report page (filled in FillReport)
        Transform after = NewPage(Page.AfterTalk);
        reportTitle = Txt(after, "Well done!", new Vector2(-w * 0.12f, h * 0.39f), new Vector2(w * 0.62f, h * 0.09f), TextAlignmentOptions.Left, Yellow, FontStyles.Bold);
        reportGrade = Txt(after, "B", new Vector2(w * 0.36f, h * 0.385f), new Vector2(w * 0.14f, h * 0.12f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        reportBadge = Txt(after, "", new Vector2(w * 0.33f, h * 0.30f), new Vector2(w * 0.26f, h * 0.035f), TextAlignmentOptions.Center, Yellow, FontStyles.Bold);
        Txt(after, "Audience engagement during your talk   (red lines = long silences)", new Vector2(-w * 0.12f, h * 0.30f), new Vector2(w * 0.62f, h * 0.045f), TextAlignmentOptions.Left, Grey);

        graphMin = new Vector2(-w * 0.40f, h * 0.0f);
        graphMax = new Vector2(w * 0.40f, h * 0.24f);
        Box("GraphCard", after, new Vector3(0f, h * 0.12f, ZCard), new Vector3(w * 0.9f, h * 0.30f, 0.004f), Mat(CardColor), false);
        Box("Graph50", after, new Vector3(0f, (graphMin.y + graphMax.y) / 2f, ZCard - 0.003f), new Vector3(graphMax.x - graphMin.x, 0.002f, 0.001f), Mat(new Color(0.25f, 0.29f, 0.38f)), false);
        Txt(after, "100%", new Vector2(-w * 0.425f, graphMax.y), new Vector2(w * 0.05f, h * 0.03f), TextAlignmentOptions.Right, Grey);
        Txt(after, "50%", new Vector2(-w * 0.425f, (graphMin.y + graphMax.y) / 2f), new Vector2(w * 0.05f, h * 0.03f), TextAlignmentOptions.Right, Grey);
        Txt(after, "0:00", new Vector2(graphMin.x, graphMin.y - h * 0.02f), new Vector2(w * 0.08f, h * 0.03f), TextAlignmentOptions.Left, Grey);
        graphEndLabel = Txt(after, "", new Vector2(graphMax.x - w * 0.04f, graphMin.y - h * 0.02f), new Vector2(w * 0.08f, h * 0.03f), TextAlignmentOptions.Right, Grey);
        graphNote = Txt(after, "", new Vector2(0f, h * 0.12f), new Vector2(w * 0.6f, h * 0.06f), TextAlignmentOptions.Center, Grey);

        // bar chart: up to 60 bars, each one an average of a slice of the talk.
        // Bars and silence marks live in their own container because their positions change each talk.
        graphRoot = new GameObject("Graph").transform;
        graphRoot.SetParent(after, false);
        for (int i = 0; i < barColors.Length; i++) barColors[i] = Mat(Gauge(i / (barColors.Length - 1f)));
        for (int i = 0; i < bars.Length; i++)
        {
            bars[i] = Box("Bar" + i, graphRoot, Vector3.zero, Vector3.one * 0.01f, barColors[0], false);
            bars[i].SetActive(false);
        }
        for (int i = 0; i < silenceMarks.Length; i++)
        {
            silenceMarks[i] = Box("SilenceMark" + i, graphRoot, Vector3.zero, new Vector3(0.004f, graphMax.y - graphMin.y, 0.001f), Mat(new Color(0.95f, 0.3f, 0.3f)), false);
            silenceMarks[i].SetActive(false);
        }

        string[] statNames = { "Pace", "Voice (pitch variety)", "Volume", "Eye contact  L / C / R", "Q&A answers" };
        float sw = w * 0.168f;
        for (int i = 0; i < statNames.Length; i++)
        {
            float x = -w * 0.36f + i * w * 0.18f;
            Box("Stat" + i, after, new Vector3(x, -h * 0.15f, ZCard), new Vector3(sw, h * 0.18f, 0.004f), Mat(CardColor), false);
            statValues[i] = Txt(after, "-", new Vector2(x, -h * 0.125f), new Vector2(sw * 0.9f, h * 0.08f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            statLabels[i] = Txt(after, statNames[i], new Vector2(x, -h * 0.205f), new Vector2(sw * 0.9f, h * 0.04f), TextAlignmentOptions.Center, Grey);
        }
        AddButton(Page.AfterTalk, after, "Practice again", new Vector2(-w * 0.33f, -h * 0.37f), new Vector2(w * 0.2f, h * 0.09f), StartColor, () => SetPage(Page.Countdown));
        listenButton = AddButton(Page.AfterTalk, after, "Listen", new Vector2(-w * 0.11f, -h * 0.37f), new Vector2(w * 0.2f, h * 0.09f), ButtonColor, ToggleReplay);
        AddButton(Page.AfterTalk, after, "Eye map", new Vector2(w * 0.11f, -h * 0.37f), new Vector2(w * 0.2f, h * 0.09f), ButtonColor, () => SetPage(Page.Map));
        AddButton(Page.AfterTalk, after, "Main menu", new Vector2(w * 0.33f, -h * 0.37f), new Vector2(w * 0.2f, h * 0.09f), ButtonColor, () => SetPage(Page.Home));
        playhead = Box("Playhead", graphRoot, Vector3.zero, new Vector3(0.004f, graphMax.y - graphMin.y + 0.02f, 0.001f), Mat(Color.white), false);
        playhead.SetActive(false);

        // PROGRESS
        Transform prog = NewPage(Page.Progress);
        Txt(prog, "Your progress", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        Txt(prog, "Average engagement of your last talks", new Vector2(0f, h * 0.29f), new Vector2(w * 0.8f, h * 0.045f), TextAlignmentOptions.Center, Grey);
        Box("ProgressCard", prog, new Vector3(0f, h * 0.06f, ZCard), new Vector3(w * 0.9f, h * 0.38f, 0.004f), Mat(CardColor), false);
        progressRoot = new GameObject("ProgressChart").transform;
        progressRoot.SetParent(prog, false);
        for (int i = 0; i < progressBars.Length; i++)
        {
            progressBars[i] = Box("Session" + i, progressRoot, Vector3.zero, Vector3.one * 0.01f, barColors[0], false);
            progressValues[i] = Txt(progressRoot, "", Vector2.zero, new Vector2(w * 0.07f, h * 0.04f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            progressDates[i] = Txt(progressRoot, "", Vector2.zero, new Vector2(w * 0.075f, h * 0.035f), TextAlignmentOptions.Center, Grey);
        }
        progressSummary = Txt(prog, "", new Vector2(0f, -h * 0.20f), new Vector2(w * 0.85f, h * 0.06f), TextAlignmentOptions.Center, Color.white);
        AddButton(Page.Progress, prog, "Back", new Vector2(-w * 0.13f, -h * 0.39f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Home));
        AddButton(Page.Progress, prog, "Badges", new Vector2(w * 0.13f, -h * 0.39f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Badges));

        // WARM UP
        Transform warm = NewPage(Page.WarmUp);
        Txt(warm, "Warm up: box breathing", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        Txt(warm, "Slow breathing calms your nerves before a talk. Follow the ring.", new Vector2(0f, h * 0.29f), new Vector2(w * 0.8f, h * 0.045f), TextAlignmentOptions.Center, Grey);
        var breathRoot = new GameObject("BreathRing").transform;
        breathRoot.SetParent(warm, false);
        breathRoot.localPosition = new Vector3(0f, -h * 0.02f, ZCard);
        Material breathMat = Mat(Accent);
        for (int i = 0; i < breathSegments.Length; i++)
        {
            float ang = i * 360f / breathSegments.Length;
            breathSegments[i] = Box("Breath" + i, breathRoot, Vector3.zero, new Vector3(0.01f, 0.03f, 0.004f), breathMat, false).transform;
            breathSegments[i].localRotation = Quaternion.Euler(0f, 0f, -ang);
        }
        breathPhase = Txt(warm, "Breathe in", new Vector2(0f, h * 0.0f), new Vector2(w * 0.24f, h * 0.07f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        breathCount = Txt(warm, "4", new Vector2(0f, -h * 0.07f), new Vector2(w * 0.1f, h * 0.06f), TextAlignmentOptions.Center, Accent, FontStyles.Bold);
        breathRound = Txt(warm, "", new Vector2(0f, -h * 0.29f), new Vector2(w * 0.4f, h * 0.04f), TextAlignmentOptions.Center, Grey);
        AddButton(Page.WarmUp, warm, "Back", new Vector2(-w * 0.13f, -h * 0.39f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Home));
        AddButton(Page.WarmUp, warm, "Start talk", new Vector2(w * 0.13f, -h * 0.39f), new Vector2(w * 0.22f, h * 0.08f), StartColor, () => SetPage(Page.Countdown));

        // BADGES
        Transform badges = NewPage(Page.Badges);
        badgesTitle = Txt(badges, "Badges", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        badgeOn = Mat(new Color(0.16f, 0.42f, 0.30f));
        badgeOff = Mat(CardColor);
        float tw = w * 0.17f, th = h * 0.27f;
        for (int i = 0; i < badgeTiles.Length; i++)
        {
            float x = -w * 0.36f + (i % 5) * w * 0.18f;
            float y = i < 5 ? h * 0.13f : -h * 0.17f;
            badgeTiles[i] = Box("Badge" + i, badges, new Vector3(x, y, ZCard), new Vector3(tw, th, 0.004f), badgeOff, false);
            badgeTitles[i] = Txt(badges, "", new Vector2(x, y + th * 0.25f), new Vector2(tw * 0.9f, th * 0.3f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
            badgeTexts[i] = Txt(badges, "", new Vector2(x, y - th * 0.15f), new Vector2(tw * 0.88f, th * 0.42f), TextAlignmentOptions.Center, Grey);
        }
        AddButton(Page.Badges, badges, "Back", new Vector2(0f, -h * 0.40f), new Vector2(w * 0.22f, h * 0.08f), ButtonColor, () => SetPage(Page.Progress));

        // ATTENTION MAP
        Transform map = NewPage(Page.Map);
        Txt(map, "Where you looked", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        Txt(map, "Seen from above. <color=#4DE68C>Green</color> = got your eye contact, <color=#F24D4D>red</color> = ignored.", new Vector2(0f, h * 0.29f), new Vector2(w * 0.85f, h * 0.045f), TextAlignmentOptions.Center, Grey);
        Box("MapCard", map, new Vector3(0f, h * 0.0f, ZCard), new Vector3(w * 0.8f, h * 0.48f, 0.004f), Mat(CardColor), false);
        mapRoot = new GameObject("MapDots").transform;
        mapRoot.SetParent(map, false);
        for (int i = 0; i < mapDots.Length; i++)
        {
            mapDots[i] = Box("Seat" + i, mapRoot, Vector3.zero, new Vector3(0.03f, 0.03f, 0.004f), barColors[0], false);
            mapDots[i].SetActive(false);
        }
        Box("You", map, new Vector3(0f, -h * 0.215f, ZCard - 0.004f), new Vector3(0.04f, 0.02f, 0.004f), Mat(Color.white), false);
        Txt(map, "You", new Vector2(0f, -h * 0.185f), new Vector2(w * 0.1f, h * 0.035f), TextAlignmentOptions.Center, Color.white);
        mapSummary = Txt(map, "", new Vector2(0f, -h * 0.30f), new Vector2(w * 0.85f, h * 0.05f), TextAlignmentOptions.Center, Color.white);
        AddButton(Page.Map, map, "Back to report", new Vector2(0f, -h * 0.40f), new Vector2(w * 0.28f, h * 0.08f), ButtonColor, () => SetPage(Page.AfterTalk));

        // CAMPUS: choose a room
        Transform campus = NewPage(Page.Campus);
        Txt(campus, "Where do you want to practise?", new Vector2(0f, h * 0.38f), new Vector2(w * 0.9f, h * 0.1f), TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        Txt(campus, "Point at a room and pull the trigger. Each room has its own audience and difficulty.", new Vector2(0f, h * 0.29f), new Vector2(w * 0.85f, h * 0.045f), TextAlignmentOptions.Center, Grey);
        var roomTexts = new List<TextMeshPro>();
        for (int i = 0; i < PracticeRooms.Choices.Length; i++)
        {
            var info = PracticeRooms.Choices[i];
            float x = (i % 2 == 0 ? -1f : 1f) * w * 0.225f, y = i < 2 ? h * 0.10f : -h * 0.20f;
            Box("RoomCard" + i, campus, new Vector3(x, y, ZCard), new Vector3(w * 0.42f, h * 0.26f, 0.004f), Mat(CardColor), false);
            Color c = info.difficulty == "Hard" ? new Color(0.75f, 0.25f, 0.25f) : info.difficulty == "Easy" ? StartColor : new Color(0.25f, 0.45f, 0.75f);
            var room = info.id;
            AddButton(Page.Campus, campus, info.title, new Vector2(x, y + h * 0.06f), new Vector2(w * 0.36f, h * 0.09f), c, () =>
            {
                if (PracticeRooms.Instance != null) PracticeRooms.Instance.Enter(room);
            });
            roomTexts.Add(Txt(campus, info.description, new Vector2(x, y - h * 0.035f), new Vector2(w * 0.38f, h * 0.05f), TextAlignmentOptions.Center, Color.white));
            Txt(campus, $"Audience: {info.people}   ·   {info.difficulty}", new Vector2(x, y - h * 0.09f), new Vector2(w * 0.38f, h * 0.035f), TextAlignmentOptions.Center, Grey);
        }
        SameFontSize(roomTexts);

        // same font size for texts of the same kind (auto-size alone makes long labels smaller)
        var byHeight = new Dictionary<int, List<TextMeshPro>>();
        foreach (var b in buttons)
        {
            int key = Mathf.RoundToInt(b.root.localScale.y * 1000f);
            if (!byHeight.TryGetValue(key, out var list)) byHeight[key] = list = new List<TextMeshPro>();
            list.Add(b.label);
        }
        foreach (var list in byHeight.Values) SameFontSize(list);
        SameFontSize(stepTextList);
        SameFontSize(new List<TextMeshPro>(statLabels));

        // remember every element's place for the slide-in animation (top elements first)
        foreach (var kv in pages)
        {
            var items = new List<Transform>();
            foreach (Transform child in kv.Value.transform) { items.Add(child); itemBase[child] = child.localPosition; }
            items.Sort((a, b) => b.localPosition.y.CompareTo(a.localPosition.y));
            pageItems[kv.Key] = items;
        }

        panel.gameObject.SetActive(false);
    }

    // auto-size each text once, then give all of them the smallest size so they match
    static void SameFontSize(List<TextMeshPro> texts)
    {
        float min = float.MaxValue;
        foreach (var t in texts) { t.ForceMeshUpdate(); min = Mathf.Min(min, t.fontSize); }
        foreach (var t in texts) { t.enableAutoSizing = false; t.fontSize = min; }
    }

    Transform NewPage(Page p)
    {
        var go = new GameObject(p.ToString());
        go.transform.SetParent(panel, false);
        pages[p] = go;
        return go.transform;
    }

    // a label on the left and one button per option on the right; the chosen one is highlighted
    void OptionRow(Transform parent, string title, float y, string[] options, Func<int> get, Action<int> set)
    {
        float w = panelSize.x, h = panelSize.y;
        Txt(parent, title, new Vector2(-w * 0.31f, y), new Vector2(w * 0.28f, h * 0.06f), TextAlignmentOptions.Left, Color.white);
        float areaW = w * 0.58f, gap = w * 0.015f;
        float bw = (areaW - gap * (options.Length - 1)) / options.Length;
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            float x = -w * 0.13f + bw / 2f + i * (bw + gap);
            var b = AddButton(Page.Settings, parent, options[i], new Vector2(x, y), new Vector2(bw, h * 0.08f), ButtonColor, () =>
            {
                set(index);
                ApplySettings();
            });
            b.isSelected = () => get() == index;
        }
    }

    MenuButton AddButton(Page p, Transform parent, string text, Vector2 pos, Vector2 size, Color color, Action onClick)
    {
        var mat = Mat(color);
        GameObject go = Box("Button " + text, parent, new Vector3(pos.x, pos.y, ZButton), new Vector3(size.x, size.y, 0.02f), mat, true);
        var label = Txt(go.transform.parent, text, pos, size * 0.8f, TextAlignmentOptions.Center, Color.white, FontStyles.Bold);
        label.transform.SetParent(go.transform, true);   // label moves and scales with its button
        var b = new MenuButton { page = p, root = go.transform, mat = mat, label = label, baseColor = color, onClick = onClick };
        buttons.Add(b);
        byCollider[go.GetComponent<Collider>()] = b;
        return b;
    }

    void BuildLaser()
    {
        laser = new GameObject("Menu Laser").AddComponent<LineRenderer>();
        laser.transform.SetParent(transform, false);
        laser.positionCount = 2;
        laser.widthMultiplier = 0.004f;
        laser.material = Mat(Accent);
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.enabled = false;

        cursor = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        cursor.name = "Menu Cursor";
        Destroy(cursor.GetComponent<Collider>());
        cursor.SetParent(transform, false);
        cursor.localScale = Vector3.one * 0.018f;
        cursor.GetComponent<Renderer>().sharedMaterial = Mat(Color.white);
        cursor.gameObject.SetActive(false);
    }

    // ---------- pages and flow ----------

    void SetPage(Page p)
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        bool wasHidden = page == Page.Hidden;
        page = p;
        foreach (var kv in pages) kv.Value.SetActive(kv.Key == p);
        panel.gameObject.SetActive(p != Page.Hidden);
        keyIndex = -1;
        keyboardMode = false;
        hovered = null;
        if (p == Page.Hidden) { StopReplay(); laser.enabled = false; cursor.gameObject.SetActive(false); return; }

        placeRaise = p == Page.AfterTalk ? 0.12f : 0f;
        if (wasHidden) { PlaceInFrontOfSpeaker(placeRaise); following = false; }
        popTimer = 0f;
        entranceTime = 0f;
        RefreshTexts();
        if (p != Page.AfterTalk) StopReplay();
        if (p == Page.AfterTalk) { FillReport(); routine = StartCoroutine(RevealReport()); }
        if (p == Page.Progress) FillProgress();
        if (p == Page.WarmUp) { warmTime = 0f; lastBreathPhase = -1; }
        if (p == Page.Badges) FillBadges();
        if (p == Page.Map) FillMap();
        if (p == Page.Countdown) routine = StartCoroutine(Countdown());
    }

    IEnumerator Countdown()
    {
        ApplySettings();
        const float total = 3f;
        float t = 0f;
        int shown = 0;
        foreach (var seg in ringSegments) seg.GetComponent<Renderer>().sharedMaterial = ringDim;
        countdownText.color = Color.white;
        while (t < total)
        {
            int n = 3 - (int)t;
            if (n != shown)
            {
                shown = n;
                countdownText.text = n.ToString();
                numberPop = 0f;
                Play(SoundBank.Tick);
                Buzz(0.15f, 0.03f);
            }
            int lit = Mathf.FloorToInt(t / total * ringSegments.Length);   // the ring fills like a clock
            for (int i = 0; i < ringSegments.Length; i++)
                ringSegments[i].GetComponent<Renderer>().sharedMaterial = i < lit ? ringLit : ringDim;
            t += Time.deltaTime;
            yield return null;
        }
        foreach (var seg in ringSegments) seg.GetComponent<Renderer>().sharedMaterial = ringLit;
        countdownText.text = "Go!";
        countdownText.color = StartColor;
        numberPop = 0f;
        Play(SoundBank.Go);
        Buzz(0.45f, 0.08f);
        yield return new WaitForSeconds(0.45f);
        routine = null;
        if (audience.Current != AudienceManager.State.Listening) audience.StartSession(); // hides the menu via OnSessionState
    }

    void OnSessionState(AudienceManager.State s)
    {
        if (s == AudienceManager.State.Listening)
        {
            sessionRecorded = false;
            if (replayClip != null) { Destroy(replayClip); replayClip = null; }   // a new talk = a new recording
            SetPage(Page.Hidden);
        }   // also when A is pressed
        else if (s == AudienceManager.State.Applause) StartCoroutine(ShowAfterTalk());
    }

    IEnumerator ShowAfterTalk()
    {
        yield return new WaitForSeconds(3f);    // let the applause and results land first
        if (audience.Current == AudienceManager.State.Applause && page == Page.Hidden) SetPage(Page.AfterTalk);
    }

    // put the panel at eye height in front of the speaker, turned to face them
    void PlaceInFrontOfSpeaker(float raise)
    {
        if (TargetPose(raise, out Vector3 pos, out Quaternion rot)) transform.SetPositionAndRotation(pos, rot);
    }

    bool TargetPose(float raise, out Vector3 pos, out Quaternion rot)
    {
        pos = transform.position; rot = transform.rotation;
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        pos = cam.transform.position + forward * distance + Vector3.up * (raise - 0.05f);
        rot = Quaternion.LookRotation(forward);
        return true;
    }

    // "tag-along": if you turn away more than 50 degrees, the panel glides back in front of you
    void FollowHead(float dt)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 look = cam.transform.forward; look.y = 0f;
        Vector3 toPanel = transform.position - cam.transform.position; toPanel.y = 0f;
        if (look.sqrMagnitude < 0.01f || toPanel.sqrMagnitude < 0.01f) return;
        if (Vector3.Angle(look, toPanel) > 50f) following = true;
        if (!following || !TargetPose(placeRaise, out Vector3 pos, out Quaternion rot)) return;
        transform.position = Vector3.Lerp(transform.position, pos, dt * 3f);
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, dt * 3f);
        if (Vector3.Distance(transform.position, pos) < 0.03f) following = false;
    }

    // ---------- report page ----------

    void FillReport()
    {
        var a = audience;
        float avg = a.AverageEngagement;
        string grade = avg >= 0.8f ? "A" : avg >= 0.65f ? "B" : avg >= 0.5f ? "C" : "D";
        reportGrade.text = grade;
        celebrate = false;
        reportGrade.color = Gauge(avg);
        SetReportTitle(0f);

        // session counter and personal best (saved on the headset)
        if (!sessionRecorded)
        {
            sessionRecorded = true;
            celebrate = grade == "A";            // only the first time the report opens, not when coming back from the map
            int sessions = PlayerPrefs.GetInt("pst.sessions", 0) + 1;
            float best = PlayerPrefs.GetFloat("pst.best", 0f);
            bool newBest = a.SessionSeconds >= 20f && avg > best;
            PlayerPrefs.SetInt("pst.sessions", sessions);
            if (newBest) PlayerPrefs.SetFloat("pst.best", avg);
            PlayerPrefs.Save();
            if (a.SessionSeconds >= 10f)
                SessionHistory.Add(new SessionHistory.Record
                {
                    ticks = DateTime.Now.Ticks,
                    seconds = a.SessionSeconds,
                    engagement = avg,
                    eyeContact = a.Gaze.Score,
                    wpm = a.WordsPerMinute,
                    goodPauses = a.GoodPauses,
                    longSilences = a.LongPauses,
                    room = PracticeRooms.Instance != null ? PracticeRooms.Instance.CurrentTitle : "Lecture hall",
                });
            reportBadge.text = newBest && sessions > 1 ? "New personal best!" : $"Session {sessions}";
            reportBadge.color = newBest && sessions > 1 ? Yellow : Grey;
            if (newBest && sessions > 1) celebrate = true;

            var fresh = Achievements.Check(new Achievements.Talk
            {
                sessionNumber = sessions,
                seconds = a.SessionSeconds,
                engagement = avg,
                eyeContact = a.Gaze.Score,
                targetSeconds = a.TargetSeconds,
                goodPauses = a.GoodPauses,
                longSilences = a.LongPauses,
                mood = a.IntensityIndex,
                answers = QuestionTime.LastAnswers.Count,
                distractions = StageDirector.DistractionsTotal,
                distractionsHandled = StageDirector.DistractionsHandled,
            });
            if (fresh.Count > 0)
            {
                reportBadge.text = "Badge: " + fresh[0].title + (fresh.Count > 1 ? $" +{fresh.Count - 1}" : "");
                reportBadge.color = Yellow;
                celebrate = true;
            }
        }

        // engagement graph
        var points = a.Timeline;
        bool enough = points.Count >= 3;
        graphNote.text = enough ? "" : "Talk longer than a few seconds to see the graph.";
        graphEndLabel.text = Clock(a.SessionSeconds);
        barCount = enough ? Mathf.Min(bars.Length, points.Count) : 0;
        float slot = (graphMax.x - graphMin.x) / Mathf.Max(1, barCount);
        for (int i = 0; i < bars.Length; i++)
        {
            bool show = i < barCount;
            bars[i].SetActive(show);
            if (!show) continue;
            // average the seconds that fall into this bar
            int from = i * points.Count / barCount, to = Mathf.Max(from + 1, (i + 1) * points.Count / barCount);
            float sum = 0f;
            for (int k = from; k < to; k++) sum += points[k];
            float v = Mathf.Clamp(sum / (to - from), 0.02f, 1f);
            barHeights[i] = (graphMax.y - graphMin.y) * v;               // RevealReport grows the bar to this
            bars[i].transform.localPosition = new Vector3(graphMin.x + slot * (i + 0.5f), graphMin.y, ZCard - 0.004f);
            bars[i].transform.localScale = new Vector3(slot * 0.75f, 0.0001f, 0.002f);
            bars[i].GetComponent<Renderer>().sharedMaterial = barColors[Mathf.RoundToInt(v * (barColors.Length - 1))];   // red = bored, green = engaged
        }
        for (int i = 0; i < silenceMarks.Length; i++)
        {
            bool show = enough && i < a.LongPauseTimes.Count;
            silenceMarks[i].SetActive(show);
            if (show)
            {
                Vector3 p = GraphPoint(Mathf.Clamp01(a.LongPauseTimes[i] / Mathf.Max(1f, a.SessionSeconds)), 0f);
                silenceMarks[i].transform.localPosition = new Vector3(p.x, (graphMin.y + graphMax.y) / 2f, ZCard - 0.006f);
            }
        }

        // voice and eye contact
        float wpm = a.WordsPerMinute;
        Stat(0, wpm > 0f ? $"~{wpm:0} wpm" : "-", a.PaceLabel);
        var voice = a.Voice;
        Stat(1, voice != null && a.VarietyLabel != "-" ? $"{a.VarietyLabel} <size=60%>{voice.PitchVariety:0.0} st</size>" : "-", a.VarietyLabel);
        Stat(2, a.VolumeLabel, a.VolumeLabel);
        var gz = a.Gaze;
        statValues[3].text = $"{Pct(gz.AudienceShare(GazeTracker.Zone.Left))} / {Pct(gz.AudienceShare(GazeTracker.Zone.Center))} / {Pct(gz.AudienceShare(GazeTracker.Zone.Right))}";
        statValues[3].color = Gauge(gz.Score);

        // Q&A
        var qa = QuestionTime.LastAnswers;
        if (qa.Count == 0) Stat(4, "-", "-");
        else
        {
            float talk = 0f, think = 0f;
            foreach (var x in qa) { talk += x.answerSeconds; think += x.thinkSeconds; }
            talk /= qa.Count; think /= qa.Count;
            bool good = think <= 6f && talk >= 8f && talk <= 90f;
            Stat(4, $"{qa.Count} <size=60%>avg {talk:0} s</size>", good ? "Good" : "Ok");
        }
    }

    // ---------- listen to your talk ----------

    void ToggleReplay()
    {
        if (replay.isPlaying) { StopReplay(); return; }
        if (replayClip == null && audience.Mic != null) replayClip = audience.Mic.CreateReplayClip();
        if (replayClip == null) { listenButton.label.text = "No audio"; return; }
        replay.clip = replayClip;
        replay.Play();
        listenButton.label.text = "Stop";
        playhead.SetActive(true);
    }

    void StopReplay()
    {
        if (replay != null) replay.Stop();
        if (listenButton != null) listenButton.label.text = "Listen";
        if (playhead != null) playhead.SetActive(false);
    }

    // white line that walks along the engagement graph while the recording plays
    void UpdatePlayhead()
    {
        if (playhead == null || !playhead.activeSelf) return;
        if (!replay.isPlaying) { StopReplay(); return; }
        float t = replayClip.length > 0f ? replay.time / replayClip.length : 0f;
        playhead.transform.localPosition = new Vector3(Mathf.Lerp(graphMin.x, graphMax.x, t), (graphMin.y + graphMax.y) / 2f, ZCard - 0.008f);
    }

    // ---------- warm-up breathing ----------

    void AnimateBreathing(float dt)
    {
        warmTime += dt;
        float cycle = BreathPhase * 4f;
        int round = Mathf.FloorToInt(warmTime / cycle);
        float radius;
        if (round >= BreathRounds)
        {
            radius = 0.12f;
            breathPhase.text = "Ready!";
            breathCount.text = "";
            breathRound.text = "You are calm and ready. Start your talk.";
        }
        else
        {
            float inCycle = warmTime - round * cycle;
            int phase = Mathf.FloorToInt(inCycle / BreathPhase);              // 0 in, 1 hold, 2 out, 3 hold
            float k = (inCycle - phase * BreathPhase) / BreathPhase;
            float smooth = k * k * (3f - 2f * k);
            float small = 0.08f, big = 0.18f;
            radius = phase == 0 ? Mathf.Lerp(small, big, smooth) : phase == 1 ? big : phase == 2 ? Mathf.Lerp(big, small, smooth) : small;
            string[] names = { "Breathe in", "Hold", "Breathe out", "Hold" };
            breathPhase.text = names[phase];
            breathCount.text = Mathf.CeilToInt(BreathPhase - (inCycle - phase * BreathPhase)).ToString();
            breathRound.text = $"Round {round + 1} of {BreathRounds}";
            int id = round * 4 + phase;
            if (id != lastBreathPhase) { lastBreathPhase = id; Play(SoundBank.Tick, 0.25f); }
        }
        for (int i = 0; i < breathSegments.Length; i++)
        {
            float ang = i * 360f / breathSegments.Length;
            breathSegments[i].localPosition = Quaternion.Euler(0f, 0f, -ang) * Vector3.up * radius;
        }
    }

    // ---------- badges ----------

    void FillBadges()
    {
        var all = Achievements.All;
        badgesTitle.text = $"Badges   <size=70%><color=#9AA1B3>{Achievements.UnlockedCount} of {all.Count} unlocked</color></size>";
        for (int i = 0; i < badgeTiles.Length; i++)
        {
            bool exists = i < all.Count;
            badgeTiles[i].SetActive(exists);
            badgeTitles[i].gameObject.SetActive(exists);
            badgeTexts[i].gameObject.SetActive(exists);
            if (!exists) continue;
            bool on = all[i].Unlocked;
            badgeTiles[i].GetComponent<Renderer>().sharedMaterial = on ? badgeOn : badgeOff;
            badgeTitles[i].text = all[i].title;
            badgeTitles[i].color = on ? Color.white : Grey;
            badgeTexts[i].text = all[i].description;
            badgeTexts[i].color = on ? new Color(0.85f, 1f, 0.9f) : new Color(0.45f, 0.48f, 0.55f);
        }
    }

    // ---------- attention map ----------

    void FillMap()
    {
        var gz = audience.Gaze;
        var seats = gz.Seated;
        float w = panelSize.x, h = panelSize.y;
        Vector3 fwd = gz.AudienceForward.normalized, right = Vector3.Cross(Vector3.up, fwd);
        float maxX = 0.5f, maxY = 0.5f, maxSeconds = 0.01f;
        for (int i = 0; i < seats.Count; i++)
        {
            if (seats[i] == null) continue;
            Vector3 rel = seats[i].transform.position - gz.SpeakerPosition;
            maxX = Mathf.Max(maxX, Mathf.Abs(Vector3.Dot(rel, right)));
            maxY = Mathf.Max(maxY, Vector3.Dot(rel, fwd));
            maxSeconds = Mathf.Max(maxSeconds, gz.SecondsLookedAt(i));
        }
        // fit the hall into the card: the speaker at the bottom, the back row at the top
        float scale = Mathf.Min(w * 0.36f / maxX, h * 0.40f / maxY);
        int looked = 0;
        for (int i = 0; i < mapDots.Length; i++)
        {
            bool show = i < seats.Count && seats[i] != null;
            mapDots[i].SetActive(show);
            if (!show) continue;
            Vector3 rel = seats[i].transform.position - gz.SpeakerPosition;
            float x = Vector3.Dot(rel, right) * scale, y = -h * 0.215f + Vector3.Dot(rel, fwd) * scale;
            mapDots[i].transform.localPosition = new Vector3(x, y, ZCard - 0.004f);
            float share = gz.SecondsLookedAt(i) / maxSeconds;
            if (gz.SecondsLookedAt(i) >= 1f) looked++;
            mapDots[i].GetComponent<Renderer>().sharedMaterial = barColors[Mathf.RoundToInt(share * (barColors.Length - 1))];
        }
        mapSummary.text = seats.Count == 0 ? "No talk yet."
            : $"You looked at <b>{looked}</b> of {seats.Count} people for at least a second.   Most ignored side: <b>{LookSide(gz.Weakest)}</b>";
    }

    static string LookSide(GazeTracker.Zone z) => z == GazeTracker.Zone.Left ? "left" : z == GazeTracker.Zone.Right ? "right" : "middle";

    // ---------- progress page ----------

    void FillProgress()
    {
        var all = SessionHistory.All;
        int n = Mathf.Min(progressBars.Length, all.Count), first = all.Count - n;
        float w = panelSize.x, h = panelSize.y;
        float left = -w * 0.40f, right = w * 0.40f, bottom = -h * 0.06f, top = h * 0.20f;
        float slot = (right - left) / progressBars.Length;
        for (int i = 0; i < progressBars.Length; i++)
        {
            bool show = i < n;
            progressBars[i].SetActive(show);
            progressValues[i].gameObject.SetActive(show);
            progressDates[i].gameObject.SetActive(show);
            if (!show) continue;
            var r = all[first + i];
            float x = left + slot * (i + 0.5f);
            progressHeights[i] = Mathf.Max(0.005f, (top - bottom) * r.engagement);
            progressBars[i].transform.localPosition = new Vector3(x, bottom, ZCard - 0.004f);
            progressBars[i].transform.localScale = new Vector3(slot * 0.6f, 0.0001f, 0.002f);
            progressBars[i].GetComponent<Renderer>().sharedMaterial = barColors[Mathf.RoundToInt(Mathf.Clamp01(r.engagement) * (barColors.Length - 1))];
            progressValues[i].transform.localPosition = new Vector3(x, bottom + progressHeights[i] + h * 0.03f, ZText);
            progressValues[i].text = Pct(r.engagement);
            progressDates[i].transform.localPosition = new Vector3(x, bottom - h * 0.035f, ZText);
            progressDates[i].text = new DateTime(r.ticks).ToString("dd MMM");
        }

        if (all.Count == 0) { progressSummary.text = "No talks yet. Finish a talk (10+ seconds) to see your progress here."; return; }
        float best = 0f;
        foreach (var r in all) best = Mathf.Max(best, r.engagement);
        string trend = "";
        if (all.Count >= 4)
        {
            // compare the newer half of the shown talks with the older half
            int half = n / 2;
            float older = 0f, newer = 0f;
            for (int i = 0; i < half; i++) older += all[first + i].engagement;
            for (int i = n - half; i < n; i++) newer += all[first + i].engagement;
            float diff = (newer - older) / Mathf.Max(1, half) * 100f;
            trend = diff >= 1f ? $"   ·   <color=#4DE68C>+{diff:0}% better lately</color>"
                  : diff <= -1f ? $"   ·   <color=#FFCC40>{diff:0}% lately - keep practising</color>"
                  : "   ·   steady";
        }
        progressSummary.text = $"Talks: {all.Count}   ·   Best: {Pct(best)}{trend}";
    }

    void AnimateProgressBars()
    {
        for (int i = 0; i < progressBars.Length; i++)
        {
            if (!progressBars[i].activeSelf) continue;
            float k = EaseOut((entranceTime - 0.2f - i * 0.06f) / 0.4f);
            float hgt = Mathf.Max(0.0001f, progressHeights[i] * k);
            Transform b = progressBars[i].transform;
            float bottom = -panelSize.y * 0.06f;
            b.localPosition = new Vector3(b.localPosition.x, bottom + hgt / 2f, b.localPosition.z);
            b.localScale = new Vector3(b.localScale.x, hgt, b.localScale.z);
            progressValues[i].transform.localScale = Vector3.one * EaseOutBack((entranceTime - 0.5f - i * 0.06f) / 0.25f);
        }
    }

    void SetReportTitle(float progress)
    {
        float avg = audience.AverageEngagement * progress;             // counts up during the reveal
        string distractions = StageDirector.DistractionsTotal > 0 ? $", distractions handled {StageDirector.DistractionsHandled}/{StageDirector.DistractionsTotal}" : "";
        reportTitle.text = $"Well done!  <size=60%><color=#9AA1B3>{Clock(audience.SessionSeconds)} talk, {Mathf.RoundToInt(avg * 100f)}% engagement{distractions}</color></size>";
    }

    // the report builds itself: bars grow left to right, numbers count up, cards pop in, the grade stamps down
    IEnumerator RevealReport()
    {
        float slotStart = 0.25f, growTime = 0.35f, spread = 0.8f;
        foreach (var v in statValues) v.transform.localScale = Vector3.zero;
        reportGrade.transform.localScale = Vector3.zero;
        reportBadge.transform.localScale = Vector3.zero;
        bool stamped = false;
        float t = 0f;
        while (t < 2.6f)
        {
            t += Time.deltaTime;
            for (int i = 0; i < barCount; i++)
            {
                float k = EaseOut(Mathf.Clamp01((t - slotStart - spread * i / Mathf.Max(1, barCount)) / growTime));
                float hgt = Mathf.Max(0.0001f, barHeights[i] * k);
                Vector3 pos = bars[i].transform.localPosition, sc = bars[i].transform.localScale;
                bars[i].transform.localPosition = new Vector3(pos.x, graphMin.y + hgt / 2f, pos.z);
                bars[i].transform.localScale = new Vector3(sc.x, hgt, sc.z);
            }
            SetReportTitle(Mathf.Clamp01(t / 1.4f));
            for (int i = 0; i < statValues.Length; i++)
                statValues[i].transform.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01((t - 1.1f - i * 0.12f) / 0.3f));
            float g = Mathf.Clamp01((t - 1.7f) / 0.22f);
            if (g > 0f && !stamped)
            {
                stamped = true;
                Play(SoundBank.Success, 0.8f);
                Buzz(0.35f, 0.07f);
                if (celebrate) { AudienceFX.Celebrate(); celebrate = false; }   // confetti for A / best / new badge
            }
            reportGrade.transform.localScale = Vector3.one * (g <= 0f ? 0f : Mathf.Lerp(2.2f, 1f, EaseOut(g)));
            reportBadge.transform.localScale = Vector3.one * EaseOutBack(Mathf.Clamp01((t - 2.0f) / 0.3f));
            yield return null;
        }
        routine = null;
    }

    static float EaseOut(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        x = Mathf.Clamp01(x);
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    void Stat(int i, string value, string label)
    {
        statValues[i].text = value;
        statValues[i].color = label == "Good" || label == "Lively" ? new Color(0.30f, 0.90f, 0.55f) : label == "-" ? Grey : Yellow;
    }

    Vector3 GraphPoint(float x01, float y01) => new Vector3(
        Mathf.Lerp(graphMin.x, graphMax.x, x01), Mathf.Lerp(graphMin.y, graphMax.y, Mathf.Clamp01(y01)), ZText + 0.004f);

    static string Pct(float v) => $"{Mathf.RoundToInt(v * 100f)}%";
    static string Clock(float s) => $"{(int)(s / 60f)}:{(int)s % 60:00}";

    static Color Gauge(float v)
    {
        Color red = new Color(0.95f, 0.30f, 0.30f), green = new Color(0.30f, 0.90f, 0.55f);
        return v < 0.5f ? Color.Lerp(red, Yellow, v * 2f) : Color.Lerp(Yellow, green, (v - 0.5f) * 2f);
    }

    // ---------- settings ----------

    void LoadSettings()
    {
        comfort = PlayerPrefs.GetInt("pst.comfort", audience.IntensityIndex);
        size = PlayerPrefs.GetInt("pst.size", 2);
        length = PlayerPrefs.GetInt("pst.length", 0);
        notes = PlayerPrefs.GetInt("pst.notes", 1) == 1;
        tips = PlayerPrefs.GetInt("pst.tips", 1) == 1;
        questionCount = PlayerPrefs.GetInt("pst.questions", 2);
    }

    void ApplySettings()
    {
        audience.SetIntensityIndex(comfort);
        audience.SetAudienceSize(SizeValues[size]);
        audience.TargetSeconds = LengthValues[length];
        if (prompter != null) prompter.gameObject.SetActive(notes);
        CoachToasts.Enabled = tips;
        audience.QuestionCount = questionCount;

        PlayerPrefs.SetInt("pst.comfort", comfort);
        PlayerPrefs.SetInt("pst.size", size);
        PlayerPrefs.SetInt("pst.length", length);
        PlayerPrefs.SetInt("pst.notes", notes ? 1 : 0);
        PlayerPrefs.SetInt("pst.tips", tips ? 1 : 0);
        PlayerPrefs.SetInt("pst.questions", questionCount);
        PlayerPrefs.Save();
        RefreshTexts();
    }

    void RefreshTexts()
    {
        comfort = audience.IntensityIndex;   // X button may have changed it during the talk
        if (summaryText != null)
            summaryText.text = (PracticeRooms.Instance != null ? $"Room: {PracticeRooms.Instance.CurrentTitle}   ·   " : "") +
                $"Mood: {AudienceManager.IntensityNames[comfort]}   ·   Audience: {SizeNames[size]}   ·   Length: {LengthNames[length]}";
        if (moodHelpText != null) moodHelpText.text = MoodHelp[comfort];
    }

    // ---------- pointing and clicking ----------

    void Update()
    {
        if (panel == null || page == Page.Hidden) return;

        // little "pop" when a page appears
        popTimer = Mathf.Min(1f, popTimer + Time.deltaTime / 0.25f);
        float ease = 1f - Mathf.Pow(1f - popTimer, 3f);
        panel.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, ease);

        // elements slide up into place one after another
        entranceTime += Time.deltaTime;
        if (pageItems.TryGetValue(page, out var items))
        {
            float step = Mathf.Min(0.022f, 0.45f / Mathf.Max(1, items.Count));
            for (int i = 0; i < items.Count; i++)
            {
                float k = EaseOut((entranceTime - i * step) / 0.3f);
                items[i].localPosition = itemBase[items[i]] + Vector3.down * (1f - k) * 0.035f;
            }
        }

        // countdown number punches in
        numberPop = Mathf.Min(1f, numberPop + Time.deltaTime / 0.3f);
        if (countdownText != null) countdownText.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, EaseOut(numberPop));

        if (page == Page.Progress) AnimateProgressBars();
        if (page == Page.WarmUp) AnimateBreathing(Time.deltaTime);
        if (page == Page.AfterTalk) UpdatePlayhead();

        FollowHead(Time.deltaTime);
        UpdatePointer();

        foreach (var b in buttons)
        {
            if (b.page != page) continue;
            bool isHover = b == hovered;
            b.hover = Mathf.MoveTowards(b.hover, isHover ? 1f : 0f, Time.deltaTime * 8f);
            bool selected = b.isSelected != null && b.isSelected();
            Color c = selected ? Accent : b.baseColor;
            c = Color.Lerp(c, Color.Lerp(c, Color.white, 0.35f), b.hover);
            b.mat.SetColor("_BaseColor", c);
            b.label.color = selected ? new Color(0.05f, 0.07f, 0.12f) : Color.white;
            b.root.localScale = new Vector3(BaseScale(b).x * (1f + 0.04f * b.hover), BaseScale(b).y * (1f + 0.04f * b.hover), BaseScale(b).z);
        }
    }

    readonly Dictionary<MenuButton, Vector3> baseScales = new Dictionary<MenuButton, Vector3>();
    Vector3 BaseScale(MenuButton b)
    {
        if (!baseScales.TryGetValue(b, out var s)) baseScales[b] = s = b.root.localScale;
        return s;
    }

    void UpdatePointer()
    {
        bool hasRay = GetPointerRay(out Ray ray, out bool isController);
        MenuButton hit = null;
        Vector3 end = ray.origin + ray.direction * 3f;

        if (hasRay && Physics.Raycast(ray, out RaycastHit info, 10f, ~0, QueryTriggerInteraction.Collide))
        {
            if (byCollider.TryGetValue(info.collider, out var b) && b.page == page) hit = b;
            if (info.collider.transform.IsChildOf(transform)) end = info.point;
        }

        if (hit != null) { hovered = hit; keyIndex = PageButtons().IndexOf(hit); keyboardMode = false; }
        else if (!keyboardMode) hovered = null;   // keep the keyboard selection, drop the pointer one
        if (hit != null && hit != lastHovered) Buzz(0.08f, 0.02f);      // tiny tick when the laser enters a button
        lastHovered = hit;

        laser.enabled = hasRay && isController;
        cursor.gameObject.SetActive(laser.enabled && hit != null);
        if (laser.enabled)
        {
            laser.SetPosition(0, ray.origin);
            laser.SetPosition(1, end);
            cursor.position = end;
        }
    }

    // On the headset: ray from the right controller. In the Editor without a headset: the mouse.
    bool GetPointerRay(out Ray ray, out bool isController)
    {
        ray = default;
        isController = UnityEngine.XR.XRSettings.isDeviceActive;
        if (!isController)
        {
            if (Mouse.current == null || Camera.main == null) return false;
            ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            return true;
        }

        if (rightController == null && !controllerSearched)
        {
            rightController = FindByName("Right Controller");
            controllerSearched = true;          // search the scene only once
        }
        if (rightController != null && rightController.gameObject.activeInHierarchy)
        {
            ray = new Ray(rightController.position, rightController.forward);
            return true;
        }

        // fallback: read the controller pose directly (it is relative to the XR rig's camera offset)
        Camera cam = Camera.main;
        if (cam == null || cam.transform.parent == null) return false;
        Transform space = cam.transform.parent;
        ray = new Ray(space.TransformPoint(handPos.ReadValue<Vector3>()),
                      space.rotation * handRot.ReadValue<Quaternion>() * Vector3.forward);
        return true;
    }

    static Transform FindByName(string name)
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == name) return t;
        return null;
    }

    List<MenuButton> PageButtons() => buttons.FindAll(b => b.page == page);

    void MoveKey(int dir)
    {
        var list = PageButtons();
        if (list.Count == 0) return;
        keyboardMode = true;
        keyIndex = keyIndex < 0 ? 0 : (keyIndex + dir + list.Count) % list.Count;
        hovered = list[keyIndex];
    }

    void Press(MenuButton b)
    {
        if (b.page != page) return;
        Play(SoundBank.Click);
        Buzz(0.3f, 0.04f);
        b.hover = 0f;                 // quick "press in" flash
        b.onClick?.Invoke();
    }

    // ---------- small helpers ----------

    void Play(AudioClip clip, float volume = 1f) => clickSound.PlayOneShot(clip, volume);

    // short vibration of the right controller (does nothing in the Editor without a headset)
    static void Buzz(float amplitude, float seconds)
    {
        if (!UnityEngine.XR.XRSettings.isDeviceActive) return;
        var controller = InputSystem.GetDevice<XRControllerWithRumble>(UnityEngine.InputSystem.CommonUsages.RightHand);
        controller?.SendImpulse(amplitude, seconds);
    }

    Material Mat(Color c)
    {
        var m = new Material(shader);
        m.SetColor("_BaseColor", c);
        return m;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    // TextMeshPro that fits its box (size = width x height in metres)
    static TextMeshPro Txt(Transform parent, string text, Vector2 pos, Vector2 size, TextAlignmentOptions align,
                           Color color, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject("Text " + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, ZText);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = size;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 20f;
        tmp.alignment = align;
        tmp.enableWordWrapping = true;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.text = text;
        return tmp;
    }
}
