#if UNITY_EDITOR
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Diagnostic: samples every clip of each character's controller and reports which way the body
/// faces relative to the character root (dot = +1 forward, -1 backwards) and how low the body sits
/// at the end of the death clip. Run in batch mode: -executeMethod AnimDiag.Run
/// </summary>
public static class AnimDiag
{
    public static void Baseline()
    {
        AnimationImport.UseOriginalOrientation = true;
        AnimationImport.Setup();
        Debug.Log("[AnimDiag] === OLD SETTING (Original orientation) ===");
        Run();
        AnimationImport.UseOriginalOrientation = false;
        AnimationImport.Setup();
        Debug.Log("[AnimDiag] === NEW SETTING (Body orientation) ===");
        Run();
    }

    public static void SetupAndRun()
    {
        AnimationImport.Setup();
        Run();
    }

    [MenuItem("Dungeon Escape/Diagnostics/Animation Facing")]
    public static void Run()
    {
        var sb = new StringBuilder("[AnimDiag] REPORT");
        var player = GameAssets.BuildPlayer(Vector3.zero, Quaternion.identity);
        Report(sb, "Player", player);
        Object.DestroyImmediate(player);
        foreach (var name in new[] { "SkeletonWarrior", "SkeletonArcher", "DarkMage", "CursedBrute", "ChainedHorror", "ForgottenKing", "Overlord" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameAssets.PrefabDir + "/Enemies/" + name + ".prefab");
            if (prefab == null) { sb.Append("\n" + name + ": no prefab"); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Report(sb, name, go);
            Object.DestroyImmediate(go);
        }
        Debug.Log(sb.ToString());
    }

    static void Report(StringBuilder sb, string label, GameObject root)
    {
        var anim = root.GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null) { sb.Append("\n" + label + ": no animator"); return; }
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.Rebind();
        void Step(float seconds) { for (float t = 0; t < seconds; t += 1f / 30f) anim.Update(1f / 30f); }
        string Measure(string tag) => $"  {tag}: face={Facing(anim, root.transform):+0.00;-0.00} low={BodyLow(anim):0.00} hips={HipsY(anim):0.00} modelRotY={anim.transform.eulerAngles.y:0}";
        bool has(string p) => anim.parameters.Any(x => x.name == p);
        string line = $"\n{label}:";
        if (has("Speed")) anim.SetFloat("Speed", 0f);
        Step(1f); line += Measure("idle");
        if (has("Speed")) { anim.SetFloat("Speed", 2f); Step(1f); line += Measure("walk"); anim.SetFloat("Speed", 6f); Step(1f); line += Measure("run"); anim.SetFloat("Speed", 0f); Step(0.5f); }
        if (has("Die"))
        {
            anim.SetTrigger("Die"); Step(4f); line += Measure("dead");
            float boundsMin = float.MaxValue, meshMin = float.MaxValue;
            var m = new Mesh();
            foreach (var smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.updateWhenOffscreen = true;
                boundsMin = Mathf.Min(boundsMin, smr.bounds.min.y);
                smr.BakeMesh(m, false);
                var mat = smr.transform.localToWorldMatrix;
                foreach (var v in m.vertices) meshMin = Mathf.Min(meshMin, mat.MultiplyPoint3x4(v).y);
            }
            // Same correction CorpseSettle applies at runtime (floor at y=0 here).
            float gap = Mathf.Clamp(CorpseSettle.RealLowestPoint(anim.gameObject, m) - 0.01f, -0.5f, 1.5f);
            if (Mathf.Abs(gap) >= 0.03f) anim.transform.position += Vector3.down * gap;
            float after = CorpseSettle.RealLowestPoint(anim.gameObject, m);
            Object.DestroyImmediate(m);
            line += $"  corpse: boundsMin={boundsMin:0.00} realMeshMin={meshMin:0.00} afterSettle={after:0.00}";
        }
        sb.Append(line);
    }

    static float BodyLow(Animator anim)
    {
        if (!anim.isHuman) return float.NaN;
        float min = float.MaxValue;
        foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head,
                                  HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
        {
            var t = anim.GetBoneTransform(b);
            if (t != null) min = Mathf.Min(min, t.position.y);
        }
        return min;
    }

    static float Facing(Animator anim, Transform root)
    {
        if (!anim.isHuman) return float.NaN;
        var l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        if (l == null || r == null) return float.NaN;
        Vector3 f = Vector3.Cross(Vector3.up, l.position - r.position);
        f.y = 0; f.Normalize();
        return Vector3.Dot(f, root.forward);
    }

    static float HipsY(Animator anim)
    {
        var h = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        return h != null ? h.position.y : float.NaN;
    }

    static float MeshMinY(Animator anim)
    {
        float min = float.MaxValue;
        var m = new Mesh();
        foreach (var smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.BakeMesh(m, true);
            var tr = smr.transform;
            var mat = Matrix4x4.TRS(tr.position, tr.rotation, Vector3.one);
            foreach (var v in m.vertices) min = Mathf.Min(min, mat.MultiplyPoint3x4(v).y);
        }
        Object.DestroyImmediate(m);
        return min == float.MaxValue ? float.NaN : min;
    }

    static float LowestBone(Animator anim)
    {
        float min = float.MaxValue;
        foreach (var t in anim.GetComponentsInChildren<Transform>())
            if (t != anim.transform) min = Mathf.Min(min, t.position.y);
        return min;
    }
}
#endif
