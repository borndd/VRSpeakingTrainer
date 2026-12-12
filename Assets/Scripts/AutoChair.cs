using System.Collections;
using UnityEngine;

// Puts a lecture-hall seat exactly under this audience member when Play starts.
// It uses the hips bone of the sitting animation, so the person never sits inside or beside a chair.
// Some clips (e.g. Bored) move the hips to another place, which pushed the body into the chair.
// So after every animation frame we pin the hips back to the spot the seat was built for
// (LateUpdate): the person can still slouch and move, but stays on the cushion.
[RequireComponent(typeof(Animator))]
public class AutoChair : MonoBehaviour
{
    [SerializeField] Color seatColor = new Color(0.16f, 0.22f, 0.38f);   // blue fabric
    [SerializeField] Color frameColor = new Color(0.12f, 0.12f, 0.13f);  // dark metal
    [SerializeField] float hipsAboveSeat = 0.08f;      // hips joint sits a bit above the cushion
    [SerializeField] float backrestDistance = 0.14f;   // how far behind the hips the backrest is
    [SerializeField] float backrestThickness = 0.04f;
    [SerializeField] float backrestHeight = 0.36f;     // low backrest, so the next row stays visible

    [SerializeField] bool pinHipsToSeat = true;

    static Material seatMat, frameMat;
    Transform hips, seat;
    Vector3 hipsOnSeat;      // where the hips belong, in the seat's space

    IEnumerator Start()
    {
        // face the speaker first (the seat is built in this direction)
        Vector3 fwd = transform.forward;
        if (Camera.main != null) fwd = Camera.main.transform.position - transform.position;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = transform.forward;
        Quaternion rot = Quaternion.LookRotation(fwd.normalized);
        transform.rotation = rot;

        yield return null;          // let the sitting animation pose the body
        yield return null;

        Animator anim = GetComponent<Animator>();
        hips = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        if (hips == null) yield break;

        if (seatMat == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            seatMat = new Material(lit); seatMat.SetColor("_BaseColor", seatColor); seatMat.SetFloat("_Smoothness", 0.15f);
            frameMat = new Material(lit); frameMat.SetColor("_BaseColor", frameColor); frameMat.SetFloat("_Smoothness", 0.5f);
        }

        float floorY = transform.position.y;
        float seatTop = hips.position.y - hipsAboveSeat - floorY;      // seat height above this person's floor
        var root = new GameObject(name + " Seat").transform;
        root.SetPositionAndRotation(new Vector3(hips.position.x, floorY, hips.position.z), rot);
        seat = root;
        hipsOnSeat = root.InverseTransformPoint(hips.position);

        float back = -backrestDistance;
        Part(root, "Cushion",   new Vector3(0f, seatTop - 0.04f, 0.06f), new Vector3(0.48f, 0.07f, 0.40f), seatMat);
        Part(root, "Backrest",  new Vector3(0f, seatTop + 0.02f + backrestHeight / 2f, back), new Vector3(0.48f, backrestHeight, backrestThickness), seatMat);
        Part(root, "Back Frame", new Vector3(0f, seatTop + 0.01f, back), new Vector3(0.05f, 0.10f, 0.04f), frameMat);
        Part(root, "Column",    new Vector3(0f, (seatTop - 0.08f) / 2f, 0.04f), new Vector3(0.06f, seatTop - 0.08f, 0.06f), frameMat);
        Part(root, "Foot",      new Vector3(0f, 0.015f, 0.04f), new Vector3(0.40f, 0.03f, 0.34f), frameMat);
        Part(root, "Armrest L", new Vector3(-0.27f, seatTop + 0.18f, 0.04f), new Vector3(0.04f, 0.04f, 0.34f), frameMat);
        Part(root, "Armrest R", new Vector3(0.27f, seatTop + 0.18f, 0.04f), new Vector3(0.04f, 0.04f, 0.34f), frameMat);
    }

    void LateUpdate()
    {
        if (!pinHipsToSeat || hips == null || seat == null) return;
        // move the hips (and with them the whole body) back onto the seat
        hips.position = seat.TransformPoint(hipsOnSeat);
    }

    static void Part(Transform parent, string name, Vector3 localPos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
    }
}