using System.Collections;
using UnityEngine;

/// <summary>
/// Brann's cell beside the Prison exit (reached after Warden Gorrik falls). Brann calls out when
/// Kael comes near; freeing him lifts the bars, plays a short talk, and Brann waits by the exit.
/// Sets the brann_freed flag: from then on he stands guard in every save room (BrannGuard).
/// This component sits on the cell door; its forward points out of the cell.
/// </summary>
public class BrannCell : MonoBehaviour, IInteractable
{
    public CutsceneActor brann;
    public Transform waitSpot;
    public float liftHeight = 3.4f;
    [Tooltip("\"Speaker: line\" - the rescue conversation.")]
    public string[] lines;

    bool called, opened;
    Transform player;

    void Start()
    {
        if (brann != null) brann.Play("Sit", 0f);
    }

    void Update()
    {
        if (called || opened || brann == null) return;
        if (player == null)
        {
            var p = FindAnyObjectByType<PlayerStats>();
            if (p == null) return;
            player = p.transform;
        }
        if ((player.position - transform.position).sqrMagnitude < 9f * 9f)
        {
            called = true;
            StartCoroutine(CallOut());
        }
    }

    IEnumerator CallOut()
    {
        brann.Idle(0.4f);
        yield return new WaitForSeconds(0.5f);
        yield return brann.TurnTo(player.position, 0.4f);
        brann.Play("Talk");
        GameEvents.Notify("Brann: Kael? KAEL! Over here - get me out of this cage!");
        yield return new WaitForSeconds(3f);
        if (!opened) brann.Play("Arms");
    }

    public string Prompt(PlayerInteractor p) => opened ? "" : "Free Brann";
    public bool CanInteract(PlayerInteractor p) => !opened;

    public void Interact(PlayerInteractor p)
    {
        if (opened) return;
        opened = true;
        StopAllCoroutines();
        StartCoroutine(Free(p.transform));
    }

    IEnumerator Free(Transform kael)
    {
        // Lift the bars.
        AudioManager.Play("swing", transform.position);
        Vector3 a = transform.position, b = a + Vector3.up * liftHeight;
        for (float t = 0; t < 1f; t += Time.deltaTime / 1.1f)
        {
            transform.position = Vector3.Lerp(a, b, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        transform.position = b;

        // Brann steps out and faces Kael.
        if (brann != null)
        {
            Vector3 door = new Vector3(a.x, brann.transform.position.y, a.z);
            brann.Idle(0.2f);
            yield return brann.WalkTo(door + transform.forward * 1.3f, 2.2f);
            yield return brann.TurnTo(kael.position, 0.3f);
            brann.Play("Talk");
        }
        bool done = false;
        Dialogue.Play(lines, () => done = true);
        while (!done) yield return null;

        StoryFlags.Set(StoryFlags.BrannFreed);
        GameEvents.Notify("Brann joins you - he'll stand guard wherever you light a brazier.");
        if (brann == null) yield break;
        brann.Play("Yes");
        yield return new WaitForSeconds(1.2f);
        if (waitSpot != null)
        {
            brann.Idle(0.2f);
            yield return brann.WalkTo(waitSpot.position, 2.2f);
            yield return brann.TurnTo(kael.position, 0.4f);
        }
        brann.Play("Ready");
    }
}
