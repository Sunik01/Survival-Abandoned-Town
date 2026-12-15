#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class BicycleSceneSetup
{
    private const string ScenePath = "Assets/3D screen.unity";
    private const string BicycleName = "Abandoned Bicycle";
    private const string ModelPath = "Assets/byc.fbx";
    private static bool creating;

    static BicycleSceneSetup()
    {
        EditorApplication.delayCall += TryCreate;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == ScenePath) EditorApplication.delayCall += TryCreate;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TryCreate;
    }

    private static void TryCreate()
    {
        if (creating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || GameObject.Find(BicycleName) != null) return;

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        SurvivalPlayerController player = Object.FindFirstObjectByType<SurvivalPlayerController>();
        if (modelAsset == null || player == null) return;

        creating = true;
        try
        {
            GameObject bicycle = new GameObject(BicycleName);
            SceneManager.MoveGameObjectToScene(bicycle, scene);
            bicycle.transform.SetPositionAndRotation(
                player.transform.position + player.transform.right * 2.35f + player.transform.forward * 0.15f,
                player.transform.rotation);

            Transform modelParent = new GameObject("Bicycle Model").transform;
            modelParent.SetParent(bicycle.transform, false);
            GameObject model = PrefabUtility.InstantiatePrefab(modelAsset, scene) as GameObject;
            model.name = "Bike Meshes";
            model.transform.SetParent(modelParent, false);

            Bounds bounds = CalculateBounds(model);
            if (bounds.size.sqrMagnitude > 0.001f)
            {
                bool lengthRunsAcrossX = bounds.size.x > bounds.size.z;
                model.transform.localRotation = Quaternion.Euler(0f, lengthRunsAcrossX ? 90f : 0f, 0f);
                float horizontalLength = Mathf.Max(bounds.size.x, bounds.size.z);
                model.transform.localScale = Vector3.one * (1.85f / Mathf.Max(0.01f, horizontalLength));
                bounds = CalculateBounds(model);
                model.transform.position += new Vector3(
                    bicycle.transform.position.x - bounds.center.x,
                    bicycle.transform.position.y - bounds.min.y,
                    bicycle.transform.position.z - bounds.center.z);
            }

            bicycle.AddComponent<BicycleRideController>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Added the imported bicycle beside the survivor spawn.");
        }
        finally
        {
            creating = false;
        }
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
#endif
