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

    /// <summary>Lowest world-space point of the posed (skinned) mesh: exact, unlike renderer bounds.</summary>
    public static float RealLowestPoint(GameObject root, Mesh scratch)
    {
        float min = float.MaxValue;
        foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (s == null || !s.enabled || s.sharedMesh == null) continue;
            s.BakeMesh(scratch, false);                       // vertices without the renderer's own scale...
            var m = s.transform.localToWorldMatrix;           // ...which this matrix adds back
            var verts = scratch.vertices;
            for (int i = 0; i < verts.Length; i += 2)         // every 2nd vertex is plenty
                min = Mathf.Min(min, m.MultiplyPoint3x4(verts[i]).y);
        }
        return min;
    }

    IEnumerator Start()
    {
        yield return new WaitForSeconds(settleDelay);
        var scratch = new Mesh();
        for (int pass = 0; pass < 2; pass++)
        {
            float lowest = RealLowestPoint(gameObject, scratch);
            if (lowest == float.MaxValue) break;

            float floor = transform.position.y;
            if (Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                floor = hit.point.y;

            // Positive = floating above the floor, negative = sunk into it.
            float gap = Mathf.Clamp(lowest - floor - 0.01f, -0.5f, 1.5f);
            if (Mathf.Abs(gap) < 0.03f) break;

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
        Destroy(scratch);
    }
}
