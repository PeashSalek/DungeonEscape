using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Brann standing guard beside a brazier (save room). Only appears once he has been freed in the
/// Prison. He greets Kael, and cuts down any enemy that comes within reach of his post.
/// </summary>
public class BrannGuard : MonoBehaviour
{
    public float strikeRange = 2.6f;
    public float alertRange = 9f;
    public float damage = 45f;
    public float strikeCooldown = 1.4f;

    static readonly string[] greetings =
    {
        "Brann: Rest, Kael. Nothing gets past me.",
        "Brann: Warm fire, cold bones. I've had worse nights.",
        "Brann: Any sign of Lyra? ...Keep going. I'll hold this room.",
        "Brann: Still breathing? Good. Same here.",
    };

    CutsceneActor actor;
    Vector3 home;
    Quaternion post;
    Transform player;
    EnemyAI target;
    float nextScan, nextStrike, nextGreet;
    bool striking, warned, playerNear;

    void Start()
    {
        if (!StoryFlags.Has(StoryFlags.BrannFreed)) { gameObject.SetActive(false); return; }
        actor = GetComponent<CutsceneActor>();
        home = transform.position;
        post = transform.rotation;
        actor.Play("Ready", 0f);
    }

    void Update()
    {
        if (actor == null || striking) return;
        if (Time.time >= nextScan) { nextScan = Time.time + 0.25f; target = NearestEnemy(); }

        if (target != null)
        {
            if (!warned) { warned = true; GameEvents.Notify("Brann: Enemies! Stay behind me!"); }
            actor.Face(target.transform.position);
            float d = Flat(target.transform.position - transform.position);
            if (d < strikeRange && Time.time >= nextStrike) StartCoroutine(Strike());
            return;
        }
        warned = false;

        if (player == null)
        {
            var p = FindAnyObjectByType<PlayerStats>();
            if (p != null) player = p.transform;
        }
        bool near = player != null && Flat(player.position - transform.position) < 4f;
        if (near)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Flatten(player.position - transform.position)), Time.deltaTime * 4f);
            if (!playerNear && Time.time >= nextGreet)
            {
                GameEvents.Notify(greetings[Random.Range(0, greetings.Length)]);
                nextGreet = Time.time + 30f;
            }
        }
        else transform.rotation = Quaternion.Slerp(transform.rotation, post, Time.deltaTime * 2f);
        playerNear = near;
    }

    IEnumerator Strike()
    {
        striking = true;
        nextStrike = Time.time + strikeCooldown;
        actor.Play("Attack0", 0.1f);
        yield return new WaitForSeconds(0.45f);
        AudioManager.Play("swing", transform.position);
        var info = new DamageInfo(damage, gameObject, transform.forward, 1.5f, true);
        Combat.MeleeSweep(transform.position + transform.forward * 1.3f + Vector3.up, 1.4f, Team.Player, info, new HashSet<IDamageable>(), gameObject);
        yield return new WaitForSeconds(0.6f);
        actor.Play("Ready", 0.2f);
        transform.position = home;
        striking = false;
    }

    EnemyAI NearestEnemy()
    {
        EnemyAI best = null;
        float bestD = alertRange;
        foreach (var e in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            if (e.Health == null || e.Health.IsDead) continue;
            float d = Flat(e.transform.position - home);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    static Vector3 Flatten(Vector3 v) { v.y = 0; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v; }
    static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
}
