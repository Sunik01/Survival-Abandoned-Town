#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class NaturalWildernessExpansion
{
    private const string ScenePath = "Assets/3D screen.unity";
    private const string RootName = "Natural Wilderness Expansion";
    private static bool building;

    static NaturalWildernessExpansion()
    {
        EditorApplication.delayCall += TryBuild;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == ScenePath)
            EditorApplication.delayCall += TryBuild;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += TryBuild;
    }

    private static void TryBuild()
    {
        if (building || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || GameObject.Find(RootName) != null)
            return;

        building = true;
        try
        {
            Build(scene);
        }
        finally
        {
            building = false;
        }
    }

    private static void Build(Scene scene)
    {
        Material meadow = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/OvergrownMeadow.mat");
        Material canopy = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/ForestCanopy.mat");
        Material canopyLight = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/ForestCanopyLight.mat");
        Material rock = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/WeatheredConcrete.mat");
        Material bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/DeadTreeBark.mat");
        Material trail = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/ForestTrail.mat");
        Material water = MakeMaterial("Assets/ZombieTown/NaturalWater.mat", trail, new Color(0.12f, 0.31f, 0.34f));
        Material darkWater = MakeMaterial("Assets/ZombieTown/NaturalDeepWater.mat", trail, new Color(0.055f, 0.14f, 0.17f));
        Material mossRock = MakeMaterial("Assets/ZombieTown/NaturalMossRock.mat", rock, new Color(0.27f, 0.30f, 0.25f));
        Material caveDark = MakeMaterial("Assets/ZombieTown/NaturalCaveDark.mat", bark, new Color(0.035f, 0.045f, 0.04f));
        if (meadow == null || canopy == null || rock == null || bark == null)
        {
            Debug.LogError("Natural expansion could not find the town's base materials.");
            return;
        }

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Transform rootTransform = root.transform;

        // Extend the walkable meadow beyond the existing west/east/south/north map edge.
        Cube(rootTransform, "Northern Wilderness Ground", new Vector3(0f, -0.43f, 510f), new Vector3(650f, 0.8f, 250f), meadow);
        Cube(rootTransform, "Far Northern Wilderness Ground", new Vector3(0f, -0.43f, 760f), new Vector3(650f, 0.8f, 250f), meadow);
        Cube(rootTransform, "Southern Wilderness Ground", new Vector3(0f, -0.43f, -515f), new Vector3(650f, 0.8f, 250f), meadow);
        Cube(rootTransform, "Far Southern Wilderness Ground", new Vector3(0f, -0.43f, -765f), new Vector3(650f, 0.8f, 250f), meadow);
        Cube(rootTransform, "Eastern Wilderness Ground", new Vector3(500f, -0.43f, 0f), new Vector3(300f, 0.8f, 1000f), meadow);
        Cube(rootTransform, "Western Wilderness Ground", new Vector3(-500f, -0.43f, 0f), new Vector3(300f, 0.8f, 1000f), meadow);

        BuildCreek(rootTransform, water, darkWater, mossRock);
        BuildPond(rootTransform, "East Forest Pond", new Vector3(515f, 0.01f, -300f), water, darkWater, mossRock, canopy, canopyLight, bark);
        BuildPond(rootTransform, "Northwest Spring", new Vector3(-485f, 0.01f, 430f), water, darkWater, mossRock, canopy, canopyLight, bark);
        BuildTrail(rootTransform, "Pine trail to the cave", trail, new Vector3(0f, 0.02f, 370f), new Vector3(25f, 0.02f, 625f), 5.5f);
        BuildTrail(rootTransform, "East pond trail", trail, new Vector3(360f, 0.02f, -190f), new Vector3(480f, 0.02f, -280f), 5f);
        BuildTrail(rootTransform, "Northwest spring trail", trail, new Vector3(-365f, 0.02f, 245f), new Vector3(-455f, 0.02f, 400f), 4.5f);
        BuildMountainRidge(rootTransform, mossRock, rock, caveDark);
        BuildForest(rootTransform, canopy, canopyLight, bark, meadow);
        BuildSouthRavine(rootTransform, mossRock, rock);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Added expanded wilderness with a creek, two pools, hills, cave entrance, ravine and forest trails.");
    }

    private static Material MakeMaterial(string path, Material baseMaterial, Color color)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
            return existing;
        if (baseMaterial == null)
            return null;

        Material result = new Material(baseMaterial) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        if (result.HasProperty("_Color")) result.color = color;
        AssetDatabase.CreateAsset(result, path);
        return result;
    }

    private static GameObject Primitive(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material, bool solid = true)
    {
        GameObject item = GameObject.CreatePrimitive(type);
        item.name = name;
        item.transform.SetParent(parent, false);
        item.transform.position = position;
        item.transform.localScale = scale;
        Renderer renderer = item.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        if (!solid)
        {
            Collider collider = item.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }
        return item;
    }

    private static GameObject Cube(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool solid = true)
    {
        return Primitive(parent, PrimitiveType.Cube, name, position, scale, material, solid);
    }

    private static void BuildCreek(Transform root, Material water, Material deepWater, Material rock)
    {
        Transform creek = new GameObject("Rill - winding creek and rocky banks").transform;
        creek.SetParent(root, false);
        Vector3[] bends =
        {
            new Vector3(390f, 0.02f, 500f), new Vector3(435f, 0.02f, 440f),
            new Vector3(405f, 0.02f, 375f), new Vector3(470f, 0.02f, 310f),
            new Vector3(510f, 0.02f, 230f), new Vector3(465f, 0.02f, 145f),
            new Vector3(530f, 0.02f, 60f), new Vector3(495f, 0.02f, -25f),
            new Vector3(555f, 0.02f, -105f), new Vector3(515f, 0.02f, -205f),
            new Vector3(565f, 0.02f, -315f), new Vector3(520f, 0.02f, -420f)
        };
        for (int i = 0; i < bends.Length - 1; i++)
        {
            Vector3 delta = bends[i + 1] - bends[i];
            GameObject segment = Cube(creek, "Creek water segment", (bends[i] + bends[i + 1]) * 0.5f, new Vector3(13f, 0.14f, delta.magnitude + 5f), (i % 3 == 0 ? deepWater : water), false);
            segment.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
            if (i % 2 == 0)
            {
                Vector3 side = Vector3.Cross(delta.normalized, Vector3.up).normalized * 10f;
                Rock(creek, "Creekside boulder", bends[i] + side + Vector3.up * 1.1f, new Vector3(4f, 2.5f, 3f), rock, (i + 21) * 13);
                Rock(creek, "Creekside boulder", bends[i] - side + Vector3.up * 0.9f, new Vector3(3.5f, 2f, 2.5f), rock, (i + 17) * 9);
            }
        }
    }

    private static void BuildTrail(Transform root, string name, Material trail, Vector3 from, Vector3 to, float width)
    {
        Vector3 delta = to - from;
        GameObject path = Cube(root, name, (from + to) * 0.5f, new Vector3(width, 0.08f, delta.magnitude), trail, false);
        path.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
    }

    private static void BuildPond(Transform root, string name, Vector3 center, Material water, Material deepWater, Material rock, Material canopy, Material canopyLight, Material bark)
    {
        Transform pond = new GameObject(name).transform;
        pond.SetParent(root, false);
        Primitive(pond, PrimitiveType.Sphere, "Still water", center, new Vector3(76f, 0.32f, 58f), deepWater, false);
        Primitive(pond, PrimitiveType.Sphere, "Shallow water edge", center + new Vector3(0f, 0.035f, 0f), new Vector3(68f, 0.35f, 50f), water, false);
        for (int i = 0; i < 18; i++)
        {
            float angle = i * Mathf.PI * 2f / 18f;
            Vector3 position = center + new Vector3(Mathf.Cos(angle) * 42f, 0.8f, Mathf.Sin(angle) * 32f);
            Rock(pond, "Pond edge stone", position, new Vector3(4.5f, 2.2f, 3.6f), rock, i * 29 + 3);
        }
        for (int i = 0; i < 9; i++)
        {
            float angle = i * 2.399f;
            Vector3 position = center + new Vector3(Mathf.Cos(angle) * (50f + (i % 3) * 8f), 0f, Mathf.Sin(angle) * (38f + (i % 2) * 7f));
            BuildTree(pond, "Pondside tree", position, 0.9f + (i % 4) * 0.12f, canopy, canopyLight, bark);
        }
    }

    private static void BuildMountainRidge(Transform root, Material rock, Material lightRock, Material caveDark)
    {
        Transform ridge = new GameObject("North Ridge - mountains and cave").transform;
        ridge.SetParent(root, false);
        Vector3[] peaks =
        {
            new Vector3(-270f, 26f, 720f), new Vector3(-160f, 36f, 745f),
            new Vector3(-75f, 28f, 735f), new Vector3(150f, 33f, 745f),
            new Vector3(265f, 27f, 725f), new Vector3(370f, 22f, 700f)
        };
        for (int i = 0; i < peaks.Length; i++)
        {
            Rock(ridge, "Ridge mountain", peaks[i], new Vector3(155f + (i % 2) * 25f, 64f + (i % 3) * 8f, 105f + (i % 2) * 15f), i % 2 == 0 ? rock : lightRock, i * 71 + 5);
            Rock(ridge, "Upper ridge outcrop", peaks[i] + new Vector3((i % 2 == 0 ? 25f : -30f), 48f, 12f), new Vector3(62f, 54f, 58f), lightRock, i * 43 + 2);
        }

        // A visible cave mouth with a short, walkable dark passage through the ridge gap.
        Cube(ridge, "Cave interior floor", new Vector3(25f, 0.12f, 663f), new Vector3(26f, 0.25f, 54f), rock);
        Cube(ridge, "Cave shadow", new Vector3(25f, 13f, 638.5f), new Vector3(24f, 22f, 0.3f), caveDark, false);
        Cube(ridge, "Cave left wall", new Vector3(12f, 8f, 665f), new Vector3(1.2f, 16f, 52f), rock);
        Cube(ridge, "Cave right wall", new Vector3(38f, 8f, 665f), new Vector3(1.2f, 16f, 52f), rock);
        Cube(ridge, "Cave ceiling", new Vector3(25f, 17f, 665f), new Vector3(27f, 1.4f, 52f), rock);
        Rock(ridge, "Cave arch left", new Vector3(10f, 11f, 639f), new Vector3(10f, 14f, 9f), lightRock, 15);
        Rock(ridge, "Cave arch right", new Vector3(40f, 11f, 639f), new Vector3(10f, 14f, 9f), rock, 25);
        Rock(ridge, "Cave arch crown", new Vector3(25f, 24f, 639f), new Vector3(25f, 9f, 11f), lightRock, 35);
        for (int i = 0; i < 14; i++)
        {
            float z = 646f + i * 3.5f;
            Cube(ridge, "Cave floor marker", new Vector3(25f, 0.27f, z), new Vector3(13f, 0.08f, 1f), caveDark, false);
        }
    }

    private static void BuildForest(Transform root, Material canopy, Material canopyLight, Material bark, Material meadow)
    {
        Transform forest = new GameObject("Outer forest belts and clearings").transform;
        forest.SetParent(root, false);
        System.Random random = new System.Random(24681357);
        for (int i = 0; i < 145; i++)
        {
            bool north = i < 60;
            float x = (float)(random.NextDouble() * 1120.0 - 560.0);
            float z = north ? 390f + (float)random.NextDouble() * 220f : -390f - (float)random.NextDouble() * 210f;
            if (Mathf.Abs(x) < 45f && (north ? z < 470f : z > -470f)) continue;
            BuildTree(forest, "Wilderness pine", new Vector3(x, 0f, z), 0.72f + (float)random.NextDouble() * 0.75f, canopy, canopyLight, bark);
        }
        for (int i = 0; i < 92; i++)
        {
            bool east = i < 46;
            float x = east ? 370f + (float)random.NextDouble() * 245f : -370f - (float)random.NextDouble() * 245f;
            float z = (float)(random.NextDouble() * 900.0 - 450.0);
            if (east && x > 420f && z > 320f) continue;
            BuildTree(forest, "Wilderness pine", new Vector3(x, 0f, z), 0.68f + (float)random.NextDouble() * 0.72f, canopy, canopyLight, bark);
        }

        // Open clearings, low shrubs and scattered rocks break up the continuous tree line.
        Vector3[] clearings = { new Vector3(-420f, 0f, 40f), new Vector3(390f, 0f, -40f), new Vector3(-110f, 0f, 520f), new Vector3(470f, 0f, 470f), new Vector3(0f, 0f, -480f) };
        for (int c = 0; c < clearings.Length; c++)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                Vector3 pos = clearings[c] + new Vector3(Mathf.Cos(angle) * (35f + i % 3 * 9f), 1.1f, Mathf.Sin(angle) * (25f + i % 2 * 12f));
                Rock(forest, "Clearing boulder", pos, new Vector3(3.5f, 2.1f, 3f), i % 2 == 0 ? meadow : bark, c * 37 + i);
            }
        }
    }

    private static void BuildSouthRavine(Transform root, Material rock, Material lightRock)
    {
        Transform ravine = new GameObject("South ravine and overlook").transform;
        ravine.SetParent(root, false);
        Vector3[] banks =
        {
            new Vector3(-250f, 6f, -470f), new Vector3(-175f, 9f, -520f),
            new Vector3(-95f, 7f, -475f), new Vector3(-5f, 10f, -535f),
            new Vector3(95f, 7f, -485f), new Vector3(195f, 11f, -545f),
            new Vector3(285f, 7f, -490f)
        };
        for (int i = 0; i < banks.Length; i++)
        {
            Rock(ravine, "Ravine ridge", banks[i], new Vector3(90f, 23f, 46f), i % 2 == 0 ? rock : lightRock, i * 83 + 11);
        }
        Cube(ravine, "Ravine dry streambed", new Vector3(10f, -0.02f, -505f), new Vector3(520f, 0.1f, 18f), rock, false);
        for (int i = 0; i < 24; i++)
        {
            float x = -235f + i * 21f;
            float z = -505f + Mathf.Sin(i * 0.7f) * 12f;
            Rock(ravine, "Ravine floor stone", new Vector3(x, 0.25f, z), new Vector3(3f + i % 3, 1f, 2.5f), lightRock, i * 41);
        }
    }

    private static void BuildTree(Transform parent, string name, Vector3 position, float scale, Material canopy, Material canopyLight, Material bark = null)
    {
        if (canopy == null) return;
        if (bark == null) bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/ZombieTown/DeadTreeBark.mat");
        Primitive(parent, PrimitiveType.Cylinder, name + " trunk", position + Vector3.up * (4.2f * scale), new Vector3(1.2f * scale, 4.2f * scale, 1.2f * scale), bark);
        Primitive(parent, PrimitiveType.Sphere, name + " crown", position + Vector3.up * (9.3f * scale), new Vector3(7f * scale, 9f * scale, 7f * scale), canopy);
        Primitive(parent, PrimitiveType.Sphere, name + " upper crown", position + Vector3.up * (14f * scale), new Vector3(5.2f * scale, 6.5f * scale, 5.2f * scale), canopyLight != null ? canopyLight : canopy);
    }

    private static void Rock(Transform parent, string name, Vector3 position, Vector3 scale, Material material, int seed)
    {
        GameObject stone = Primitive(parent, PrimitiveType.Sphere, name, position, scale, material);
        Random.State oldState = Random.state;
        Random.InitState(seed);
        stone.transform.rotation = Quaternion.Euler(Random.Range(-14f, 14f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
        Random.state = oldState;
    }
}
#endif
