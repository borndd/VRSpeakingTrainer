using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Badges you unlock by practising (saved on the device with PlayerPrefs).
/// After each talk, Check() is called with the talk's numbers and returns the badges that were
/// unlocked just now, so the report can celebrate them. The Badges page shows all of them.
/// </summary>
public static class Achievements
{
    /// <summary>Numbers of one finished talk.</summary>
    public struct Talk
    {
        public int sessionNumber;
        public float seconds, engagement, eyeContact, targetSeconds;
        public int goodPauses, longSilences, mood, answers, distractions, distractionsHandled;
    }

    public class Badge
    {
        public string id, title, description;
        public Func<Talk, bool> earned;
        public bool Unlocked => PlayerPrefs.GetInt("pst.badge." + id, 0) == 1;
    }

    public static readonly List<Badge> All = new List<Badge>
    {
        new Badge { id = "first",     title = "First steps",       description = "Finish your first talk",                          earned = t => t.sessionNumber >= 1 },
        new Badge { id = "regular",   title = "Regular",           description = "Finish 5 talks",                                  earned = t => t.sessionNumber >= 5 },
        new Badge { id = "pauses",    title = "Pause master",      description = "6 good pauses in one talk",                       earned = t => t.goodPauses >= 6 },
        new Badge { id = "nosilence", title = "No awkward silence",description = "A 1-minute+ talk with no long silence",            earned = t => t.seconds >= 60f && t.longSilences == 0 },
        new Badge { id = "eyes",      title = "Eye contact pro",   description = "75% eye contact score",                           earned = t => t.eyeContact >= 0.75f && t.seconds >= 30f },
        new Badge { id = "strict",    title = "Tough crowd",       description = "Grade B or better on Strict",                     earned = t => t.mood == 2 && t.engagement >= 0.65f },
        new Badge { id = "qa",        title = "Q&A ready",         description = "Answer 3 audience questions",                     earned = t => t.answers >= 3 },
        new Badge { id = "calm",      title = "Unshakeable",       description = "Handle every distraction (at least 2)",           earned = t => t.distractions >= 2 && t.distractionsHandled == t.distractions },
        new Badge { id = "marathon",  title = "Marathon",          description = "Speak for 5 minutes",                             earned = t => t.seconds >= 300f },
        new Badge { id = "ontime",    title = "Right on time",     description = "Finish within 15 s of your talk length goal",     earned = t => t.targetSeconds > 0f && Mathf.Abs(t.seconds - t.targetSeconds) <= 15f },
    };

    public static int UnlockedCount
    {
        get { int n = 0; foreach (var b in All) if (b.Unlocked) n++; return n; }
    }

    /// <summary>Unlocks every badge this talk earned and returns the ones that are new.</summary>
    public static List<Badge> Check(Talk talk)
    {
        var fresh = new List<Badge>();
        foreach (var b in All)
        {
            if (b.Unlocked || !b.earned(talk)) continue;
            PlayerPrefs.SetInt("pst.badge." + b.id, 1);
            fresh.Add(b);
        }
        if (fresh.Count > 0) PlayerPrefs.Save();
        return fresh;
    }
}
