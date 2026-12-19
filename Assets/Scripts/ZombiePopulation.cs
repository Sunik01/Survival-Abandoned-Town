using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Places the scene's zombie model on open ground when the town loads.</summary>
public sealed class ZombiePopulation : MonoBehaviour
{
    private const int CityCount = 40;
    private const int WildernessCount = 30;
    private const float PlayerExclusionDistance = 50f;

    private static readonly string[] CityGrounds =
    {
        "Town Ground", "Outer District Ground", "East Square Ground",
        "West Square Ground", "Rear Square Ground"
    };

    private static readonly string[] WildernessGrounds =
    {
        "West Meadow", "East Meadow", "North Meadow", "South Meadow",
        "Northern Wilderness Ground", "Far Northern Wilderness Ground",
        "Southern Wilderness Ground", "Far Southern Wilderness Ground",
        "Eastern Wilderness Ground", "Western Wilderness Ground"
    };

    private readonly List<Bounds> structures = new List<Bounds>();
    private readonly List<Vector3> occupied = new List<Vector3>();
    private Vector3 playerSpawnPosition;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "3D screen") return;

        ZombieChaser template = null;
        foreach (ZombieChaser zombie in FindObjectsByType<ZombieChaser>(FindObjectsSortMode.None))
        {
            if (zombie.gameObject.scene == scene)
            {
                template = zombie;
                break;
            }
        }
        if (template == null) return;

        // Keep the existing model as a hidden source for all instances.
        template.gameObject.SetActive(false);
        GameObject population = new GameObject("Random Zombie Population");
        SceneManager.MoveGameObjectToScene(population, scene);
        ZombiePopulation spawner = population.AddComponent<ZombiePopulation>();
        spawner.Populate(template.gameObject);
    }

    private void Populate(GameObject template)
    {
        SurvivalPlayerController player = null;
        foreach (SurvivalPlayerController candidate in FindObjectsByType<SurvivalPlayerController>(FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene == gameObject.scene)
            {
                player = candidate;
                break;
            }
        }
        // Never place zombies if the player's starting position is unavailable.
        if (player == null) return;
        playerSpawnPosition = player.transform.position;

        foreach (string groupName in new[] { "Ruined Buildings", "Sides and Rear - Square Town", "Outer Districts Expansion" })
        {
            GameObject group = GameObject.Find(groupName);
            if (group == null) continue;
            foreach (Renderer renderer in group.GetComponentsInChildren<Renderer>())
            {
                Bounds bounds = renderer.bounds;
                if (bounds.max.y > 1.8f && bounds.size.y > 1f)
                    structures.Add(bounds);
            }
        }

        Physics.SyncTransforms();
        SpawnZone(template, CityGrounds, CityCount, 7f, "City");
        SpawnZone(template, WildernessGrounds, WildernessCount, 40f, "Wilderness");
    }

    private void SpawnZone(GameObject template, string[] names, int count, float spacing, string zone)
    {
        List<Collider> grounds = new List<Collider>();
        foreach (string groundName in names)
        {
            GameObject ground = GameObject.Find(groundName);
            Collider collider = ground != null ? ground.GetComponent<Collider>() : null;
            if (collider != null) grounds.Add(collider);
        }

        // Shuffle so repeated runs distribute zombies among different regions.
        for (int i = grounds.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Collider swap = grounds[i];
            grounds[i] = grounds[j];
            grounds[j] = swap;
        }

        int placed = 0;
        for (int attempt = 0; attempt < count * 200 && grounds.Count > 0 && placed < count; attempt++)
        {
            Collider ground = grounds[attempt % grounds.Count];
            Bounds bounds = ground.bounds;
            if (bounds.size.x < 3f || bounds.size.z < 3f) continue;
            Vector3 origin = new Vector3(
                Random.Range(bounds.min.x + 1.5f, bounds.max.x - 1.5f),
                bounds.max.y + 2f,
                Random.Range(bounds.min.z + 1.5f, bounds.max.z - 1.5f));
            if (!ground.Raycast(new Ray(origin, Vector3.down), out RaycastHit hit, bounds.size.y + 4f)
                || hit.normal.y < 0.8f) continue;

            Vector3 point = hit.point;
            if (!IsOpenGround(point, spacing)) continue;

            CharacterController shape = template.GetComponent<CharacterController>();
            float rootHeight = shape != null ? shape.height * 0.5f - shape.center.y : 1f;
            GameObject instance = Instantiate(template, point + Vector3.up * (rootHeight + 0.05f),
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            instance.name = "Zombie " + zone + " " + (placed + 1);
            instance.SetActive(true);
            occupied.Add(point);
            placed++;
        }
    }

    private bool IsOpenGround(Vector3 point, float spacing)
    {
        Vector3 fromPlayer = point - playerSpawnPosition;
        if (Mathf.Abs(fromPlayer.x) <= PlayerExclusionDistance &&
            Mathf.Abs(fromPlayer.y) <= PlayerExclusionDistance &&
            Mathf.Abs(fromPlayer.z) <= PlayerExclusionDistance) return false;

        foreach (Vector3 other in occupied)
        {
            Vector2 delta = new Vector2(point.x - other.x, point.z - other.z);
            if (delta.sqrMagnitude < spacing * spacing) return false;
        }

        foreach (Bounds bounds in structures)
        {
            if (point.x >= bounds.min.x - 1f && point.x <= bounds.max.x + 1f &&
                point.z >= bounds.min.z - 1f && point.z <= bounds.max.z + 1f)
                return false;
        }

        // Reject walls, roofs, trees and other objects above the ground surface.
        if (Physics.Raycast(point + Vector3.up * 150f, Vector3.down, 149.7f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

        return !Physics.CheckCapsule(point + Vector3.up * 0.5f, point + Vector3.up * 1.6f, 0.38f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
