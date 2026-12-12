using System;
using UnityEngine;

/// <summary>
/// Unity AudioClips made from ProceduralSounds. Each clip is generated the first time it is
/// needed and then reused. Several variants of clapping / murmurs / coughs so a crowd doesn't
/// sound like one person copied many times.
/// </summary>
public static class SoundBank
{
    static AudioClip[] claps, murmurs, coughs, birds;
    static AudioClip wind;
    public static AudioClip[] Birds => birds ??= Many("Bird", 4, ProceduralSounds.Bird);
    public static AudioClip Wind => wind ??= Make("Wind", ProceduralSounds.Wind());
    static AudioClip room, click, tick, go, success, ring, door;

    public static AudioClip[] Claps => claps ??= Many("Clapping", 6, s => ProceduralSounds.Clapping(s));
    public static AudioClip[] Murmurs => murmurs ??= Many("Murmur", 5, s => ProceduralSounds.Murmur(s));
    public static AudioClip[] Coughs => coughs ??= Many("Cough", 3, ProceduralSounds.Cough);
    public static AudioClip RoomTone => room ??= Make("RoomTone", ProceduralSounds.RoomTone());
    public static AudioClip Click => click ??= Make("Click", ProceduralSounds.Click());
    public static AudioClip Tick => tick ??= Make("Tick", ProceduralSounds.Tick());
    public static AudioClip Go => go ??= Make("Go", ProceduralSounds.Go());
    public static AudioClip Success => success ??= Make("Success", ProceduralSounds.Success());
    public static AudioClip Ringtone => ring ??= Make("Ringtone", ProceduralSounds.Ringtone());
    public static AudioClip DoorBang => door ??= Make("DoorBang", ProceduralSounds.DoorBang());

    static AudioClip[] Many(string name, int count, Func<int, float[]> make)
    {
        var clips = new AudioClip[count];
        for (int i = 0; i < count; i++) clips[i] = Make(name + i, make(100 + i * 17));
        return clips;
    }

    static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, ProceduralSounds.Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
