using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Starts / ends the presentation with controller buttons
/// (e.g. A = start, B = end -> applause). Assign actions from the XRI Default Input Actions.
/// </summary>
public class SessionInput : MonoBehaviour
{
    [SerializeField] AudienceManager audience;
    [SerializeField] InputActionReference startAction;
    [SerializeField] InputActionReference endAction;

    void OnEnable()
    {
        if (startAction != null) { startAction.action.Enable(); startAction.action.performed += OnStart; }
        if (endAction != null) { endAction.action.Enable(); endAction.action.performed += OnEnd; }
    }

    void OnDisable()
    {
        if (startAction != null) startAction.action.performed -= OnStart;
        if (endAction != null) endAction.action.performed -= OnEnd;
    }

    void OnStart(InputAction.CallbackContext _) => audience.StartSession();
    void OnEnd(InputAction.CallbackContext _) => audience.EndSession();
}
