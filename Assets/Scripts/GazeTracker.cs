using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eye contact: where is the speaker looking?
/// The audience is split into three zones (Left / Center / Right) by the angle of each seat
/// from the speaker. Every frame the head direction (the VR camera) is put into one of:
///   Left, Center, Right  - looking at that part of the audience
///   Notes                - looking down (stage monitor / notes board)
///   Away                 - looking somewhere else (walls, ceiling)
/// A zone that has not been looked at for a while is "neglected": people there get bored.
/// This is a plain C# class (no MonoBehaviour) so it is easy to unit-test.
/// </summary>
public class GazeTracker
{
    public enum Zone { Left, Center, Right, Notes, Away }

    // tuning (degrees / seconds)
    public float LookDownPitch = 20f;      // head pitched down more than this = looking at notes
    public float EdgeMargin = 12f;         // a bit outside the outermost seats still counts
    public float NeglectAfter = 8f;        // seconds without a look before a zone gets bored
    public float NeglectFull = 10f;        // seconds after that until the penalty is maximum
    public float MaxPenalty = 0.35f;       // engagement lost by a fully neglected zone

    public Zone Current { get; private set; } = Zone.Away;

    readonly float[] lookSeconds = new float[5];
    readonly float[] sinceLook = new float[3];
    readonly Dictionary<Component, Zone> memberZone = new Dictionary<Component, Zone>();
    readonly List<Component> seated = new List<Component>();          // members in this talk
    readonly List<float> seatYaw = new List<float>();                   // their angle from the speaker
    readonly List<float> seatSeconds = new List<float>();               // how long the speaker looked at them

    /// <summary>Half-width of the "eye contact cone": a person within this many degrees of the head direction is looked at.</summary>
    public float ConeDegrees = 12f;
    Vector3 forward = Vector3.forward;      // speaker -> centre of the audience (flat)
    float minAngle = -30f, maxAngle = 30f;

    /// <summary>Call when a talk starts. head = speaker's head, members = visible audience.</summary>
    public void Begin(Vector3 headPos, IList<Component> members)
    {
        System.Array.Clear(lookSeconds, 0, lookSeconds.Length);
        System.Array.Clear(sinceLook, 0, sinceLook.Length);
        memberZone.Clear();
        seated.Clear(); seatYaw.Clear(); seatSeconds.Clear();
        Current = Zone.Away;
        if (members.Count == 0) return;

        SpeakerPosition = headPos;
        Vector3 centre = Vector3.zero;
        foreach (var m in members) centre += m.transform.position;
        centre /= members.Count;
        forward = Flat(centre - headPos);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

        minAngle = float.MaxValue; maxAngle = float.MinValue;
        var angles = new float[members.Count];
        for (int i = 0; i < members.Count; i++)
        {
            angles[i] = SignedYaw(members[i].transform.position - headPos);
            minAngle = Mathf.Min(minAngle, angles[i]);
            maxAngle = Mathf.Max(maxAngle, angles[i]);
        }
        if (maxAngle - minAngle < 10f) { minAngle -= 5f; maxAngle += 5f; }   // tiny audience
        for (int i = 0; i < members.Count; i++)
        {
            memberZone[members[i]] = ZoneForYaw(angles[i]);
            seated.Add(members[i]); seatYaw.Add(angles[i]); seatSeconds.Add(0f);
        }
    }

