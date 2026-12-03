#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Creates the shared materials (Poly Haven textures) and prefabs (player, enemies,
/// bosses, projectiles, shrine). Character models are picked from Assets/Characters/&lt;Type&gt;/
/// (the Sketchfab downloads) and fall back to the Quaternius mannequin until those exist.
/// </summary>
public static class GameAssets
{
    public const string MatDir = "Assets/Materials/Game";
    public const string PrefabDir = "Assets/Prefabs";
    const string PolyHaven = "Assets/ThirdParty/PolyHaven";

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    // ------------------------------------------------------------ materials

    public static Material Textured(string name, string texture, Vector2 tiling, Color tint, float smoothness = 0.2f)
    {
        string key = name;
        if (mats.TryGetValue(key, out var cached)) return cached;
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        var diff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PolyHaven}/{texture}/{texture}_diff.jpg");
        string norPath = $"{PolyHaven}/{texture}/{texture}_nor_gl.jpg";
        var imp = AssetImporter.GetAtPath(norPath) as TextureImporter;
        if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
        var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
        m.SetTexture("_BaseMap", diff);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetColor("_BaseColor", tint);
        if (nor != null) { m.SetTexture("_BumpMap", nor); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
        m.SetFloat("_Smoothness", smoothness);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", Color.black);
        EditorUtility.SetDirty(m);
        mats[key] = m;
        return m;
    }

