using System.Collections;
using UnityEngine;
using Unity.XR.CoreUtils;

// Keeps the player on the stage: places the head at the start point
// when the app starts, and puts the player back if they fall or drift away.
[RequireComponent(typeof(XROrigin))]
public class KeepInHall : MonoBehaviour
{
    public float fallLimit = 2f;     // metres below the start before reset
    public float maxDistance = 15f;  // metres away from the start before reset

    XROrigin origin;
    CharacterController cc;
    Vector3 startPos;

    void Awake()
    {
        origin = GetComponent<XROrigin>();
        cc = GetComponent<CharacterController>();
        startPos = transform.position;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(0.5f);   // wait until head tracking starts
        ResetToStart();
    }

    void LateUpdate()
    {
        Vector3 p = transform.position;
        Vector3 flat = new Vector3(p.x - startPos.x, 0f, p.z - startPos.z);
        if (p.y < startPos.y - fallLimit || flat.magnitude > maxDistance)
            ResetToStart();
    }

    /// <summary>Move the player to a new home spot (used when changing rooms) and keep them there.</summary>
    public void SetHome(Vector3 position)
    {
        startPos = position;
        ResetToStart();
    }

    public void ResetToStart()
    {
        if (cc) cc.enabled = false;
        transform.position = startPos;
        // put the head right above the start point, at the user's real height
        Vector3 head = origin.Camera.transform.position;
        origin.MoveCameraToWorldLocation(new Vector3(startPos.x, head.y, startPos.z));
        if (cc) cc.enabled = true;
    }
}