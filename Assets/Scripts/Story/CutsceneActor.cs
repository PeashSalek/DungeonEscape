using System.Collections;
using UnityEngine;

/// <summary>
/// A character in a cutscene: walks to points, turns, and plays named animator states
/// (Sit, Talk, Interact, GetUp, Death ...) from the Cutscene controller.
/// </summary>
public class CutsceneActor : MonoBehaviour
{
    public Animator animator;
    public float walkSpeed = 1.6f;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    public Vector3 Head => transform.position + Vector3.up * 1.6f;

    public void Play(string state, float fade = 0.25f)
    {
        if (animator != null) animator.CrossFadeInFixedTime(state, fade);
    }

    /// <summary>Jump straight to the end of a state (e.g. lying on the floor at the end of Death).</summary>
    public void Snap(string state, float normalizedTime = 1f)
    {
        if (animator != null) animator.Play(state, 0, normalizedTime);
    }

    public void Trigger(string name)
    {
        if (animator != null) animator.SetTrigger(name);
    }

    public void SetInt(string name, int v)
    {
        if (animator != null) animator.SetInteger(name, v);
    }

    public void Idle(float fade = 0.25f) => Play("Locomotion", fade);

    public void Face(Vector3 point)
    {
        Vector3 d = point - transform.position; d.y = 0;
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
    }

    public IEnumerator TurnTo(Vector3 point, float time = 0.5f)
    {
        Vector3 d = point - transform.position; d.y = 0;
        if (d.sqrMagnitude < 0.001f) yield break;
        Quaternion a = transform.rotation, b = Quaternion.LookRotation(d);
        for (float t = 0; t < 1f; t += Time.deltaTime / time)
        {
            transform.rotation = Quaternion.Slerp(a, b, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        transform.rotation = b;
    }

    public IEnumerator WalkTo(Vector3 target, float speed = -1f)
    {
        if (speed <= 0) speed = walkSpeed;
        target.y = transform.position.y;
        if (animator != null) animator.SetFloat("Speed", speed);
        while ((target - transform.position).sqrMagnitude > 0.01f)
        {
            Vector3 d = target - transform.position;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 8f);
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            yield return null;
        }
        if (animator != null) animator.SetFloat("Speed", 0f);
    }

    /// <summary>Slides to a point without turning (stumbling back).</summary>
    public IEnumerator StepTo(Vector3 target, float time)
    {
        target.y = transform.position.y;
        Vector3 a = transform.position;
        for (float t = 0; t < 1f; t += Time.deltaTime / time)
        {
            transform.position = Vector3.Lerp(a, target, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        transform.position = target;
    }

    /// <summary>Thrown by a blast: slides away from a point and falls to the floor.</summary>
    public IEnumerator Thrown(Vector3 from, float distance)
    {
        Vector3 d = transform.position - from; d.y = 0;
        if (d.sqrMagnitude < 0.01f) d = -transform.forward;
        d.Normalize();
        transform.rotation = Quaternion.LookRotation(-d);
        Play("Knockback", 0.05f);
        Vector3 a = transform.position, b = a + d * distance;
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.45f)
        {
            transform.position = Vector3.Lerp(a, b, 1f - (1f - t) * (1f - t));
            yield return null;
        }
        transform.position = b;
        Play("Death", 0.15f);
    }
}
