using System.Collections.Generic;
using UnityEngine;

/// <summary>A persistent corpse that can supply one inventory item.</summary>
public sealed class ZombieCorpseLoot : MonoBehaviour
{
    [SerializeField, Min(1f)] private float lifetime = 60f;
    private static readonly List<ZombieCorpseLoot> available = new List<ZombieCorpseLoot>();
    public static IReadOnlyList<ZombieCorpseLoot> Available => available;
    public Sprite Icon { get; private set; }
    public Vector3 InteractionPosition { get; private set; }
    public bool Collected { get; private set; }

    private void OnEnable()
    {
        if (!available.Contains(this)) available.Add(this);
    }

    private void OnDisable() => available.Remove(this);

    public void Initialize(Sprite icon, Transform visual)
    {
        Icon = icon;
        Destroy(gameObject, lifetime);
        Transform body = visual != null ? visual : transform;
        Vector3 origin = transform.position;
        float groundY = origin.y - 1f;
        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(origin + Vector3.up * 2f, Vector3.down, 20f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<CharacterController>() != null ||
                hit.normal.y < 0.7f || hit.distance >= nearest) continue;
            nearest = hit.distance;
            groundY = hit.point.y;
        }

        // Lay the visual on its side and rest its lowest point on the ground.
        transform.rotation = Quaternion.FromToRotation(Vector3.up, transform.forward) * transform.rotation;
        Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            transform.position += Vector3.up * (groundY + 0.03f - bounds.min.y);
            InteractionPosition = bounds.center + Vector3.up * (groundY + 0.03f - bounds.min.y);
        }
        else
        {
            InteractionPosition = transform.position;
        }
    }

    public void MarkCollected()
    {
        if (Collected) return;
        Collected = true;
        available.Remove(this);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
