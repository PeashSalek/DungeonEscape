using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cinematics for the Intro and Ending scenes. Any key skips.
/// Intro: the scripted opening (narration, the four friends at the castle gate, the ambush,
/// the explosion, Gorrik's blow and Kael waking in his cell). Falls back to a simple
/// camera-path narration when no actors are assigned.
/// Ending: camera path with narration, the run summary and scrolling credits.
/// </summary>
public class StorySequence : MonoBehaviour
{
    public enum Mode { Intro, Ending }
    /// <summary>Off during the automated screenshot tour so stray input can't cut the cutscene short.</summary>
    public static bool AllowSkip = true;
    public Mode mode = Mode.Intro;
    public Transform[] cameraPath;
    public float secondsPerShot = 6f;
    [TextArea(2, 4)] public string[] lines;
    [TextArea(10, 40)] public string credits;

    [Header("Opening cutscene")]
    public CutsceneActor kael;
    public CutsceneActor brann, lyra, elric, gorrik;
    public CutsceneActor[] archers, mages;
    public Door gate;
    public Transform kaelStop, brannStop, lyraStop, elricStop, cellSpot, cellCam;
    public GameObject arrowFX, orbFX, blastFX;

    Camera cam;
    Text subtitle, summary, creditsText, skipHint;
    CanvasGroup subtitleGroup;
    Image fade, flash;
    bool skipping;

    // Camera state, applied every frame (plus shake).
    Vector3 camPos, camLook;
    bool camDriven;
    Coroutine camMove;
    float shake;

    void Start()
    {
        cam = Camera.main;
        ThirdPersonCamera.SetCursorLocked(true);
        BuildUI();
        if (RunStats.Instance != null && mode == Mode.Ending) RunStats.Instance.timing = false;
        if (mode == Mode.Ending) StartCoroutine(PlayEnding());
        else StartCoroutine(kael != null ? PlayOpening() : PlayIntro());
    }

