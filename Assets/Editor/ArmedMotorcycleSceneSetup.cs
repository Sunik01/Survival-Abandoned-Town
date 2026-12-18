#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class ArmedMotorcycleSceneSetup
{
    private const string ScenePath = "Assets/3D screen.unity";
    private const string MotorcycleName = "bycgun";
    private const string ModelPath = "Assets/bycgun.fbx";
    private static bool settingUp;

    static ArmedMotorcycleSceneSetup()
    {
        EditorApplication.delayCall += Setup;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == ScenePath) EditorApplication.delayCall += Setup;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Setup;
    }

    private static void Setup()
    {
        if (settingUp || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) return;
        SurvivalPlayerController player = Object.FindFirstObjectByType<SurvivalPlayerController>();
        if (player == null) return;

        GameObject motorcycle = GameObject.Find(MotorcycleName);
        if (motorcycle == null)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (modelAsset == null) return;
            motorcycle = PrefabUtility.InstantiatePrefab(modelAsset, scene) as GameObject;
            if (motorcycle == null) return;
            motorcycle.name = MotorcycleName;
            motorcycle.transform.SetPositionAndRotation(
                player.transform.position + player.transform.right * 3.1f + player.transform.forward * 1.2f,
                player.transform.rotation);
            NormalizeNewModel(motorcycle);
        }

        bool changed = false;
        BicycleRideController bicycleController = motorcycle.GetComponent<BicycleRideController>();
        if (bicycleController != null)
        {
            Object.DestroyImmediate(bicycleController);
            changed = true;
        }

        ArmedMotorcycleController controller = motorcycle.GetComponent<ArmedMotorcycleController>();
        if (controller == null)
        {
            controller = motorcycle.AddComponent<ArmedMotorcycleController>();
            changed = true;
        }

        if (motorcycle.transform.Find("Driver Seat") == null)
        {
            CreateDriverSeat(motorcycle);
            changed = true;
        }

        if (!HasMuzzle(motorcycle.transform, "Left Gun Muzzle") ||
            !HasMuzzle(motorcycle.transform, "Right Gun Muzzle"))
        {
            BuildTwinWeapons(motorcycle);
            changed = true;
        }
        if (motorcycle.GetComponentInChildren<Collider>(true) == null)
        {
            AddCollider(motorcycle);
            changed = true;
        }

        BoxCollider bodyCollider = motorcycle.GetComponent<BoxCollider>();
        if (bodyCollider != null && bodyCollider.enabled)
        {
            bodyCollider.enabled = false;
            changed = true;
        }

        if (!changed) return;
        settingUp = true;
        try
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Configured bycgun with ride controls and twin mounted guns.");
        }
        finally { settingUp = false; }
    }

    private static void CreateDriverSeat(GameObject motorcycle)
    {
        Bounds bounds = CalculateBounds(motorcycle);
        Transform seat = new GameObject("Driver Seat").transform;
        seat.SetParent(motorcycle.transform, true);
        float seatHeight = bounds.min.y + Mathf.Min(bounds.size.y * 0.42f, 0.75f);
        seat.position = bounds.center - motorcycle.transform.forward * bounds.extents.z * 0.08f;
        seat.position = new Vector3(seat.position.x, seatHeight, seat.position.z);
        seat.rotation = motorcycle.transform.rotation;
    }

    private static void NormalizeNewModel(GameObject model)
    {
        Bounds bounds = CalculateBounds(model);
        if (bounds.size.sqrMagnitude < 0.001f) return;
        bool lengthRunsAcrossX = bounds.size.x > bounds.size.z;
        model.transform.rotation = Quaternion.Euler(0f,
            model.transform.eulerAngles.y + (lengthRunsAcrossX ? 90f : 0f), 0f);
        bounds = CalculateBounds(model);
        float length = Mathf.Max(bounds.size.x, bounds.size.z);
        model.transform.localScale *= 2.8f / Mathf.Max(0.01f, length);
        bounds = CalculateBounds(model);
        model.transform.position += new Vector3(model.transform.position.x - bounds.center.x,
            model.transform.position.y - bounds.min.y, model.transform.position.z - bounds.center.z);
    }

    private static void BuildTwinWeapons(GameObject motorcycle)
    {
        Bounds bounds = CalculateBounds(motorcycle);
        Material weaponMaterial = FindBodyMaterial(motorcycle);
        float sideOffset = Mathf.Max(0.28f, bounds.extents.x * 0.72f);
        float height = Mathf.Max(0.08f, bounds.extents.y * 0.12f);
        float front = bounds.extents.z * 0.16f;
        Vector3 center = bounds.center;
        Vector3 left = center - motorcycle.transform.right * sideOffset + Vector3.up * height + motorcycle.transform.forward * front;
        Vector3 right = center + motorcycle.transform.right * sideOffset + Vector3.up * height + motorcycle.transform.forward * front;
        CreateMountedGun(motorcycle.transform, "Left Gun", left, weaponMaterial);
        CreateMountedGun(motorcycle.transform, "Right Gun", right, weaponMaterial);
    }

    private static bool HasMuzzle(Transform root, string muzzleName)
    {
        Transform[] children = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
            if (children[i].name == muzzleName) return true;
        return false;
    }

    private static void CreateMountedGun(Transform vehicle, string gunName, Vector3 worldPosition, Material material)
    {
        GameObject gun = new GameObject(gunName);
        gun.transform.SetParent(vehicle, false);
        gun.transform.localPosition = vehicle.InverseTransformPoint(worldPosition);
        gun.transform.localRotation = Quaternion.identity;

        CreateWeaponPart(gunName + " Receiver", PrimitiveType.Cube, gun.transform,
            new Vector3(0f, 0f, 0.05f), new Vector3(0.22f, 0.18f, 0.36f), material);
        CreateWeaponPart(gunName + " Barrel", PrimitiveType.Cylinder, gun.transform,
            new Vector3(0f, 0.015f, 0.38f), new Vector3(0.075f, 0.39f, 0.075f), material,
            Quaternion.Euler(90f, 0f, 0f));
        CreateWeaponPart(gunName + " Mount", PrimitiveType.Cube, gun.transform,
            new Vector3(0f, -0.13f, -0.02f), new Vector3(0.32f, 0.08f, 0.2f), material);

        Transform muzzle = new GameObject(gunName.Replace("Gun", "Gun Muzzle")).transform;
        muzzle.SetParent(gun.transform, false);
        float parentScale = Mathf.Max(0.001f, Mathf.Abs(gun.transform.lossyScale.z));
        muzzle.localPosition = new Vector3(0f, 0f, 0.78f / parentScale);
        muzzle.localRotation = Quaternion.identity;
    }

    private static GameObject CreateWeaponPart(string name, PrimitiveType shape, Transform parent,
        Vector3 worldDimensions, Vector3 worldScale, Material material, Quaternion rotation = default)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        Vector3 parentPositionScale = parent.lossyScale;
        part.transform.localPosition = new Vector3(
            worldDimensions.x / Mathf.Max(0.001f, Mathf.Abs(parentPositionScale.x)),
            worldDimensions.y / Mathf.Max(0.001f, Mathf.Abs(parentPositionScale.y)),
            worldDimensions.z / Mathf.Max(0.001f, Mathf.Abs(parentPositionScale.z)));
        part.transform.localRotation = rotation;
        Vector3 parentScale = parent.lossyScale;
        part.transform.localScale = new Vector3(worldScale.x / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
            worldScale.y / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
            worldScale.z / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null && material != null) renderer.sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        return part;
    }

    private static Material FindBodyMaterial(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i].sharedMaterial != null) return renderers[i].sharedMaterial;
        return AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
    }

    private static void AddCollider(GameObject root)
    {
        Bounds bounds = CalculateBounds(root);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = root.transform.InverseTransformPoint(bounds.center);
        Vector3 scale = root.transform.lossyScale;
        collider.size = new Vector3(bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
            bounds.size.z / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, new Vector3(1.8f, 1f, 2.8f));
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
#endif
