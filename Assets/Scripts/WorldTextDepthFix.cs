using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Ensures world-space TextMesh labels are hidden behind opaque scene geometry.</summary>
internal static class WorldTextDepthFix
{
    private static readonly Dictionary<Material, Material> MaterialCache = new Dictionary<Material, Material>();
    private static Material depthTestTemplate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ApplyToLoadedScene()
    {
        ApplyToAllLabels();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToAllLabels();
    }

    private static void ApplyToAllLabels()
    {
        TextMesh[] labels = Object.FindObjectsOfType<TextMesh>(true);
        foreach (TextMesh label in labels)
        {
            if (label == null || label.font == null)
                continue;

            Renderer labelRenderer = label.GetComponent<Renderer>();
            Material source = label.font.material;
            if (labelRenderer == null || source == null)
                continue;

            if (!MaterialCache.TryGetValue(source, out Material depthMaterial) || depthMaterial == null)
            {
                if (depthTestTemplate == null)
                    depthTestTemplate = Resources.Load<Material>("WorldTextDepthTest");

                if (depthTestTemplate == null)
                {
                    Debug.LogError("WorldTextDepthTest material is missing from Assets/Resources.");
                    return;
                }

                depthMaterial = new Material(depthTestTemplate)
                {
                    name = source.name + " (Depth Tested)"
                };
                depthMaterial.mainTexture = source.mainTexture;
                MaterialCache[source] = depthMaterial;
            }

            labelRenderer.sharedMaterial = depthMaterial;
        }
    }
}
