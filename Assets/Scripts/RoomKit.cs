using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Small helpers to build rooms from code: boxes with materials, lights, signs and glowing panels.
/// All positions are local to a room "root" whose origin is the speaker's spot, facing +Z (the audience).
/// Materials are cached by colour, so 100 identical chairs share one material (cheaper on the Quest).
/// Later, any of these simple shapes can be replaced by real models from an asset pack.
/// </summary>
public static class RoomKit
{
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static Shader lit, unlit;

    public static Material Lit(Color c, float smooth = 0.3f, float metal = 0f)
    {
        string key = $"L{c}{smooth}{metal}";
        if (cache.TryGetValue(key, out var m)) return m;
        if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(lit);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        cache[key] = m;
        return m;
    }

    /// <summary>A material that looks like it gives off light (screens, lamps, signs, windows).</summary>
    public static Material Glow(Color c)
    {
        string key = $"G{c}";
        if (cache.TryGetValue(key, out var m)) return m;
        if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Unlit");
        m = new Material(unlit);
        m.SetColor("_BaseColor", c);
        cache[key] = m;
        return m;
    }

    public static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, float yaw = 0f)
    {
        return Shape(PrimitiveType.Cube, parent, name, pos, size, m, yaw);
    }

    public static Transform Shape(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 size, Material m, float yaw = 0f)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// <summary>Floor, ceiling and four walls of a rectangular room (inside faces), with an opening in the back wall.</summary>
    public static void Shell(Transform root, Vector3 centre, Vector3 size, Material floor, Material walls, Material ceiling)
    {
        float w = size.x, h = size.y, d = size.z, t = 0.1f;
        Box(root, "Floor", centre + new Vector3(0f, -t / 2f, 0f), new Vector3(w, t, d), floor);
        Box(root, "Ceiling", centre + new Vector3(0f, h + t / 2f, 0f), new Vector3(w, t, d), ceiling);
        Box(root, "Wall Front", centre + new Vector3(0f, h / 2f, d / 2f + t / 2f), new Vector3(w, h, t), walls);
        Box(root, "Wall Back", centre + new Vector3(0f, h / 2f, -d / 2f - t / 2f), new Vector3(w, h, t), walls);
        Box(root, "Wall Left", centre + new Vector3(-w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), walls);
        Box(root, "Wall Right", centre + new Vector3(w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), walls);
    }

    public static Light PointLight(Transform parent, Vector3 pos, Color c, float intensity, float range)
    {
        var l = new GameObject("Light").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    public static Light SpotLight(Transform parent, Vector3 pos, Vector3 target, Color c, float intensity, float angle, float range)
    {
        var l = new GameObject("Spot").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        l.transform.LookAt(parent.TransformPoint(target));
        l.type = LightType.Spot;
        l.color = c;
        l.intensity = intensity;
        l.spotAngle = angle;
        l.innerSpotAngle = angle * 0.6f;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    public static TextMeshPro Text(Transform parent, string text, Vector3 pos, Vector2 size, Color c, float yaw = 0f, bool bold = true)
    {
        var go = new GameObject("Text " + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.05f;
        t.fontSizeMax = 40f;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.color = c;
        t.text = text;
        return t;
    }

    /// <summary>A simple tree: trunk + a few overlapping leaf balls.</summary>
    public static void Tree(Transform parent, Vector3 pos, float height, System.Random rnd)
    {
        var trunk = Lit(new Color(0.33f, 0.24f, 0.17f), 0.1f);
        var leaves = Lit(new Color(0.22f + (float)rnd.NextDouble() * 0.08f, 0.42f + (float)rnd.NextDouble() * 0.12f, 0.2f), 0.05f);
        Shape(PrimitiveType.Cylinder, parent, "Trunk", pos + Vector3.up * height * 0.3f, new Vector3(0.25f, height * 0.3f, 0.25f), trunk);
        for (int i = 0; i < 4; i++)
        {
            Vector3 o = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() * 0.6f, (float)rnd.NextDouble() - 0.5f) * height * 0.35f;
            float s = height * (0.45f + (float)rnd.NextDouble() * 0.2f);
            Shape(PrimitiveType.Sphere, parent, "Leaves", pos + Vector3.up * height * 0.75f + o, Vector3.one * s, leaves);
        }
    }

    public static void Bench(Transform parent, Vector3 pos, float yaw)
    {
        var wood = Lit(new Color(0.55f, 0.38f, 0.22f), 0.35f);
        var metal = Lit(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.7f);
        var b = new GameObject("Bench").transform;
        b.SetParent(parent, false);
        b.localPosition = pos;
        b.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Box(b, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.06f, 0.45f), wood);
        Box(b, "Back", new Vector3(0f, 0.75f, -0.2f), new Vector3(1.6f, 0.4f, 0.05f), wood);
        Box(b, "Leg L", new Vector3(-0.7f, 0.22f, 0f), new Vector3(0.06f, 0.45f, 0.4f), metal);
        Box(b, "Leg R", new Vector3(0.7f, 0.22f, 0f), new Vector3(0.06f, 0.45f, 0.4f), metal);
    }

    public static void LampPost(Transform parent, Vector3 pos)
    {
        var metal = Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.6f);
        Shape(PrimitiveType.Cylinder, parent, "Post", pos + Vector3.up * 1.8f, new Vector3(0.1f, 1.8f, 0.1f), metal);
        Shape(PrimitiveType.Sphere, parent, "Lamp", pos + Vector3.up * 3.7f, Vector3.one * 0.35f, Glow(new Color(1f, 0.92f, 0.75f)));
    }

    public static void Plant(Transform parent, Vector3 pos)
    {
        Shape(PrimitiveType.Cylinder, parent, "Pot", pos + Vector3.up * 0.2f, new Vector3(0.4f, 0.2f, 0.4f), Lit(new Color(0.85f, 0.85f, 0.82f), 0.5f));
        Shape(PrimitiveType.Sphere, parent, "Leaves", pos + Vector3.up * 0.7f, new Vector3(0.6f, 0.8f, 0.6f), Lit(new Color(0.2f, 0.45f, 0.22f), 0.1f));
    }
}
