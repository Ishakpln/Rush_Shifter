using UnityEngine;

[DisallowMultipleComponent]
public class Level : MonoBehaviour
{
    [Tooltip("TerrainData belonging to this terrain prefab, including its Start and Finish markers.")]
    [SerializeField] private TerrainData terrainData;
    [Header("Maximum completion time in seconds")]
    [SerializeField, Min(0.01f)] private float oneStarTime = 90f;
    [SerializeField, Min(0.01f)] private float twoStarTime = 60f;
    [SerializeField, Min(0.01f)] private float threeStarTime = 30f;
    [SerializeField, Min(1)] private int slots = 2;

    public TerrainData Terrain => terrainData;
    public int Slots => Mathf.Max(1, slots);
    public float OneStarTime => oneStarTime;
    public float TwoStarTime => twoStarTime;
    public float ThreeStarTime => threeStarTime;

    public int GetStars(float seconds)
    {
        if (seconds <= threeStarTime) return 3;
        if (seconds <= twoStarTime) return 2;
        if (seconds <= oneStarTime) return 1;
        return 0;
    }

    private void OnValidate()
    {
        slots = Mathf.Max(1, slots);
        threeStarTime = Mathf.Max(0.01f, threeStarTime);
        twoStarTime = Mathf.Max(threeStarTime, twoStarTime);
        oneStarTime = Mathf.Max(twoStarTime, oneStarTime);
    }
}