    /// <summary>Call every frame during the talk with the direction the speaker's head points.</summary>
    public void Tick(Vector3 headForward, float dt)
    {
        Current = Classify(headForward);
        lookSeconds[(int)Current] += dt;
        if (Current <= Zone.Right)
        {
            float yaw = SignedYaw(headForward);
            for (int i = 0; i < seated.Count; i++)
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, seatYaw[i])) < ConeDegrees) seatSeconds[i] += dt;
        }
        for (int z = 0; z < 3; z++)
            sinceLook[z] = (int)Current == z ? 0f : sinceLook[z] + dt;
    }

    public Zone Classify(Vector3 headForward)
    {
        float pitch = Mathf.Asin(Mathf.Clamp(headForward.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        if (pitch < -LookDownPitch) return Zone.Notes;
        float yaw = SignedYaw(headForward);
        if (yaw < minAngle - EdgeMargin || yaw > maxAngle + EdgeMargin) return Zone.Away;
        return ZoneForYaw(yaw);
    }

    /// <summary>0 = fine, MaxPenalty = this zone has been ignored for a long time.</summary>
    public float ZonePenalty(Zone z)
    {
        if (z > Zone.Right) return 0f;
        float t = (sinceLook[(int)z] - NeglectAfter) / NeglectFull;
        return Mathf.Clamp01(t) * MaxPenalty;
    }

    public float PenaltyFor(Component member) =>
        member != null && memberZone.TryGetValue(member, out var z) ? ZonePenalty(z) : 0f;

    /// <summary>Share of the neglected audience right now (0..1), used to lower overall engagement.</summary>
    public float NeglectedShare
    {
        get
        {
            float sum = 0f;
            for (int z = 0; z < 3; z++) sum += ZonePenalty((Zone)z) / MaxPenalty;
            return sum / 3f;
        }
    }

    public float Seconds(Zone z) => lookSeconds[(int)z];

    /// <summary>The audience members of the last talk and how many seconds each got eye contact (for the attention map).</summary>
    public IReadOnlyList<Component> Seated => seated;
    public float SecondsLookedAt(int seatIndex) => seatSeconds[seatIndex];

    /// <summary>Direction from the speaker to the middle of the audience (flat), used to draw the map.</summary>
    public Vector3 AudienceForward => forward;
    public Vector3 SpeakerPosition { get; private set; }

    /// <summary>Seconds since the speaker last looked at this audience zone.</summary>
    public float SecondsSinceLook(Zone z) => z <= Zone.Right ? sinceLook[(int)z] : 0f;

    float AudienceSeconds => lookSeconds[0] + lookSeconds[1] + lookSeconds[2];
    float TotalSeconds => AudienceSeconds + lookSeconds[3] + lookSeconds[4];

    /// <summary>Share of audience-looking time spent on one zone (Left/Center/Right add up to 1).</summary>
    public float AudienceShare(Zone z) => AudienceSeconds > 0f && z <= Zone.Right ? lookSeconds[(int)z] / AudienceSeconds : 0f;

    /// <summary>Share of the whole talk spent looking at the audience (not notes, not away).</summary>
    public float LookingAtAudience => TotalSeconds > 0f ? AudienceSeconds / TotalSeconds : 0f;

    /// <summary>
    /// 0..1 eye contact score: how evenly you looked at all three zones (1 = perfect thirds),
    /// times how much of the time you looked at the audience at all.
    /// </summary>
    public float Score
    {
        get
        {
            if (AudienceSeconds <= 0f) return 0f;
            float deviation = 0f;
            for (int z = 0; z < 3; z++) deviation += Mathf.Abs(AudienceShare((Zone)z) - 1f / 3f);
            float balance = 1f - deviation / (4f / 3f);         // 4/3 = all time on one zone
            return Mathf.Clamp01(balance) * Mathf.Sqrt(LookingAtAudience);
        }
    }

    /// <summary>The audience zone that got the least attention.</summary>
    public Zone Weakest
    {
        get
        {
            Zone w = Zone.Left;
            for (int z = 1; z < 3; z++) if (lookSeconds[z] < lookSeconds[(int)w]) w = (Zone)z;
            return w;
        }
    }

    Zone ZoneForYaw(float yaw)
    {
        float third = (maxAngle - minAngle) / 3f;
        if (yaw < minAngle + third) return Zone.Left;
        if (yaw > maxAngle - third) return Zone.Right;
        return Zone.Center;
    }

    // angle left (-) / right (+) of the audience direction, in degrees
    float SignedYaw(Vector3 dir) => Vector3.SignedAngle(forward, Flat(dir), Vector3.up);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
