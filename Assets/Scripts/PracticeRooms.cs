using System;
using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Several places to practise, plus an outdoor campus where you choose one.
///   Campus      - outside a university building: sky, trees, benches, birds, four lit doors with signs
///   Lecture hall- the original hall of the scene
///   Classroom   - 12 students at desks, whiteboard, bright daylight
///   Interview   - three interviewers behind a table in a quiet office (close and personal)
///   Main stage  - a dark auditorium on raised rows, a red round carpet and a spotlight on you
/// The new places are built from code far away from the lecture hall (fog hides them from each other).
/// Moving between them is a short "blink" (the screen goes black for a moment), the standard
/// comfortable way to move in VR. The stage monitor and notes board travel with you.
/// Audience people for the new rooms are copies of the people in the lecture hall.
/// Every room has its own light, fog, echo (AudioReverbZone), audience size and difficulty.
/// Setup: none, it creates itself when the scene has an AudienceManager and an XR Origin.
/// </summary>
public class PracticeRooms : MonoBehaviour
{
    public enum Room { Campus, LectureHall, Classroom, Interview, Stage }

    public class Info
    {
        public Room id;
        public string title, description, difficulty;
        public int people;
    }

    public static readonly Info[] Choices =
    {
        new Info { id = Room.Classroom,   title = "Classroom",    description = "A class presentation for 12 students.",          difficulty = "Easy",   people = 12 },
        new Info { id = Room.Interview,   title = "Job interview",description = "Three interviewers, close and personal.",       difficulty = "Medium", people = 3 },
        new Info { id = Room.LectureHall, title = "Lecture hall", description = "The university lecture hall.",                    difficulty = "Medium", people = 10 },
        new Info { id = Room.Stage,       title = "Main stage",   description = "A big dark auditorium, spotlight on you.",        difficulty = "Hard",   people = 40 },
    };

    public static PracticeRooms Instance { get; private set; }
    public Room Current { get; private set; } = Room.LectureHall;
    public event Action<Room> RoomChanged;

    public string CurrentTitle
    {
        get
        {
            foreach (var c in Choices) if (c.id == Current) return c.title;
            return "Campus";
        }
    }

    // where each place is built (fog hides them from each other)
    static readonly Dictionary<Room, Vector3> Origins = new Dictionary<Room, Vector3>
    {
        { Room.Campus,    new Vector3(-700f, 0f, 0f) },
        { Room.Classroom, new Vector3(700f, 0f, 0f) },
        { Room.Interview, new Vector3(700f, 0f, 400f) },
        { Room.Stage,     new Vector3(-700f, 0f, 400f) },
    };

    AudienceManager audience;
    XROrigin origin;
    KeepInHall keeper;
    StageDirector director;
    Vector3 hallPos;
    Quaternion hallRot;
    readonly Dictionary<Room, Transform> roots = new Dictionary<Room, Transform>();
    readonly Dictionary<Component, Room> memberRoom = new Dictionary<Component, Room>();
    readonly List<GameObject> templates = new List<GameObject>();
    readonly List<(Transform t, Vector3 pos, Quaternion rot)> kit = new List<(Transform, Vector3, Quaternion)>();
    Transform pool;
    Light sun;
    GameObject blink;
    AudioSource outdoor;
    bool moving;

    // the lecture hall's own look, restored when you go back there
    AmbientSnapshot hallLook;

    struct AmbientSnapshot
    {
        public UnityEngine.Rendering.AmbientMode mode;
        public Color sky, equator, ground, ambient, fog;
        public float fogDensity, sunIntensity;
        public bool fogOn, sunOn;
        public FogMode fogMode;
        public float reflections;
    }

