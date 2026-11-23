using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The Dawn Fox: Kael's companion. It follows the player, sits when he stops, and
/// glows and growls just before an ambush or near cursed things, so a glow always
/// means "something is about to happen". Enemies ignore it and it cannot be hurt.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class FoxCompanion : MonoBehaviour
{
    public static FoxCompanion Instance { get; private set; }

    public float followDistance = 2.4f;
    public float catchUpDistance = 14f;   // teleport behind the player if left far behind
    public Light glowLight;
    public Renderer[] glowRenderers;
    public Transform body;                // bobbed while walking (simple procedural gait)
    public Transform tail;

    NavMeshAgent agent;
    Transform player;
    float warnUntil;
    float baseBodyY;
    MaterialPropertyBlock mpb;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly Color GlowColor = new Color(1f, 0.7f, 0.25f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        Instance = this;
        agent = GetComponent<NavMeshAgent>();
        mpb = new MaterialPropertyBlock();
        if (body != null) baseBodyY = body.localPosition.y;
        SetGlow(0f);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Glow and growl for a while: an ambush or a cursed thing is near.</summary>
    public static void Warn(float seconds = 2.5f)
    {
        if (Instance == null) return;
        Instance.warnUntil = Time.time + seconds;
        AudioManager.Play("brute_growl", Instance.transform.position, 0.35f, 0.3f);
    }

    void Update()
    {
        if (player == null)
        {
            var ps = FindAnyObjectByType<PlayerStats>();
            if (ps == null) return;
            player = ps.transform;
        }
        if (!agent.isOnNavMesh) return;

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > catchUpDistance && NavMesh.SamplePosition(player.position - player.forward * 2f, out var hit, 3f, NavMesh.AllAreas))
            agent.Warp(hit.position);
        else if (dist > followDistance)
        {
            agent.speed = dist > 6f ? 8.5f : 5f;
            agent.SetDestination(player.position - player.forward * 1.2f + player.right * 1.1f);
        }
        else if (agent.hasPath) agent.ResetPath();

        // Simple gait: bob the body and wag the tail by speed.
        float speed = agent.velocity.magnitude;
        if (body != null)
            body.localPosition = new Vector3(body.localPosition.x, baseBodyY + Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.04f * Mathf.Clamp01(speed / 3f), body.localPosition.z);
        if (tail != null)
            tail.localRotation = Quaternion.Euler(-25f, Mathf.Sin(Time.time * (speed > 0.5f ? 10f : 3f)) * 25f, 0f);
        if (speed < 0.2f && dist < followDistance + 0.5f)
        {
            Vector3 look = player.position - transform.position; look.y = 0;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 4f * Time.deltaTime);
        }

        float k = Time.time < warnUntil ? 0.55f + 0.45f * Mathf.Sin(Time.time * 9f) : 0f;
        SetGlow(Mathf.Max(0f, k));
    }

    void SetGlow(float k)
    {
        if (glowLight != null) { glowLight.enabled = k > 0.01f; glowLight.intensity = 3.5f * k; }
        if (glowRenderers == null) return;
        foreach (var r in glowRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionId, GlowColor * (k * 2.5f));
            r.SetPropertyBlock(mpb);
        }
    }
}
