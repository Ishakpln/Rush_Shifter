using UnityEngine;

[DisallowMultipleComponent]
public class Level : MonoBehaviour
{
    public const int MaxVehicleSlots = 10;
    [Tooltip("Terrain child of this level, including its Start and Finish markers.")]
    [SerializeField] private TerrainData terrainData;
    [Tooltip("Backgrounds child that moves this level's background layers with parallax.")]
    [SerializeField] private Background backgrounds;
    [Header("Maximum completion time in seconds")]
    [SerializeField, Min(0.01f)] private float oneStarTime = 90f;
    [SerializeField, Min(0.01f)] private float twoStarTime = 60f;
    [SerializeField, Min(0.01f)] private float threeStarTime = 30f;
    [SerializeField, Range(1, MaxVehicleSlots)] private int slots = 2;
    [Header("Finish Line")]
    [SerializeField] private Sprite finishLineSprite;
    [SerializeField, Min(0.05f)] private float finishLineWidth = 0.7f;

    private void Awake()
    {
        if (finishLineSprite == null || terrainData == null || terrainData.Finish == null) return;
        var host = new GameObject("Finish line artwork");
        host.transform.SetParent(terrainData.Finish.transform, false);
        host.AddComponent<FinishLineVisual>().Initialize(terrainData.Finish, finishLineSprite, finishLineWidth);
    }

    public TerrainData Terrain => terrainData;
    public Background Backgrounds => backgrounds;
    public int Slots => Mathf.Clamp(slots, 1, MaxVehicleSlots);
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
        if (terrainData == null) terrainData = GetComponentInChildren<TerrainData>(true);
        if (backgrounds == null) backgrounds = GetComponentInChildren<Background>(true);
        slots = Mathf.Clamp(slots, 1, MaxVehicleSlots);
        threeStarTime = Mathf.Max(0.01f, threeStarTime);
        twoStarTime = Mathf.Max(threeStarTime, twoStarTime);
        oneStarTime = Mathf.Max(twoStarTime, oneStarTime);
    }
}