    // ---------- setup ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<PracticeRooms>() != null) return;
        var manager = FindFirstObjectByType<AudienceManager>();
        var xr = FindFirstObjectByType<XROrigin>();
        if (manager == null || xr == null) return;
        var rooms = new GameObject("Practice Rooms").AddComponent<PracticeRooms>();
        rooms.Init(manager, xr);
    }

    void Init(AudienceManager manager, XROrigin xr)
    {
        Instance = this;
        audience = manager;
        origin = xr;
        keeper = xr.GetComponent<KeepInHall>();

        // the lecture hall: where the player starts, facing the people
        hallPos = xr.transform.position;
        var hallPeople = FindObjectsByType<MixamoAudienceMember>(FindObjectsSortMode.InstanceID);
        Vector3 centre = Vector3.zero;
        foreach (var p in hallPeople) centre += p.transform.position;
        Vector3 look = hallPeople.Length > 0 ? centre / hallPeople.Length - hallPos : xr.transform.forward;
        look.y = 0f;
        hallRot = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward);

        // copies of the hall's people, kept switched off, used to fill the other rooms.
        // They are made now, before their Start() runs, so they copy a clean person (no chair or hat yet).
        pool = new GameObject("Audience templates").transform;
        pool.gameObject.SetActive(false);
        var seen = new HashSet<string>();
        foreach (var p in hallPeople)
        {
            string model = p.name.Contains("_Ch") ? p.name.Substring(p.name.IndexOf("_Ch")) : p.name;
            if (!seen.Add(model)) continue;
            templates.Add(Instantiate(p.gameObject, pool));
        }

        audience.MemberFilter = c => RoomOf(c) == Current;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        hallLook = Capture();
    }

    IEnumerator Start()
    {
        director = FindFirstObjectByType<StageDirector>();
        blink = MakeBlink();

        outdoor = gameObject.AddComponent<AudioSource>();
        outdoor.clip = SoundBank.Wind;
        outdoor.loop = true;
        outdoor.spatialBlend = 0f;
        outdoor.volume = 0f;
        outdoor.Play();

        yield return null;
        yield return null;
        // remember where the monitor and the notes board stand relative to the speaker
        var monitor = FindFirstObjectByType<StageMonitor>();
        var board = FindFirstObjectByType<TeleprompterBoard>(FindObjectsInactive.Include);
        foreach (var t in new Transform[] { monitor != null ? monitor.transform : null, board != null ? board.transform : null })
            if (t != null) kit.Add((t, Quaternion.Inverse(hallRot) * (t.position - hallPos), Quaternion.Inverse(hallRot) * t.rotation));

        // start outside on the campus
        StartCoroutine(Move(Room.Campus, instant: true));
    }

    Room RoomOf(Component c) => c != null && memberRoom.TryGetValue(c, out var r) ? r : Room.LectureHall;

    // ---------- moving ----------

    public void Enter(Room room)
    {
        var state = audience.Current;
        bool talking = state == AudienceManager.State.Listening || state == AudienceManager.State.Questions;
        if (!moving && !talking && room != Current) StartCoroutine(Move(room, false));
    }

    IEnumerator Move(Room room, bool instant)
    {
        moving = true;
        blink.SetActive(true);
        if (!instant) { Play(SoundBank.Click); yield return new WaitForSeconds(0.12f); }

        Current = room;
        bool firstVisit = room != Room.LectureHall && !roots.ContainsKey(room);
        Transform root = room == Room.LectureHall ? null : GetRoot(room);

        // only this room's people are on
        foreach (var kv in new List<KeyValuePair<Component, Room>>(memberRoom))
            if (kv.Key != null) kv.Key.gameObject.SetActive(kv.Value == room);
        foreach (var p in FindObjectsByType<MixamoAudienceMember>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!memberRoom.ContainsKey(p) && p.transform.parent != pool) p.gameObject.SetActive(room == Room.LectureHall);
        foreach (var kv in roots) kv.Value.gameObject.SetActive(kv.Key == room);

        // the speaker's spot in this room
        Vector3 spot = room == Room.LectureHall ? hallPos : root.position;
        Quaternion facing = room == Room.LectureHall ? hallRot : root.rotation;

        // monitor and notes board come along (not needed outside)
        foreach (var k in kit)
        {
            k.t.gameObject.SetActive(room != Room.Campus);
            Vector3 local = KitSpot(room, k.pos);
            k.t.SetPositionAndRotation(spot + facing * local, facing * k.rot);
            // a raised monitor would float on its floor stand: hide the stand there
            bool raised = local.y > k.pos.y + 0.05f;
            foreach (Transform child in k.t)
                if (child.name == "Base" || child.name == "Stand") child.gameObject.SetActive(!raised);
        }

        // move the player: turn to face the room, then stand on the spot
        origin.MatchOriginUpCameraForward(Vector3.up, facing * Vector3.forward);
        if (keeper != null) keeper.SetHome(spot);
        else origin.MoveCameraToWorldLocation(new Vector3(spot.x, origin.Camera.transform.position.y - origin.transform.position.y + spot.y, spot.z));

        ApplyLook(room);
        audience.Locked = room == Room.Campus;

        // people are created after the player arrives, so their chairs face the right way
        if (firstVisit) SpawnPeople(room, root);

        yield return new WaitForSeconds(instant ? 0.05f : 0.15f);
        blink.SetActive(false);
        moving = false;
        RoomChanged?.Invoke(room);
    }

    // where the monitor (left, x < 0) and notes board (right) stand in each room, relative to the speaker.
    // The hall's own layout (1.8 m ahead) is used unless a room needs them closer.
    static Vector3 KitSpot(Room room, Vector3 hallSpot)
    {
        float side = hallSpot.x < 0f ? -1f : 1f;
        switch (room)
        {
            case Room.Interview:
                // close and low, so you look over them at the interviewers behind the table
                // raised into the empty space at the sides, fully visible, clear of the panel
                return new Vector3(side * 1.0f, hallSpot.y + 0.4f, 1.5f);
            case Room.Classroom:
                return new Vector3(side * 0.95f, hallSpot.y, 1.5f);
            default:
                return hallSpot;
        }
    }

    Transform GetRoot(Room room)
    {
        if (roots.TryGetValue(room, out var r)) return r;
        r = new GameObject(room + " (built in code)").transform;
        r.position = Origins[room];
        r.rotation = Quaternion.identity;
        roots[room] = r;
        switch (room)
        {
            case Room.Campus: BuildCampus(r); break;
            case Room.Classroom: BuildClassroom(r); break;
            case Room.Interview: BuildInterview(r); break;
            case Room.Stage: BuildStage(r); break;
        }
        return r;
    }

    // ---------- looks per room ----------

    AmbientSnapshot Capture() => new AmbientSnapshot
    {
        mode = RenderSettings.ambientMode,
        sky = RenderSettings.ambientSkyColor, equator = RenderSettings.ambientEquatorColor,
        ground = RenderSettings.ambientGroundColor, ambient = RenderSettings.ambientLight,
        fog = RenderSettings.fogColor, fogDensity = RenderSettings.fogDensity, fogOn = RenderSettings.fog, fogMode = RenderSettings.fogMode, reflections = RenderSettings.reflectionIntensity,
        sunOn = sun != null && sun.enabled, sunIntensity = sun != null ? sun.intensity : 1f,
    };

    void ApplyLook(Room room)
    {
        if (room == Room.LectureHall)
        {
            var h = hallLook;
            RenderSettings.ambientMode = h.mode;
            RenderSettings.ambientSkyColor = h.sky; RenderSettings.ambientEquatorColor = h.equator; RenderSettings.ambientGroundColor = h.ground;
            RenderSettings.ambientLight = h.ambient;
            RenderSettings.fog = h.fogOn; RenderSettings.fogColor = h.fog; RenderSettings.fogDensity = h.fogDensity; RenderSettings.fogMode = h.fogMode; RenderSettings.reflectionIntensity = h.reflections;
            if (sun != null) { sun.enabled = h.sunOn; sun.intensity = h.sunIntensity; }
            SetSound(0f, 1f, 4f);
            return;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        // shiny things indoors reflected the blue outdoor sky; keep that for the campus only
        RenderSettings.reflectionIntensity = room == Room.Campus ? 1f : room == Room.Stage ? 0.1f : 0.2f;
        switch (room)
        {
            case Room.Campus:
                Trilight(new Color(0.62f, 0.72f, 0.85f), new Color(0.55f, 0.55f, 0.52f), new Color(0.32f, 0.30f, 0.26f));
                Fog(new Color(0.72f, 0.80f, 0.88f), 0.012f);
                Sun(true, 1.1f);
                SetSound(0.5f, 0f, 0f);
                break;
            case Room.Classroom:
                Trilight(new Color(0.78f, 0.76f, 0.72f), new Color(0.60f, 0.56f, 0.50f), new Color(0.34f, 0.30f, 0.26f));
                Fog(new Color(0.80f, 0.78f, 0.74f), 0.003f);
                Sun(false, 0f);
                SetSound(0f, 0.7f, 2.5f);
                break;
            case Room.Interview:
                Trilight(new Color(0.80f, 0.76f, 0.70f), new Color(0.62f, 0.57f, 0.50f), new Color(0.34f, 0.30f, 0.25f));
                Fog(new Color(0.7f, 0.68f, 0.65f), 0.003f);
                Sun(false, 0f);
                SetSound(0f, 0.5f, 2f);
                break;
            case Room.Stage:
                Trilight(new Color(0.12f, 0.12f, 0.18f), new Color(0.08f, 0.07f, 0.10f), new Color(0.04f, 0.04f, 0.05f));
                Fog(new Color(0.02f, 0.02f, 0.04f), 0.02f);
                Sun(false, 0f);
                SetSound(0f, 1.2f, 7f);
                break;
        }
    }

    static void Trilight(Color sky, Color equator, Color ground)
    {
        RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
    }

    static void Fog(Color c, float density) { RenderSettings.fogColor = c; RenderSettings.fogDensity = density; }

    void Sun(bool on, float intensity)
    {
        if (sun == null) return;
        sun.enabled = on;
        if (on) sun.intensity = intensity;
    }

    void SetSound(float outdoorVolume, float roomTone, float spot)
    {
        outdoor.volume = outdoorVolume;
        if (director != null)
        {
            director.SetRoomTone(0.12f * roomTone);
            director.SpotIntensity = spot;
        }
    }

    void Update()
    {
        // birds now and then on the campus
        if (Current == Room.Campus && UnityEngine.Random.value < Time.deltaTime / 3.5f && Camera.main != null)
        {
            var birds = SoundBank.Birds;
            Vector3 pos = Camera.main.transform.position + new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(4f, 9f), UnityEngine.Random.Range(-10f, 20f));
            AudioSource.PlayClipAtPoint(birds[UnityEngine.Random.Range(0, birds.Length)], pos, 0.35f);
        }
    }

    // ---------- people ----------

    readonly Dictionary<Room, List<(Vector3 pos, float yaw)>> seats = new Dictionary<Room, List<(Vector3, float)>>();

    void Seat(Room room, Vector3 local)
    {
        if (!seats.TryGetValue(room, out var list)) seats[room] = list = new List<(Vector3, float)>();
        list.Add((local, 180f));     // everyone faces the speaker (towards -Z)
    }

    void SpawnPeople(Room room, Transform root)
    {
        if (templates.Count == 0 || !seats.TryGetValue(room, out var list)) return;
        var people = new GameObject("People").transform;
        people.SetParent(root, false);
        for (int i = 0; i < list.Count; i++)
        {
            var go = Instantiate(templates[i % templates.Count], people);
            go.name = $"{room}_Seat_{i + 1:00}{templates[i % templates.Count].name.Replace("(Clone)", "")}";
            go.transform.localPosition = list[i].pos;
            go.transform.localRotation = Quaternion.Euler(0f, list[i].yaw, 0f);
            var member = go.GetComponent<MixamoAudienceMember>();
            if (member != null) memberRoom[member] = room;
        }
    }

    // ---------- the places ----------

    void BuildCampus(Transform r)
    {
        var rnd = new System.Random(3);
        var paving = RoomKit.Lit(new Color(0.62f, 0.60f, 0.57f), 0.15f);
        var grass = RoomKit.Lit(new Color(0.30f, 0.50f, 0.24f), 0.05f);
        var stone = RoomKit.Lit(new Color(0.86f, 0.83f, 0.77f), 0.25f);
        var darkStone = RoomKit.Lit(new Color(0.55f, 0.52f, 0.48f), 0.2f);
        var glass = RoomKit.Glow(new Color(0.55f, 0.70f, 0.85f));
        var frame = RoomKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.5f, 0.5f);

        RoomKit.Box(r, "Ground", new Vector3(0f, -0.05f, 0f), new Vector3(160f, 0.1f, 160f), grass);
        RoomKit.Box(r, "Plaza", new Vector3(0f, -0.04f, 6f), new Vector3(34f, 0.1f, 22f), paving);
        RoomKit.Box(r, "Path", new Vector3(0f, -0.04f, -20f), new Vector3(5f, 0.1f, 30f), paving);

        // main building with rows of windows
        float bz = 18f;
        RoomKit.Box(r, "Building", new Vector3(0f, 7f, bz + 6f), new Vector3(46f, 14f, 12f), stone);
        RoomKit.Box(r, "Roof edge", new Vector3(0f, 14.2f, bz + 6f), new Vector3(47f, 0.5f, 12.6f), darkStone);
        for (int floor = 0; floor < 3; floor++)
            for (int i = 0; i < 12; i++)
            {
                float x = -20f + i * 3.6f, y = 5.2f + floor * 3.2f;
                RoomKit.Box(r, "Window", new Vector3(x, y, bz - 0.02f), new Vector3(1.8f, 2f, 0.1f), glass);
                RoomKit.Box(r, "Sill", new Vector3(x, y - 1.05f, bz - 0.1f), new Vector3(2f, 0.1f, 0.25f), darkStone);
            }
        RoomKit.Text(r, "CENTRAL CAMPUS", new Vector3(0f, 12.6f, bz - 0.15f), new Vector2(16f, 1.2f), new Color(0.25f, 0.27f, 0.32f), 0f);
        RoomKit.Box(r, "Steps 1", new Vector3(0f, 0.1f, bz - 1.6f), new Vector3(30f, 0.2f, 1.2f), darkStone);
        RoomKit.Box(r, "Steps 2", new Vector3(0f, 0.3f, bz - 1.0f), new Vector3(30f, 0.2f, 1.0f), darkStone);
        RoomKit.Box(r, "Porch", new Vector3(0f, 3.9f, bz - 1.5f), new Vector3(30f, 0.35f, 3.2f), stone);
        for (int i = 0; i < 6; i++)
            RoomKit.Shape(PrimitiveType.Cylinder, r, "Column", new Vector3(-12.5f + i * 5f, 2f, bz - 2.7f), new Vector3(0.5f, 2f, 0.5f), stone);

        // one lit door per room, with a sign above it
        float[] doorX = { -9f, -3f, 3f, 9f };
        for (int i = 0; i < Choices.Length; i++)
        {
            var c = Choices[i];
            Vector3 d = new Vector3(doorX[i], 0f, bz - 0.05f);
            RoomKit.Box(r, "Door frame", d + new Vector3(0f, 1.4f, 0f), new Vector3(2.2f, 2.9f, 0.15f), frame);
            RoomKit.Box(r, "Door", d + new Vector3(0f, 1.35f, -0.05f), new Vector3(1.8f, 2.6f, 0.08f), RoomKit.Glow(new Color(1f, 0.85f, 0.6f)));
            RoomKit.Box(r, "Sign", d + new Vector3(0f, 3.2f, -0.12f), new Vector3(2.6f, 0.6f, 0.08f), RoomKit.Lit(new Color(0.08f, 0.1f, 0.16f), 0.6f));
            RoomKit.Text(r, c.title.ToUpper(), d + new Vector3(0f, 3.25f, -0.18f), new Vector2(2.4f, 0.35f), Color.white, 0f);
            RoomKit.Text(r, c.difficulty, d + new Vector3(0f, 3.02f, -0.18f), new Vector2(2.4f, 0.15f), c.difficulty == "Hard" ? new Color(1f, 0.45f, 0.4f) : c.difficulty == "Easy" ? new Color(0.4f, 0.95f, 0.6f) : new Color(1f, 0.8f, 0.3f), 0f);
            RoomKit.PointLight(r, d + new Vector3(0f, 2f, -1.5f), new Color(1f, 0.85f, 0.65f), 1.2f, 5f);
        }

        // trees, benches and lamps around the plaza
        for (int i = 0; i < 10; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            RoomKit.Tree(r, new Vector3(side * (19f + (float)rnd.NextDouble() * 6f), 0f, -14f + i * 3.5f), 5f + (float)rnd.NextDouble() * 2f, rnd);
        }
        for (int i = 0; i < 4; i++)
        {
            RoomKit.Tree(r, new Vector3(-14f + i * 9.3f, 0f, -12f - (float)rnd.NextDouble() * 4f), 4.5f + (float)rnd.NextDouble() * 2f, rnd);
        }
        RoomKit.Bench(r, new Vector3(-8f, 0f, 2f), 90f);
        RoomKit.Bench(r, new Vector3(8f, 0f, 2f), -90f);
        RoomKit.Bench(r, new Vector3(-8f, 0f, 8f), 90f);
        RoomKit.Bench(r, new Vector3(8f, 0f, 8f), -90f);
        foreach (float x in new[] { -13f, 13f }) foreach (float z in new[] { -4f, 10f }) RoomKit.LampPost(r, new Vector3(x, 0f, z));
        RoomKit.Shape(PrimitiveType.Cylinder, r, "Fountain", new Vector3(0f, 0.3f, 9f), new Vector3(4f, 0.3f, 4f), darkStone);
        RoomKit.Shape(PrimitiveType.Cylinder, r, "Water", new Vector3(0f, 0.55f, 9f), new Vector3(3.5f, 0.05f, 3.5f), RoomKit.Lit(new Color(0.35f, 0.55f, 0.7f), 0.95f));

        Reverb(r, AudioReverbPreset.Plain, 60f);
    }

    void BuildClassroom(Transform r)
    {
        var floor = RoomKit.Lit(new Color(0.55f, 0.42f, 0.30f), 0.35f);
        var wall = RoomKit.Lit(new Color(0.90f, 0.89f, 0.85f), 0.1f);
        var ceiling = RoomKit.Lit(new Color(0.95f, 0.95f, 0.95f), 0.05f);
        var wood = RoomKit.Lit(new Color(0.72f, 0.56f, 0.38f), 0.4f);
        var metal = RoomKit.Lit(new Color(0.25f, 0.27f, 0.30f), 0.5f, 0.6f);
        var lamp = RoomKit.Glow(new Color(1f, 0.98f, 0.92f));

        RoomKit.Shell(r, new Vector3(0f, 0f, 3.7f), new Vector3(10f, 3.2f, 11f), floor, wall, ceiling);
        RoomKit.Box(r, "Whiteboard", new Vector3(0f, 1.6f, -1.72f), new Vector3(3.6f, 1.2f, 0.04f), RoomKit.Glow(new Color(0.96f, 0.96f, 0.96f)));
        RoomKit.Box(r, "Board frame", new Vector3(0f, 1.6f, -1.70f), new Vector3(3.7f, 1.3f, 0.02f), metal);
        RoomKit.Text(r, "Today: Presentations", new Vector3(0f, 1.95f, -1.68f), new Vector2(3f, 0.3f), new Color(0.15f, 0.25f, 0.55f), 180f);   // faces the students
        // windows along the right wall (daylight)
        for (int i = 0; i < 4; i++)
            RoomKit.Box(r, "Window", new Vector3(4.94f, 1.7f, 0.2f + i * 2.6f), new Vector3(0.05f, 1.6f, 1.9f), RoomKit.Glow(new Color(0.80f, 0.90f, 1f)));
        RoomKit.PointLight(r, new Vector3(3.5f, 2f, 3.5f), new Color(0.85f, 0.92f, 1f), 1.5f, 9f);
        // ceiling lamps
        for (int x = -1; x <= 1; x++)
            for (int z = 0; z < 3; z++)
            {
                RoomKit.Box(r, "Ceiling lamp", new Vector3(x * 3f, 3.17f, 1.5f + z * 2.8f), new Vector3(1.2f, 0.04f, 0.4f), lamp);
            }
        RoomKit.PointLight(r, new Vector3(0f, 2.9f, 4f), new Color(1f, 0.95f, 0.85f), 1.4f, 11f);
        RoomKit.Plant(r, new Vector3(-4.3f, 0f, -1.2f));
        // the teacher's desk behind the speaker, at the side
        RoomKit.Box(r, "Teacher desk", new Vector3(-2.8f, 0.38f, -0.9f), new Vector3(1.4f, 0.76f, 0.7f), wood);

        // 3 rows x 4 students with desks
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 4; col++)
            {
                float x = -2.7f + col * 1.8f, z = 4.3f + row * 1.6f;   // first desk ~3.7 m away: room for the monitor
                RoomKit.Box(r, "Desk", new Vector3(x, 0.72f, z - 0.62f), new Vector3(1.0f, 0.04f, 0.5f), wood);
                RoomKit.Box(r, "Desk leg", new Vector3(x, 0.36f, z - 0.62f), new Vector3(0.06f, 0.72f, 0.06f), metal);
                Seat(Room.Classroom, new Vector3(x, 0f, z));
            }
        Reverb(r, AudioReverbPreset.Livingroom, 10f);
    }

    void BuildInterview(Transform r)
    {
        var floor = RoomKit.Lit(new Color(0.35f, 0.36f, 0.40f), 0.15f);      // carpet
        var wall = RoomKit.Lit(new Color(0.88f, 0.84f, 0.76f), 0.05f);        // warm off-white
        var accent = RoomKit.Lit(new Color(0.20f, 0.29f, 0.40f), 0.1f);
        var ceiling = RoomKit.Lit(new Color(0.93f, 0.93f, 0.93f), 0.05f);
        var tableTop = RoomKit.Lit(new Color(0.36f, 0.25f, 0.17f), 0.25f);
        var metal = RoomKit.Lit(new Color(0.65f, 0.66f, 0.68f), 0.35f, 0.6f);

        RoomKit.Shell(r, new Vector3(0f, 0f, 1.5f), new Vector3(7f, 2.9f, 7f), floor, wall, ceiling);
        RoomKit.Box(r, "Accent wall", new Vector3(0f, 1.45f, 4.94f), new Vector3(7f, 2.9f, 0.05f), accent);
        RoomKit.Text(r, "INTERVIEW", new Vector3(0f, 2.2f, 4.9f), new Vector2(3f, 0.35f), new Color(0.85f, 0.88f, 0.95f), 0f);
        RoomKit.Box(r, "Window", new Vector3(-3.44f, 1.6f, 1.5f), new Vector3(0.05f, 1.4f, 3f), RoomKit.Glow(new Color(0.78f, 0.86f, 0.95f)));
        RoomKit.PointLight(r, new Vector3(-2.5f, 2f, 1.5f), new Color(0.85f, 0.9f, 1f), 1.2f, 7f);
        RoomKit.PointLight(r, new Vector3(0f, 2.6f, 2.4f), new Color(1f, 0.94f, 0.84f), 1.5f, 8f);
        // soft warm "key light" from the speaker's side, so the interviewers' faces are lit
        RoomKit.SpotLight(r, new Vector3(0f, 2.5f, 0.2f), new Vector3(0f, 1.1f, 3.2f), new Color(1f, 0.9f, 0.78f), 2.2f, 60f, 7f);
        RoomKit.Box(r, "Ceiling lamp", new Vector3(0f, 2.87f, 2.4f), new Vector3(1.6f, 0.04f, 0.5f), RoomKit.Glow(new Color(1f, 0.98f, 0.92f)));

        // the interview table between you and the panel
        // (2.5 m away, so your monitor and notes board stand in front of it)
        RoomKit.Box(r, "Table", new Vector3(0f, 0.74f, 2.5f), new Vector3(2.6f, 0.05f, 0.9f), tableTop);
        RoomKit.Box(r, "Table front", new Vector3(0f, 0.45f, 2.07f), new Vector3(2.6f, 0.55f, 0.03f), tableTop);   // modesty panel
        RoomKit.Box(r, "Table leg L", new Vector3(-1.2f, 0.37f, 2.5f), new Vector3(0.06f, 0.74f, 0.8f), metal);
        RoomKit.Box(r, "Table leg R", new Vector3(1.2f, 0.37f, 2.5f), new Vector3(0.06f, 0.74f, 0.8f), metal);
        for (int i = -1; i <= 1; i++)
        {
            RoomKit.Box(r, "Papers", new Vector3(i * 0.8f, 0.775f, 2.35f), new Vector3(0.21f, 0.01f, 0.3f), RoomKit.Lit(new Color(0.95f, 0.94f, 0.9f), 0.05f), i * 8f);
            RoomKit.Shape(PrimitiveType.Cylinder, r, "Glass", new Vector3(i * 0.8f + 0.25f, 0.83f, 2.25f), new Vector3(0.07f, 0.06f, 0.07f), RoomKit.Lit(new Color(0.75f, 0.82f, 0.85f), 0.4f));
            RoomKit.Box(r, "Laptop", new Vector3(i * 0.8f - 0.25f, 0.78f, 2.55f), new Vector3(0.32f, 0.02f, 0.22f), RoomKit.Lit(new Color(0.2f, 0.2f, 0.22f), 0.3f, 0.5f));
            Seat(Room.Interview, new Vector3(i * 0.85f, 0f, 3.2f));
        }
        RoomKit.Plant(r, new Vector3(2.9f, 0f, 4.3f));
        RoomKit.Plant(r, new Vector3(-2.9f, 0f, 4.3f));
        Reverb(r, AudioReverbPreset.Room, 6f);
    }

    void BuildStage(Transform r)
    {
        var dark = RoomKit.Lit(new Color(0.06f, 0.06f, 0.08f), 0.2f);
        var stageFloor = RoomKit.Lit(new Color(0.12f, 0.10f, 0.10f), 0.55f);
        var red = RoomKit.Lit(new Color(0.65f, 0.05f, 0.06f), 0.15f);
        var seatMat = RoomKit.Lit(new Color(0.35f, 0.06f, 0.08f), 0.2f);
        var silhouette = RoomKit.Lit(new Color(0.05f, 0.05f, 0.06f), 0.1f);

        RoomKit.Shell(r, new Vector3(0f, 0f, 6f), new Vector3(26f, 9f, 26f), dark, dark, dark);
        RoomKit.Box(r, "Stage", new Vector3(0f, -0.04f, 0f), new Vector3(12f, 0.1f, 6f), stageFloor);
        RoomKit.Shape(PrimitiveType.Cylinder, r, "Red carpet", new Vector3(0f, 0.012f, 0.2f), new Vector3(3.8f, 0.01f, 3.8f), red);
        // big screen behind the speaker (visible when you turn around, and in videos)
        RoomKit.Box(r, "Screen", new Vector3(0f, 3.4f, -3.6f), new Vector3(8f, 4.5f, 0.1f), RoomKit.Glow(new Color(0.08f, 0.10f, 0.18f)));
        RoomKit.Text(r, "PUBLIC SPEAK TRAINER", new Vector3(0f, 3.8f, -3.5f), new Vector2(7f, 0.8f), Color.white, 180f);                   // faces the audience
        RoomKit.Text(r, "Diyorbek Ismoilov", new Vector3(0f, 2.9f, -3.5f), new Vector2(7f, 0.4f), new Color(1f, 0.35f, 0.35f), 180f);
        RoomKit.SpotLight(r, new Vector3(0f, 7f, 4f), new Vector3(0f, 0f, 0f), new Color(1f, 0.92f, 0.8f), 6f, 28f, 14f);
        RoomKit.SpotLight(r, new Vector3(-6f, 7f, -1f), new Vector3(0f, 3f, -3.6f), new Color(0.4f, 0.5f, 1f), 3f, 45f, 12f);

        // tiers rising away from the stage: real people in front, dark silhouettes at the back (cheaper on the Quest)
        int rows = 6, perRow = 7;
        for (int row = 0; row < rows; row++)
        {
            float z = 4.5f + row * 1.3f, y = row * 0.4f;
            RoomKit.Box(r, "Tier", new Vector3(0f, y - 0.05f, z), new Vector3(13f, 0.1f + (row > 0 ? 0.0f : 0f), 1.3f), dark);
            if (row > 0) RoomKit.Box(r, "Riser", new Vector3(0f, y / 2f - 0.05f, z - 0.65f), new Vector3(13f, y, 0.05f), dark);
            for (int i = 0; i < perRow; i++)
            {
                float x = -4.5f + i * 1.5f + (row % 2) * 0.4f;
                if (row < 3) Seat(Room.Stage, new Vector3(x, y, z));
                else
                {
                    // seat + simple dark person shape
                    RoomKit.Box(r, "Seat", new Vector3(x, y + 0.42f, z + 0.1f), new Vector3(0.55f, 0.1f, 0.5f), seatMat);
                    RoomKit.Box(r, "Seat back", new Vector3(x, y + 0.75f, z + 0.35f), new Vector3(0.55f, 0.6f, 0.08f), seatMat);
                    RoomKit.Shape(PrimitiveType.Capsule, r, "Person", new Vector3(x, y + 0.95f, z + 0.1f), new Vector3(0.45f, 0.45f, 0.35f), silhouette);
                    RoomKit.Shape(PrimitiveType.Sphere, r, "Head", new Vector3(x, y + 1.45f, z + 0.05f), Vector3.one * 0.24f, silhouette);
                }
            }
        }
        // small lights along the steps
        for (int row = 0; row < rows; row++)
            RoomKit.Box(r, "Step light", new Vector3(-6.4f, row * 0.4f + 0.03f, 4.5f + row * 1.3f - 0.6f), new Vector3(0.3f, 0.03f, 0.05f), RoomKit.Glow(new Color(1f, 0.6f, 0.3f)));
        Reverb(r, AudioReverbPreset.Auditorium, 30f);
    }

    static void Reverb(Transform r, AudioReverbPreset preset, float size)
    {
        var zone = r.gameObject.AddComponent<AudioReverbZone>();
        zone.reverbPreset = preset;
        zone.minDistance = size;
        zone.maxDistance = size * 1.5f;
    }

    // ---------- small helpers ----------

    GameObject MakeBlink()
    {
        var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        s.name = "Blink";
        Destroy(s.GetComponent<Collider>());
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetColor("_BaseColor", Color.black);
        m.SetFloat("_Cull", 1f);                         // draw the inside of the sphere
        m.renderQueue = 4000;                            // on top of everything
        s.GetComponent<Renderer>().sharedMaterial = m;
        s.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (Camera.main != null) { s.transform.SetParent(Camera.main.transform, false); }
        s.transform.localScale = Vector3.one * 0.5f;
        s.SetActive(false);
        return s;
    }

    void Play(AudioClip clip)
    {
        if (outdoor != null) outdoor.PlayOneShot(clip, 0.6f);
    }
}
