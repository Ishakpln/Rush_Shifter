using System;
using UnityEngine;

// Save an ID so reordering the Inspector catalog does not change the selection.
public static class GarageSelection
{
    private const string PreferenceKey = "Garage.Style";
    [Serializable]
    public sealed class Style
    {
        public string Id, Name;
        public Sprite Background;
        public bool Available => !string.IsNullOrEmpty(Id) && Background != null;
    }

    public static Style[] Styles => ProjectAssets.Current.Garages;
    public static int SelectedIndex
    {
        get
        {
            string saved = PlayerPrefs.GetString(PreferenceKey, "");
            int fallback = -1;
            for (int i = 0; i < Styles.Length; i++)
            {
                if (Styles[i] == null || !Styles[i].Available) continue;
                if (fallback < 0) fallback = i;
                if (Styles[i].Id == saved) return i;
            }
            return fallback;
        }
    }

    public static Sprite Background(Sprite fallback)
    {
        int index = SelectedIndex;
        return index >= 0 ? Styles[index].Background : fallback;
    }

    public static bool Select(int index)
    {
        if (index < 0 || index >= Styles.Length || Styles[index] == null || !Styles[index].Available) return false;
        PlayerPrefs.SetString(PreferenceKey, Styles[index].Id); PlayerPrefs.Save();
        return true;
    }
}
