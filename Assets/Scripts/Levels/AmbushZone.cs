using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An ambush: when the player walks in, the fox glows a warning, then enemies burst out of
/// side passages in waves and rush the player together. Big ambushes lock their gates until
/// every wave is beaten. Each ambush happens once (after death the player respawns at the
/// last save room and the ambush that killed them can trigger again).
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class AmbushZone : MonoBehaviour
{
    [System.Serializable]
    public class Wave
    {
        public GameObject[] enemies;   // spawned in order, cycling through the spawn points
    }

    public string announce = "Ambush!";
    public Transform[] spawnPoints;
    public Wave[] waves;
    public Door[] lockGates;           // big ambushes: close on start, open when cleared
    public float warningTime = 1.3f;   // fox glow before the first wave
    public float waveGap = 1.2f;

    bool running, cleared;
    readonly List<Health> alive = new List<Health>();

    void Awake() { GetComponent<BoxCollider>().isTrigger = true; }

    void OnTriggerEnter(Collider other)
    {
        if (running || cleared) return;
        var ps = other.GetComponentInParent<PlayerStats>();
        if (ps == null || ps.Health.IsDead) return;
        StartCoroutine(Run(ps));
    }

    IEnumerator Run(PlayerStats player)
    {
        running = true;
        FoxCompanion.Warn(warningTime + 1.5f);
        yield return new WaitForSeconds(warningTime);
        foreach (var g in lockGates) if (g != null) g.Close();
        if (!string.IsNullOrEmpty(announce)) GameEvents.Notify(announce);
        AudioManager.Play("skeleton_growl", transform.position, 1f, 0.1f);

        int spawnIndex = 0;
        for (int w = 0; w < waves.Length; w++)
        {
            if (waves.Length > 1) GameEvents.Notify($"Wave {w + 1} of {waves.Length}");
            foreach (var prefab in waves[w].enemies)
            {
                if (prefab == null || spawnPoints.Length == 0) continue;
                var sp = spawnPoints[spawnIndex++ % spawnPoints.Length];
                var go = Instantiate(prefab, sp.position, Quaternion.LookRotation(Flat(player.transform.position - sp.position)));
                var ai = go.GetComponent<EnemyAI>();
                if (ai != null) { ai.sightRange = 40f; ai.loseTargetTime = 30f; ai.Alert(player.transform); }
                alive.Add(go.GetComponent<Health>());
                yield return new WaitForSeconds(0.25f);
            }
            // Wait until this wave is down (or the player died).
            while (alive.Exists(h => h != null && !h.IsDead))
            {
                if (player == null || player.Health.IsDead) { Abort(); yield break; }
                yield return new WaitForSeconds(0.3f);
            }
            alive.Clear();
            if (w < waves.Length - 1) { FoxCompanion.Warn(waveGap + 1f); yield return new WaitForSeconds(waveGap); }
        }
        cleared = true;
        running = false;
        foreach (var g in lockGates) if (g != null) g.Open();
        if (lockGates.Length > 0) GameEvents.Notify("The gates grind open.");
    }

    /// <summary>The player died mid-ambush: remove what is left so it can play again later.</summary>
    void Abort()
    {
        foreach (var h in alive) if (h != null) Destroy(h.gameObject);
        alive.Clear();
        foreach (var g in lockGates) if (g != null) g.Open();
        running = false;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 0.01f ? Vector3.forward : v; }
}