    public static Material Solid(string name, Color color, Color? emission = null, float smoothness = 0.2f, float metallic = 0f)
    {
        if (mats.TryGetValue(name, out var cached)) return cached;
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", emission ?? Color.black);
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    public static void ClearCache() => mats.Clear();

    // ------------------------------------------------------------ characters

    /// <summary>Model asset for a character type: Sketchfab download if present, otherwise the mannequin.</summary>
    public static GameObject ModelFor(string type, out bool isPlaceholder)
    {
        string dir = "Assets/Characters/" + type;
        if (AssetDatabase.IsValidFolder(dir))
        {
            var guid = AssetDatabase.FindAssets("t:Model", new[] { dir }).FirstOrDefault();
            if (guid != null)
            {
                isPlaceholder = false;
                return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            }
        }
        isPlaceholder = true;
        if (type.EndsWith("_F"))
        {
            var f = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Quaternius/Mannequin_F.fbx");
            if (f != null && f.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) return f;
        }
        return Mannequin();
    }

    public static GameObject Mannequin()
    {
        foreach (var p in new[] { "Assets/ThirdParty/Quaternius/AnimationLibrary_Unity_Standard.fbx", "Assets/ThirdParty/Quaternius/Mannequin_F.fbx" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) return go;
        }
        return null;
    }

    /// <summary>Instantiates a character model under parent with the given controller, height and tint.</summary>
    public static GameObject AddModel(Transform parent, string type, string controller, float height, Color tint, string tintName)
        => AddModel(parent, type, controller, height, tint, tintName, out _);

    public static GameObject AddModel(Transform parent, string type, string controller, float height, Color tint, string tintName, out bool placeholder)
    {
        var asset = ModelFor(type, out placeholder);
        GameObject model;
        if (asset != null)
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.name = "Model";
            model.transform.SetParent(parent, false);
            // Normalise height so any downloaded model fits the gameplay capsule.
            var bounds = CalcBounds(model);
            if (bounds.size.y > 0.01f) model.transform.localScale *= height / bounds.size.y;
            bounds = CalcBounds(model);
            model.transform.position += Vector3.up * (parent.position.y - bounds.min.y);
            if (placeholder)
            {
                var mat = Solid("Char_" + tintName, tint, null, 0.35f);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
            }
            else
            {
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials) if (m != null) { m.EnableKeyword("_EMISSION"); }
            }
        }
        else
        {
            model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            model.name = "Model";
            model.transform.SetParent(parent, false);
            model.transform.localPosition = new Vector3(0, height / 2f, 0);
            model.transform.localScale = new Vector3(0.6f, height / 2f, 0.6f);
            Object.DestroyImmediate(model.GetComponent<Collider>());
            model.GetComponent<Renderer>().sharedMaterial = Solid("Char_" + tintName, tint);
        }
        var anim = model.GetComponent<Animator>() ?? model.GetComponentInChildren<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        if (!placeholder && asset != null && !CharacterImport.IsHumanoid(asset) && AnimatorFactory.Load(type + "_Generic") != null)
            controller = type + "_Generic";
        var ctrl = AnimatorFactory.Load(controller);
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var c in model.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
        foreach (var l in model.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);
        return model;
    }

    static Bounds CalcBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>Simple sword mesh attached to the right hand bone.</summary>
    public static Transform AttachSword(GameObject model, float length, Material blade, Material hilt)
    {
        var anim = model.GetComponentInChildren<Animator>();
        Transform hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand == null) return null; // non-humanoid rigs keep their own weapons
        var sword = new GameObject("Sword").transform;
        sword.SetParent(hand != null ? hand : model.transform, false);
        // Counter the model scale so the sword keeps real-world size.
        float s = 1f / Mathf.Max(0.0001f, sword.lossyScale.x);
        sword.localScale = Vector3.one * s;
        sword.localPosition = hand != null ? new Vector3(0, 0.08f, 0.02f) * s : new Vector3(0.4f, 1f, 0.3f);
        sword.localRotation = Quaternion.Euler(0, 0, 0);
        Part(sword, "Blade", new Vector3(0, length * 0.5f + 0.12f, 0), new Vector3(0.06f, length, 0.015f), blade);
        Part(sword, "Guard", new Vector3(0, 0.1f, 0), new Vector3(0.28f, 0.04f, 0.05f), hilt);
        Part(sword, "Grip", new Vector3(0, -0.02f, 0), new Vector3(0.035f, 0.2f, 0.035f), hilt);
        return sword;
    }

    static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    // ------------------------------------------------------------ prefabs

    public static Material Steel => Solid("Steel", new Color(0.62f, 0.62f, 0.64f), null, 0.5f, 0.45f);
    public static Material Gold => Solid("Gold", new Color(0.8f, 0.6f, 0.2f), null, 0.6f, 1f);
    public static Material DarkIron => Solid("DarkIron", new Color(0.18f, 0.18f, 0.2f), null, 0.4f, 0.8f);

    public static GameObject BuildPlayer(Vector3 pos, Quaternion rot)
    {
        var root = new GameObject("Player");
        root.transform.SetPositionAndRotation(pos, rot);
        var cc = root.AddComponent<CharacterController>();
        cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.8f; cc.radius = 0.35f;
        root.AddComponent<Health>().maxHealth = 100f;
        root.AddComponent<PlayerStats>();
        root.AddComponent<PlayerMovement>();
        var combat = root.AddComponent<PlayerCombat>();
        root.AddComponent<PlayerInteractor>();
        root.AddComponent<PowerUps>();

        // Prefer the textured import in Assets/Characters/Knight; the old Models/Player copy has no materials.
        var knightAsset = AssetDatabase.IsValidFolder("Assets/Characters/Knight") ? null
            : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Player/Knight.fbx");
        GameObject model;
        if (knightAsset != null)
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(knightAsset);
            model.name = "Knight";
            model.transform.SetParent(root.transform, false);
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.runtimeAnimatorController = AnimatorFactory.Load("Player");
        }
        else
        {
            model = AddModel(root.transform, "Knight", "Player", 1.8f, Color.gray, "Knight");
            model.name = "Knight";
            var knightAnim = model.GetComponentInChildren<Animator>();
            if (knightAnim != null) knightAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        var playerSword = AttachSword(model, 0.9f, Steel, Gold);
        combat.weaponVisual = playerSword != null ? playerSword.gameObject : null;
        combat.armedController = AnimatorFactory.Load("Player");
        combat.unarmedController = AnimatorFactory.Load("PlayerUnarmed");
        // Soft light that follows the knight so he stays readable in dark rooms.
        var lamp = new GameObject("PlayerLight").AddComponent<Light>();
        lamp.transform.SetParent(root.transform, false);
        lamp.transform.localPosition = new Vector3(0, 2.6f, -0.8f);
        lamp.color = new Color(1f, 0.85f, 0.7f); lamp.range = 8f; lamp.intensity = 1.6f; lamp.shadows = LightShadows.None;
        var a = model.GetComponentInChildren<Animator>();
        root.GetComponent<PlayerMovement>().animator = a;
        combat.animator = a;
        return root;
    }

    public class EnemySpec
    {
        public string name, type, controller, growl = "skeleton_growl", death = "skeleton_die";
        public EnemyAI.AttackStyle style;
        public float hp = 60, height = 1.8f, radius = 0.4f;
        public Color tint;
        public Projectile projectile;
        public bool sword = true;
        public string prefabName;          // defaults to type (several prefabs can share one model)
        public System.Action<EnemyAI> tune;
    }

    public static GameObject EnemyPrefab(EnemySpec s)
    {
        Directory.CreateDirectory(PrefabDir + "/Enemies");
        var root = new GameObject(s.name);
        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, s.height / 2f, 0); col.height = s.height; col.radius = s.radius;
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = s.radius; agent.height = s.height; agent.angularSpeed = 540f; agent.acceleration = 14f;
        agent.stoppingDistance = s.style == EnemyAI.AttackStyle.Melee ? 1.3f : 0.5f;
        root.AddComponent<Health>().maxHealth = s.hp;
        var model = AddModel(root.transform, s.type, s.controller, s.height, s.tint, s.type, out bool placeholder);
        if (s.sword && (placeholder || s.type == "SkeletonWarrior")) AttachSword(model, s.height > 2.2f ? 1.4f : 0.85f, s.height > 2.2f ? DarkIron : Steel, DarkIron);
        var ai = root.AddComponent<EnemyAI>();
        ai.displayName = s.name;
        ai.style = s.style;
        ai.projectilePrefab = s.projectile;
        ai.animator = model.GetComponentInChildren<Animator>();
        ai.flashRenderers = model.GetComponentsInChildren<Renderer>();
        ai.growlSound = s.growl;
        ai.deathSound = s.death;
        s.tune?.Invoke(ai);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Enemies/{s.prefabName ?? s.type}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    public static GameObject BossPrefab(string name, string title, string type, string controller, float hp, float height, Color tint,
        Projectile orb, GameObject[] summons, float speed, string modelType = null, Color? recolor = null, Color? glow = null,
        System.Action<GameObject, BossAI> tune = null)
    {
        Directory.CreateDirectory(PrefabDir + "/Enemies");
        var root = new GameObject(name);
        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0, height / 2f, 0); col.height = height; col.radius = 0.7f;
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.7f; agent.height = height; agent.angularSpeed = 300f; agent.acceleration = 10f; agent.stoppingDistance = 2f;
        root.AddComponent<Health>().maxHealth = hp;
        var model = AddModel(root.transform, modelType ?? type, controller, height, tint, type, out bool placeholder);
        if (!placeholder && recolor.HasValue) Recolor(model, type, recolor.Value, glow ?? Color.black);
        if (placeholder || modelType != null) AttachSword(model, 1.6f, Gold, DarkIron);
        var boss = root.AddComponent<BossAI>();
        boss.bossTitle = title;
        boss.orbPrefab = orb;
        boss.summonOnPhase2 = summons ?? new GameObject[0];
        boss.moveSpeed = speed;
        boss.animator = model.GetComponentInChildren<Animator>();
        boss.flashRenderers = model.GetComponentsInChildren<Renderer>();
        tune?.Invoke(model, boss);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Enemies/{type}.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>Gives a reused model its own tinted, glowing copies of its materials so it looks distinct.</summary>
    static void Recolor(GameObject model, string prefix, Color tint, Color glow)
    {
        string dir = MatDir + "/" + prefix;
        Directory.CreateDirectory(dir);
        var copies = new Dictionary<Material, Material>();
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var arr = r.sharedMaterials;
            for (int i = 0; i < arr.Length; i++)
            {
                var src = arr[i];
                if (src == null) continue;
                if (!copies.TryGetValue(src, out var copy))
                {
                    string path = dir + "/" + prefix + "_" + src.name.Replace("/", "_") + ".mat";
                    AssetDatabase.DeleteAsset(path);
                    copy = new Material(src);
                    if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", src.GetColor("_BaseColor") * tint);
                    copy.EnableKeyword("_EMISSION");
                    if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", glow);
                    AssetDatabase.CreateAsset(copy, path);
                    copies[src] = copy;
                }
                arr[i] = copy;
            }
            r.sharedMaterials = arr;
        }
    }

    /// <summary>
    /// The Dawn Fox companion, built from simple shapes until an animated model is imported
    /// (Assets/Prefabs/Fox.prefab). Body parts are kept separate so the script can bob and wag them.
    /// </summary>
    public static GameObject BuildFox()
    {
        var fur = Solid("FoxFur", new Color(0.86f, 0.42f, 0.12f), null, 0.25f);
        var white = Solid("FoxWhite", new Color(0.95f, 0.92f, 0.86f), null, 0.25f);
        var dark = Solid("FoxDark", new Color(0.12f, 0.08f, 0.06f), null, 0.2f);
        var root = new GameObject("Dawn Fox");
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.3f; agent.height = 0.7f; agent.speed = 5f; agent.angularSpeed = 720f; agent.acceleration = 20f;
        agent.stoppingDistance = 0.6f; agent.avoidancePriority = 99; agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        var body = new GameObject("Body").transform; body.SetParent(root.transform, false); body.localPosition = new Vector3(0, 0.42f, 0);
        var torso = Child(body, PrimitiveType.Capsule, "Torso", Vector3.zero, new Vector3(0.32f, 0.38f, 0.32f), fur, false);
        torso.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Child(body, PrimitiveType.Sphere, "Chest", new Vector3(0, -0.05f, 0.24f), new Vector3(0.26f, 0.26f, 0.26f), white, false);
        var head = Child(body, PrimitiveType.Sphere, "Head", new Vector3(0, 0.16f, 0.42f), new Vector3(0.26f, 0.24f, 0.26f), fur, false);
        Child(head.transform, PrimitiveType.Cube, "Snout", new Vector3(0, -0.15f, 0.55f), new Vector3(0.45f, 0.4f, 0.7f), white, false);
        Child(head.transform, PrimitiveType.Sphere, "Nose", new Vector3(0, -0.12f, 0.92f), new Vector3(0.16f, 0.16f, 0.16f), dark, false);
        foreach (float side in new[] { -1f, 1f })
        {
            var ear = Child(head.transform, PrimitiveType.Cube, "Ear", new Vector3(0.28f * side, 0.55f, -0.05f), new Vector3(0.22f, 0.5f, 0.1f), dark, false);
            ear.transform.localRotation = Quaternion.Euler(0, 0, -18f * side);
            Child(head.transform, PrimitiveType.Sphere, "Eye", new Vector3(0.22f * side, 0.12f, 0.42f), new Vector3(0.11f, 0.11f, 0.11f), dark, false);
        }
        foreach (var (x, z) in new[] { (-0.1f, 0.2f), (0.1f, 0.2f), (-0.1f, -0.2f), (0.1f, -0.2f) })
            Child(root.transform, PrimitiveType.Cylinder, "Leg", new Vector3(x, 0.15f, z), new Vector3(0.07f, 0.15f, 0.07f), dark, false);
        var tail = new GameObject("Tail").transform; tail.SetParent(body, false); tail.localPosition = new Vector3(0, 0.05f, -0.3f);
        var t1 = Child(tail, PrimitiveType.Capsule, "TailFur", new Vector3(0, 0, -0.22f), new Vector3(0.18f, 0.24f, 0.18f), fur, false);
        t1.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Child(tail, PrimitiveType.Sphere, "TailTip", new Vector3(0, 0, -0.45f), new Vector3(0.16f, 0.16f, 0.16f), white, false);
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(root.transform, false); glow.transform.localPosition = new Vector3(0, 0.8f, 0);
        glow.type = LightType.Point; glow.range = 7f; glow.color = new Color(1f, 0.72f, 0.3f); glow.shadows = LightShadows.None;
        // Solid body: the player and other characters bump into the fox instead of walking through it.
        var foxCol = root.AddComponent<BoxCollider>();
        foxCol.center = new Vector3(0, 0.38f, 0.05f); foxCol.size = new Vector3(0.45f, 0.75f, 1.1f);
        var fox = root.AddComponent<FoxCompanion>();
        fox.body = body; fox.tail = tail; fox.glowLight = glow;
        fox.glowRenderers = root.GetComponentsInChildren<Renderer>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Fox.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    public static Projectile ProjectilePrefab(string name, Vector3 scale, Material mat, float speed, float homing, PrimitiveType shape, Color? light)
    {
        Directory.CreateDirectory(PrefabDir);
        var go = new GameObject(name);
        var vis = GameObject.CreatePrimitive(shape);
        vis.transform.SetParent(go.transform, false);
        vis.transform.localScale = scale;
        vis.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(vis.GetComponent<Collider>());
        if (light.HasValue)
        {
            var l = go.AddComponent<Light>();
            l.color = light.Value; l.range = 4f; l.intensity = 2.5f;
        }
        var p = go.AddComponent<Projectile>();
        p.speed = speed; p.homingStrength = homing;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Projectile>();
    }

    /// <summary>Builds every character prefab. Run again after adding Sketchfab models.</summary>
    [MenuItem("Dungeon Escape/Build Character Prefabs")]
    public static void BuildAllPrefabs()
    {
        ClearCache();
        var arrow = ProjectilePrefab("Arrow", new Vector3(0.04f, 0.04f, 0.8f), Solid("ArrowWood", new Color(0.45f, 0.33f, 0.2f)), 20f, 0f, PrimitiveType.Cube, null);
        var orb = ProjectilePrefab("MageOrb", Vector3.one * 0.35f, Solid("OrbPurple", new Color(0.5f, 0.15f, 0.9f), new Color(0.7f, 0.25f, 1f) * 4f), 7f, 70f, PrimitiveType.Sphere, new Color(0.6f, 0.3f, 1f));
        var kingOrb = ProjectilePrefab("CurseOrb", Vector3.one * 0.5f, Solid("OrbCurse", new Color(0.8f, 0.1f, 0.3f), new Color(1f, 0.1f, 0.3f) * 4f), 9f, 40f, PrimitiveType.Sphere, new Color(1f, 0.2f, 0.3f));

        var bone = new Color(0.82f, 0.78f, 0.66f);
        EnemyPrefab(new EnemySpec { name = "Skeleton Warrior", type = "SkeletonWarrior", controller = "SkeletonWarrior", style = EnemyAI.AttackStyle.Melee, hp = 60, tint = bone,
            tune = ai => { ai.attackDamage = 11; ai.attackWindup = 0.6f; ai.attackCooldown = 1.4f; } });
        EnemyPrefab(new EnemySpec { name = "Skeleton Archer", type = "SkeletonArcher", controller = "SkeletonArcher", style = EnemyAI.AttackStyle.Ranged, hp = 40, tint = new Color(0.7f, 0.68f, 0.55f), projectile = arrow, sword = false,
            tune = ai => { ai.attackRange = 13; ai.preferredDistance = 9; ai.attackDamage = 9; ai.attackWindup = 0.85f; ai.attackCooldown = 2.2f; } });
        EnemyPrefab(new EnemySpec { name = "Dark Mage", type = "DarkMage", controller = "DarkMage", style = EnemyAI.AttackStyle.Caster, hp = 45, tint = new Color(0.22f, 0.1f, 0.3f), projectile = orb, sword = false, growl = "mage_cast", death = "skeleton_die",
            tune = ai => { ai.attackRange = 14; ai.preferredDistance = 10; ai.attackDamage = 12; ai.attackWindup = 1f; ai.attackCooldown = 2.6f; ai.chaseSpeed = 3f; ai.coinDrop = new Vector2Int(6, 12); } });
        EnemyPrefab(new EnemySpec { name = "Cursed Brute", type = "CursedBrute", controller = "CursedBrute", style = EnemyAI.AttackStyle.Melee, hp = 170, height = 2.4f, radius = 0.6f, tint = new Color(0.35f, 0.38f, 0.25f), sword = false, growl = "brute_growl", death = "brute_die",
            tune = ai => { ai.attackDamage = 22; ai.attackWindup = 0.95f; ai.heavyAttack = true; ai.chaseSpeed = 2.8f; ai.poiseHits = 5; ai.attackRadius = 1.6f; ai.attackRange = 2.5f; ai.coinDrop = new Vector2Int(15, 25); ai.potionDropChance = 0.3f; } });
        var horror = EnemyPrefab(new EnemySpec { name = "The Chained Horror", type = "ChainedHorror", controller = "ChainedHorror", style = EnemyAI.AttackStyle.Melee, hp = 180, height = 2.6f, radius = 0.6f, tint = new Color(0.4f, 0.18f, 0.18f), sword = false, growl = "horror_growl", death = "horror_die",
            tune = ai => { ai.attackDamage = 24; ai.attackWindup = 0.8f; ai.heavyAttack = true; ai.chaseSpeed = 3.4f; ai.poiseHits = 6; ai.attackRadius = 1.7f; ai.attackRange = 2.6f; ai.sightRange = 40; ai.hearingRange = 40; } });
        var warrior = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Enemies/SkeletonWarrior.prefab");

        BossPrefab("The Forgotten King", "Malgrath, the Forgotten King", "ForgottenKing", "ForgottenKing", 600, 2.9f, new Color(0.45f, 0.38f, 0.3f), kingOrb,
            new[] { horror, warrior }, 3.2f);
        BossPrefab("The Overlord", "The Overlord, Champion of the Trial", "Overlord", "Overlord", 500, 2.7f, new Color(0.15f, 0.13f, 0.13f), kingOrb,
            new[] { warrior, warrior }, 3.5f, "DarkMage", new Color(0.75f, 0.35f, 0.32f), new Color(0.35f, 0.02f, 0.02f));

        // Level 1: unarmed skeletons Kael fights with his fists before he finds his sword.
        EnemyPrefab(new EnemySpec { name = "Unarmed Skeleton", type = "SkeletonWarrior", controller = "SkeletonBrawler", prefabName = "SkeletonBrawler",
            style = EnemyAI.AttackStyle.Melee, hp = 32, tint = bone, sword = false,
            tune = ai => { ai.attackDamage = 6; ai.attackWindup = 0.7f; ai.attackCooldown = 1.7f; ai.attackRange = 1.5f; ai.chaseSpeed = 3f; ai.coinDrop = new Vector2Int(1, 4); ai.poiseHits = 1; } });

        // Level 1 boss: Warden Gorrik, the jailer (easy boss). A cursed brute in iron with a mace.
        BossPrefab("Warden Gorrik", "Warden Gorrik, the Jailer", "Gorrik", "Overlord", 380, 2.5f, new Color(0.3f, 0.3f, 0.32f), null,
            new[] { warrior, warrior }, 3.0f, "CursedBrute", new Color(0.62f, 0.64f, 0.72f), new Color(0.02f, 0.03f, 0.08f),
            (model, boss) =>
            {
                boss.comboDamage = 9f; boss.slamDamage = 18f; boss.chargeDamage = 14f; boss.pauseBetweenAttacks = 1.5f;
                boss.roarSound = "brute_growl";
                var sword = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Sword");
                if (sword != null)
                {
                    // Turn the attached blade into a mace: iron haft with a heavy spiked head.
                    foreach (Transform part in sword) if (part.name == "Blade") { part.localScale = new Vector3(0.07f, 1.2f, 0.07f); part.localPosition = new Vector3(0, 0.7f, 0); }
                    var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    head.name = "MaceHead"; Object.DestroyImmediate(head.GetComponent<Collider>());
                    head.transform.SetParent(sword, false);
                    head.transform.localPosition = new Vector3(0, 1.35f, 0); head.transform.localScale = Vector3.one * 0.32f;
                    head.GetComponent<Renderer>().sharedMaterial = DarkIron;
                    for (int i = 0; i < 6; i++)
                    {
                        var spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(spike.GetComponent<Collider>());
                        spike.transform.SetParent(head.transform, false);
                        spike.transform.localRotation = Quaternion.Euler(i * 60f, i * 37f, 45f);
                        spike.transform.localScale = new Vector3(0.25f, 1.5f, 0.25f);
                        spike.GetComponent<Renderer>().sharedMaterial = Steel;
                    }
                }
            });

        BuildFox();

        // Additive particle material for hit sparks (loaded at runtime from Resources).
        System.IO.Directory.CreateDirectory("Assets/Resources/FX");
        var spark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/FX/SparkMat.mat");
        if (spark == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh != null)
            {
                spark = new Material(sh);
                spark.SetFloat("_Surface", 1f);
                spark.SetFloat("_Blend", 2f);
                spark.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                spark.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                spark.SetFloat("_ZWrite", 0f);
                spark.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                spark.renderQueue = 3000;
                spark.SetColor("_BaseColor", Color.white);
                AssetDatabase.CreateAsset(spark, "Assets/Resources/FX/SparkMat.mat");
            }
        }

        // Shrine prefab for the Trial
        var shrine = BuildShrine(Vector3.zero, Quaternion.identity);
        PrefabUtility.SaveAsPrefabAsset(shrine, PrefabDir + "/CurseShrine.prefab");
        Object.DestroyImmediate(shrine);
        AssetDatabase.SaveAssets();
        Debug.Log("[GameAssets] Prefabs built");
    }

    public static GameObject BuildShrine(Vector3 pos, Quaternion rot)
    {
        var root = new GameObject("CurseShrine");
        root.transform.SetPositionAndRotation(pos, rot);
        var stone = Textured("ShrineStone", "castle_wall_slates", new Vector2(1, 1), new Color(0.5f, 0.5f, 0.55f));
        Child(root.transform, PrimitiveType.Cube, "Altar", new Vector3(0, 0.5f, 0), new Vector3(1.8f, 1f, 1f), stone, true);
        Child(root.transform, PrimitiveType.Cube, "Obelisk", new Vector3(0, 2f, 0.25f), new Vector3(0.6f, 2.2f, 0.4f),
            Solid("Obsidian", new Color(0.06f, 0.03f, 0.08f), new Color(0.55f, 0.1f, 0.9f) * 1.2f, 0.8f), true);
        var l = new GameObject("CurseLight").AddComponent<Light>();
        l.transform.SetParent(root.transform, false);
        l.transform.localPosition = new Vector3(0, 2.4f, -0.8f);
        l.color = new Color(0.6f, 0.2f, 1f); l.range = 8f; l.intensity = 3f;
        l.gameObject.AddComponent<TorchFlicker>().amount = 0.15f;
        root.AddComponent<CurseShrine>().shrineLight = l;
        return root;
    }

    public static GameObject Child(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }
}
#endif
