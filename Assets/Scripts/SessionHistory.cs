using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Saves a short summary of every talk on the device (a small JSON file), so the Progress
/// page can show how you improve over time. Keeps the last 50 talks.
/// File: Application.persistentDataPath/sessions.json
/// </summary>
public static class SessionHistory
{
    [Serializable]
    public class Record
    {
        public long ticks;          // when (DateTime ticks)
        public float seconds;       // talk length
        public float engagement;    // average 0..1
        public float eyeContact;    // 0..1
        public float wpm;           // estimated words per minute (0 = unknown)
        public int goodPauses;
        public int longSilences;
        public string room;         // where the talk was given
    }

    [Serializable]
    class FileData { public List<Record> sessions = new List<Record>(); }

    const int MaxSessions = 50;
    static FileData data;

    static string PathOnDisk => Path.Combine(Application.persistentDataPath, "sessions.json");

    public static IReadOnlyList<Record> All { get { Load(); return data.sessions; } }

    public static void Add(Record r)
    {
        Load();
        data.sessions.Add(r);
        if (data.sessions.Count > MaxSessions) data.sessions.RemoveAt(0);
        try { File.WriteAllText(PathOnDisk, JsonUtility.ToJson(data)); }
        catch (Exception e) { Debug.LogWarning("Could not save session history: " + e.Message); }
    }

    static void Load()
    {
        if (data != null) return;
        data = new FileData();
        try
        {
            if (File.Exists(PathOnDisk)) data = JsonUtility.FromJson<FileData>(File.ReadAllText(PathOnDisk)) ?? new FileData();
        }
        catch (Exception e) { Debug.LogWarning("Could not read session history: " + e.Message); }
        if (data.sessions == null) data.sessions = new List<Record>();
    }
}