    void BuildUI()
    {
        var canvas = UIFactory.CreateCanvas("Story Canvas", 20);
        canvas.transform.SetParent(transform, false);
        var bc = new Vector2(0.5f, 0); var c = new Vector2(0.5f, 0.5f);
        fade = UIFactory.CreateImage(canvas.transform, "Fade", new Color(0, 0, 0, mode == Mode.Intro && kael != null ? 1f : 0f), Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero);
        flash = UIFactory.CreateImage(canvas.transform, "Flash", new Color(1f, 0.95f, 0.85f, 0f), Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero);
        fade.raycastTarget = flash.raycastTarget = false;
        // Letterbox bars
        UIFactory.CreateImage(canvas.transform, "BarTop", Color.black, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 110));
        UIFactory.CreateImage(canvas.transform, "BarBottom", Color.black, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 160));
        subtitle = UIFactory.CreateText(canvas.transform, "Subtitle", "", 36, TextAnchor.MiddleCenter, UIFactory.Parchment, bc, bc, bc, new Vector2(0, 60), new Vector2(1600, 120));
        subtitle.supportRichText = true;
        subtitleGroup = subtitle.gameObject.AddComponent<CanvasGroup>();
        subtitleGroup.alpha = 0f;
        summary = UIFactory.CreateText(canvas.transform, "Summary", "", 40, TextAnchor.MiddleCenter, UIFactory.Gold, c, c, c, new Vector2(0, 0), new Vector2(1400, 600));
        creditsText = UIFactory.CreateText(canvas.transform, "Credits", "", 32, TextAnchor.UpperCenter, UIFactory.Parchment, c, c, new Vector2(0.5f, 1), new Vector2(0, -600), new Vector2(1500, 2400));
        skipHint = UIFactory.CreateText(canvas.transform, "Skip", "Press any key to skip", 22, TextAnchor.LowerRight, new Color(1, 1, 1, 0.5f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 20), new Vector2(500, 40));
    }

    void Update()
    {
        if (AllowSkip && !skipping && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame && Time.timeSinceLevelLoad > 1f)
        {
            skipping = true;
            Debug.Log("[Story] skipped at " + Time.timeSinceLevelLoad.ToString("0.0") + "s");
            Finish();
        }
    }

    void LateUpdate()
    {
        if (!camDriven || cam == null) return;
        Vector3 jitter = shake > 0f ? UnityEngine.Random.insideUnitSphere * shake : Vector3.zero;
        shake = Mathf.Max(0f, shake - Time.deltaTime * 1.2f);
        Vector3 d = camLook - camPos;
        cam.transform.SetPositionAndRotation(camPos + jitter, d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : cam.transform.rotation);
    }

    // ================================================================ opening

    IEnumerator PlayOpening()
    {
        AudioManager.PlayMusic("ambience");
        camDriven = true;
        Vector3 up = Vector3.up;
        Vector3 G = gate.transform.position; G.y = 0f;
        Vector3 N = G - kael.transform.position; N.y = 0f; N.Normalize();   // towards the castle
        Vector3 E = Vector3.Cross(Vector3.up, N);                          // to the right when facing the castle
        Color baseFog = RenderSettings.fogColor; float baseDensity = RenderSettings.fogDensity;
        foreach (var a in archers) SetEyes(a, false);
        foreach (var m in mages) SetEyes(m, false);

        // ---- 1. Narration over the cursed castle
        Shot(G - N * 20f - E * 6f + up * 9f, G + up * 3f, G - N * 16f + E * 3f + up * 7f, G + up * 4f, 7f);
        StartCoroutine(FadeTo(fade, 0f, 3f));
        yield return Narrate(lines[0], 6.5f);
        Shot(G - N * 7f + up * 1f, G + up * 6f, G - N * 5.5f + up * 1.3f, G + up * 6.5f, 6.5f);
        yield return Narrate(lines[1], 6.5f);
        // The friends start walking up the road while the camera studies the gate.
        StartCoroutine(kael.WalkTo(kaelStop.position));
        StartCoroutine(After(0.6f, brann.WalkTo(brannStop.position)));
        StartCoroutine(After(0.3f, lyra.WalkTo(lyraStop.position)));
        StartCoroutine(After(1.0f, elric.WalkTo(elricStop.position)));
        Shot(G - N * 5f + E * 3f + up * 2.5f, G + up * 2.5f, G - N * 3.5f + E * 1.5f + up * 2.2f, G + up * 2.2f, 6.5f);
        yield return Narrate(lines[2], 6.5f);
        Track(() => G - N * 3.5f + E * 5f + up * 1.8f, () => kael.Head - up * 0.3f, 7f);
        yield return Narrate(lines[3], 6.5f);
        yield return WaitArrived(6f);

        // ---- 2. A moment of calm at the gate
        Vector3 centre = (kaelStop.position + brannStop.position + lyraStop.position + elricStop.position) / 4f;
        brann.transform.rotation = brannStop.rotation;
        lyra.transform.rotation = lyraStop.rotation;
        elric.transform.rotation = elricStop.rotation;
        StartCoroutine(kael.TurnTo(centre, 0.6f));
        brann.Play("Sit", 0.4f);
        lyra.Play("Arms", 0.5f);
        Shot(G - N * 3.5f + E * 4.5f + up * 1.9f, centre + up * 1.1f, G - N * 3.8f + E * 3.6f + up * 1.8f, centre + up * 1.1f, 9f);
        yield return Wait(1.2f);
        brann.Play("SitTalk");
        CloseUp(brann, 1.0f);
        yield return Say("Brann", "Three days of mud for one door. It had better be made of gold.", 4.5f);
        brann.Play("Sit");
        CloseUp(lyra, 1.6f);
        yield return Say("Lyra", "Keep your voice down. Nobody who went into this castle ever came back out.", 4.8f);
        elric.Play("Talk");
        CloseUp(elric, 1.6f);
        yield return Say("Elric", "Because nobody went in prepared. The curse is old... I can feel it sleeping behind those stones.", 5.5f);
        elric.Idle();
        brann.Play("SitTalk");
        Shot(G - N * 3.5f + E * 4.5f + up * 1.9f, centre + up * 1.1f, G - N * 3.2f + E * 3.2f + up * 1.7f, centre + up * 1.1f, 5f);
        yield return Say("Brann", "Then we tiptoe. Grab the King's treasure and we're home before breakfast.", 4.6f);
        brann.Play("Sit");
        kael.Play("Talk");
        CloseUp(kael, 1.6f);
        yield return Say("Kael", "Nobody gets left behind. Whatever is in there, we stay together.", 4.6f);
        kael.Idle();
        lyra.Idle();
        CloseUp(lyra, 1.5f);
        yield return Say("Lyra", "Together. Lead the way, Kael.", 3.2f);

        // ---- 3. Kael opens the door
        brann.Play("Locomotion", 0.5f);
        StartCoroutine(brann.TurnTo(G, 0.8f));
        StartCoroutine(lyra.TurnTo(G, 0.8f));
        StartCoroutine(elric.TurnTo(G, 0.8f));
        Vector3 doorStop = G - N * 2.2f;
        Track(() => kael.transform.position - N * 3f + E * 0.9f + up * 1.9f, () => kael.transform.position + N * 4f + up * 1.3f, 4f);
        yield return kael.WalkTo(doorStop);
        kael.Face(G);
        kael.Play("Interact", 0.15f);
        yield return Wait(0.6f);
        gate.OpenAwayFrom(kael.transform.position);
        Shot(kael.transform.position - N * 2.6f + E * 0.8f + up * 1.8f, G + N * 6f + up * 1.2f,
             kael.transform.position - N * 2.2f + E * 0.6f + up * 1.7f, G + N * 6f + up * 1.2f, 3.5f);
        yield return Wait(2f);
        foreach (var a in archers) SetEyes(a, true);
        foreach (var m in mages) SetEyes(m, true);
        AudioManager.Play("skeleton_growl", G + N * 5f, 0.9f);
        yield return Say("Lyra", "Kael... something is moving in there.", 2.6f);

        // ---- 4. Ambush: arrows and magic from the dark
        AudioManager.PlayMusic("boss", 0.4f);
        Vector3 party = (brannStop.position + lyraStop.position + elricStop.position) / 3f;
        Shot(G + N * 8f + E * 1.5f + up * 2.6f, G - N * 4f + up * 1f, G + N * 7f + E * 0.8f + up * 2.3f, G - N * 4f + up * 1f, 2.6f);
        StartCoroutine(Volley(G, N, party, 4.5f));
        yield return Wait(1.6f);
        brann.Play("Ready", 0.2f);
        lyra.Play("Crouch", 0.2f);
        elric.Play("Cast", 0.2f);
        kael.Trigger("Hit");
        AudioManager.Play("clash1", kael.Head, 0.8f);
        StartCoroutine(kael.StepTo(G - N * 3.6f, 0.6f));
        Shot(G - N * 10.5f - E * 3f + up * 2.2f, (party + kael.transform.position) / 2f + up * 1.2f,
             G - N * 10f - E * 2.4f + up * 2f, (party + kael.transform.position) / 2f + up * 1.2f, 3f);
        StartCoroutine(Say("Brann", "AMBUSH! Shields up!", 2.2f));
        yield return Wait(2.8f);

        // ---- 5. The explosion
        Vector3 blast = G - N * 5.2f + E * 0.3f;
        Shot(G - N * 6f + E * 7.5f + up * 2.4f, blast + up * 1f, G - N * 6f + E * 8.5f + up * 2.8f, blast + up * 1f, 3f);
        var mage = mages.Length > 0 ? mages[0] : null;
        if (mage != null) mage.Trigger("Attack");
        yield return Wait(0.5f);
        Vector3 from = mage != null ? mage.transform.position + up * 1.5f : G + N * 6f + up * 1.5f;
        yield return Fly(orbFX, from, blast + up * 0.5f, 16f, false, 1.8f);
        yield return Explode(blast);
        StartCoroutine(kael.Thrown(blast, 1.6f));
        StartCoroutine(brann.Thrown(blast, 2.4f));
        StartCoroutine(lyra.Thrown(blast, 2.2f));
        StartCoroutine(elric.Thrown(blast, 2.6f));
        StartCoroutine(Smoke(new Color(0.32f, 0.3f, 0.28f), 0.11f, 0.4f));
        yield return Wait(1.6f);

        // ---- 6. Dazed... Kael gets up and is struck from behind
        fade.color = new Color(0, 0, 0, 0.9f);
        yield return Wait(0.8f);
        Vector3 k = kael.transform.position;
        Shot(k - N * 1.2f - E * 1.1f + up * 0.4f, party + up * 0.4f, k - N * 1.3f - E * 0.9f + up * 0.6f, party + up * 0.5f, 5f);
        yield return FadeTo(fade, 0.35f, 0.7f);
        yield return FadeTo(fade, 0.8f, 0.5f);
        StartCoroutine(Smoke(baseFog * 1.6f + new Color(0.06f, 0.06f, 0.06f), baseDensity * 2.2f, 6f));
        yield return FadeTo(fade, 0f, 1.2f);
        kael.Play("GetUp", 0.2f);
        yield return Wait(2.6f);
        yield return kael.TurnTo(party, 0.7f);
        Shot(k - N * 0.6f + E * 3.6f + up * 1.6f, k + up * 1.3f, k - N * 0.2f + E * 3f + up * 1.6f, k + N * 0.8f + up * 1.4f, 7f);
        StartCoroutine(Say("Kael", "Brann...? Lyra! Elric!", 3f));
        StartCoroutine(kael.WalkTo(k - N * 1.2f, 1.2f));
        // Gorrik steps out of the doorway behind him.
        gorrik.transform.position = G + N * 3f;
        yield return gorrik.WalkTo(k - N * 1.2f + N * 2.1f, 2.2f);
        gorrik.Face(k);
        gorrik.SetInt("Combo", 0);
        gorrik.Trigger("Attack");
        AudioManager.Play("brute_growl", gorrik.Head, 0.8f);
        yield return Wait(0.6f);
        AudioManager.Play("hit3", kael.Head, 1f);
        AudioManager.Play("clash2", kael.Head, 0.8f);
        shake = 0.25f;
        kael.Play("Death", 0.05f);
        fade.color = Color.black;
        subtitleGroup.alpha = 0f;
        StopCoroutineSafe();
        yield return Wait(1.2f);
        yield return Say("Warden Gorrik", "Another rat for my cells. Take the rest to the Priestess.", 4.2f);
        summary.text = "Some time later...";
        yield return Wait(2.6f);
        summary.text = "";

        // ---- 7. Kael wakes in his cell
        AudioManager.PlayMusic("ambience");
        RenderSettings.fogColor = baseFog; RenderSettings.fogDensity = baseDensity;
        foreach (var t in kael.GetComponentsInChildren<Transform>(true)) if (t.name == "Sword") t.gameObject.SetActive(false);
        kael.transform.SetPositionAndRotation(cellSpot.position, cellSpot.rotation);
        kael.Snap("Death", 1f);
        Vector3 cs = cellSpot.position, cc = cellCam.position;
        Vector3 toKael = cs - cc; toKael.y = 0f;
        Shot(cc, cs + up * 0.3f, cc + up * 0.15f + toKael * 0.05f, cs + up * 0.4f, 4f);
        yield return FadeTo(fade, 0f, 2f);
        yield return Wait(0.8f);
        kael.Play("GetUp", 0.25f);
        Shot(cc + up * 0.15f + toKael * 0.05f, cs + up * 0.6f, cc + up * 0.8f + toKael * 0.15f, cs + up * 1.4f, 3f);
        yield return Wait(3f);
        yield return Say("Kael", "My sword... my armour... they took everything.", 3.8f);
        kael.Play("No", 0.3f);
        yield return Say("Kael", "Brann, Lyra, Elric... hold on. I'm coming for you.", 4f);
        kael.Idle();
        yield return FadeTo(fade, 1f, 1.5f);
        Finish();
    }

    void StopCoroutineSafe()
    {
        if (camMove != null) StopCoroutine(camMove);
        camMove = null;
    }

    IEnumerator WaitArrived(float max)
    {
        float t = 0;
        while (t < max && (Far(kael, kaelStop) || Far(brann, brannStop) || Far(lyra, lyraStop) || Far(elric, elricStop)))
        {
            t += Time.deltaTime;
            yield return null;
        }
    }

    static bool Far(CutsceneActor a, Transform p) => (a.transform.position - p.position).sqrMagnitude > 0.05f;

    void SetEyes(CutsceneActor a, bool on)
    {
        if (a == null) return;
        foreach (var l in a.GetComponentsInChildren<Light>(true)) if (l.name == "Eyes") l.enabled = on;
    }

    IEnumerator Volley(Vector3 G, Vector3 N, Vector3 party, float duration)
    {
        float end = Time.time + duration;
        float nextArrow = 0, nextOrb = 0.8f;
        int ai = 0, mi = 0;
        while (Time.time < end)
        {
            float t = Time.time - (end - duration);
            if (t >= nextArrow && archers.Length > 0)
            {
                var a = archers[ai++ % archers.Length];
                a.Trigger("Attack");
                Vector3 target = party + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0.02f, UnityEngine.Random.Range(-2.5f, 2.5f));
                if (ai % 3 == 0) target = kael.transform.position + new Vector3(UnityEngine.Random.Range(-1f, 1f), 0.02f, UnityEngine.Random.Range(-1f, 1f));
                StartCoroutine(After(0.5f, Fly(arrowFX, a.transform.position + Vector3.up * 1.4f, target, 26f, true, 0f)));
                nextArrow += 0.35f;
            }
            if (t >= nextOrb && mages.Length > 1)
            {
                var m = mages[1 + mi++ % (mages.Length - 1)];
                m.Trigger("Attack");
                Vector3 target = party + new Vector3(UnityEngine.Random.Range(-4f, 4f), 0.3f, UnityEngine.Random.Range(-3f, 3f));
                StartCoroutine(After(0.8f, Fly(orbFX, m.transform.position + Vector3.up * 1.5f, target, 13f, false, 0.5f)));
                nextOrb += 1.3f;
            }
            yield return null;
        }
    }

    /// <summary>Moves a copy of a template from a to b. Arrows stick where they land; orbs burst.</summary>
    IEnumerator Fly(GameObject template, Vector3 a, Vector3 b, float speed, bool stick, float burst)
    {
        if (template == null) yield break;
        var go = Instantiate(template, a, Quaternion.LookRotation(b - a));
        go.SetActive(true);
        float dur = Vector3.Distance(a, b) / speed;
        for (float t = 0; t < 1f; t += Time.deltaTime / dur)
        {
            go.transform.position = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * (stick ? 0.6f : 0.2f);
            yield return null;
        }
        go.transform.position = b;
        if (stick)
        {
            go.transform.rotation *= Quaternion.Euler(25f, 0, 0);
            go.transform.position = b + go.transform.forward * -0.3f;
            AudioManager.Play("wood", b, 0.5f);
        }
        else
        {
            if (CombatFeedback.Instance != null) CombatFeedback.Instance.Spark(b, new Color(0.7f, 0.35f, 1f), 18);
            AudioManager.Play("magic", b, 0.8f);
            shake = Mathf.Max(shake, 0.08f * burst);
            Destroy(go);
        }
    }

    IEnumerator Explode(Vector3 p)
    {
        AudioManager.Play("spell", p, 1f);
        AudioManager.Play("brute_growl", p, 0.6f);
        AudioManager.Play("clash3", p, 1f);
        shake = 0.6f;
        flash.color = new Color(1f, 0.92f, 0.8f, 1f);
        StartCoroutine(FadeTo(flash, 0f, 1.1f));
        if (CombatFeedback.Instance != null)
        {
            CombatFeedback.Instance.Spark(p + Vector3.up, new Color(1f, 0.6f, 0.2f), 80);
            CombatFeedback.Instance.Spark(p + Vector3.up * 0.5f, new Color(0.7f, 0.35f, 1f), 50);
        }
        if (blastFX == null) yield break;
        var go = Instantiate(blastFX, p + Vector3.up * 0.5f, Quaternion.identity);
        go.SetActive(true);
        var light = go.GetComponentInChildren<Light>();
        var ball = go.transform.Find("Ball");
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.9f)
        {
            if (ball != null) ball.localScale = Vector3.one * (t < 0.35f ? Mathf.Lerp(0.3f, 4.5f, t / 0.35f) : Mathf.Lerp(4.5f, 0f, (t - 0.35f) / 0.65f));
            if (light != null) light.intensity = Mathf.Lerp(40f, 0f, t);
            yield return null;
        }
        Destroy(go);
    }

    IEnumerator Smoke(Color color, float density, float time)
    {
        Color c0 = RenderSettings.fogColor; float d0 = RenderSettings.fogDensity;
        for (float t = 0; t < 1f; t += Time.deltaTime / time)
        {
            RenderSettings.fogColor = Color.Lerp(c0, color, t);
            RenderSettings.fogDensity = Mathf.Lerp(d0, density, t);
            yield return null;
        }
        RenderSettings.fogColor = color; RenderSettings.fogDensity = density;
    }

    // ---- camera helpers

    void Shot(Vector3 p0, Vector3 l0, Vector3 p1, Vector3 l1, float duration)
    {
        if (camMove != null) StopCoroutine(camMove);
        camMove = StartCoroutine(CamMove(p0, l0, p1, l1, duration));
    }

    IEnumerator CamMove(Vector3 p0, Vector3 l0, Vector3 p1, Vector3 l1, float duration)
    {
        for (float t = 0; t < 1f; t += Time.deltaTime / duration)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            camPos = Vector3.Lerp(p0, p1, k); camLook = Vector3.Lerp(l0, l1, k);
            yield return null;
        }
        camPos = p1; camLook = l1;
    }

    void Track(Func<Vector3> pos, Func<Vector3> look, float duration)
    {
        if (camMove != null) StopCoroutine(camMove);
        camMove = StartCoroutine(CamTrack(pos, look, duration));
    }

    IEnumerator CamTrack(Func<Vector3> pos, Func<Vector3> look, float duration)
    {
        camPos = pos(); camLook = look();
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            camPos = Vector3.Lerp(camPos, pos(), Time.deltaTime * 3f);
            camLook = Vector3.Lerp(camLook, look(), Time.deltaTime * 4f);
            yield return null;
        }
    }

    /// <summary>Over-the-shoulder style close-up on an actor's face.</summary>
    void CloseUp(CutsceneActor a, float side)
    {
        Vector3 f = a.transform.forward, r = a.transform.right;
        Vector3 head = a.animator != null && a.animator.isHuman && a.animator.GetBoneTransform(HumanBodyBones.Head) != null
            ? a.animator.GetBoneTransform(HumanBodyBones.Head).position : a.Head;
        Vector3 p0 = head + f * 2.1f + r * side * 0.6f + Vector3.down * 0.1f;
        Vector3 p1 = head + f * 1.8f + r * side * 0.45f + Vector3.down * 0.05f;
        Shot(p0, head - Vector3.up * 0.1f, p1, head - Vector3.up * 0.05f, 5f);
    }

    // ---- text and timing helpers

    IEnumerator Narrate(string line, float duration) => ShowLine("<i>" + line + "</i>", duration);

    IEnumerator Say(string speaker, string text, float duration) =>
        ShowLine("<color=#F2C75A>" + speaker + "</color>\n" + text, duration);

    IEnumerator FadeTo(Image img, float alpha, float time)
    {
        Color c = img.color; float a0 = c.a;
        for (float t = 0; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, time))
        {
            c.a = Mathf.Lerp(a0, alpha, t); img.color = c;
            yield return null;
        }
        c.a = alpha; img.color = c;
    }

    static IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

    IEnumerator After(float delay, IEnumerator then)
    {
        yield return new WaitForSeconds(delay);
        yield return StartCoroutine(then);
    }

    // ================================================================ simple intro / ending

    IEnumerator PlayIntro()
    {
        for (int i = 0; i < lines.Length; i++)
        {
            int shot = cameraPath.Length > 0 ? Mathf.Min(i, cameraPath.Length - 2) : -1;
            StartCoroutine(Fly(shot, secondsPerShot));
            yield return ShowLine(lines[i], secondsPerShot);
        }
        Finish();
    }

    IEnumerator PlayEnding()
    {
        for (int i = 0; i < lines.Length; i++)
        {
            int shot = cameraPath.Length > 1 ? Mathf.Min(i, cameraPath.Length - 2) : -1;
            StartCoroutine(Fly(shot, secondsPerShot));
            yield return ShowLine(lines[i], secondsPerShot);
        }
        var rs = RunStats.Instance;
        summary.text = "THE CURSE IS BROKEN\n\n" +
            (rs != null ? "Time  " + RunStats.FormatTime(rs.playTime) + "\nEnemies defeated  " + rs.kills + "\nDeaths  " + rs.deaths + "\n" : "") +
            "Blessings  " + (BlessingSystem.Instance != null && BlessingSystem.Instance.active.Count > 0 ? BlessingSystem.Instance.ActiveSummary : "none");
        yield return new WaitForSeconds(6f);
        summary.text = "";
        creditsText.text = credits;
        var rt = creditsText.rectTransform;
        float y = -600;
        while (y < 2000)
        {
            y += 70f * Time.deltaTime;
            rt.anchoredPosition = new Vector2(0, y);
            yield return null;
        }
        Finish();
    }

    IEnumerator ShowLine(string line, float duration)
    {
        subtitle.text = line;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.6f) { subtitleGroup.alpha = t; yield return null; }
        subtitleGroup.alpha = 1f;
        yield return new WaitForSeconds(Mathf.Max(0.1f, duration - 1.2f));
        for (float t = 1; t > 0f; t -= Time.deltaTime / 0.6f) { subtitleGroup.alpha = t; yield return null; }
        subtitleGroup.alpha = 0f;
    }

    IEnumerator Fly(int shot, float duration)
    {
        if (cam == null || shot < 0 || cameraPath.Length < 2) yield break;
        Transform a = cameraPath[shot], b = cameraPath[shot + 1];
        for (float t = 0; t < 1f; t += Time.deltaTime / duration)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, k), Quaternion.Slerp(a.rotation, b.rotation, k));
            yield return null;
        }
    }

    void Finish()
    {
        Debug.Log("[Story] finished at " + Time.timeSinceLevelLoad.ToString("0.0") + "s");
        StopAllCoroutines();
        if (mode == Mode.Intro) GameFlow.Load(GameFlow.Prison);
        else
        {
            SaveSystem.DeleteSave();
            GameFlow.ToMainMenu();
        }
    }
}
