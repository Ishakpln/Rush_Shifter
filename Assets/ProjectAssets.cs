using System;
using UnityEngine;

// Loaded through Player Settings > Preloaded Assets. References survive asset
// moves and are included in builds without requiring Resources folder names.
[CreateAssetMenu(menuName = "Project Shift/Project Assets")]
public sealed class ProjectAssets : ScriptableObject
{
    [Header("Rendering")]
    [SerializeField] private Shader spriteUnlit;
    [SerializeField] private Shader vehiclePaper;
    [SerializeField] private Shader vehicleFragments;
    [SerializeField] private Shader vehicleCollapse;
    [SerializeField] private Shader garagePreview;
    [SerializeField] private Shader backgroundComposite;
    [Header("Garage")]
    [SerializeField] private GarageWaterPool garageWaterPool;
    [Tooltip("Garage popup options. IDs keep the saved choice stable when entries are reordered.")]
    [SerializeField] private GarageSelection.Style[] garages = Array.Empty<GarageSelection.Style>();
    [Header("Airborne wind")]
    [SerializeField] private VehicleWindSettings airborneWind;
    [Header("Shift styles (IDs preserve the saved selection)")]
    [SerializeField] private VehicleTransitionSelection.Style[] transitionStyles = Array.Empty<VehicleTransitionSelection.Style>();

    private static ProjectAssets current;
    private void OnEnable() => current = this;
    private void OnDisable() { if (current == this) current = null; }
    public static ProjectAssets Current
    {
        get
        {
            if (current != null) return current;
#if UNITY_EDITOR
            string[] matches = UnityEditor.AssetDatabase.FindAssets("t:" + nameof(ProjectAssets));
            if (matches.Length == 1)
                current = UnityEditor.AssetDatabase.LoadAssetAtPath<ProjectAssets>(UnityEditor.AssetDatabase.GUIDToAssetPath(matches[0]));
#endif
            if (current == null)
                throw new InvalidOperationException("Assign Project Assets in Player Settings > Preloaded Assets.");
            return current;
        }
    }

    private T Required<T>(T value, string field) where T : UnityEngine.Object => value != null ? value
        : throw new InvalidOperationException("Assign " + field + " in " + name + ".");
    public Shader SpriteUnlit => Required(spriteUnlit, nameof(spriteUnlit));
    public Shader VehiclePaper => Required(vehiclePaper, nameof(vehiclePaper));
    public Shader VehicleFragments => Required(vehicleFragments, nameof(vehicleFragments));
    public Shader VehicleCollapse => Required(vehicleCollapse, nameof(vehicleCollapse));
    public Shader GaragePreview => Required(garagePreview, nameof(garagePreview));
    public Shader BackgroundComposite => Required(backgroundComposite, nameof(backgroundComposite));
    public GarageWaterPool GarageWaterPool => Required(garageWaterPool, nameof(garageWaterPool));
    public GarageSelection.Style[] Garages => garages;
    public VehicleWindSettings AirborneWind => airborneWind;
    public VehicleTransitionSelection.Style[] TransitionStyles => transitionStyles;
}
