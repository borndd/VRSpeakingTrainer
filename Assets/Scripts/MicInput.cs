using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

/// <summary>
/// Reads the headset microphone and decides whether the user is currently speaking.
/// Uses RMS loudness with hysteresis + a short "hangover" so tiny gaps between words
/// are not treated as pauses.
/// </summary>
public class MicInput : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] float speakThreshold = 0.02f;   // RMS above this -> speaking
    [SerializeField] float silenceThreshold = 0.012f; // RMS below this -> candidate silence
    [SerializeField] float hangoverTime = 0.3f;       // silence must last this long to count
    [SerializeField] int sampleWindow = 256;
    [SerializeField] int sampleRate = 16000;

    public float Level { get; private set; }
    public bool IsSpeaking { get; private set; }
    public bool HasDevice => clip != null;

    AudioClip clip;
    string device;
    float[] buffer;
    float quietTimer;

    void Start()
    {
        buffer = new float[sampleWindow];
#if UNITY_ANDROID
        // Meta Quest needs the RECORD_AUDIO permission at runtime
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            Permission.RequestUserPermission(Permission.Microphone);
#endif
    }

    void Update()
    {
        if (clip == null) { TryStartMic(); return; }

        int pos = Microphone.GetPosition(device) - sampleWindow;
        if (pos < 0) return;
        clip.GetData(buffer, pos);

        float sum = 0f;
        for (int i = 0; i < buffer.Length; i++) sum += buffer[i] * buffer[i];
        Level = Mathf.Sqrt(sum / buffer.Length);

        if (Level > speakThreshold)
        {
            IsSpeaking = true;
            quietTimer = 0f;
        }
        else if (Level < silenceThreshold)
        {
            quietTimer += Time.deltaTime;
            if (quietTimer >= hangoverTime) IsSpeaking = false;
        }
    }

    void TryStartMic()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone)) return;
#endif
        if (Microphone.devices.Length == 0) return;
        device = Microphone.devices[0];
        clip = Microphone.Start(device, true, 10, sampleRate);
    }

    void OnDisable()
    {
        if (clip != null) Microphone.End(device);
        clip = null;
    }
}
