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
    [Tooltip("World-space trigger height, centered on the Finish marker. Completion also checks horizontal progress at any altitude.")]
    [SerializeField, Min(12f)] private float finishLineHeight = 2000f;

    private void Awake()
    {
        if (terrainData == null || terrainData.Finish == null) return;
        if (terrainData.Finish is BoxCollider2D trigger)
        {
            Vector2 size = trigger.size;
            size.y = Mathf.Max(size.y, finishLineHeight / Mathf.Max(.001f, Mathf.Abs(trigger.transform.lossyScale.y)));
            trigger.size = size;
            trigger.offset = new Vector2(trigger.offset.x, 0f);
        }
        if (finishLineSprite == null) return;
        var visual = terrainData.Finish.GetComponentInChildren<FinishLineVisual>(true);
        if (visual == null)
        {
            var host = new GameObject("Finish line artwork");
            host.transform.SetParent(terrainData.Finish.transform, false);
            visual = host.AddComponent<FinishLineVisual>();
        }
        visual.Initialize(terrainData.Finish, finishLineSprite, finishLineWidth);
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
