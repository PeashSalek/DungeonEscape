using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Story conversations (boss talks, friends, the fox). Lines are written "Speaker: text".
/// While a conversation runs the player cannot move or attack. A line advances when its
/// reading time is up or when the player presses Interact or Attack.
/// </summary>
public class Dialogue : MonoBehaviour
{
    public static Dialogue Instance { get; private set; }
    /// <summary>True while a conversation is on screen (player input is blocked).</summary>
    public static bool Active { get; private set; }

    Text speakerText, lineText, hintText;
    GameObject panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; Instance = null; }

    static Dialogue Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Dialogue");
        return go.AddComponent<Dialogue>();
    }

    void Awake()
    {
        Instance = this;
        var canvas = UIFactory.CreateCanvas("Dialogue Canvas", 60);
        canvas.transform.SetParent(transform, false);
        var bg = UIFactory.CreateImage(canvas.transform, "Panel", new Color(0.04f, 0.03f, 0.03f, 0.88f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(1300, 210));
        panel = bg.gameObject;
        speakerText = UIFactory.CreateText(bg.transform, "Speaker", "", 34, TextAnchor.UpperLeft, UIFactory.Gold,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -22), new Vector2(900, 46));
        lineText = UIFactory.CreateText(bg.transform, "Line", "", 30, TextAnchor.UpperLeft, UIFactory.Parchment,
            new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -74), new Vector2(1220, 110));
        hintText = UIFactory.CreateText(bg.transform, "Hint", "", 20, TextAnchor.LowerRight, new Color(1, 1, 1, 0.55f),
            new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 14), new Vector2(500, 30));
        panel.SetActive(false);
    }

    /// <summary>Play a conversation, then call onDone.</summary>
    public static void Play(string[] lines, Action onDone = null)
    {
        if (lines == null || lines.Length == 0) { onDone?.Invoke(); return; }
        var d = Ensure();
        d.StopAllCoroutines();
        d.StartCoroutine(d.Run(lines, onDone));
    }

    IEnumerator Run(string[] lines, Action onDone)
    {
        Active = true;
        panel.SetActive(true);
        hintText.text = "[" + GameInput.DisplayName(GameInput.Interact) + "] continue";
        foreach (var raw in lines)
        {
            int split = raw.IndexOf(':');
            speakerText.text = split > 0 ? raw.Substring(0, split).Trim() : "";
            string text = split > 0 ? raw.Substring(split + 1).Trim() : raw;
            lineText.text = "";
            // Type the line out, then wait for a press or the reading time.
            float typed = 0f;
            while (lineText.text.Length < text.Length)
            {
                typed += Time.unscaledDeltaTime * 55f;
                lineText.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(typed)));
                if (Pressed() && typed > 3f) { lineText.text = text; break; }
                yield return null;
            }
            yield return null;
            float wait = 1.6f + text.Length * 0.045f;
            for (float t = 0; t < wait; t += Time.unscaledDeltaTime)
            {
                if (Pressed()) break;
                yield return null;
            }
            yield return null;
        }
        panel.SetActive(false);
        Active = false;
        onDone?.Invoke();
    }

    static bool Pressed() =>
        GameInput.Interact.WasPressedThisFrame() || GameInput.LightAttack.WasPressedThisFrame();
}
