#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds every scene of the game from the text maps in LevelMaps.
/// Menu: Dungeon Escape > Build All Scenes (also runnable in batch mode).
/// </summary>
public static class DungeonBuilder
{
    public const float Cell = 4f;
    const string SceneDir = "Assets/Scenes";

    public class Theme
    {
        public string wallTex = "castle_brick_07", floorTex = "cobblestone_floor_08";
        public Color wallTint = new Color(0.75f, 0.72f, 0.7f), floorTint = new Color(0.7f, 0.68f, 0.66f);
        public Color ambient = new Color(0.3f, 0.28f, 0.32f), fog = new Color(0.03f, 0.03f, 0.05f);
        public float fogDensity = 0.022f, wallHeight = 5f;
        public Color torchColor = new Color(1f, 0.58f, 0.25f);
        public bool ceiling = true;
    }

    public class Level
    {
        public string scene, title, subtitle, keyId = "key", keyName = "Rusty Key";
        public string[] map;
        public Theme theme = new Theme();
        public bool player = true, systems = true;
        public bool startUnarmed;
    }

    // Collected while building a level
    static Transform root, geo, entities;
    static Level current;
    static readonly List<Door> gates = new List<Door>();
    static readonly List<Transform> spawnPoints = new List<Transform>();
    static Transform shrinePoint;
    static Vector3 playerStart;
    static Quaternion playerRot;
    static GameObject playerObj;
    static Door arenaGate;
    static Transform bossPoint;
    static int torchCounter;
    static readonly List<Door> ambushGates = new List<Door>();
    static Vector3? foxStart;
    static (int r, int c)? brannCell;
    static bool profileRebuilt;

    [MenuItem("Dungeon Escape/Build All Scenes")]
    public static void BuildAll()
    {
        AnimatorFactory.BuildAll();
        CharacterImport.ImportAll();
        GameAssets.BuildAllPrefabs();
        PreserveOldPrototype();

        BuildMenu();
        BuildIntro();
        BuildPrison();
        BuildInterlude();
        BuildCrypt();
        BuildKingsChamber();
        BuildTrial();
        BuildEnding();

        EditorBuildSettings.scenes = new[]
        {
            GameFlow.MainMenu, GameFlow.Intro, GameFlow.Prison, GameFlow.Interlude, GameFlow.Crypt,
            GameFlow.KingsChamber, GameFlow.Trial, GameFlow.Ending,
        }.Select(n => new EditorBuildSettingsScene($"{SceneDir}/{n}.unity", true)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("[DungeonBuilder] All scenes built");
    }

    static void PreserveOldPrototype()
    {
        string old = SceneDir + "/Level01_Prison.unity";
        string dest = SceneDir + "/Prototype/Level01_Prison_Prototype.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(dest) == null && AssetDatabase.LoadAssetAtPath<SceneAsset>(old) != null)
        {
            if (!AssetDatabase.IsValidFolder(SceneDir + "/Prototype")) AssetDatabase.CreateFolder(SceneDir, "Prototype");
            AssetDatabase.MoveAsset(old, dest);
        }
    }

    // ================================================================ levels

    public static void BuildPrison()
    {
        var l = new Level { scene = GameFlow.Prison, title = "THE PRISON", subtitle = "No sword. No armour. Find a way out.", map = LevelMaps.Prison,
            keyId = "prison_key", keyName = "Jailer's Key", startUnarmed = true };
        Begin(l);
        string e = GameAssets.PrefabDir + "/Enemies/";
        var warrior = AssetDatabase.LoadAssetAtPath<GameObject>(e + "SkeletonWarrior.prefab");
        var brawler = AssetDatabase.LoadAssetAtPath<GameObject>(e + "SkeletonBrawler.prefab");
        PlaceFox();

        // Small ambush: the rat nest (skeletons climb out of the holes in the walls).
        Ambush("Ambush - Rat Nest", 9, 9, 12, 12, new[] { (8, 9), (8, 12), (11, 7) }, "They crawl out of the walls!",
            new[] { new[] { warrior, brawler, warrior } }, null);
        // Big ambush: the guard room. Gates slam shut until both waves are beaten.
        Ambush("Ambush - Guard Room", 15, 8, 17, 13, new[] { (14, 5), (18, 5), (14, 16), (18, 16) }, "The gates slam shut - it's a trap!",
            new[] { new[] { warrior, warrior, warrior }, new[] { warrior, warrior, brawler, warrior } }, ambushGates.ToArray());
        // Medium ambush: the Warden's hall - his last guards charge from the alcoves.
        Ambush("Ambush - Warden's Hall", 27, 24, 28, 27, new[] { (26, 26), (26, 28), (26, 30) }, "The Warden's guards charge!",
            new[] { new[] { warrior, warrior, warrior } }, null);

        // Boss: Warden Gorrik in the execution yard.
        BossRoom("Gorrik.prefab", Quaternion.Euler(0, -90, 0), 27, 32, completeLevel: false,
            intro: new[]
            {
                "Warden Gorrik: Another one out of his cell? Three hundred years, and you lot still think you can leave.",
                "Kael: Where are the other knights? Where are my friends?",
                "Warden Gorrik: Deeper. With the Priestess. You'll join them soon enough - as bones.",
                "Kael: Then I'll go through you to find them.",
                "Warden Gorrik: Ha! Guards! Back to your cells, all of you... after we break this one!",
            },
            outro: new[]
            {
                "Warden Gorrik: The doors... I locked every door that night, as the King commanded...",
                "Warden Gorrik: My boy was inside. Are the doors... finally open?",
                "Kael: They are. Rest now, Warden.",
            },
            reward: GearRack.Reward.IronKnightArmour, rewardText: "Open the Warden's chest");

        // Tutorial hints (row, column, size in cells, text).
        Hint(2, 2, 1, "You wake in a cell - no sword, no armour. Move with {Move}, look with the mouse, {Sprint} to sprint, {Jump} to jump.");
        Hint(2, 3, 1, "A fox in the next cage watches you... it follows you out. When it glows, danger is coming.");
        Hint(2, 7, 1, "Spikes! Jump over them with {Jump}, or roll through with {Dodge} - you can't be hurt mid-roll.");
        Hint(2, 17, 1, "Fight with your fists: {LightAttack} for a jab-cross-hook combo, {HeavyAttack} for a heavy punch that knocks enemies back.");
        Hint(2, 30, 1, "The guards threw your gear somewhere near here... try the side door.");
        Hint(2, 34, 1, "Light the brazier with {Interact} to save. If you die, you wake up at the last brazier you lit.");
        Hint(10, 33, 1, "The spikes rise in a rhythm. Watch, then time your run - or jump.");
        Hint(16, 4, 1, "Two ways onward: swinging blades to the west, poisoned drains to the east. Both lead to the old well.");
        Hint(24, 13, 1, "Drink a potion with {UsePotion}. {LockOn} locks on to an enemy.");
        Hint(12, 9, 1, "Locked chests need lockpicks: press {Interact} when the pick is in the gold zone.");
        Hint(1, 35, 1, "Pray at the curse shrine with {Interact}: every blessing has a price.");
        BuildBrannCell();
        Finish();
    }

    public static void BuildCrypt()
    {
        var l = new Level
        {
            scene = GameFlow.Crypt, title = "THE CRYPT", subtitle = "Beware the poisoned water", map = LevelMaps.Crypt, keyId = "crypt_key", keyName = "Bone Key",
            theme = new Theme { wallTex = "castle_wall_slates", floorTex = "brick_floor_02", wallTint = new Color(0.6f, 0.65f, 0.7f), floorTint = new Color(0.6f, 0.62f, 0.66f),
                ambient = new Color(0.34f, 0.40f, 0.42f), fog = new Color(0.03f, 0.06f, 0.06f), fogDensity = 0.02f, torchColor = new Color(0.55f, 0.95f, 0.75f) },
        };
        Begin(l);
        Finish();
    }

    public static void BuildKingsChamber()
    {
        var l = new Level
        {
            scene = GameFlow.KingsChamber, title = "THE KING'S CHAMBER", subtitle = "The throne awaits", map = LevelMaps.KingsChamber,
            theme = new Theme { wallTex = "castle_brick_broken_06", floorTex = "marble_01", wallTint = new Color(0.55f, 0.5f, 0.55f), floorTint = new Color(0.4f, 0.38f, 0.42f),
                ambient = new Color(0.3f, 0.22f, 0.33f), fog = new Color(0.06f, 0.02f, 0.06f), fogDensity = 0.018f, wallHeight = 8f, torchColor = new Color(0.9f, 0.35f, 1f) },
        };
        Begin(l);

        // Boss arena: trigger just past the gate, the King in the middle.
        var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameAssets.PrefabDir + "/Enemies/ForgottenKing.prefab");
        var boss = Place(bossPrefab, bossPoint.position, Quaternion.Euler(0, -90, 0));
        var bossAI = boss.GetComponent<BossAI>();
        bossAI.summonPoints = spawnPoints.ToArray();
        BuildThrone(bossPoint.position + new Vector3(7, 0, 0));
        var arena = new GameObject("BossArena").AddComponent<BoxCollider>();
        arena.transform.SetParent(entities);
        arena.transform.position = arenaGate.transform.position + new Vector3(Cell * 1.5f, 2, 0);
        arena.size = new Vector3(Cell, 4, Cell * 2);
        var ba = arena.gameObject.AddComponent<BossArena>();
        ba.boss = bossAI;
        ba.sealDoors = new[] { arenaGate };
        ba.completeLevelOnVictory = true;
        ba.victoryDelay = 6f;
        Finish();
    }

