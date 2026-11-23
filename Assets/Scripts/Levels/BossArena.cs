using UnityEngine;

/// <summary>
/// Boss room: when the player walks in, the doors seal, the boss talks with Kael, then the
/// fight starts. On victory the boss says his last words, the exit opens and the boss chest
/// (gear, never coins) appears.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class BossArena : MonoBehaviour
{
    public BossAI boss;
    public Door[] sealDoors;      // close behind the player (start open)
    public Door exitDoor;         // opens on victory
    public bool completeLevelOnVictory = true;
    public float victoryDelay = 4f;
    [Tooltip("\"Speaker: line\" - played before the fight starts.")]
    public string[] introLines;
    [Tooltip("\"Speaker: line\" - the boss's last words.")]
    public string[] victoryLines;
    [Tooltip("Hidden until the boss falls (the boss chest).")]
    public GameObject rewardChest;
    bool started;

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (rewardChest != null) rewardChest.SetActive(false);
    }

    void Start()
    {
        if (boss != null) boss.Defeated += OnVictory;
    }

    void OnTriggerEnter(Collider other)
    {
        if (started || other.GetComponentInParent<PlayerStats>() == null || boss == null) return;
        started = true;
        foreach (var d in sealDoors) if (d != null) d.Close();
        FoxCompanion.Warn(3f);
        Dialogue.Play(introLines, () => boss.Activate());
    }

    void OnVictory()
    {
        GameEvents.Notify(boss.bossTitle.Split(',')[0] + " has fallen!");
        Dialogue.Play(victoryLines, () =>
        {
            if (exitDoor != null) exitDoor.Open();
            foreach (var d in sealDoors) if (d != null) d.Open();
            if (rewardChest != null)
            {
                rewardChest.SetActive(true);
                GameEvents.Notify("A chest lies where the boss fell.");
            }
            if (completeLevelOnVictory) Invoke(nameof(Complete), victoryDelay);
        });
    }

    void Complete()
    {
        var p = FindAnyObjectByType<PlayerStats>();
        if (p != null && !p.Health.IsDead) GameFlow.CompleteLevel(p);
    }
}
