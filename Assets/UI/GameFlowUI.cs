using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class GameFlowUI : MonoBehaviour
{
    public enum Screen { Garage, Levels, Configuration, Gameplay, Results }

    [Header("Optional background images; red is used until assigned")]
    [SerializeField] private Sprite garageBackground;
    [SerializeField] private Sprite levelSelectionBackground;
    [SerializeField] private Sprite configurationBackground;

    private static readonly Color Green = new Color(0.05f, 0.8f, 0.25f);
    private static readonly Color Purple = new Color(0.56f, 0.1f, 1f);
    private static readonly Color Cyan = new Color(0f, 1f, 0.92f);
    private static readonly Color Yellow = new Color(1f, 0.85f, 0f);
    private static readonly KeyCode[] Keys = (KeyCode[])Enum.GetValues(typeof(KeyCode));

    private LevelSceneManager manager;
    private StageController stage;
    private Level[] levels;
    private Canvas canvas;
    private Font font;
    private readonly Dictionary<Screen, GameObject> panels = new Dictionary<Screen, GameObject>();
    private readonly Dictionary<GameObject, Dictionary<Enum, KeyCode>> bindings = new Dictionary<GameObject, Dictionary<Enum, KeyCode>>();
    private readonly Dictionary<Level, int[]> loadouts = new Dictionary<Level, int[]>();
    private readonly List<Image> garageThumbnails = new List<Image>();
    private readonly List<Image> configurationThumbnails = new List<Image>();
    private readonly List<Image> gameplaySlotImages = new List<Image>();
    private readonly Dictionary<Enum, Text> bindingLabels = new Dictionary<Enum, Text>();

    private Text garageName, configurationName, timerLabel, resultsTime, bindingTitle, bindingMessage;
    private Image garagePreview, configurationPreview;
    private Button garageStart, configurationStart, controlsButton, previousPage, nextPage;
    private RectTransform levelContainer, slotContainer, gameplaySlots, bindingRows;
    private GameObject controlsWindow;
    private readonly MenuIcon[] resultStars = new MenuIcon[3];
    private int selectedVehicleIndex, selectedLevelIndex = -1, levelPage;
    private Enum waitingForAction;
    private int waitingFrame;

    public Screen CurrentScreen { get; private set; }
    public int SelectedVehicleIndex => selectedVehicleIndex;
    public RectTransform CanvasTransform => canvas.transform as RectTransform;
    private Level SelectedLevel => selectedLevelIndex >= 0 && selectedLevelIndex < levels.Length ? levels[selectedLevelIndex] : null;
    private int VehicleCount => stage.AvailableVehicles != null ? stage.AvailableVehicles.Count : 0;

    public void Initialize(LevelSceneManager sceneManager, StageController controller, Level[] availableLevels)
    {
        manager = sceneManager;
        stage = controller;
        levels = availableLevels;
        BuildUI();
        ShowGarage();
    }

    private void Update()
    {
        if (manager == null) return;
        if (CurrentScreen == Screen.Gameplay)
        {
            int stars = manager.CurrentLevel.GetStars(manager.ElapsedTime);
            timerLabel.text = $"Time: {manager.ElapsedTime:0.00}s   Stars: {stars}/3";
            for (int i = 0; i < gameplaySlotImages.Count; i++)
                gameplaySlotImages[i].color = i == stage.CurrentVehicleIndex ? Yellow : Color.white;
        }
        if (waitingForAction == null || Time.frameCount <= waitingFrame || !Input.anyKeyDown) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelKeyCapture();
            return;
        }
        foreach (KeyCode key in Keys)
        {
            if (!Input.GetKeyDown(key)) continue;
            if (TryRebindAction(waitingForAction, key, out string message))
            {
                waitingForAction = null;
                RefreshBindingLabels();
            }
            bindingMessage.text = message;
            break;
        }
    }

    public void ShowGarage()
    {
        SetScreen(Screen.Garage);
        RefreshPreview();
    }

    public void ShowLevelSelection()
    {
        SetScreen(Screen.Levels);
        RefreshLevels();
    }

    public void SelectVehicle(int index)
    {
        if (index < 0 || index >= VehicleCount || Prototype(index) == null) return;
        selectedVehicleIndex = index;
        RefreshPreview();
    }

    public void SelectLevel(int index)
    {
        if (index < 0 || index >= levels.Length || levels[index] == null) return;
        selectedLevelIndex = index;
        Level level = SelectedLevel;
        if (!loadouts.TryGetValue(level, out int[] slots) || slots.Length != level.Slots)
        {
            slots = new int[level.Slots];
            for (int i = 0; i < slots.Length; i++) slots[i] = -1;
            if (Prototype(selectedVehicleIndex) != null) slots[0] = selectedVehicleIndex;
            loadouts[level] = slots;
        }
        SetScreen(Screen.Configuration);
        RefreshPreview();
        RefreshSlots();
    }

    public void AssignVehicle(int slotIndex, int vehicleIndex)
    {
        if (CurrentScreen != Screen.Configuration || SelectedLevel == null || Prototype(vehicleIndex) == null) return;
        int[] slots = loadouts[SelectedLevel];
        if (slotIndex < 0 || slotIndex >= slots.Length) return;
        slots[slotIndex] = vehicleIndex;
        SelectVehicle(vehicleIndex);
        RefreshSlots();
    }

    public bool StartConfiguredLevel()
    {
        if (SelectedLevel == null) return false;
        int[] assigned = loadouts[SelectedLevel];
        var prefabs = new GameObject[assigned.Length];
        var profiles = new IReadOnlyDictionary<Enum, KeyCode>[assigned.Length];
        for (int i = 0; i < assigned.Length; i++)
        {
            if (assigned[i] < 0) continue;
            prefabs[i] = stage.AvailableVehicles[assigned[i]];
            profiles[i] = Profile(assigned[i]);
        }
        return manager.StartLevel(SelectedLevel, prefabs, profiles);
    }

    public void ShowGameplay()
    {
        SetScreen(Screen.Gameplay);
        Clear(gameplaySlots);
        gameplaySlotImages.Clear();
        for (int i = 0; i < stage.RunSlots.Count; i++)
        {
            int slot = i;
            GameObject prefab = stage.RunSlots[i];
            Button button = MakeButton(gameplaySlots, "Run slot " + (i + 1), SlotRect(i, stage.RunSlots.Count),
                Color.white, "", () => stage.SelectVehicle(slot));
            button.interactable = prefab != null;
            gameplaySlotImages.Add(button.image);
            Vehicle prototype = prefab != null ? prefab.GetComponent<Vehicle>() : null;
            AddPreview(button.transform, prototype != null ? prototype.PreviewSprite : null, new Rect(0.08f, 0.2f, 0.84f, 0.75f));
            MakeText(button.transform, "Slot number", new Rect(0f, 0f, 1f, 0.26f), (i + 1).ToString(), 17, Color.black);
        }
    }

    public void ShowResults(float seconds, int stars)
    {
        SetScreen(Screen.Results);
        resultsTime.text = $"Time: {seconds:0.00}s";
        for (int i = 0; i < resultStars.Length; i++)
            resultStars[i].color = i < stars ? Yellow : new Color(0.4f, 0.4f, 0.4f);
    }

    public void OpenControls()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return;
        controlsWindow.SetActive(true);
        bindingTitle.text = prototype.DisplayName + " controls";
        Clear(bindingRows);
        bindingLabels.Clear();
        int count = prototype.AvailableActions.Count;
        for (int i = 0; i < count; i++)
        {
            Vehicle.ActionDefinition definition = prototype.AvailableActions[i];
            float height = Mathf.Min(0.23f, 1f / Mathf.Max(1, count));
            float bottom = 1f - (i + 1) * height;
            MakeText(bindingRows, definition.Name, new Rect(0f, bottom, 0.48f, height * 0.8f), definition.Name, 25, Color.black);
            Button button = MakeButton(bindingRows, definition.Name + " key", new Rect(0.52f, bottom, 0.48f, height * 0.8f),
                new Color(0.85f, 0.85f, 0.85f), "", () => BeginKeyCapture(definition.Id));
            bindingLabels[definition.Id] = button.GetComponentInChildren<Text>();
        }
        CancelKeyCapture();
    }

    public bool TryRebindAction(Enum action, KeyCode key, out string message)
    {
        message = "Choose another key. R and 1-9 are used for restart and vehicle slots.";
        if (key == KeyCode.None || key == KeyCode.Escape || key == KeyCode.R ||
            (key >= KeyCode.Alpha1 && key <= KeyCode.Alpha9) ||
            (key >= KeyCode.Keypad1 && key <= KeyCode.Keypad9) ||
            (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)) return false;
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return false;
        Dictionary<Enum, KeyCode> profile = Profile(selectedVehicleIndex);
        if (!profile.ContainsKey(action)) return false;
        foreach (Vehicle.ActionDefinition definition in prototype.AvailableActions)
        {
            if (!definition.Id.Equals(action) && profile[definition.Id] == key)
            {
                message = key + " is already used for " + definition.Name + ".";
                return false;
            }
        }
        profile[action] = key;
        message = action + " = " + key;
        return true;
    }

    public Sprite GetVehiclePreview(int index) => Prototype(index) != null ? Prototype(index).PreviewSprite : null;

    private Vehicle Prototype(int index)
    {
        if (index < 0 || index >= VehicleCount) return null;
        GameObject prefab = stage.AvailableVehicles[index];
        return prefab != null ? prefab.GetComponent<Vehicle>() : null;
    }

    private Dictionary<Enum, KeyCode> Profile(int index)
    {
        GameObject prefab = stage.AvailableVehicles[index];
        if (!bindings.TryGetValue(prefab, out Dictionary<Enum, KeyCode> profile))
        {
            profile = new Dictionary<Enum, KeyCode>();
            foreach (Vehicle.ActionDefinition definition in Prototype(index).AvailableActions)
                profile[definition.Id] = definition.DefaultKey;
            bindings[prefab] = profile;
        }
        return profile;
    }

    private void RefreshPreview()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        string title = prototype != null ? prototype.DisplayName : "Assign vehicle prefabs";
        garageName.text = configurationName.text = title;
        garagePreview.sprite = configurationPreview.sprite = prototype != null ? prototype.PreviewSprite : null;
        garagePreview.enabled = configurationPreview.enabled = prototype != null && prototype.PreviewSprite != null;
        garageStart.interactable = controlsButton.interactable = prototype != null;
        for (int i = 0; i < garageThumbnails.Count; i++)
        {
            Color color = i == selectedVehicleIndex ? new Color(0.8f, 0.8f, 0.8f) : Color.white;
            garageThumbnails[i].color = color;
            configurationThumbnails[i].color = color;
        }
    }

    private void RefreshSlots()
    {
        Clear(slotContainer);
        bool any = false;
        int[] slots = loadouts[SelectedLevel];
        for (int i = 0; i < slots.Length; i++)
        {
            int index = slots[i];
            any |= index >= 0;
            Button button = MakeButton(slotContainer, "Loadout slot " + (i + 1), SlotRect(i, slots.Length),
                Color.black, "", () => SelectVehicle(index));
            Outline outline = button.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(0.6f, -0.6f);
            button.gameObject.AddComponent<VehicleSlotDropTarget>().Initialize(this, i);
            AddPreview(button.transform, GetVehiclePreview(index), new Rect(0.04f, 0.2f, 0.92f, 0.78f));
            MakeText(button.transform, "Slot number", new Rect(0f, 0f, 1f, 0.28f), (i + 1).ToString(), 17,
                Color.white);
        }
        configurationStart.interactable = any;
    }

    private void RefreshLevels()
    {
        Clear(levelContainer);
        const int perPage = 18;
        int first = levelPage * perPage;
        Vector2 size = levelContainer.rect.size;
        float square = Mathf.Min(size.x * 0.12f, size.y * 0.25f);
        for (int i = first; i < Mathf.Min(levels.Length, first + perPage); i++)
        {
            int index = i;
            int cell = i - first;
            MakeButton(levelContainer, "Level " + (i + 1),
                new Rect(0.035f + cell % 6 * 0.155f, 0.67f - cell / 6 * 0.31f,
                    square / Mathf.Max(1f, size.x), square / Mathf.Max(1f, size.y)),
                Color.white, (i + 1).ToString(), () => SelectLevel(index));
        }
        previousPage.interactable = levelPage > 0;
        nextPage.interactable = first + perPage < levels.Length;
    }

    private void BeginKeyCapture(Enum action)
    {
        CancelKeyCapture();
        waitingForAction = action;
        waitingFrame = Time.frameCount;
        bindingLabels[action].text = "Press a key...";
        bindingMessage.text = "Press a keyboard key. Escape cancels.";
    }

    private void CancelKeyCapture()
    {
        waitingForAction = null;
        RefreshBindingLabels();
        bindingMessage.text = "Click a key to change it. R restarts; 1-9 select vehicle slots.";
    }

    private void RefreshBindingLabels()
    {
        if (Prototype(selectedVehicleIndex) == null) return;
        Dictionary<Enum, KeyCode> profile = Profile(selectedVehicleIndex);
        foreach (KeyValuePair<Enum, Text> pair in bindingLabels) pair.Value.text = profile[pair.Key].ToString();
    }

    private void SetScreen(Screen screen)
    {
        CurrentScreen = screen;
        foreach (KeyValuePair<Screen, GameObject> panel in panels) panel.Value.SetActive(panel.Key == screen);
        waitingForAction = null;
        controlsWindow.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Canvas.ForceUpdateCanvases();
    }

    private void BuildUI()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("Menu Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1366f, 700f);
        scaler.matchWidthOrHeight = 0.5f;
        if (EventSystem.current == null)
            new GameObject("Menu Event System", typeof(EventSystem), typeof(StandaloneInputModule));

        RectTransform garage = Panel(Screen.Garage, garageBackground);
        RectTransform selection = Panel(Screen.Levels, levelSelectionBackground);
        RectTransform configuration = Panel(Screen.Configuration, configurationBackground);
        RectTransform gameplay = Panel(Screen.Gameplay, null, false);
        RectTransform results = Panel(Screen.Results, null);

        BuildVehicleView(garage, out garageName, out garagePreview);
        BuildVehicleView(configuration, out configurationName, out configurationPreview);
        Button upgrade = MakeButton(garage, "Upgrade (not implemented)", new Rect(0.41f, 0.16f, 0.16f, 0.065f),
            new Color(0.8f, 0.8f, 0.8f), "Upgrade", null);
        upgrade.interactable = false;
        Button garageBack = MakeButton(garage, "Back", new Rect(0.035f, 0.045f, 0.065f, 0.08f), Purple, "Back", null);
        garageBack.interactable = false;
        garageStart = MakeButton(garage, "Start", new Rect(0.85f, 0.045f, 0.125f, 0.08f), Cyan, "Start", ShowLevelSelection);
        RectTransform garageBar = MakeImage(garage, "Vehicle thumbnails", new Rect(0.27f, 0.045f, 0.46f, 0.085f), Color.white).rectTransform;
        RectTransform configurationBar = MakeImage(configuration, "Draggable vehicles", new Rect(0.27f, 0.045f, 0.46f, 0.085f), Color.white).rectTransform;
        for (int i = 0; i < VehicleCount; i++)
        {
            AddThumbnail(garageBar, i, false, garageThumbnails);
            AddThumbnail(configurationBar, i, true, configurationThumbnails);
        }

        MakeButton(selection, "Back", new Rect(0.035f, 0.86f, 0.065f, 0.08f), Purple, "Back", ShowGarage);
        levelContainer = MakeImage(selection, "Level button container", new Rect(0.16f, 0.15f, 0.68f, 0.7f), Yellow).rectTransform;
        previousPage = MakeButton(selection, "Previous levels", new Rect(0.035f, 0.45f, 0.055f, 0.105f), Green, "<", () => { levelPage--; RefreshLevels(); });
        nextPage = MakeButton(selection, "Next levels", new Rect(0.91f, 0.45f, 0.055f, 0.105f), Green, ">", () => { levelPage++; RefreshLevels(); });

        MakeButton(configuration, "Back", new Rect(0.035f, 0.045f, 0.065f, 0.08f), Purple, "Back", ShowLevelSelection);
        configurationStart = MakeButton(configuration, "Start", new Rect(0.85f, 0.045f, 0.125f, 0.08f), Cyan, "Start", () => StartConfiguredLevel());
        slotContainer = MakeImage(configuration, "Level vehicle slots", new Rect(0.27f, 0.155f, 0.27f, 0.065f), Color.black).rectTransform;
        MakeText(configuration, "Slot instructions", new Rect(0.27f, 0.225f, 0.46f, 0.04f), "Drag vehicles from the white bar into the slots.", 17, Color.white);
        controlsButton = MakeButton(configuration, "Vehicle controls", new Rect(0.7f, 0.155f, 0.04f, 0.065f), Color.clear, "", OpenControls);
        AddIcon(controlsButton.transform, MenuIcon.Kind.Gear, new Rect(0.05f, 0.05f, 0.9f, 0.9f), Color.black);

        timerLabel = MakeText(gameplay, "Run timer", new Rect(0.015f, 0.9f, 0.5f, 0.08f), "Time: 0.00s", 26, Color.white, TextAnchor.MiddleLeft);
        timerLabel.gameObject.AddComponent<Outline>().effectColor = Color.black;
        gameplaySlots = MakeImage(gameplay, "Equipped vehicle slots", new Rect(0.35f, 0.015f, 0.3f, 0.085f), Color.black).rectTransform;
        MakeText(results, "Finished", new Rect(0.25f, 0.72f, 0.5f, 0.1f), "Finished", 42, Color.white);
        resultsTime = MakeText(results, "Completion time", new Rect(0.25f, 0.58f, 0.5f, 0.09f), "", 32, Color.white);
        for (int i = 0; i < 3; i++) resultStars[i] = AddIcon(results, MenuIcon.Kind.Star, new Rect(0.365f + i * 0.09f, 0.4f, 0.075f, 0.15f), Yellow);
        MakeButton(results, "Restart", new Rect(0.52f, 0.22f, 0.17f, 0.085f), Cyan, "Restart", manager.RestartLevel);
        MakeButton(results, "Garage", new Rect(0.31f, 0.22f, 0.17f, 0.085f), Purple, "Garage", manager.ReturnToGarage);

        controlsWindow = MakeImage(CanvasTransform, "Controls window", new Rect(0, 0, 1, 1), new Color(0, 0, 0, 0.65f)).gameObject;
        RectTransform window = MakeImage(controlsWindow.transform, "Controls panel", new Rect(0.26f, 0.2f, 0.48f, 0.62f), Color.white).rectTransform;
        MakeButton(window, "Back", new Rect(0.04f, 0.84f, 0.17f, 0.11f), Purple, "Back", () => { waitingForAction = null; controlsWindow.SetActive(false); });
        bindingTitle = MakeText(window, "Vehicle name", new Rect(0.24f, 0.84f, 0.72f, 0.11f), "Controls", 27, Color.black);
        bindingRows = MakeRect(window, "Available actions", new Rect(0.09f, 0.23f, 0.82f, 0.55f));
        bindingMessage = MakeText(window, "Binding message", new Rect(0.08f, 0.04f, 0.84f, 0.16f), "", 18, Color.black);
    }

    private void BuildVehicleView(RectTransform parent, out Text title, out Image preview)
    {
        title = MakeText(parent, "Car name", new Rect(0.28f, 0.72f, 0.44f, 0.08f), "Car Name", 32, Color.white);
        RectTransform frame = MakeImage(parent, "Gray vehicle preview", new Rect(0.28f, 0.32f, 0.44f, 0.36f), new Color(0.42f, 0.42f, 0.42f)).rectTransform;
        preview = AddPreview(frame, null, new Rect(0.035f, 0.035f, 0.93f, 0.93f));
        MakeButton(parent, "Previous vehicle", new Rect(0.035f, 0.45f, 0.055f, 0.105f), Green, "<", () =>
        { if (VehicleCount > 0) SelectVehicle((selectedVehicleIndex - 1 + VehicleCount) % VehicleCount); });
        MakeButton(parent, "Next vehicle", new Rect(0.91f, 0.45f, 0.055f, 0.105f), Green, ">", () =>
        { if (VehicleCount > 0) SelectVehicle((selectedVehicleIndex + 1) % VehicleCount); });
    }

    private void AddThumbnail(RectTransform parent, int index, bool draggable, List<Image> images)
    {
        Button button = MakeButton(parent, "Vehicle " + index, SlotRect(index, VehicleCount), Color.white, "", () => SelectVehicle(index));
        images.Add(button.image);
        AddPreview(button.transform, GetVehiclePreview(index), new Rect(0.05f, 0.24f, 0.9f, 0.73f));
        Vehicle prototype = Prototype(index);
        MakeText(button.transform, "Vehicle name", new Rect(0.02f, 0f, 0.96f, 0.3f), prototype != null ? prototype.DisplayName : "Missing", 16, Color.black);
        button.interactable = prototype != null;
        if (draggable) button.gameObject.AddComponent<VehicleDragItem>().Initialize(this, index);
    }

    private RectTransform Panel(Screen screen, Sprite background, bool opaque = true)
    {
        Image image = MakeImage(CanvasTransform, screen.ToString(), new Rect(0, 0, 1, 1), background != null ? Color.white : Color.red);
        image.sprite = background;
        if (!opaque) { image.color = Color.clear; image.raycastTarget = false; }
        panels[screen] = image.gameObject;
        return image.rectTransform;
    }

    private RectTransform MakeRect(Transform parent, string name, Rect area)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = area.min;
        rect.anchorMax = area.max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private Image MakeImage(Transform parent, string name, Rect area, Color color)
    {
        Image image = MakeRect(parent, name, area).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private Image AddPreview(Transform parent, Sprite sprite, Rect area)
    {
        Image image = MakeImage(parent, "Chassis image", area, Color.white);
        image.sprite = sprite;
        image.enabled = sprite != null;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private Text MakeText(Transform parent, string name, Rect area, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
    {
        Text label = MakeRect(parent, name, area).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = anchor;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 10;
        label.resizeTextMaxSize = size;
        label.supportRichText = false;
        return label;
    }

    private Button MakeButton(Transform parent, string name, Rect area, Color color, string text, UnityEngine.Events.UnityAction clicked)
    {
        Image image = MakeImage(parent, name, area, color);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        MakeText(button.transform, "Label", new Rect(0.02f, 0.02f, 0.96f, 0.96f), text, 29, Color.black);
        if (clicked != null) button.onClick.AddListener(clicked);
        return button;
    }

    private MenuIcon AddIcon(Transform parent, MenuIcon.Kind kind, Rect area, Color color)
    {
        MenuIcon icon = MakeRect(parent, kind.ToString(), area).gameObject.AddComponent<MenuIcon>();
        icon.Icon = kind;
        icon.color = color;
        icon.raycastTarget = false;
        return icon;
    }

    private static Rect SlotRect(int index, int count)
    {
        float width = 1f / Mathf.Max(1, count);
        return new Rect(index * width + 0.008f, 0.04f, width - 0.016f, 0.92f);
    }

    private static void Clear(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }
}
