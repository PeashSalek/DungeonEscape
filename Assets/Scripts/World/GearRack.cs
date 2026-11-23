using UnityEngine;

/// <summary>
/// Where the guards threw Kael's gear. Interacting gives back his sword (switching from fists
/// to sword combat) and his armour. Also used for boss chests that hold a gear upgrade.
/// </summary>
public class GearRack : MonoBehaviour, IInteractable
{
    public enum Reward { SwordAndArmour, IronKnightArmour }
    public Reward reward = Reward.SwordAndArmour;
    public string promptText = "Take your gear";
    public GameObject[] hideWhenTaken;   // the props shown on the rack
    public Transform lid;                // boss chest lid (optional)

    public bool Taken { get; private set; }

    public string Prompt(PlayerInteractor p) => Taken ? "" : promptText;
    public bool CanInteract(PlayerInteractor p) => !Taken;

    public void Interact(PlayerInteractor p)
    {
        if (Taken) return;
        Taken = true;
        foreach (var go in hideWhenTaken) if (go != null) go.SetActive(false);
        if (lid != null) lid.localRotation = Quaternion.Euler(-110f, 0f, 0f);
        var combat = p.GetComponent<PlayerCombat>();
        switch (reward)
        {
            case Reward.SwordAndArmour:
                if (combat != null) combat.SetArmed(true);
                p.Stats.GrantMaxHealth(20f);
                GameEvents.Notify("You found your sword, shield and armour!");
                if (HUD.Instance != null) HUD.Instance.ShowHint("Your sword is back. Fists are fast but weak - the sword hits much harder.", 6f);
                break;
            case Reward.IronKnightArmour:
                p.Stats.GrantMaxHealth(40f);
                GameEvents.Notify("Iron Knight Armour: +40 maximum health!");
                break;
        }
        AudioManager.Play("coin", transform.position, 1f);
        AudioManager.Play("armor", transform.position, 0.9f);
    }
}
