using UnityEngine;

// Stable identifiers keep saved choices independent of card order and display names.
public static class VehicleTransitionSelection
{
    private const string PreferenceKey = "VehicleTransition.Style";
    [System.Serializable]
    public sealed class Style
    {
        public string Id, Name;
        [TextArea] public string Description;
        [SerializeField] private VehicleTransition prefab;
        public Style(string id, string name, string description, VehicleTransition prefab)
        { Id = id; Name = name; Description = description; this.prefab = prefab; }
        public VehicleTransition Load() => prefab;
    }

    public static Style[] Styles => ProjectAssets.Current.TransitionStyles;

    public static int SelectedIndex
    {
        get
        {
            if (Styles.Length == 0) return 0;
            string saved = PlayerPrefs.GetString(PreferenceKey, Styles[0].Id);
            for (int i = 0; i < Styles.Length; i++) if (Styles[i].Id == saved) return i;
            return 0;
        }
    }

    public static void Select(int index)
    {
        if (index < 0 || index >= Styles.Length || Styles[index].Load() == null) return;
        PlayerPrefs.SetString(PreferenceKey, Styles[index].Id);
        PlayerPrefs.Save();
    }

    public static VehicleTransition LoadSelected(VehicleTransition fallback = null)
    {
        string saved = PlayerPrefs.GetString(PreferenceKey, "");
        foreach (Style style in Styles)
            if (style.Id == saved && style.Load() is VehicleTransition effect) return effect;
        return fallback != null ? fallback : Styles.Length > 0 ? Styles[0].Load() : null;
    }
}