    public static void BuildTrial()
    {
        var l = new Level
        {
            scene = GameFlow.Trial, title = "TRIAL OF THE KING", subtitle = "Survive as long as you can", map = LevelMaps.Trial,
            theme = new Theme { wallTex = "castle_brick_02_white", floorTex = "cobblestone_large_01", wallTint = new Color(0.55f, 0.5f, 0.5f), floorTint = new Color(0.6f, 0.55f, 0.5f),
                ambient = new Color(0.34f, 0.27f, 0.27f), fog = new Color(0.05f, 0.02f, 0.02f), fogDensity = 0.012f, wallHeight = 7f, torchColor = new Color(1f, 0.4f, 0.2f), ceiling = false },
        };
        l.theme.wallTex = "castle_brick_07";
        Begin(l);
        var tm = new GameObject("TrialManager").AddComponent<TrialManager>();
        tm.transform.SetParent(root);
        string e = GameAssets.PrefabDir + "/Enemies/";
        tm.enemyPrefabs = new[] { "SkeletonWarrior", "SkeletonArcher", "DarkMage", "CursedBrute" }
            .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(e + n + ".prefab")).ToArray();
        tm.overlordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(e + "Overlord.prefab");
        tm.spawnPoints = spawnPoints.ToArray();
        tm.shrinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameAssets.PrefabDir + "/CurseShrine.prefab").GetComponent<CurseShrine>();
        tm.shrinePoint = shrinePoint;
        Finish();
    }

    public static void BuildMenu()
    {
        var l = new Level { scene = GameFlow.MainMenu, map = LevelMaps.MenuRoom, player = false, systems = false,
            theme = new Theme { ambient = new Color(0.18f, 0.16f, 0.17f), fogDensity = 0.02f } };
        Begin(l);
        // Knight standing by the brazier, camera framing him on the right side of the screen.
        var knight = GameAssets.BuildPlayer(playerStart, Quaternion.Euler(0, 200, 0));
        StripGameplay(knight);
        knight.transform.SetParent(entities);
        var cam = MakeCamera(false);
        cam.transform.position = playerStart + new Vector3(-2.2f, 1.7f, -4.2f);
        cam.transform.LookAt(playerStart + new Vector3(-1.4f, 1.2f, 0));
        cam.gameObject.AddComponent<MenuCameraDrift>();
        new GameObject("MainMenu").AddComponent<MainMenu>().transform.SetParent(root);
        Finish(false);
    }

    public static void BuildInterlude()
    {
        var l = new Level { scene = GameFlow.Interlude, map = LevelMaps.MenuRoom, player = false, systems = false,
            theme = new Theme { wallTex = "castle_wall_slates", ambient = new Color(0.06f, 0.1f, 0.14f), torchColor = new Color(0.4f, 0.8f, 1f) } };
        Begin(l);
        var merchant = new GameObject("Ghost Merchant");
        merchant.transform.SetParent(entities);
        merchant.transform.position = playerStart + new Vector3(0, 0, 2);
        merchant.transform.rotation = Quaternion.Euler(0, 180, 0);
        GameAssets.AddModel(merchant.transform, "Merchant", "Merchant", 1.85f, new Color(0.3f, 0.7f, 0.9f), "GhostMerchant");
        foreach (var r in merchant.GetComponentsInChildren<Renderer>())
            r.sharedMaterial = GameAssets.Solid("GhostGlow", new Color(0.2f, 0.45f, 0.6f), new Color(0.2f, 0.6f, 0.9f) * 1.3f, 0.9f);
        var glow = new GameObject("GhostLight").AddComponent<Light>();
        glow.transform.SetParent(merchant.transform, false);
        glow.transform.localPosition = new Vector3(0, 1.5f, 1f);
        glow.color = new Color(0.4f, 0.8f, 1f); glow.range = 6; glow.intensity = 2.5f;
        var cam = MakeCamera(false);
        cam.transform.position = merchant.transform.position + new Vector3(1.2f, 1.6f, -4.5f);
        cam.transform.LookAt(merchant.transform.position + new Vector3(1.6f, 1.2f, 0));
        new GameObject("Interlude").AddComponent<InterludeScreen>().transform.SetParent(root);
        Finish(false);
    }

    public static void BuildIntro()
    {
        var l = new Level { scene = GameFlow.Intro, map = LevelMaps.IntroGate, player = false, systems = false,
            theme = new Theme { wallHeight = 8f, ceiling = false, ambient = new Color(0.24f, 0.26f, 0.36f), fog = new Color(0.09f, 0.11f, 0.17f), fogDensity = 0.0065f } };
        Begin(l);
        string e = GameAssets.PrefabDir + "/Enemies/";
        Vector3 G = CellPos(4, 8), N = Vector3.forward, E = Vector3.right;
        var gate = entities.GetComponentsInChildren<Door>().OrderBy(d => (d.transform.position - G).sqrMagnitude).First();

        // Moonlight over the courtyard.
        var moon = new GameObject("Moonlight").AddComponent<Light>();
        moon.transform.SetParent(root);
        moon.type = LightType.Directional; moon.color = new Color(0.5f, 0.6f, 0.85f); moon.intensity = 0.8f; moon.shadows = LightShadows.Soft;
        moon.transform.rotation = Quaternion.Euler(38f, 155f, 0f);
        BuildIntroScenery(moon);
        // The courtyard (rows 5-12) is outdoors: low stone walls so the forest and mountains show around it.
        var lowWall = GameAssets.Textured("LowWall_" + l.theme.wallTex, l.theme.wallTex, new Vector2(2, 0.45f), l.theme.wallTint);
        foreach (Transform t in geo)
        {
            int row = Mathf.RoundToInt(-t.position.z / Cell);
            if (t.name != "Wall" || row < 5 || row > 12) continue;
            t.localScale = new Vector3(t.localScale.x, 1.4f, t.localScale.z);
            t.position = new Vector3(t.position.x, 0.7f, t.position.z);
            t.GetComponent<Renderer>().sharedMaterial = lowWall;
        }
        foreach (var t in entities.Cast<Transform>().Where(t => t.name == "Torch").ToList())
        {
            int row = Mathf.RoundToInt(-t.position.z / Cell);
            if (row >= 5 && row <= 12) Object.DestroyImmediate(t.gameObject);
        }
        moon.intensity = 1.1f;

        // The four friends start at the far end of the road.
        Quaternion north = Quaternion.LookRotation(N);
        var kaelObj = GameAssets.BuildPlayer(G - N * 24f, north);
        kaelObj.name = "Kael";
        StripGameplay(kaelObj);
        kaelObj.transform.SetParent(entities, true);
        var kaelAnim = kaelObj.GetComponentInChildren<Animator>();
        if (kaelAnim != null) kaelAnim.runtimeAnimatorController = AnimatorFactory.Load("Cutscene");
        var kael = kaelObj.AddComponent<CutsceneActor>();
        kael.animator = kaelAnim;

        var brann = Friend("Brann", "Brann", "Cutscene", 1.95f, new Color(0.55f, 0.32f, 0.22f), G - N * 25f - E * 1.3f, north, out var brannModel);
        GameAssets.AttachSword(brannModel, 1.15f, GameAssets.Steel, GameAssets.DarkIron);
        var lyra = Friend("Lyra", "Lyra_F", "Cutscene", 1.72f, new Color(0.25f, 0.45f, 0.3f), G - N * 24.6f + E * 1.2f, north, out var lyraModel);
        GameAssets.AttachSword(lyraModel, 0.4f, GameAssets.Steel, GameAssets.Gold);
        var elric = Friend("Elric", "Elric", "CutsceneTorch", 1.8f, new Color(0.25f, 0.28f, 0.55f), G - N * 26f + E * 0.2f, north, out var elricModel);
        AttachTorch(elricModel);

        // Where they stop at the gate, all turned towards the middle of the group.
        Vector3 centre = G - N * 7.7f;
        var kaelStop = Marker("KaelStop", G - N * 6.5f + E * 0.2f, centre);
        var brannStop = Marker("BrannStop", G - N * 7.6f - E * 2.4f, centre);
        var lyraStop = Marker("LyraStop", G - N * 7.4f + E * 2.3f, centre);
        var elricStop = Marker("ElricStop", G - N * 9.2f + E * 0.3f, centre);
        // Brann's seat: an old crate.
        Box(geo, "Crate", brannStop.position - brannStop.forward * 0.38f + Vector3.up * 0.22f, new Vector3(0.6f, 0.44f, 0.6f),
            GameAssets.Solid("CrateWood", new Color(0.36f, 0.25f, 0.15f)));

        // The ambush waiting in the dark hall.
        Quaternion south = Quaternion.LookRotation(-N);
        var archers = new[] { G + N * 6f - E * 1.6f, G + N * 6.5f + E * 1.8f, G + N * 9f + E * 0.4f }
            .Select(p => Actorize(Place(AssetDatabase.LoadAssetAtPath<GameObject>(e + "SkeletonArcher.prefab"), p, south), 1.6f)).ToArray();
        var mages = new[] { G + N * 8f, G + N * 9.5f - E * 2f, G + N * 9.5f + E * 2f }
            .Select(p => Actorize(Place(AssetDatabase.LoadAssetAtPath<GameObject>(e + "DarkMage.prefab"), p, south), 1.6f)).ToArray();
        var gorrik = Actorize(Place(AssetDatabase.LoadAssetAtPath<GameObject>(e + "Gorrik.prefab"), G + N * 11f, south), 0f);

        // Kael's cell (bars between the cell and the corridor), seen after Gorrik's blow.
        Vector3 c0 = CellPos(14, 2), c1 = CellPos(14, 3);
        Box(geo, "CellCeiling", (c0 + c1) / 2f + Vector3.up * 3.6f, new Vector3(Cell * 2f, 0.3f, Cell), GameAssets.Textured("Ceil_" + l.theme.wallTex, l.theme.wallTex, new Vector2(2, 2), l.theme.wallTint * 0.45f));
        float barX = c0.x + Cell / 2f + 0.8f;
        for (float z = c0.z - Cell / 2f + 0.15f; z < c0.z + Cell / 2f; z += 0.32f)
            Box(geo, "Bar", new Vector3(barX, 1.8f, z), new Vector3(0.06f, 3.6f, 0.06f), GameAssets.DarkIron);
        Box(geo, "BarRail", new Vector3(barX, 3.4f, c0.z), new Vector3(0.1f, 0.1f, Cell), GameAssets.DarkIron);
        Box(geo, "Straw", c0 + new Vector3(-0.6f, 0.03f, 0.4f), new Vector3(1.6f, 0.06f, 2.2f), GameAssets.Solid("Straw", new Color(0.45f, 0.38f, 0.2f)), false);
        var cellLight = new GameObject("CellLight").AddComponent<Light>();
        cellLight.transform.SetParent(root);
        cellLight.transform.position = c1 + new Vector3(0.8f, 2.6f, 0);
        cellLight.color = new Color(1f, 0.6f, 0.3f); cellLight.range = 9f; cellLight.intensity = 2.2f;
        var cellSpot = Marker("CellSpot", c0 + new Vector3(0.6f, 0, -0.4f), c0 + new Vector3(-3f, 0, -0.4f));
        var cellCam = new GameObject("CellCam").transform; cellCam.SetParent(root);
        cellCam.position = c0 + new Vector3(-1.4f, 0.9f, 1.2f);

        var cam = MakeCamera(false);
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.farClipPlane = 450f;
        cam.transform.position = G - N * 20f - E * 6f + Vector3.up * 9f;
        cam.transform.LookAt(G + Vector3.up * 3f);
        var seq = new GameObject("Intro").AddComponent<StorySequence>();
        seq.transform.SetParent(root);
        seq.mode = StorySequence.Mode.Intro;
        seq.cameraPath = new Transform[0];
        seq.kael = kael; seq.brann = brann; seq.lyra = lyra; seq.elric = elric; seq.gorrik = gorrik;
        seq.archers = archers; seq.mages = mages; seq.gate = gate;
        seq.kaelStop = kaelStop; seq.brannStop = brannStop; seq.lyraStop = lyraStop; seq.elricStop = elricStop;
        seq.cellSpot = cellSpot; seq.cellCam = cellCam;
        seq.arrowFX = FxArrow(seq.transform); seq.orbFX = FxOrb(seq.transform); seq.blastFX = FxBlast(seq.transform);
        seq.lines = new[]
        {
            "Long ago, King Malgrath traded the lives of his people for a crown that could never be taken.",
            "The curse that followed buried his castle beneath the mountain, and every soul inside it.",
            "But the legends say his treasure still waits in the deepest hall, for anyone brave enough... or foolish enough.",
            "Tonight, four friends have come to claim it.",
        };
        Finish(false);
    }

    // ================================================================ intro scenery

    /// <summary>
    /// The world around the castle gate in the opening: night sky, ground, a pine forest, a ring of
    /// snowy mountains, and the castle itself (wings, keep, towers, battlements, lit windows) rising
    /// behind the gate. Pure scenery, no colliders. Map rows 0-4 are the castle; the gate is (4, 8).
    /// </summary>
    static void BuildIntroScenery(Light moon)
    {
        var s = new GameObject("Scenery").transform;
        s.SetParent(root);
        var map = current.map;
        int h = map.Length, w = map[0].Length;
        float minX = -Cell / 2f, maxX = (w - 1) * Cell + Cell / 2f;      // map edges
        float maxZ = Cell / 2f, minZ = -(h - 1) * Cell - Cell / 2f;
        float midX = (minX + maxX) / 2f;
        var rng = new System.Random(7);
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // Night sky (procedural, the moon is the "sun" disc).
        const string skyPath = "Assets/Settings/NightSky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetFloat("_SunDisk", 1f);
        sky.SetFloat("_SunSize", 0.05f);
        sky.SetFloat("_SunSizeConvergence", 8f);
        sky.SetFloat("_AtmosphereThickness", 0.45f);
        sky.SetColor("_SkyTint", new Color(0.28f, 0.33f, 0.55f));
        sky.SetColor("_GroundColor", new Color(0.07f, 0.08f, 0.11f));
        sky.SetFloat("_Exposure", 0.32f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.sun = moon;

        var grass = GameAssets.Solid("NightGrass", new Color(0.11f, 0.15f, 0.1f), null, 0.05f);
        var pine = GameAssets.Solid("PineNeedles", new Color(0.06f, 0.13f, 0.08f), null, 0.05f);
        var bark = GameAssets.Solid("PineBark", new Color(0.2f, 0.13f, 0.08f), null, 0.05f);
        var rock = GameAssets.Solid("MountainRock", new Color(0.17f, 0.19f, 0.25f), null, 0.1f);
        var snow = GameAssets.Solid("MountainSnow", new Color(0.75f, 0.8f, 0.9f), null, 0.2f);
        var stone = GameAssets.Textured("CastleStone", current.theme.wallTex, new Vector2(8, 4), current.theme.wallTint * 0.85f);
        var roof = GameAssets.Solid("RoofSlate", new Color(0.12f, 0.12f, 0.17f), null, 0.3f);
        var window = GameAssets.Solid("WindowGlow", new Color(1f, 0.6f, 0.25f), new Color(1f, 0.55f, 0.2f) * 4f);
        var cone = ConeMesh();

        // Ground under everything.
        Box(s, "Ground", new Vector3(midX, -0.12f, (minZ + maxZ) / 2f), new Vector3(700, 0.2f, 700), grass, false);

        // Mountains all around (beyond the forest).
        Vector3 mid = new Vector3(midX, 0, (minZ + maxZ) / 2f);
        for (int i = 0; i < 26; i++)
        {
            float ang = i / 26f * Mathf.PI * 2f + Rand(-0.08f, 0.08f);
            float dist = Rand(175f, 235f), height = Rand(45f, 95f), rad = Rand(35f, 60f);
            Vector3 p = mid + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * dist;
            float yaw = Rand(0, 360);
            MeshObj(s, "Mountain", cone, p, new Vector3(rad * 2f, height, rad * 2f), rock, yaw);
            MeshObj(s, "Snow", cone, p + Vector3.up * height * 0.68f, new Vector3(rad * 2f * 0.355f, height * 0.33f, rad * 2f * 0.355f), snow, yaw);
        }

        // Pine forest: on the empty ground inside the map, and all around it (not where the castle stands).
        void Tree(Vector3 p)
        {
            float k = Rand(0.8f, 1.35f), yaw = Rand(0, 360);
            var t = new GameObject("Pine").transform;
            t.SetParent(s); t.position = p; t.rotation = Quaternion.Euler(0, yaw, 0);
            Box(t, "Trunk", p + Vector3.up * 0.9f * k, new Vector3(0.35f, 1.8f, 0.35f) * k, bark, false);
            MeshObj(t, "Lower", cone, p + Vector3.up * 1.3f * k, new Vector3(3.4f, 4.6f, 3.4f) * k, pine, yaw);
            MeshObj(t, "Upper", cone, p + Vector3.up * 3.8f * k, new Vector3(2.4f, 4f, 2.4f) * k, pine, yaw + 18f);
        }
        float castleBack = maxZ + 30f, castleFront = -4.5f * Cell;   // castle footprint (z) - no trees there
        for (int r = 6; r < h; r++)
            for (int c = 0; c < w; c++)
                if (map[r][c] == '#' && !TouchesFloor(map, r, c) && rng.NextDouble() < 0.75)
                    Tree(CellPos(r, c) + new Vector3(Rand(-1.2f, 1.2f), 0, Rand(-1.2f, 1.2f)));
        for (float x = minX - 70f; x < maxX + 70f; x += 6.5f)
            for (float z = minZ - 70f; z < maxZ + 70f; z += 6.5f)
            {
                bool insideMap = x > minX - 2f && x < maxX + 2f && z > minZ - 2f && z < maxZ + 2f;
                bool castle = z > castleFront - 4f && z < castleBack + 6f && x > minX - 12f && x < maxX + 12f;
                if (insideMap || castle || rng.NextDouble() > 0.7) continue;
                Tree(new Vector3(x + Rand(-2.5f, 2.5f), 0, z + Rand(-2.5f, 2.5f)));
            }

        // The castle: two wings either side of the entry hall, a tall keep behind it, towers and battlements.
        float hallL = CellPos(0, 5).x - Cell / 2f, hallR = CellPos(0, 11).x + Cell / 2f;   // outer faces of the hall walls
        float frontZ = CellPos(4, 0).z - Cell / 2f;                                          // south face of the gate wall
        void Block(string name, float x0, float x1, float z0, float z1, float height, int windows)
        {
            Vector3 c = new Vector3((x0 + x1) / 2f, height / 2f, (z0 + z1) / 2f);
            Box(s, name, c, new Vector3(x1 - x0, height, z1 - z0), stone, false);
            Battlements(s, x0, x1, z0, z1, height, stone);
            for (int i = 0; i < windows; i++)
                Box(s, "Window", new Vector3(Rand(x0 + 2f, x1 - 2f), Rand(height * 0.4f, height * 0.85f), z0 - 0.06f), new Vector3(0.7f, 1.3f, 0.12f), window, false);
        }
        Block("WingWest", minX - 8f, hallL, frontZ, maxZ, 12f, 4);
        Block("WingEast", hallR, maxX + 8f, frontZ, maxZ, 12f, 4);
        Block("Keep", hallL - 4f, hallR + 4f, maxZ, maxZ + 26f, 22f, 6);
        void Tower(Vector3 p, float radius, float height)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            t.name = "Tower"; t.transform.SetParent(s);
            t.transform.position = p + Vector3.up * height / 2f;
            t.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            t.GetComponent<Renderer>().sharedMaterial = stone;
            Object.DestroyImmediate(t.GetComponent<Collider>());
            MeshObj(s, "TowerRoof", cone, p + Vector3.up * height, new Vector3(radius * 2.5f, radius * 2.2f, radius * 2.5f), roof, 0);
            Box(s, "Window", p + new Vector3(0, height * 0.75f, -radius - 0.02f), new Vector3(0.6f, 1.2f, 0.12f), window, false);
        }
        float gz = CellPos(4, 0).z;
        Tower(new Vector3(CellPos(4, 5).x, 0, gz), 1.95f, 15f);                 // gatehouse towers (on the gate wall)
        Tower(new Vector3(CellPos(4, 11).x, 0, gz), 1.95f, 15f);
        Tower(new Vector3(minX - 8f, 0, frontZ), 3.2f, 18f);                    // wing corners
        Tower(new Vector3(maxX + 8f, 0, frontZ), 3.2f, 18f);
        Tower(new Vector3(minX - 8f, 0, maxZ + 4f), 3f, 20f);
        Tower(new Vector3(maxX + 8f, 0, maxZ + 4f), 3f, 20f);
        Tower(new Vector3(hallL - 4f, 0, maxZ + 26f), 3.4f, 30f);              // keep towers
        Tower(new Vector3(hallR + 4f, 0, maxZ + 26f), 3.4f, 30f);
        // Battlements along the top of the gate wall.
        float gateWallTop = current.theme.wallHeight;
        for (float x = CellPos(4, 5).x - Cell / 2f + 0.5f; x < CellPos(4, 11).x + Cell / 2f; x += 1.6f)
            Box(s, "Merlon", new Vector3(x, gateWallTop + 0.5f, frontZ + 0.5f), new Vector3(0.8f, 1f, 1f), stone, false);
    }

    static void Battlements(Transform parent, float x0, float x1, float z0, float z1, float top, Material mat)
    {
        for (float x = x0 + 0.5f; x < x1; x += 1.6f)
        {
            Box(parent, "Merlon", new Vector3(x, top + 0.5f, z0 + 0.5f), new Vector3(0.8f, 1f, 1f), mat, false);
            Box(parent, "Merlon", new Vector3(x, top + 0.5f, z1 - 0.5f), new Vector3(0.8f, 1f, 1f), mat, false);
        }
        for (float z = z0 + 2f; z < z1 - 1f; z += 1.6f)
        {
            Box(parent, "Merlon", new Vector3(x0 + 0.5f, top + 0.5f, z), new Vector3(1f, 1f, 0.8f), mat, false);
            Box(parent, "Merlon", new Vector3(x1 - 0.5f, top + 0.5f, z), new Vector3(1f, 1f, 0.8f), mat, false);
        }
    }

    static GameObject MeshObj(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat, float yaw)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>A low-poly cone (base radius 0.5 at y = 0, tip at y = 1), saved as an asset, flat shaded.</summary>
    static Mesh ConeMesh()
    {
        const string path = "Assets/Settings/LowPolyCone.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        const int n = 9;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < n; i++)
        {
            float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f);
            Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f);
            Vector3 tip = Vector3.up;
            Vector3 outward = (p0 + p1) * 0.5f;
            int b = verts.Count;
            verts.Add(p0); verts.Add(tip); verts.Add(p1);
            // Unity front faces: normal = cross(b - a, c - a) must point outwards.
            if (Vector3.Dot(Vector3.Cross(tip - p0, p1 - p0), outward) > 0) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); }
            else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); }
        }
        mesh = new Mesh { name = "LowPolyCone" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static CutsceneActor Friend(string name, string modelType, string controller, float height, Color tint, Vector3 pos, Quaternion rot, out GameObject model)
    {
        var go = new GameObject(name);
        go.transform.SetParent(entities);
        go.transform.SetPositionAndRotation(pos, rot);
        model = GameAssets.AddModel(go.transform, modelType, controller, height, tint, name);
        var a = go.AddComponent<CutsceneActor>();
        a.animator = model.GetComponentInChildren<Animator>();
        // Solid body so nobody walks through a friend.
        var cap = go.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0, height * 0.5f, 0); cap.height = height; cap.radius = 0.38f;
        return a;
    }

    /// <summary>Turns a gameplay enemy into a puppet for a cutscene (no AI, no health). Optional red eyes.</summary>
    static CutsceneActor Actorize(GameObject go, float eyeHeight)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            var comps = go.GetComponents<MonoBehaviour>();
            for (int i = comps.Length - 1; i >= 0; i--) Object.DestroyImmediate(comps[i]);
        }
        var agent = go.GetComponent<NavMeshAgent>();
        if (agent != null) Object.DestroyImmediate(agent);
        if (eyeHeight > 0f)
        {
            var eyes = new GameObject("Eyes").AddComponent<Light>();
            eyes.transform.SetParent(go.transform, false);
            eyes.transform.localPosition = new Vector3(0, eyeHeight, 0.35f);
            eyes.color = new Color(1f, 0.15f, 0.1f); eyes.range = 2.2f; eyes.intensity = 4f; eyes.enabled = false;
        }
        var a = go.AddComponent<CutsceneActor>();
        a.animator = go.GetComponentInChildren<Animator>();
        return a;
    }

    static Transform Marker(string name, Vector3 pos, Vector3 lookAt)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root);
        t.position = pos;
        var d = lookAt - pos; d.y = 0;
        t.rotation = Quaternion.LookRotation(d);
        return t;
    }

    static void AttachTorch(GameObject model)
    {
        var anim = model.GetComponentInChildren<Animator>();
        Transform hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand == null) return;
        var torch = new GameObject("Torch").transform;
        torch.SetParent(hand, false);
        torch.localScale = Vector3.one / Mathf.Max(0.0001f, torch.lossyScale.x);
        torch.localPosition = new Vector3(0, 0.08f, 0.02f) * torch.localScale.x;
        GameAssets.Child(torch, PrimitiveType.Cylinder, "Stick", new Vector3(0, 0.15f, 0), new Vector3(0.04f, 0.25f, 0.04f), GameAssets.Solid("ArrowWood", new Color(0.45f, 0.33f, 0.2f)), false);
        var col = new Color(1f, 0.58f, 0.25f);
        GameAssets.Child(torch, PrimitiveType.Sphere, "Flame", new Vector3(0, 0.4f, 0), new Vector3(0.07f, 0.12f, 0.07f), GameAssets.Solid("TorchFlame", col, col * 2.5f), false);
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(torch, false);
        light.transform.localPosition = new Vector3(0, 0.5f, 0);
        light.color = col; light.range = 9f; light.intensity = 2.6f; light.shadows = LightShadows.None;
        light.gameObject.AddComponent<TorchFlicker>();
    }

    static GameObject FxArrow(Transform parent)
    {
        var go = new GameObject("ArrowFX");
        go.transform.SetParent(parent, false);
        GameAssets.Child(go.transform, PrimitiveType.Cube, "Shaft", Vector3.zero, new Vector3(0.035f, 0.035f, 0.8f), GameAssets.Solid("ArrowWood", new Color(0.45f, 0.33f, 0.2f)), false);
        GameAssets.Child(go.transform, PrimitiveType.Cube, "Tip", new Vector3(0, 0, 0.42f), new Vector3(0.06f, 0.06f, 0.1f), GameAssets.Steel, false);
        go.SetActive(false);
        return go;
    }

    static GameObject FxOrb(Transform parent)
    {
        var go = new GameObject("OrbFX");
        go.transform.SetParent(parent, false);
        GameAssets.Child(go.transform, PrimitiveType.Sphere, "Ball", Vector3.zero, Vector3.one * 0.4f,
            GameAssets.Solid("OrbPurple", new Color(0.5f, 0.15f, 0.9f), new Color(0.7f, 0.25f, 1f) * 4f), false);
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.color = new Color(0.6f, 0.3f, 1f); light.range = 6f; light.intensity = 4f;
        go.SetActive(false);
        return go;
    }

    static GameObject FxBlast(Transform parent)
    {
        var go = new GameObject("BlastFX");
        go.transform.SetParent(parent, false);
        GameAssets.Child(go.transform, PrimitiveType.Sphere, "Ball", Vector3.zero, Vector3.one * 0.3f,
            GameAssets.Solid("BlastFire", new Color(1f, 0.6f, 0.25f), new Color(1f, 0.55f, 0.2f) * 8f), false);
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(go.transform, false);
        light.color = new Color(1f, 0.6f, 0.3f); light.range = 22f; light.intensity = 40f;
        go.SetActive(false);
        return go;
    }

    public static void BuildEnding()
    {
        var l = new Level { scene = GameFlow.Ending, map = LevelMaps.EndingHall, player = false, systems = false,
            theme = new Theme { ambient = new Color(0.3f, 0.28f, 0.25f), fog = new Color(0.7f, 0.65f, 0.55f), fogDensity = 0.03f } };
        Begin(l);
        var knight = GameAssets.BuildPlayer(playerStart, Quaternion.Euler(0, 180, 0));
        StripGameplay(knight);
        var sun = new GameObject("Daylight").AddComponent<Light>();
        sun.type = LightType.Spot; sun.spotAngle = 70; sun.range = 30; sun.intensity = 8; sun.color = new Color(1f, 0.92f, 0.75f);
        sun.transform.position = CellPos(5, 4) + new Vector3(0, 3, -2);
        sun.transform.LookAt(playerStart);
        var cam = MakeCamera(false);
        var path = new[]
        {
            Waypoint("Shot0", playerStart + new Vector3(0, 1.8f, -3f), playerStart + Vector3.up * 1.4f),
            Waypoint("Shot1", playerStart + new Vector3(2.5f, 1.5f, -2f), playerStart + Vector3.up * 1.4f),
            Waypoint("Shot2", playerStart + new Vector3(0, 2.5f, 4f), CellPos(5, 4) + Vector3.up * 2),
            Waypoint("Shot3", CellPos(5, 4) + new Vector3(0, 2f, 3f), CellPos(5, 4) + new Vector3(0, 2, -5)),
        };
        cam.transform.SetPositionAndRotation(path[0].position, path[0].rotation);
        var seq = new GameObject("Ending").AddComponent<StorySequence>();
        seq.transform.SetParent(root);
        seq.mode = StorySequence.Mode.Ending;
        seq.cameraPath = path;
        seq.lines = new[]
        {
            "With a final cry, Malgrath fell - and the curse he had fed for centuries died with him.",
            "The stones began to fall. Every trapped soul rose toward the light.",
            "And for the first time in a thousand years, someone walked out of the King's dungeon alive.",
        };
        seq.credits = CreditsText;
        Finish(false);
    }

    public const string CreditsText =
        "DUNGEON ESCAPE\nCurse of the Forgotten King\n\n\n" +
        "GAME DESIGN, LEVELS & STORY\nPeash Salek\n\n" +
        "PROGRAMMING\nPeash Salek\n\n" +
        "ENGINE\nUnity 6 (Universal Render Pipeline)\n\n" +
        "CHARACTERS\nKnight: Mixamo (Adobe)\nEnemy and boss models: Sketchfab artists (CC BY) - see CREDITS.md\n\n" +
        "ANIMATIONS\nUniversal Animation Library 1 & 2 by Quaternius (CC0)\n\n" +
        "TEXTURES\nPoly Haven (CC0)\n\n" +
        "SOUND EFFECTS\nRPG Sound Pack by artisticdude (CC0)\nSword sounds by StarNinjas (CC0)\n\n" +
        "MUSIC\nDungeon Ambience by yd (CC0)\nDark Cavern Ambient by Paul Wortmann (CC0)\nHeavy Dungeon by MintoDog (CC0)\n\n\n" +
        "Made for the LUT University Game Development Project\n\n\nThank you for playing!";

    // ================================================================ core

    static void Begin(Level level)
    {
        current = level;
        gates.Clear(); spawnPoints.Clear(); ambushGates.Clear(); foxStart = null; brannCell = null; shrinePoint = null; arenaGate = null; bossPoint = null; playerObj = null; torchCounter = 0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        root = new GameObject("Level").transform;
        geo = new GameObject("Geometry").transform; geo.SetParent(root);
        entities = new GameObject("Entities").transform; entities.SetParent(root);

        var t = level.theme;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = t.ambient * 1.55f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = t.fog;
        RenderSettings.fogDensity = t.fogDensity;

        var map = level.map;
        int h = map.Length, w = map[0].Length;
        var wallMat = GameAssets.Textured("Wall_" + t.wallTex, t.wallTex, new Vector2(2, 2.5f), t.wallTint);
        var floorMat = GameAssets.Textured("Floor_" + t.floorTex, t.floorTex, new Vector2(2, 2), t.floorTint);
        var ceilMat = GameAssets.Textured("Ceil_" + t.wallTex, t.wallTex, new Vector2(2, 2), t.wallTint * 0.45f);

        for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                char ch = map[r][c];
                Vector3 p = CellPos(r, c);
                if (ch == '#')
                {
                    if (TouchesFloor(map, r, c))
                    {
                        var wall = Box(geo, "Wall", p + Vector3.up * t.wallHeight / 2f, new Vector3(Cell, t.wallHeight, Cell), wallMat);
                        TryTorch(map, r, c, p, t);
                    }
                    continue;
                }
                Box(geo, "Floor", p + Vector3.down * 0.15f, new Vector3(Cell, 0.3f, Cell), floorMat);
                if (t.ceiling) Box(geo, "Ceiling", p + Vector3.up * (t.wallHeight + 0.15f), new Vector3(Cell, 0.3f, Cell), ceilMat);
                PlaceEntity(ch, r, c, p);
            }

        // Lever opens every lever gate in the level.
        foreach (var lever in entities.GetComponentsInChildren<Lever>()) lever.targets = gates.ToArray();

        if (level.player)
        {
            playerObj = GameAssets.BuildPlayer(playerStart, playerRot);
            var cam = MakeCamera(true);
            cam.GetComponent<ThirdPersonCamera>().target = playerObj.transform;
            cam.transform.position = playerStart + playerRot * new Vector3(0, 3, -6);
        }
        if (level.systems)
        {
            var sys = new GameObject("Systems");
            sys.AddComponent<HUD>();
            sys.AddComponent<LockpickMinigame>();
            sys.AddComponent<PauseMenu>();
            sys.AddComponent<Respawner>();
            var ls = sys.AddComponent<LevelStart>();
            ls.levelTitle = level.title;
            ls.levelSubtitle = level.subtitle;
            ls.startUnarmed = level.startUnarmed;
        }
        MakePostProcessing();
    }

    static void Finish(bool bakeNav = true)
    {
        foreach (Transform t in geo) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        if (bakeNav)
        {
            // Only the static geometry is baked; doors carve at runtime, props are avoided by agents.
            var surface = geo.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.BuildNavMesh();
        }
        string path = SceneDir + "/" + current.scene + ".unity";
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
        Debug.Log("[DungeonBuilder] Saved " + path);
    }

    static void PlaceFox()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameAssets.PrefabDir + "/Fox.prefab");
        if (prefab == null || !foxStart.HasValue) return;
        Place(prefab, foxStart.Value, Quaternion.LookRotation(playerStart - foxStart.Value));
    }

    /// <summary>An ambush: trigger rectangle (rows r1..r2, cols c1..c2), spawn cells, waves and optional gates.</summary>
    static void Ambush(string name, int r1, int c1, int r2, int c2, (int r, int c)[] spawns, string announce, GameObject[][] waves, Door[] gatesToLock)
    {
        var go = new GameObject(name);
        go.transform.SetParent(entities);
        Vector3 a = CellPos(r1, c1), b = CellPos(r2, c2);
        go.transform.position = (a + b) / 2f + Vector3.up * 1.5f;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(Mathf.Abs(b.x - a.x) + Cell * 0.8f, 3f, Mathf.Abs(b.z - a.z) + Cell * 0.8f);
        var zone = go.AddComponent<AmbushZone>();
        zone.announce = announce;
        zone.spawnPoints = spawns.Select(s =>
        {
            var t = new GameObject(name + " Spawn").transform;
            t.SetParent(go.transform, true);
            t.position = CellPos(s.r, s.c);
            return t;
        }).ToArray();
        zone.waves = waves.Select(w => new AmbushZone.Wave { enemies = w }).ToArray();
        zone.lockGates = gatesToLock ?? new Door[0];
    }

    /// <summary>Boss arena around the 'O' cell: boss, conversation, sealing gate ('Y'), exit gate ('G') and the boss chest.</summary>
    static void BossRoom(string prefabName, Quaternion facing, int triggerR, int triggerC, bool completeLevel,
        string[] intro, string[] outro, GearRack.Reward reward, string rewardText)
    {
        var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameAssets.PrefabDir + "/Enemies/" + prefabName);
        if (bossPrefab == null || bossPoint == null) { Debug.LogWarning("[DungeonBuilder] boss room incomplete: " + prefabName); return; }
        var boss = Place(bossPrefab, bossPoint.position, facing);
        var bossAI = boss.GetComponent<BossAI>();
        bossAI.summonPoints = spawnPoints.ToArray();
        var arena = new GameObject("BossArena").AddComponent<BoxCollider>();
        arena.transform.SetParent(entities);
        arena.transform.position = CellPos(triggerR, triggerC) + new Vector3(Cell, 2, 0);
        arena.size = new Vector3(Cell, 4, Cell * 2);
        var ba = arena.gameObject.AddComponent<BossArena>();
        ba.boss = bossAI;
        ba.sealDoors = arenaGate != null ? new[] { arenaGate } : new Door[0];
        ba.exitDoor = gates.Count > 0 ? gates[0] : null;
        ba.completeLevelOnVictory = completeLevel;
        ba.introLines = intro;
        ba.victoryLines = outro;
        ba.rewardChest = MakeBossChest(bossPoint.position + new Vector3(0, 0, -Cell), reward, rewardText);
    }

    static GameObject MakeBossChest(Vector3 p, GearRack.Reward reward, string prompt)
    {
        var rootT = new GameObject("BossChest").transform;
        rootT.SetParent(entities);
        rootT.position = p;
        var wood = GameAssets.Textured("ChestWood", "dark_wooden_planks", new Vector2(1, 1), new Color(0.9f, 0.75f, 0.6f));
        GameAssets.Child(rootT, PrimitiveType.Cube, "Base", new Vector3(0, 0.5f, 0), new Vector3(1.8f, 1f, 1.1f), wood, true);
        GameAssets.Child(rootT, PrimitiveType.Cube, "Band", new Vector3(0, 0.5f, 0), new Vector3(1.84f, 0.12f, 1.14f), GameAssets.Gold, false);
        var lid = new GameObject("LidHinge").transform;
        lid.SetParent(rootT, false);
        lid.localPosition = new Vector3(0, 1f, -0.55f);
        GameAssets.Child(lid, PrimitiveType.Cube, "Lid", new Vector3(0, 0.15f, 0.55f), new Vector3(1.8f, 0.3f, 1.1f), wood, false);
        GameAssets.Child(lid, PrimitiveType.Cube, "Crest", new Vector3(0, 0.15f, 1.12f), new Vector3(0.35f, 0.3f, 0.05f), GameAssets.Gold, false);
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(rootT, false); glow.transform.localPosition = new Vector3(0, 2f, 0);
        glow.color = new Color(1f, 0.8f, 0.4f); glow.range = 6f; glow.intensity = 2.5f; glow.shadows = LightShadows.None;
        var rack = rootT.gameObject.AddComponent<GearRack>();
        rack.reward = reward;
        rack.promptText = prompt;
        rack.lid = lid;
        return rootT.gameObject;
    }

    /// <summary>The guard storeroom rack holding Kael's sword, shield and armour.</summary>
    static void MakeGearRack(Vector3 p, Quaternion facing)
    {
        var rootT = new GameObject("GearRack").transform;
        rootT.SetParent(entities);
        rootT.SetPositionAndRotation(p, facing);
        var wood = GameAssets.Textured("ChestWood", "dark_wooden_planks", new Vector2(1, 1), new Color(0.9f, 0.75f, 0.6f));
        GameAssets.Child(rootT, PrimitiveType.Cube, "Table", new Vector3(0, 0.45f, 0), new Vector3(2f, 0.9f, 0.9f), wood, true);
        var props = new List<GameObject>();
        var sword = new GameObject("Sword").transform; sword.SetParent(rootT, false);
        sword.localPosition = new Vector3(-0.4f, 0.95f, 0); sword.localRotation = Quaternion.Euler(0, 0, 90);
        props.Add(GameAssets.Child(sword, PrimitiveType.Cube, "Blade", new Vector3(0, 0.5f, 0), new Vector3(0.07f, 0.95f, 0.02f), GameAssets.Steel, false));
        props.Add(GameAssets.Child(sword, PrimitiveType.Cube, "Guard", new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.05f, 0.06f), GameAssets.Gold, false));
        props.Add(GameAssets.Child(rootT, PrimitiveType.Cylinder, "Shield", new Vector3(0.5f, 1.25f, 0.2f), new Vector3(0.75f, 0.04f, 0.75f), GameAssets.Solid("ShieldRed", new Color(0.55f, 0.12f, 0.1f), null, 0.35f, 0.2f), false));
        props[props.Count - 1].transform.localRotation = Quaternion.Euler(80, 0, 0);
        props.Add(GameAssets.Child(rootT, PrimitiveType.Cube, "ArmourChest", new Vector3(0.1f, 1.05f, -0.15f), new Vector3(0.55f, 0.3f, 0.35f), GameAssets.Steel, false));
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(rootT, false); glow.transform.localPosition = new Vector3(0, 2f, 0);
        glow.color = new Color(1f, 0.85f, 0.55f); glow.range = 5f; glow.intensity = 2f; glow.shadows = LightShadows.None;
        props.Add(glow.gameObject);
        var rack = rootT.gameObject.AddComponent<GearRack>();
        rack.reward = GearRack.Reward.SwordAndArmour;
        rack.promptText = "Take back your sword, shield and armour";
        rack.hideWhenTaken = props.ToArray();
    }

    static void Hint(int r, int c, int cells, string text)
    {
        var go = new GameObject("TutorialHint");
        go.transform.SetParent(entities);
        go.transform.position = CellPos(r, c) + new Vector3((cells - 1) * Cell * 0.5f, 1.5f, -(cells - 1) * Cell * 0.5f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(Cell * cells, 3f, Cell * cells);
        go.AddComponent<TutorialHint>().message = text;
    }

    /// <summary>Removes gameplay scripts (in dependency-safe order) so a character can be scenery.</summary>
    static void StripGameplay(GameObject go)
    {
        var comps = go.GetComponents<MonoBehaviour>();
        for (int i = comps.Length - 1; i >= 0; i--) Object.DestroyImmediate(comps[i]);
        var cc = go.GetComponent<CharacterController>();
        if (cc != null) Object.DestroyImmediate(cc);
    }

    static Vector3 CellPos(int r, int c) => new Vector3(c * Cell, 0, -r * Cell);

    static bool IsFloor(string[] m, int r, int c) => r >= 0 && r < m.Length && c >= 0 && c < m[0].Length && m[r][c] != '#';

    static bool TouchesFloor(string[] m, int r, int c)
    {
        for (int dr = -1; dr <= 1; dr++) for (int dc = -1; dc <= 1; dc++) if (IsFloor(m, r + dr, c + dc)) return true;
        return false;
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Place(GameObject prefab, Vector3 pos, Quaternion rot)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(entities, true);
        go.transform.SetPositionAndRotation(pos, rot);
        return go;
    }

    static Transform Waypoint(string name, Vector3 pos, Vector3 lookAt)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root);
        t.position = pos;
        t.LookAt(lookAt);
        return t;
    }

    static Camera MakeCamera(bool gameplay)
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 250f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        go.AddComponent<AudioListener>();
        var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        if (gameplay) go.AddComponent<ThirdPersonCamera>();
        return cam;
    }

    static void MakePostProcessing()
    {
        string path = "Assets/Settings/GamePostProcess.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null && !profileRebuilt) { AssetDatabase.DeleteAsset(path); profile = null; }
        profileRebuilt = true;
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.8f); bloom.threshold.Override(1.0f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.38f); vig.smoothness.Override(0.45f);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(1.0f); ca.contrast.Override(12f); ca.saturation.Override(-8f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        var vol = new GameObject("Global Volume").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;
    }

    static void TryTorch(string[] m, int r, int c, Vector3 p, Theme t)
    {
        // Put a torch on a wall that faces an open floor cell, spaced out.
        (int dr, int dc)[] dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        foreach (var d in dirs)
        {
            if (!IsFloor(m, r + d.dr, c + d.dc)) continue;
            if ((r * 7 + c * 3 + torchCounter) % 3 != 0) return;
            torchCounter++;
            Vector3 dir = new Vector3(d.dc, 0, -d.dr);
            Vector3 pos = p + dir * (Cell / 2f + 0.15f) + Vector3.up * 2.8f;
            var torch = new GameObject("Torch").transform;
            torch.SetParent(entities);
            torch.position = pos;
            GameAssets.Child(torch, PrimitiveType.Cube, "Bracket", -dir * 0.1f, new Vector3(0.12f, 0.5f, 0.12f), GameAssets.DarkIron, false);
            GameAssets.Child(torch, PrimitiveType.Sphere, "Flame", Vector3.up * 0.32f, new Vector3(0.18f, 0.28f, 0.18f),
                GameAssets.Solid("Flame_" + ColorUtility.ToHtmlStringRGB(t.torchColor), t.torchColor, t.torchColor * 6f), false);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(torch, false);
            light.transform.localPosition = dir * 0.6f + Vector3.up * 0.3f;
            light.color = t.torchColor; light.range = 14f; light.intensity = 3.4f; light.shadows = LightShadows.None;
            light.gameObject.AddComponent<TorchFlicker>();
            return;
        }
    }

    static Quaternion FacingOpen(string[] m, int r, int c)
    {
        if (IsFloor(m, r + 1, c)) return Quaternion.Euler(0, 180, 0);
        if (IsFloor(m, r, c + 1)) return Quaternion.Euler(0, 90, 0);
        if (IsFloor(m, r, c - 1)) return Quaternion.Euler(0, -90, 0);
        return Quaternion.identity;
    }

    // ================================================================ entities

    static void PlaceEntity(char ch, int r, int c, Vector3 p)
    {
        var m = current.map;
        string e = GameAssets.PrefabDir + "/Enemies/";
        switch (ch)
        {
            case '@': playerStart = p; playerRot = FacingOpen(m, r, c); break;
            case 'D': MakeDoor(r, c, p, Door.OpenMode.Interact, false, false); break;
            case 'K': MakeDoor(r, c, p, Door.OpenMode.Key, false, false); break;
            case 'G': gates.Add(MakeDoor(r, c, p, Door.OpenMode.LeverOnly, true, false)); break;
            case 'Y': arenaGate = MakeDoor(r, c, p, Door.OpenMode.LeverOnly, true, true); break;
            case 'L': MakeLever(p); break;
            case 'k': MakePickup(p, PickupType.Key, 1, current.keyId, current.keyName); break;
            case 'l': MakePickup(p, PickupType.Lockpick, 2, "", "Lockpicks"); break;
            case 'p': MakePickup(p, PickupType.Potion, 1, "", "Potion"); break;
            case 'r': MakePickup(p, PickupType.PowerUpRage, 1, "", "Rage"); break;
            case 'w': MakePickup(p, PickupType.PowerUpWard, 1, "", "Ward"); break;
            case 'C': MakeChest(p, false, FacingOpen(m, r, c)); break;
            case 'X': MakeChest(p, true, FacingOpen(m, r, c)); break;
            case 'B': for (int i = 0; i < 3; i++) MakeBarrel(p + new Vector3((i - 1) * 1.1f, 0, (i % 2) * 1.1f - 0.5f)); break;
            case 'F': MakeBrazier(p, r, c); break;
            case 'H': GameAssets.BuildShrine(p, FacingOpen(m, r, c)).transform.SetParent(entities); break;
            case 'E': MakeExit(p); break;
            case 'S': MakeHazard(p, Hazard.Kind.Spikes); break;
            case 'P': MakeHazard(p, Hazard.Kind.PoisonWater); break;
            case 'Q': MakeHazard(p, Hazard.Kind.Blade); break;
            case 'W': Enemy(e + "SkeletonWarrior.prefab", r, c, p, true); break;
            case 'u': Enemy(e + "SkeletonBrawler.prefab", r, c, p, true); break;
            case 'J': MakeGearRack(p, FacingOpen(m, r, c)); break;
            case 'Z': ambushGates.Add(MakeDoor(r, c, p, Door.OpenMode.LeverOnly, true, true)); break;
            case 'f': foxStart = p; break;
            case 'b': brannCell = (r, c); break;
            case 'A': Enemy(e + "SkeletonArcher.prefab", r, c, p, false); break;
            case 'M': Enemy(e + "DarkMage.prefab", r, c, p, false); break;
            case 'R': Enemy(e + "CursedBrute.prefab", r, c, p, false); break;
            case 'O': bossPoint = new GameObject("BossPoint").transform; bossPoint.SetParent(entities); bossPoint.position = p; break;
            case 'U': var sp = new GameObject("SpawnPoint").transform; sp.SetParent(entities); sp.position = p; spawnPoints.Add(sp); break;
            case 'h': shrinePoint = new GameObject("ShrinePoint").transform; shrinePoint.SetParent(entities); shrinePoint.position = p; break;
        }
    }

    static void Enemy(string prefabPath, int r, int c, Vector3 p, bool patrol)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning("Missing prefab " + prefabPath); return; }
        var go = Place(prefab, p, Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0));
        if (!patrol) return;
        // Patrol to a floor cell up to 2 cells away.
        var m = current.map;
        var pts = new List<Transform>();
        foreach (var (dr, dc) in new[] { (0, 2), (0, -2), (2, 0), (-2, 0), (0, 1), (1, 0) })
            if (IsFloor(m, r + dr, c + dc) && IsFloor(m, r + dr / 2, c + dc / 2) && "DKGY".IndexOf(m[r + dr][c + dc]) < 0)
            {
                var t = new GameObject(go.name + "_Patrol").transform;
                t.SetParent(entities);
                t.position = CellPos(r + dr, c + dc);
                pts.Add(t);
                if (pts.Count == 1) { var home = new GameObject(go.name + "_Home").transform; home.SetParent(entities); home.position = p; pts.Add(home); }
                break;
            }
        if (pts.Count > 0) go.GetComponent<EnemyAI>().patrolPoints = pts.ToArray();
    }

    static Door MakeDoor(int r, int c, Vector3 p, Door.OpenMode mode, bool gate, bool startOpen)
    {
        var m = current.map;
        bool wallsNS = !IsFloor(m, r - 1, c) && !IsFloor(m, r + 1, c); // passage runs east-west
        var rootT = new GameObject(gate ? "Gate" : mode == Door.OpenMode.Key ? "KeyDoor" : "Door").transform;
        rootT.SetParent(entities);
        rootT.position = p;
        rootT.rotation = Quaternion.Euler(0, wallsNS ? 90 : 0, 0); // local X spans the opening
        var wallMat = GameAssets.Textured("Wall_" + current.theme.wallTex, current.theme.wallTex, new Vector2(2, 2.5f), current.theme.wallTint);
        float wh = current.theme.wallHeight;
        // Lintel above the 4 m opening
        var lintel = Box(rootT, "Lintel", p + Vector3.up * (4f + (wh - 4f) / 2f), new Vector3(Cell, wh - 4f, Cell * 0.5f), wallMat);
        lintel.transform.rotation = rootT.rotation;
        foreach (float side in new[] { -1f, 1f })
        {
            var post = Box(rootT, "Post", Vector3.zero, new Vector3(0.4f, 4f, 0.6f), GameAssets.DarkIron);
            post.transform.localPosition = new Vector3(side * (Cell / 2f - 0.2f), 2f, 0);
            post.transform.localRotation = Quaternion.identity;
        }
        var hinge = new GameObject("Hinge").transform;
        hinge.SetParent(rootT, false);
        hinge.localPosition = gate ? Vector3.zero : new Vector3(-Cell / 2f + 0.4f, 0, 0);
        GameObject panel;
        if (gate)
        {
            panel = new GameObject("Bars");
            panel.transform.SetParent(hinge, false);
            for (int i = 0; i < 8; i++)
                GameAssets.Child(panel.transform, PrimitiveType.Cube, "Bar", new Vector3(-1.4f + i * 0.4f, 2f, 0), new Vector3(0.09f, 4f, 0.09f), GameAssets.DarkIron, false);
            GameAssets.Child(panel.transform, PrimitiveType.Cube, "Rail", new Vector3(0, 3.6f, 0), new Vector3(3.2f, 0.15f, 0.12f), GameAssets.DarkIron, false);
            GameAssets.Child(panel.transform, PrimitiveType.Cube, "Rail", new Vector3(0, 0.4f, 0), new Vector3(3.2f, 0.15f, 0.12f), GameAssets.DarkIron, false);
            var col = panel.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 2f, 0); col.size = new Vector3(3.2f, 4f, 0.3f);
        }
        else
        {
            var wood = GameAssets.Textured("DoorWood", "dark_wooden_planks", new Vector2(1, 1.3f), mode == Door.OpenMode.Key ? new Color(0.75f, 0.6f, 0.5f) : Color.white);
            panel = GameAssets.Child(hinge, PrimitiveType.Cube, "Panel", new Vector3(Cell / 2f - 0.4f, 1.95f, 0), new Vector3(3.2f, 3.9f, 0.2f), wood, true);
            if (mode == Door.OpenMode.Key)
                for (int i = 0; i < 3; i++)
                    GameAssets.Child(panel.transform, PrimitiveType.Cube, "Band", new Vector3(0, -0.35f + i * 0.35f, -0.6f), new Vector3(1.02f, 0.05f, 0.3f), GameAssets.DarkIron, false);
        }
        var obstacle = panel.AddComponent<NavMeshObstacle>();
        obstacle.carving = true;
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(3.2f, 4f, 0.4f);
        obstacle.center = gate ? new Vector3(0, 2f, 0) : Vector3.zero;
        if (!gate) obstacle.size = new Vector3(1f, 1f, 2f);

        var door = rootT.gameObject.AddComponent<Door>();
        door.mode = mode;
        door.keyId = current.keyId;
        door.keyDisplayName = current.keyName;
        door.movingPart = hinge;
        door.slideDown = gate;
        door.slideDistance = 3.9f;
        door.openAngle = 100f;
        door.startOpen = startOpen;
        var trig = rootT.gameObject.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0, 1.5f, 0);
        trig.size = new Vector3(Cell, 3f, Cell);
        return door;
    }

    static void MakeLever(Vector3 p)
    {
        var lever = new GameObject("Lever").transform;
        lever.SetParent(entities);
        lever.position = p + new Vector3(0, 0, 1.2f);
        GameAssets.Child(lever, PrimitiveType.Cube, "Base", new Vector3(0, 0.5f, 0), new Vector3(0.7f, 1f, 0.5f), GameAssets.DarkIron, true);
        var handle = new GameObject("Handle").transform;
        handle.SetParent(lever, false);
        handle.localPosition = new Vector3(0, 1f, 0);
        handle.localRotation = Quaternion.Euler(40, 0, 0);
        GameAssets.Child(handle, PrimitiveType.Cube, "Stick", new Vector3(0, 0.4f, 0), new Vector3(0.1f, 0.8f, 0.1f), GameAssets.Steel, false);
        GameAssets.Child(handle, PrimitiveType.Sphere, "Knob", new Vector3(0, 0.82f, 0), Vector3.one * 0.18f, GameAssets.Solid("LeverRed", new Color(0.6f, 0.1f, 0.08f)), false);
        var l = lever.gameObject.AddComponent<Lever>();
        l.handle = handle;
        var col = lever.gameObject.AddComponent<BoxCollider>();
        col.isTrigger = true; col.center = new Vector3(0, 1, 0); col.size = new Vector3(1.4f, 2, 1.4f);
    }

    static void MakePickup(Vector3 p, PickupType type, int amount, string keyId, string display)
    {
        var shape = type == PickupType.Key ? PrimitiveType.Cube : type == PickupType.Potion ? PrimitiveType.Capsule : PrimitiveType.Sphere;
        var go = GameObject.CreatePrimitive(shape);
        go.name = display;
        go.transform.SetParent(entities);
        go.transform.position = p + Vector3.up * 0.8f;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        Color c = type == PickupType.Key ? new Color(0.95f, 0.7f, 0.2f) : type == PickupType.Potion ? new Color(0.85f, 0.1f, 0.15f) :
                  type == PickupType.PowerUpRage ? new Color(1f, 0.3f, 0.1f) : type == PickupType.PowerUpWard ? new Color(0.3f, 0.6f, 1f) : new Color(0.8f, 0.8f, 0.85f);
        go.transform.localScale = type == PickupType.Key ? new Vector3(0.12f, 0.45f, 0.06f) : type == PickupType.Potion ? new Vector3(0.25f, 0.2f, 0.25f) : Vector3.one * 0.3f;
        go.GetComponent<Renderer>().sharedMaterial = GameAssets.Solid("Pickup_" + type, c, c * 2f, 0.8f);
        var l = new GameObject("Glow").AddComponent<Light>();
        l.transform.SetParent(go.transform, false);
        l.color = c; l.range = 3f; l.intensity = 1.5f;
        go.AddComponent<SphereCollider>();
        var pu = go.AddComponent<Pickup>();
        pu.type = type; pu.amount = amount; pu.keyId = keyId; pu.displayName = display;
    }

    static void MakeChest(Vector3 p, bool locked, Quaternion facing)
    {
        var rootT = new GameObject(locked ? "LockedChest" : "Chest").transform;
        rootT.SetParent(entities);
        rootT.SetPositionAndRotation(p, facing);
        var wood = GameAssets.Textured("ChestWood", "dark_wooden_planks", new Vector2(1, 1), new Color(0.9f, 0.75f, 0.6f));
        GameAssets.Child(rootT, PrimitiveType.Cube, "Base", new Vector3(0, 0.35f, 0), new Vector3(1.2f, 0.7f, 0.8f), wood, true);
        GameAssets.Child(rootT, PrimitiveType.Cube, "Band", new Vector3(0, 0.35f, 0), new Vector3(1.24f, 0.08f, 0.84f), locked ? GameAssets.Gold : GameAssets.DarkIron, false);
        var lid = new GameObject("LidHinge").transform;
        lid.SetParent(rootT, false);
        lid.localPosition = new Vector3(0, 0.7f, -0.4f);
        GameAssets.Child(lid, PrimitiveType.Cube, "Lid", new Vector3(0, 0.12f, 0.4f), new Vector3(1.2f, 0.25f, 0.8f), wood, false);
        if (locked) GameAssets.Child(lid, PrimitiveType.Cube, "Lock", new Vector3(0, 0f, 0.82f), new Vector3(0.18f, 0.22f, 0.06f), GameAssets.Gold, false);
        var chest = rootT.gameObject.AddComponent<Chest>();
        chest.locked = locked;
        chest.lockDifficulty = locked ? 3 : 1;
        chest.lid = lid;
        if (locked) { chest.coins = new Vector2Int(40, 70); chest.powerUpChance = 0.6f; chest.potionChance = 0.6f; }
    }

    static void MakeBarrel(Vector3 p)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Barrel";
        go.transform.SetParent(entities);
        go.transform.position = p + new Vector3(0, 0.55f, 0);
        go.transform.localScale = new Vector3(0.8f, 0.55f, 0.8f);
        go.GetComponent<Renderer>().sharedMaterial = GameAssets.Textured("BarrelWood", "dark_wooden_planks", new Vector2(2, 1), new Color(1f, 0.85f, 0.7f));
        go.AddComponent<Breakable>();
    }

    static void MakeBrazier(Vector3 p, int r, int c)
    {
        var rootT = new GameObject("Brazier").transform;
        rootT.SetParent(entities);
        rootT.SetPositionAndRotation(p, FacingOpen(current.map, r, c));
        GameAssets.Child(rootT, PrimitiveType.Cylinder, "Stand", new Vector3(0, 0.5f, 0), new Vector3(0.3f, 0.5f, 0.3f), GameAssets.DarkIron, true);
        GameAssets.Child(rootT, PrimitiveType.Cylinder, "Bowl", new Vector3(0, 1.05f, 0), new Vector3(1f, 0.12f, 1f), GameAssets.DarkIron, false);
        var fire = GameAssets.Child(rootT, PrimitiveType.Sphere, "Fire", new Vector3(0, 1.3f, 0), new Vector3(0.6f, 0.5f, 0.6f),
            GameAssets.Solid("BrazierFire", new Color(1f, 0.5f, 0.1f), new Color(1f, 0.45f, 0.1f) * 8f), false);
        var light = new GameObject("FireLight").AddComponent<Light>();
        light.transform.SetParent(rootT, false);
        light.transform.localPosition = new Vector3(0, 1.8f, 0);
        light.color = new Color(1f, 0.55f, 0.2f); light.range = 10f; light.intensity = 3.5f;
        light.gameObject.AddComponent<TorchFlicker>();
        var spawn = new GameObject("Respawn").transform;
        spawn.SetParent(rootT, false);
        spawn.localPosition = new Vector3(0, 0, 0.5f);
        var b = rootT.gameObject.AddComponent<Brazier>();
        b.checkpointId = current.scene + "_" + r + "_" + c;
        b.fireLight = light;
        b.fireEffect = fire;
        b.respawnPoint = spawn;
        var col = rootT.gameObject.AddComponent<BoxCollider>();
        col.isTrigger = true; col.center = new Vector3(0, 1, 0); col.size = new Vector3(2, 2, 2);
        // Once freed in the Prison, Brann stands guard by every brazier of the later levels.
        if (current.player && current.scene != GameFlow.Prison) MakeBrannGuard(rootT);
    }

    static GameObject MakeBrannModel(Vector3 pos, Quaternion rot, out CutsceneActor actor)
    {
        actor = Friend("Brann", "Brann", "Cutscene", 1.95f, new Color(0.55f, 0.32f, 0.22f), pos, rot, out var model);
        GameAssets.AttachSword(model, 1.15f, GameAssets.Steel, GameAssets.DarkIron);
        return actor.gameObject;
    }

    static void MakeBrannGuard(Transform brazier)
    {
        Vector3 pos = brazier.position + brazier.right * 1.8f + brazier.forward * 0.4f;
        var go = MakeBrannModel(pos, brazier.rotation, out _);
        go.name = "Brann (guard)";
        go.AddComponent<BrannGuard>();
    }

    /// <summary>
    /// Brann's cell at the 'b' cell (Prison, beside the exit): bars on the west side, a lifting cell door
    /// on Brann's row, Brann sitting on a crate. The exit stays shut until he is free.
    /// </summary>
    static void BuildBrannCell()
    {
        if (!brannCell.HasValue) return;
        var (r, c) = brannCell.Value;
        Vector3 seat = CellPos(r, c);
        Vector3 west = Vector3.left;
        float barX = CellPos(r, c - 1).x - Cell / 2f;   // west edge of the cell block
        // Fixed bars on the row above, the cell door on Brann's row.
        Vector3 fixedC = new Vector3(barX, 0, CellPos(r - 1, c).z);
        for (float z = fixedC.z - Cell / 2f + 0.16f; z < fixedC.z + Cell / 2f; z += 0.32f)
            Box(geo, "CellBar", new Vector3(barX, 1.8f, z), new Vector3(0.06f, 3.6f, 0.06f), GameAssets.DarkIron);
        Box(geo, "CellRail", new Vector3(barX, 3.4f, fixedC.z), new Vector3(0.1f, 0.1f, Cell), GameAssets.DarkIron);
        Box(geo, "CellLintel", new Vector3(barX, 4.3f, CellPos(r, c).z + Cell / 2f), new Vector3(0.3f, 1.4f, Cell * 2f), GameAssets.DarkIron);

        var door = new GameObject("BrannCellDoor").transform;
        door.SetParent(entities);
        door.SetPositionAndRotation(new Vector3(barX, 0, seat.z), Quaternion.LookRotation(west));
        for (float x = -Cell / 2f + 0.16f; x < Cell / 2f; x += 0.32f)
        {
            var bar = Box(door, "Bar", door.TransformPoint(new Vector3(x, 1.8f, 0)), new Vector3(0.06f, 3.6f, 0.06f), GameAssets.DarkIron, false);
            bar.transform.localRotation = Quaternion.identity;
        }
        foreach (float y in new[] { 0.3f, 3.4f })
        {
            var rail = Box(door, "Rail", door.TransformPoint(new Vector3(0, y, 0)), new Vector3(Cell - 0.1f, 0.1f, 0.1f), GameAssets.DarkIron, false);
            rail.transform.localRotation = Quaternion.identity;
        }
        var lockBox = Box(door, "Lock", door.TransformPoint(new Vector3(-Cell / 2f + 0.5f, 1.3f, 0.06f)), new Vector3(0.25f, 0.3f, 0.12f), GameAssets.Gold, false);
        lockBox.transform.localRotation = Quaternion.identity;
        var doorCol = door.gameObject.AddComponent<BoxCollider>();
        doorCol.center = new Vector3(0, 1.8f, 0); doorCol.size = new Vector3(Cell, 3.6f, 0.25f);

        // Brann, sitting on a crate and facing the bars.
        Quaternion faceBars = Quaternion.LookRotation(west);
        Box(geo, "BrannCrate", seat - west * 0.38f + Vector3.up * 0.22f, new Vector3(0.6f, 0.44f, 0.6f),
            GameAssets.Solid("CrateWood", new Color(0.36f, 0.25f, 0.15f)));
        Box(geo, "BrannStraw", seat + new Vector3(0.6f, 0.03f, 1.2f), new Vector3(1.6f, 0.06f, 2.4f), GameAssets.Solid("Straw", new Color(0.45f, 0.38f, 0.2f)), false);
        MakeBrannModel(seat, faceBars, out var brann);
        var light = new GameObject("BrannCellLight").AddComponent<Light>();
        light.transform.SetParent(entities);
        light.transform.position = seat + new Vector3(0, 3f, 1.5f);
        light.color = new Color(1f, 0.6f, 0.3f); light.range = 8f; light.intensity = 2f; light.shadows = LightShadows.None;

        var cell = door.gameObject.AddComponent<BrannCell>();
        cell.brann = brann;
        cell.waitSpot = Marker("BrannWait", CellPos(r, c - 4) + new Vector3(0.6f, 0, 0), CellPos(r - 1, c - 3));
        cell.lines = new[]
        {
            "Brann: Kael! By the old gods... I thought that brute had cracked your skull for good.",
            "Kael: He nearly did. Hold still - there. You're out.",
            "Brann: Gorrik threw me in here after the blast. I heard the whole fight through the wall. With your bare fists, Kael?",
            "Kael: Mostly. Where are Lyra and Elric?",
            "Brann: The dead dragged Lyra down towards the crypt - to their Priestess, they said. Elric I never saw.",
            "Kael: Then we go down after them.",
            "Brann: My leg's half broken, I'd only slow you in the tunnels. But I can still swing a sword.",
            "Brann: Light the braziers. Wherever you rest, I'll be there to guard your back. Nothing gets past me twice.",
            "Kael: Deal. Stay alive, big man.",
        };
        Hint(r, c - 3, 1, "Someone is calling from the cell. Press {Interact} at the bars to free him.");

        var exit = entities.GetComponentInChildren<LevelExit>();
        if (exit != null)
        {
            exit.requiredFlag = StoryFlags.BrannFreed;
            exit.lockedMessage = "You can't leave Brann behind - free him from his cell.";
        }
    }

    static void MakeExit(Vector3 p)
    {
        var rootT = new GameObject("Exit").transform;
        rootT.SetParent(entities);
        rootT.position = p;
        var stone = GameAssets.Textured("ExitStone", "castle_wall_slates", new Vector2(1, 2), Color.white);
        GameAssets.Child(rootT, PrimitiveType.Cube, "ArchL", new Vector3(-1.5f, 1.75f, 0), new Vector3(0.6f, 3.5f, 0.6f), stone, true);
        GameAssets.Child(rootT, PrimitiveType.Cube, "ArchR", new Vector3(1.5f, 1.75f, 0), new Vector3(0.6f, 3.5f, 0.6f), stone, true);
        GameAssets.Child(rootT, PrimitiveType.Cube, "ArchTop", new Vector3(0, 3.7f, 0), new Vector3(3.6f, 0.5f, 0.6f), stone, false);
        GameAssets.Child(rootT, PrimitiveType.Cube, "Portal", new Vector3(0, 1.75f, 0), new Vector3(2.4f, 3.4f, 0.05f),
            GameAssets.Solid("PortalLight", new Color(0.9f, 0.8f, 0.5f), new Color(1f, 0.85f, 0.5f) * 3f), false);
        var l = new GameObject("ExitLight").AddComponent<Light>();
        l.transform.SetParent(rootT, false);
        l.transform.localPosition = new Vector3(0, 2, -1);
        l.color = new Color(1f, 0.85f, 0.55f); l.range = 10; l.intensity = 3;
        var col = rootT.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 1.5f, 0); col.size = new Vector3(2.6f, 3f, 1.5f);
        rootT.gameObject.AddComponent<LevelExit>();
    }

    static void MakeHazard(Vector3 p, Hazard.Kind kind)
    {
        var rootT = new GameObject(kind.ToString()).transform;
        rootT.SetParent(entities);
        rootT.position = p;
        var col = rootT.gameObject.AddComponent<BoxCollider>();
        col.isTrigger = true;
        var hz = rootT.gameObject.AddComponent<Hazard>();
        hz.kind = kind;
        if (kind == Hazard.Kind.Spikes)
        {
            col.center = new Vector3(0, 0.5f, 0); col.size = new Vector3(Cell - 0.4f, 1f, Cell - 0.4f);
            GameAssets.Child(rootT, PrimitiveType.Cube, "Plate", new Vector3(0, 0.02f, 0), new Vector3(Cell - 0.2f, 0.04f, Cell - 0.2f), GameAssets.DarkIron, false);
            var spikes = new GameObject("Spikes").transform;
            spikes.SetParent(rootT, false);
            for (float x = -1.6f; x <= 1.6f; x += 0.4f)
                for (float z = -1.6f; z <= 1.6f; z += 0.4f)
                    GameAssets.Child(spikes, PrimitiveType.Cube, "Spike", new Vector3(x, 0.3f, z), new Vector3(0.06f, 0.6f, 0.06f), GameAssets.Steel, false)
                        .transform.localRotation = Quaternion.Euler(0, 45, 0);
            hz.spikesVisual = spikes;
            hz.damage = 18f;
        }
        else if (kind == Hazard.Kind.PoisonWater)
        {
            col.center = new Vector3(0, 0.3f, 0); col.size = new Vector3(Cell, 0.6f, Cell);
            GameAssets.Child(rootT, PrimitiveType.Cube, "Water", new Vector3(0, 0.03f, 0), new Vector3(Cell, 0.05f, Cell),
                GameAssets.Solid("PoisonWater", new Color(0.12f, 0.3f, 0.1f), new Color(0.15f, 0.55f, 0.1f) * 0.6f, 0.95f), false);
            hz.damage = 4f; hz.damageInterval = 0.7f; hz.slowMultiplier = 0.5f;
        }
        else
        {
            col.center = new Vector3(0, 1f, 0); col.size = new Vector3(Cell, 2f, 1.2f);
            var pivot = new GameObject("BladePivot").transform;
            pivot.SetParent(rootT, false);
            pivot.localPosition = new Vector3(0, 4.6f, 0);
            GameAssets.Child(pivot, PrimitiveType.Cube, "Arm", new Vector3(0, -1.8f, 0), new Vector3(0.1f, 3.6f, 0.1f), GameAssets.DarkIron, false);
            GameAssets.Child(pivot, PrimitiveType.Cube, "Blade", new Vector3(0, -3.8f, 0), new Vector3(1.6f, 0.5f, 0.06f), GameAssets.Steel, false);
            hz.bladePivot = pivot;
            hz.damage = 22f; hz.knockback = 2f; hz.damageInterval = 0.8f;
        }
    }

    /// <summary>A stepped dais with a high-backed gold throne, facing -X (towards the arena gate).</summary>
    static void BuildThrone(Vector3 basePos)
    {
        var root = new GameObject("Throne").transform;
        root.SetParent(entities, false);
        root.position = basePos;
        var stone = GameAssets.Textured("ThroneStone", "marble_01", new Vector2(1, 1), new Color(0.35f, 0.33f, 0.36f), 0.5f);
        var gold = GameAssets.Solid("ThroneGold", new Color(0.55f, 0.4f, 0.14f), new Color(0.05f, 0.03f, 0f), 0.75f, 1f);
        var velvet = GameAssets.Solid("ThroneVelvet", new Color(0.32f, 0.03f, 0.06f), null, 0.15f);
        var P = PrimitiveType.Cube;
        GameAssets.Child(root, P, "Dais1", new Vector3(0, 0.15f, 0), new Vector3(5f, 0.3f, 5.5f), stone, true);
        GameAssets.Child(root, P, "Dais2", new Vector3(0.4f, 0.45f, 0), new Vector3(3.8f, 0.3f, 4.2f), stone, true);
        GameAssets.Child(root, P, "Carpet", new Vector3(-3.5f, 0.02f, 0), new Vector3(5f, 0.04f, 1.6f), velvet, false);
        GameAssets.Child(root, P, "Seat", new Vector3(0.6f, 1.05f, 0), new Vector3(1.6f, 0.9f, 2f), gold, true);
        GameAssets.Child(root, P, "Cushion", new Vector3(0.5f, 1.55f, 0), new Vector3(1.4f, 0.15f, 1.7f), velvet, false);
        GameAssets.Child(root, P, "Back", new Vector3(1.35f, 2.9f, 0), new Vector3(0.3f, 4f, 2f), gold, true);
        GameAssets.Child(root, P, "BackPanel", new Vector3(1.18f, 2.7f, 0), new Vector3(0.06f, 2.6f, 1.4f), velvet, false);
        GameAssets.Child(root, P, "ArmL", new Vector3(0.5f, 1.85f, 1.05f), new Vector3(1.5f, 0.25f, 0.25f), gold, false);
        GameAssets.Child(root, P, "ArmR", new Vector3(0.5f, 1.85f, -1.05f), new Vector3(1.5f, 0.25f, 0.25f), gold, false);
        GameAssets.Child(root, PrimitiveType.Cylinder, "PostL", new Vector3(-0.15f, 1.35f, 1.05f), new Vector3(0.22f, 0.5f, 0.22f), gold, false);
        GameAssets.Child(root, PrimitiveType.Cylinder, "PostR", new Vector3(-0.15f, 1.35f, -1.05f), new Vector3(0.22f, 0.5f, 0.22f), gold, false);
        GameAssets.Child(root, PrimitiveType.Sphere, "FinialL", new Vector3(1.35f, 5.05f, 0.85f), Vector3.one * 0.35f, gold, false);
        GameAssets.Child(root, PrimitiveType.Sphere, "FinialR", new Vector3(1.35f, 5.05f, -0.85f), Vector3.one * 0.35f, gold, false);
        var crest = GameAssets.Child(root, P, "Crest", new Vector3(1.35f, 5.2f, 0), Vector3.one * 0.5f, gold, false);
        crest.transform.localRotation = Quaternion.Euler(45, 0, 0);
        foreach (int side in new[] { 1, -1 })
        {
            GameAssets.Child(root, PrimitiveType.Cylinder, "Pillar", new Vector3(1f, 2.5f, side * 3.2f), new Vector3(0.6f, 2.5f, 0.6f), stone, true);
            var bowl = GameAssets.Child(root, PrimitiveType.Cylinder, "Brazier", new Vector3(1f, 5.1f, side * 3.2f), new Vector3(0.9f, 0.12f, 0.9f), gold, false);
            var l = new GameObject("ThroneFire").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(1f, 5.6f, side * 3.2f);
            l.type = LightType.Point; l.range = 9f; l.intensity = 2.6f; l.color = new Color(1f, 0.55f, 0.25f);
            l.gameObject.AddComponent<TorchFlicker>();
        }
    }
}

#endif
