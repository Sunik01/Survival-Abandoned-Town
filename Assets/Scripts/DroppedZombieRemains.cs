using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>A dropped stack that can be collected again with Q.</summary>
public sealed class DroppedZombieRemains : MonoBehaviour
{
    private static readonly List<DroppedZombieRemains> available = new List<DroppedZombieRemains>();
    public static IReadOnlyList<DroppedZombieRemains> Available => available;
    public int Count { get; private set; }
    public Sprite Icon { get; private set; }

    private void OnEnable() => available.Add(this);
    private void OnDisable() => available.Remove(this);

    public static void Create(Vector3 ground, int count, Sprite icon, Scene scene)
    {
        if (count <= 0) return;
        GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        SceneManager.MoveGameObjectToScene(bag, scene);
        bag.name = "Dropped Zombie Remains";
        bag.transform.position = ground + Vector3.up * 0.12f;
        bag.transform.localScale = new Vector3(0.48f, 0.24f, 0.38f);
        Collider collider = bag.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        var properties = new MaterialPropertyBlock();
        Color color = new Color(0.27f, 0.38f, 0.25f);
        properties.SetColor("_Color", color);
        properties.SetColor("_BaseColor", color);
        bag.GetComponent<Renderer>().SetPropertyBlock(properties);
        DroppedZombieRemains drop = bag.AddComponent<DroppedZombieRemains>();
        drop.Count = count;
        drop.Icon = icon;
    }

    public void Take(int amount)
    {
        Count -= Mathf.Clamp(amount, 0, Count);
        if (Count > 0) return;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
