using UnityEngine;

// Wall clock in the hall: shows the real time, and the talk timer (red) while you speak.
[RequireComponent(typeof(TextMesh))]
public class HallClock : MonoBehaviour
{
    [SerializeField] AudienceManager audience;
    TextMesh text;

    void Awake()
    {
        text = GetComponent<TextMesh>();
        if (audience == null) audience = FindFirstObjectByType<AudienceManager>();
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