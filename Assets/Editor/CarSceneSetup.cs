#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CarSceneSetup
{
    private const string ScenePath = "Assets/3D screen.unity";
    private const string CarName = "car1";
    private const string ModelPath = "Assets/car1.fbx";
    private static bool settingUp;

    static CarSceneSetup()
    {
        EditorApplication.delayCall += SetupCar;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == ScenePath) EditorApplication.delayCall += SetupCar;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += SetupCar;
    }

    private static void SetupCar()
    {
        if (settingUp || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) return;

        SurvivalPlayerController player = Object.FindFirstObjectByType<SurvivalPlayerController>();
        if (player == null) return;

        GameObject car = GameObject.Find(CarName);
        if (car == null)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) return;
            settingUp = true;
            try
            {
                car = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (car == null) return;
                car.name = CarName;
                car.transform.SetPositionAndRotation(
                    player.transform.position - player.transform.right * 3.6f + player.transform.forward * 0.2f,
                    player.transform.rotation);
                NormalizeModel(car);
            }
            finally { settingUp = false; }
        }

        if (car.GetComponent<CarRideController>() != null) return;
        settingUp = true;
        try
        {
            AddDriverSeat(car);
            AddCollider(car);
            car.AddComponent<CarRideController>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Configured car1 for driving in the main town scene.");
        }
        finally { settingUp = false; }
    }

    private static void NormalizeModel(GameObject car)
    {
        Bounds bounds = CalculateBounds(car);
        if (bounds.size.sqrMagnitude < 0.001f) return;
        bool lengthRunsAcrossX = bounds.size.x > bounds.size.z;
        car.transform.rotation = Quaternion.Euler(0f, car.transform.eulerAngles.y + (lengthRunsAcrossX ? 90f : 0f), 0f);
        bounds = CalculateBounds(car);
        float horizontalLength = Mathf.Max(bounds.size.x, bounds.size.z);
        float scaleFactor = 4.4f / Mathf.Max(0.01f, horizontalLength);
        car.transform.localScale *= scaleFactor;
        bounds = CalculateBounds(car);
        car.transform.position += new Vector3(car.transform.position.x - bounds.center.x,
            car.transform.position.y - bounds.min.y, car.transform.position.z - bounds.center.z);
    }

    private static void AddDriverSeat(GameObject car)
    {
        Transform seat = car.transform.Find("Driver Seat");
        if (seat != null) return;
        Bounds bounds = CalculateBounds(car);
        seat = new GameObject("Driver Seat").transform;
        seat.SetParent(car.transform, true);
        seat.position = bounds.center + Vector3.up * (bounds.extents.y * 0.02f) + car.transform.forward * (bounds.extents.z * 0.12f);
        seat.rotation = car.transform.rotation;
    }

    private static void AddCollider(GameObject car)
    {
        if (car.GetComponentInChildren<Collider>(true) != null) return;
        Bounds bounds = CalculateBounds(car);
        BoxCollider collider = car.AddComponent<BoxCollider>();
        collider.center = car.transform.InverseTransformPoint(bounds.center);
        Vector3 scale = car.transform.lossyScale;
        collider.size = new Vector3(bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
            bounds.size.z / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, new Vector3(2f, 1.5f, 4f));
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
#endif
