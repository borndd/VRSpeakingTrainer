using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controls for the talk. Bindings are created in code, so no Input Actions asset is needed.
///   Start talk      : A (right controller)  or F1
///   End talk        : B (right controller)  or F2
///   Comfort level   : X (left controller)   or F3  (Friendly / Normal / Strict)
/// F-keys are used so they do not clash with the XR Device Simulator in the Editor.
/// </summary>
public class SessionInput : MonoBehaviour
{
    [SerializeField] AudienceManager audience;

    InputAction startAction, endAction, intensityAction;

    void Awake()
    {
        startAction = new InputAction("StartTalk", InputActionType.Button);
        startAction.AddBinding("<XRController>{RightHand}/primaryButton");
        startAction.AddBinding("<Keyboard>/f1");

        endAction = new InputAction("EndTalk", InputActionType.Button);
        endAction.AddBinding("<XRController>{RightHand}/secondaryButton");
        endAction.AddBinding("<Keyboard>/f2");

        intensityAction = new InputAction("ComfortLevel", InputActionType.Button);
        intensityAction.AddBinding("<XRController>{LeftHand}/primaryButton");
        intensityAction.AddBinding("<Keyboard>/f3");
    }

    void OnEnable()
    {
        startAction.performed += OnStart;
        endAction.performed += OnEnd;
        intensityAction.performed += OnIntensity;
        startAction.Enable();
        endAction.Enable();
        intensityAction.Enable();
    }

    void OnDisable()
    {
        startAction.performed -= OnStart;
        endAction.performed -= OnEnd;
        intensityAction.performed -= OnIntensity;
        startAction.Disable();
        endAction.Disable();
        intensityAction.Disable();
    }

    void OnStart(InputAction.CallbackContext _)
    {
        // start only from the ready screen or after the results (not in the middle of the Q&A)
        if (audience != null && (audience.Current == AudienceManager.State.Idle || audience.Current == AudienceManager.State.Applause))
            audience.StartSession();
    }

    void OnEnd(InputAction.CallbackContext _)
    {
        if (audience != null) audience.EndSession();
    }

    void OnIntensity(InputAction.CallbackContext _)
    {
        if (audience != null) audience.CycleIntensity();
    }
}
