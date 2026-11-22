using System.Collections;
using UnityEngine;

/// <summary>
/// Lowers a dead character's model until its mesh actually touches the floor.
/// Humanoid death clips retargeted onto differently proportioned models (skeletons, the horror)
/// can leave the body lying in mid-air; this measures the real skinned-mesh bounds after the
/// death animation and slides the model down onto the ground.
/// </summary>
public class CorpseSettle : MonoBehaviour
{
    Transform model;
    float settleDelay;

    public static void Begin(GameObject character, Animator animator, float delay = 1.8f)
    {
        if (character == null) return;
        var cs = character.AddComponent<CorpseSettle>();
        cs.model = animator != null ? animator.transform : character.transform;
        cs.settleDelay = delay;
    }

    IEnumerator Start()
    {
        var skins = GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var s in skins) s.updateWhenOffscreen = true; // accurate bounds from the posed mesh
        yield return new WaitForSeconds(settleDelay);

        for (int pass = 0; pass < 2; pass++)
        {
            float lowest = float.MaxValue;
            foreach (var s in skins) if (s != null && s.enabled) lowest = Mathf.Min(lowest, s.bounds.min.y);
            if (lowest == float.MaxValue) yield break;

            float floor = transform.position.y;
            if (Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                floor = hit.point.y;

            float gap = lowest - floor;
            if (gap < 0.04f) yield break;                 // already on the ground
            gap = Mathf.Min(gap, 1.5f);

            Vector3 start = model.position;
            Vector3 end = start + Vector3.down * gap;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                model.position = Vector3.Lerp(start, end, t * t);
                yield return null;
            }
            model.position = end;
            yield return new WaitForSeconds(0.6f); // re-check once the pose has fully settled
        }
    }
}
