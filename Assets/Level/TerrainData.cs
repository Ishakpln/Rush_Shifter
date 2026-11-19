using UnityEngine;

public class TerrainData : MonoBehaviour
{
    public enum TerrainType
    {
        Grass = 0,
        Snow = 1,
        Asphalt = 2,
        None = -1
    }
    [System.Serializable]
    public struct surfaceData
    {
        public float start;
        public float end;
        public TerrainType type;
    }
    [Tooltip("Surface sections in world-space X coordinates. At a shared boundary, the next section begins.")]
    [SerializeField] private surfaceData[] surfaceDatas;
    [SerializeField] private Transform startPos;
    [SerializeField] private Collider2D finish;

    [Header("Smooth Collider")]
    [Tooltip("Maximum distance between samples on curved sections, in world units. Rebuild after changing this.")]
    [SerializeField, Min(0.02f)] private float colliderPointSpacing = 0.1f;
    [Tooltip("Move the rebuilt collider along the terrain's local Y axis to align it with the road artwork.")]
    [SerializeField] private float colliderVerticalOffset;

    public Transform StartPosition => startPos;
    public Collider2D Finish => finish;
    public float ColliderPointSpacing => colliderPointSpacing;
    public float ColliderVerticalOffset => colliderVerticalOffset;

    public bool TryGetSurface(Vector2 worldPoint, out TerrainType surface)
    {
        surface = TerrainType.None;
        if (surfaceDatas == null)
            return false;

        for (int i = 0; i < surfaceDatas.Length; i++)
        {
            surfaceData section = surfaceDatas[i];
            float left = Mathf.Min(section.start, section.end);
            float right = Mathf.Max(section.start, section.end);
            bool atLastEnd = i == surfaceDatas.Length - 1 && worldPoint.x == right;
            if (worldPoint.x >= left && (worldPoint.x < right || atLastEnd))
            {
                surface = section.type;
                return surface != TerrainType.None;
            }
        }

        return false;
    }
}
