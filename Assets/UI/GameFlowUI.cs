using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(BackgroundMusic))]
public class GameFlowUI : MonoBehaviour
{
    public enum Screen { Garage, Levels, Configuration, Gameplay, Results }

    [Header("Menu backgrounds")]
    [SerializeField] private Sprite garageBackground;
    [SerializeField] private Sprite levelSelectionBackground;
    [SerializeField] private Sprite configurationBackground;

    [Header("Garage and configuration vehicle preview")]
    [SerializeField] private Sprite vehicleShadow;
    [Tooltip("Sets the shared menu display size and tire baseline. Every preview uses its own sprite's Pixels Per Unit for relative sizing.")]
    [SerializeField] private Vehicle previewReferenceVehicle;

    [Header("UI artwork")]
    [SerializeField] private Font menuFont;
    [SerializeField] private Sprite backButtonSprite;
    [SerializeField] private Sprite startButtonSprite;
    [SerializeField] private Sprite upgradeButtonSprite;
    [SerializeField] private Sprite leftArrowSprite;
    [SerializeField] private Sprite rightArrowSprite;
    [SerializeField] private Sprite controlsButtonSprite;
    [SerializeField] private Sprite infoButtonSprite;
    [SerializeField] private Sprite saveButtonSprite;
    [SerializeField] private Sprite garageButtonSprite;
    [SerializeField] private Sprite restartButtonSprite;
    [SerializeField] private Sprite filledStarSprite;
    [SerializeField] private Sprite emptyStarSprite;
    [SerializeField] private Shader resultsBlurShader;

    private sealed class VehiclePreview
    {
        public RectTransform Frame, Content;
        public Image Image, Shadow;

        public void Show(Vehicle prototype, Vehicle reference, bool showShadow)
        {
            Image.sprite = prototype != null ? prototype.PreviewSprite : null;
            Image.enabled = Image.sprite != null;
            Shadow.enabled = Image.sprite != null && showShadow;
            UpdateLayout(prototype, reference);
        }

        public void UpdateLayout(Vehicle prototype, Vehicle reference)
        {
            if (prototype == null || Image.sprite == null) return;
            Sprite referenceSprite = reference != null ? reference.PreviewSprite : null;
            if (referenceSprite == null) referenceSprite = Image.sprite;
            float referenceAspect = referenceSprite.rect.width / referenceSprite.rect.height;
            float referenceWidth = Mathf.Min(Frame.rect.width, Frame.rect.height * referenceAspect);
            // Use one shared world-to-UI conversion, preserving each preview
            // sprite's authored dimensions and Pixels Per Unit.
            float displayScale = referenceWidth * referenceSprite.pixelsPerUnit / referenceSprite.rect.width;
            Vector2 size = Image.sprite.rect.size / Image.sprite.pixelsPerUnit * displayScale;
            Vector2 baseline = new Vector2(0f, -0.5f * referenceWidth / referenceAspect);
            if (Content.sizeDelta != size) Content.sizeDelta = size;
            if (Content.anchoredPosition != baseline) Content.anchoredPosition = baseline;
        }

    }

    private static readonly Color TrayColor = new Color(0.075f, 0.09f, 0.10f, 0.72f);
    private static readonly Color CellColor = new Color(0.045f, 0.055f, 0.06f, 0.75f);
    private static readonly Color Gold = new Color(1f, 0.72f, 0.19f);
    private static readonly KeyCode[] Keys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
    private const int LevelsPerPage = 15;
    private const int VisibleVehicleCells = 7;

    private LevelSceneManager manager;
    private StageController stage;
    private Level[] levels;
    private Canvas canvas;
    private Font font;
    private readonly Dictionary<Screen, GameObject> panels = new Dictionary<Screen, GameObject>();
    private readonly Dictionary<GameObject, Dictionary<Enum, KeyCode>> bindings = new Dictionary<GameObject, Dictionary<Enum, KeyCode>>();
    private readonly Dictionary<Level, int[]> loadouts = new Dictionary<Level, int[]>();
    private readonly List<GameObject> garageHighlights = new List<GameObject>();
    private readonly List<GameObject> configurationHighlights = new List<GameObject>();
    private readonly List<Graphic> gameplaySlotImages = new List<Graphic>();
    private readonly Dictionary<Enum, Text> bindingLabels = new Dictionary<Enum, Text>();
    private readonly Image[] resultStars = new Image[3];

    private Text timerLabel, resultsTime, bindingMessage, infoTitle, infoBody;
    private VehiclePreview garagePreview, configurationPreview;
    private Button garageStart, configurationStart, controlsButton, previousPage, nextPage;
    private RectTransform levelContainer, slotContainer, gameplaySlots, bindingRows;
    private ScrollRect garageScroll, configurationScroll;
    private GameObject controlsWindow, infoWindow;
    private RawImage resultsBackdropView;
    private RenderTexture resultsBackdrop;
    private Material blurMaterial;
    private Dictionary<Enum, KeyCode> draftBindings;
    private int selectedVehicleIndex, selectedLevelIndex = -1, levelPage, editingVehicleIndex = -1;
    private Enum waitingForAction;
    private int waitingFrame;
    private BackgroundMusic backgroundMusic;

    private void Awake() => backgroundMusic = GetComponent<BackgroundMusic>();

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
        if (CurrentScreen == Screen.Garage || CurrentScreen == Screen.Configuration)
        {
            Vehicle prototype = Prototype(selectedVehicleIndex);
            Vehicle reference = PreviewReference;
            if (CurrentScreen == Screen.Garage) garagePreview.UpdateLayout(prototype, reference);
            else configurationPreview.UpdateLayout(prototype, reference);
        }
        if (CurrentScreen == Screen.Gameplay)
        {
            int stars = manager.CurrentLevel.GetStars(manager.ElapsedTime);
            timerLabel.text = $"Time: {manager.ElapsedTime:0.00}s   Stars: {stars}/3";
            for (int i = 0; i < gameplaySlotImages.Count; i++)
                gameplaySlotImages[i].color = i == stage.CurrentVehicleIndex ? Gold : Color.white;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (waitingForAction != null) CancelKeyCapture();
            else if (controlsWindow.activeSelf) CloseControls();
            else if (infoWindow.activeSelf) infoWindow.SetActive(false);
            else if (CurrentScreen == Screen.Configuration) ShowLevelSelection();
            else if (CurrentScreen == Screen.Levels) ShowGarage();
            return;
        }
        if (waitingForAction == null || Time.frameCount <= waitingFrame || !Input.anyKeyDown) return;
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

    public void ShowGarage() => SetScreen(Screen.Garage);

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

    private void CycleVehicle(int direction)
    {
        if (VehicleCount > 0)
            SelectVehicle((selectedVehicleIndex + direction + VehicleCount) % VehicleCount);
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
            Button button = MakeRoundedButton(gameplaySlots, "Run slot " + (i + 1),
                CellRect(i, stage.RunSlots.Count), Color.white, "", () => stage.SelectVehicle(slot), 7f);
            button.interactable = prefab != null;
            gameplaySlotImages.Add(button.targetGraphic);
            Vehicle prototype = prefab != null ? prefab.GetComponent<Vehicle>() : null;
            AddPreview(button.transform, prototype != null ? prototype.PreviewSprite : null, new Rect(0.06f, 0.24f, 0.88f, 0.7f));
            MakeText(button.transform, "Slot number", new Rect(0f, 0f, 1f, 0.24f), (i + 1).ToString(), 17, Color.black);
        }
    }

    public void ShowResults(float seconds, int stars)
    {
        CaptureResultsBackdrop();
        SetScreen(Screen.Results);
        resultsTime.text = $"Time: {seconds:0.00}";
        for (int i = 0; i < resultStars.Length; i++)
            resultStars[i].sprite = i < stars ? filledStarSprite : emptyStarSprite;
    }

    public void OpenControls()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return;
        editingVehicleIndex = selectedVehicleIndex;
        draftBindings = new Dictionary<Enum, KeyCode>(Profile(editingVehicleIndex));
        controlsWindow.SetActive(true);
        Clear(bindingRows);
        bindingLabels.Clear();
        int count = prototype.AvailableActions.Count;
        for (int i = 0; i < count; i++)
        {
            Vehicle.ActionDefinition definition = prototype.AvailableActions[i];
            float height = Mathf.Min(0.4f, 1f / Mathf.Max(1, count));
            float bottom = 1f - (i + 1) * height;
            MakeText(bindingRows, definition.Name, new Rect(0f, bottom, 0.6f, height * 0.8f),
                definition.Name, 56, Color.black, TextAnchor.MiddleLeft);
            Button button = MakeRoundedButton(bindingRows, definition.Name + " key",
                new Rect(0.67f, bottom + height * 0.08f, 0.32f, height * 0.66f),
                new Color(0.87f, 0.87f, 0.87f), "", () => BeginKeyCapture(definition.Id), 100f);
            bindingLabels[definition.Id] = MakeText(button.transform, "Key", new Rect(0.04f, 0.02f, 0.92f, 0.96f), "", 52, Color.black);
            if (i < count - 1)
            {
                Image line = MakeImage(bindingRows, "Divider", new Rect(0.01f, bottom - height * 0.04f, 0.98f, 0f), new Color(0.76f, 0.76f, 0.76f));
                line.rectTransform.sizeDelta = new Vector2(0f, 1f);
                line.raycastTarget = false;
            }
        }
        CancelKeyCapture();
    }

    public void SaveControls()
    {
        if (draftBindings == null || editingVehicleIndex < 0) return;
        Dictionary<Enum, KeyCode> profile = Profile(editingVehicleIndex);
        foreach (KeyValuePair<Enum, KeyCode> pair in draftBindings)
        {
            profile[pair.Key] = pair.Value;
            PlayerPrefs.SetInt(BindingPreferenceKey(editingVehicleIndex, pair.Key), (int)pair.Value);
        }
        PlayerPrefs.Save();
        CloseControls();
    }

    private void CloseControls()
    {
        waitingForAction = null;
        draftBindings = null;
        editingVehicleIndex = -1;
        bindingLabels.Clear();
        controlsWindow.SetActive(false);
    }

    public bool TryRebindAction(Enum action, KeyCode key, out string message)
    {
        message = "Choose another key. R and 1-9 are reserved.";
        if (key == KeyCode.None || key == KeyCode.Escape || key == KeyCode.R ||
            (key >= KeyCode.Alpha1 && key <= KeyCode.Alpha9) ||
            (key >= KeyCode.Keypad1 && key <= KeyCode.Keypad9) ||
            (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6)) return false;
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return false;
        Dictionary<Enum, KeyCode> profile = draftBindings != null && editingVehicleIndex == selectedVehicleIndex
            ? draftBindings : Profile(selectedVehicleIndex);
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
        message = "";
        return true;
    }

    private void OpenVehicleInfo()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return;
        infoTitle.text = prototype.DisplayName;
        var lines = new List<string>();
        foreach (Vehicle.ActionDefinition definition in prototype.AvailableActions)
            lines.Add(definition.Name + "   " + Profile(selectedVehicleIndex)[definition.Id]);
        infoBody.text = string.Join("\n\n", lines);
        infoWindow.SetActive(true);
    }

    public Sprite GetVehiclePreview(int index) => Prototype(index) != null ? Prototype(index).PreviewSprite : null;

    private Vehicle Prototype(int index)
    {
        if (index < 0 || index >= VehicleCount) return null;
        GameObject prefab = stage.AvailableVehicles[index];
        return prefab != null ? prefab.GetComponent<Vehicle>() : null;
    }

    private string BindingPreferenceKey(int index, Enum action) =>
        "VehicleControls." + stage.AvailableVehicles[index].name + "." + action.GetType().FullName + "." + action;

    private Dictionary<Enum, KeyCode> Profile(int index)
    {
        GameObject prefab = stage.AvailableVehicles[index];
        if (!bindings.TryGetValue(prefab, out Dictionary<Enum, KeyCode> profile))
        {
            profile = new Dictionary<Enum, KeyCode>();
            // Migrate the original Shift transformation default to Tab once;
            // later player rebindings remain editable and persistent.
            if (Prototype(index) is FutureCar)
            {
                string transformKey = BindingPreferenceKey(index, FutureCar.FlightAction.Transform);
                string migrationKey = transformKey + ".TabDefault";
                if (!PlayerPrefs.HasKey(migrationKey))
                {
                    if (PlayerPrefs.GetInt(transformKey, (int)KeyCode.Tab) == (int)KeyCode.LeftShift)
                        PlayerPrefs.SetInt(transformKey, (int)KeyCode.Tab);
                    PlayerPrefs.SetInt(migrationKey, 1);
                }
            }
            foreach (Vehicle.ActionDefinition definition in Prototype(index).AvailableActions)
            {
                int saved = PlayerPrefs.GetInt(BindingPreferenceKey(index, definition.Id), (int)definition.DefaultKey);
                profile[definition.Id] = Enum.IsDefined(typeof(KeyCode), saved) ? (KeyCode)saved : definition.DefaultKey;
            }
            bindings[prefab] = profile;
        }
        return profile;
    }

    private Vehicle PreviewReference
    {
        get
        {
            if (previewReferenceVehicle != null) return previewReferenceVehicle;
            for (int i = 0; i < VehicleCount; i++)
            {
                Vehicle prototype = Prototype(i);
                if (prototype != null && prototype.PreviewSprite != null) return prototype;
            }
            return null;
        }
    }

    private void RefreshPreview()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        Vehicle reference = PreviewReference;
        garagePreview.Show(prototype, reference, vehicleShadow != null);
        configurationPreview.Show(prototype, reference, vehicleShadow != null);
        garageStart.interactable = controlsButton.interactable = prototype != null;
        for (int i = 0; i < garageHighlights.Count; i++)
        {
            garageHighlights[i].SetActive(i == selectedVehicleIndex);
            configurationHighlights[i].SetActive(i == selectedVehicleIndex);
        }
        RevealVehicle(garageScroll);
        RevealVehicle(configurationScroll);
    }

    private void RevealVehicle(ScrollRect scroll)
    {
        if (VehicleCount <= VisibleVehicleCells) return;
        scroll.horizontalNormalizedPosition = Mathf.Clamp01((selectedVehicleIndex - 3f) / (VehicleCount - VisibleVehicleCells));
    }

    private void RefreshSlots()
    {
        Clear(slotContainer);
        bool any = false;
        int[] slots = loadouts[SelectedLevel];
        Vector2 maximum = slotContainer.anchorMax;
        maximum.x = slotContainer.anchorMin.x + Mathf.Min(0.53f, 0.05f * slots.Length + 0.008f);
        slotContainer.anchorMax = maximum;
        for (int i = 0; i < slots.Length; i++)
        {
            int index = slots[i];
            any |= index >= 0;
            float cellWidth = 1f / slots.Length;
            Button button = MakeRoundedButton(slotContainer, "Loadout slot " + (i + 1),
                new Rect(i * cellWidth + 0.012f, 0.25f, cellWidth - 0.024f, 0.72f),
                Color.white, "", () => SelectVehicle(index), 6f);
            button.gameObject.AddComponent<VehicleSlotDropTarget>().Initialize(this, i);
            AddPreview(button.transform, GetVehiclePreview(index), new Rect(0.04f, 0.08f, 0.92f, 0.84f));
            RectTransform badge = MakePanel(slotContainer, "Slot badge " + (i + 1),
                new Rect(i * cellWidth + cellWidth * 0.4f, 0.015f, cellWidth * 0.2f, 0.19f), Color.white, 100f).rectTransform;
            MakeText(badge, "Slot number", new Rect(0f, 0f, 1f, 1f), (i + 1).ToString(), 14, Color.black);
        }
        configurationStart.interactable = any;
    }

    private void RefreshLevels()
    {
        Clear(levelContainer);
        int pageCount = Mathf.Max(1, Mathf.CeilToInt(levels.Length / (float)LevelsPerPage));
        levelPage = Mathf.Clamp(levelPage, 0, pageCount - 1);
        int first = levelPage * LevelsPerPage;
        for (int i = first; i < Mathf.Min(levels.Length, first + LevelsPerPage); i++)
        {
            int index = i;
            int cell = i - first;
            RectTransform space = MakeRect(levelContainer, "Level cell " + (i + 1),
                new Rect(0.065f + cell % 5 * 0.185f, 0.70f - cell / 5 * 0.285f, 0.13f, 0.195f));
            Button button = MakeRoundedButton(space, "Level " + (i + 1), new Rect(0f, 0f, 1f, 1f),
                new Color(0.95f, 0.95f, 0.95f), (i + 1).ToString(), () => SelectLevel(index), 12f, 2f, 52);
            button.interactable = levels[i] != null;
        }
        previousPage.interactable = levelPage > 0;
        nextPage.interactable = levelPage + 1 < pageCount;
    }

    private void BeginKeyCapture(Enum action)
    {
        CancelKeyCapture();
        waitingForAction = action;
        waitingFrame = Time.frameCount;
        bindingLabels[action].text = "...";
        bindingMessage.text = "Press a key. Escape cancels.";
    }

    private void CancelKeyCapture()
    {
        waitingForAction = null;
        RefreshBindingLabels();
        bindingMessage.text = "";
    }

    private void RefreshBindingLabels()
    {
        if (Prototype(selectedVehicleIndex) == null) return;
        Dictionary<Enum, KeyCode> profile = draftBindings ?? Profile(selectedVehicleIndex);
        foreach (KeyValuePair<Enum, Text> pair in bindingLabels) pair.Value.text = profile[pair.Key].ToString();
    }

    private void SetScreen(Screen screen)
    {
        CloseControls();
        infoWindow.SetActive(false);
        CurrentScreen = screen;
        if (backgroundMusic == null) backgroundMusic = GetComponent<BackgroundMusic>();
        if (backgroundMusic != null)
            backgroundMusic.SetGarage(screen == Screen.Garage || screen == Screen.Levels || screen == Screen.Configuration);
        foreach (KeyValuePair<Screen, GameObject> panel in panels) panel.Value.SetActive(panel.Key == screen);
        RefreshPreview();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Canvas.ForceUpdateCanvases();
    }

    private void BuildUI()
    {
        font = menuFont != null ? menuFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
        RectTransform selection = Panel(Screen.Levels, levelSelectionBackground != null ? levelSelectionBackground : garageBackground);
        RectTransform configuration = Panel(Screen.Configuration, configurationBackground != null ? configurationBackground : garageBackground);
        RectTransform gameplay = Panel(Screen.Gameplay, null, false);
        RectTransform results = Panel(Screen.Results, null, false);

        garagePreview = BuildVehicleView(garage);
        configurationPreview = BuildVehicleView(configuration);
        Button upgrade = MakeImageButton(garage, "Upgrade (not implemented)", new Rect(0.425f, 0.16f, 0.15f, 0.09f), upgradeButtonSprite, "Upgrade", null);
        upgrade.interactable = false;
        ColorBlock upgradeColors = upgrade.colors;
        upgradeColors.disabledColor = Color.white;
        upgrade.colors = upgradeColors;
        Button garageBack = MakeImageButton(garage, "Back", BackRect, backButtonSprite, "Back", null);
        garageBack.interactable = false;
        ColorBlock backColors = garageBack.colors;
        backColors.disabledColor = Color.white;
        garageBack.colors = backColors;
        garageStart = MakeImageButton(garage, "Start", StartRect, startButtonSprite, "Start", ShowLevelSelection);
        MakeImageButton(garage, "Vehicle info", new Rect(0.74f, 0.165f, 0.045f, 0.07f), infoButtonSprite, "i", OpenVehicleInfo);
        garageScroll = BuildVehicleTray(garage, "Vehicle thumbnails", false, garageHighlights);
        configurationScroll = BuildVehicleTray(configuration, "Draggable vehicles", true, configurationHighlights);

        MakeImageButton(selection, "Back", BackRect, backButtonSprite, "Back", ShowGarage);
        levelContainer = MakePanel(selection, "Level button container", new Rect(0.14f, 0.105f, 0.69f, 0.75f),
            new Color(0.32f, 0.33f, 0.33f), 40f, 5f).rectTransform;
        previousPage = MakeImageButton(selection, "Previous levels", new Rect(0.028f, 0.40f, 0.065f, 0.12f),
            leftArrowSprite, "<", () => { levelPage--; RefreshLevels(); });
        nextPage = MakeImageButton(selection, "Next levels", new Rect(0.91f, 0.40f, 0.065f, 0.12f),
            rightArrowSprite, ">", () => { levelPage++; RefreshLevels(); });

        MakeImageButton(configuration, "Back", BackRect, backButtonSprite, "Back", ShowLevelSelection);
        configurationStart = MakeImageButton(configuration, "Start", StartRect, startButtonSprite, "Start", () => StartConfiguredLevel());
        slotContainer = MakePanel(configuration, "Level vehicle slots", new Rect(0.20f, 0.145f, 0.25f, 0.105f), TrayColor, 5f).rectTransform;
        controlsButton = MakeImageButton(configuration, "Vehicle controls", new Rect(0.69f, 0.16f, 0.10f, 0.065f),
            controlsButtonSprite, "Controls", OpenControls);

        timerLabel = MakeText(gameplay, "Run timer", new Rect(0.015f, 0.9f, 0.5f, 0.08f), "Time: 0.00s", 29, Color.white, TextAnchor.MiddleLeft);
        timerLabel.fontStyle = FontStyle.Normal;
        timerLabel.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        gameplaySlots = MakePanel(gameplay, "Equipped vehicle slots", new Rect(0.35f, 0.02f, 0.3f, 0.085f), TrayColor, 8f).rectTransform;

        resultsBackdropView = MakeRect(results, "Blurred gameplay", new Rect(0f, 0f, 1f, 1f)).gameObject.AddComponent<RawImage>();
        resultsBackdropView.raycastTarget = false;
        MakeImage(results, "Results tint", new Rect(0f, 0f, 1f, 1f), new Color(0.21f, 0.20f, 0.20f, 0.62f));
        MakeText(results, "Finished", new Rect(0.25f, 0.68f, 0.5f, 0.12f), "Finished", 56, Color.white);
        resultsTime = MakeText(results, "Completion time", new Rect(0.25f, 0.61f, 0.5f, 0.07f), "", 27, Color.white);
        resultsTime.fontStyle = FontStyle.Normal;
        RectTransform starRow = MakeRect(results, "Stars", new Rect(0.37f, 0.43f, 0.26f, 0.15f));
        for (int i = 0; i < 3; i++)
        {
            resultStars[i] = MakeImage(starRow, "Star " + (i + 1), new Rect(i / 3f + 0.018f, 0f, 0.297f, 1f), Color.white);
            resultStars[i].sprite = emptyStarSprite;
            resultStars[i].preserveAspect = true;
            resultStars[i].raycastTarget = false;
        }
        MakeImageButton(results, "Garage", new Rect(0.37f, 0.255f, 0.11f, 0.08f), garageButtonSprite, "Garage", manager.ReturnToGarage);
        MakeImageButton(results, "Restart", new Rect(0.52f, 0.255f, 0.11f, 0.08f), restartButtonSprite, "Restart", manager.RestartLevel);

        controlsWindow = MakeImage(CanvasTransform, "Controls window", new Rect(0f, 0f, 1f, 1f), new Color(0f, 0f, 0f, 0.46f)).gameObject;
        RectTransform window = BuildPaperWindow(controlsWindow.transform, "Controls panel");
        MakeText(window, "Title", new Rect(0.16f, 0.80f, 0.68f, 0.14f), "Controls", 70, Color.black);
        bindingRows = MakeRect(window, "Available actions", new Rect(0.10f, 0.30f, 0.85f, 0.39f));
        bindingMessage = MakeText(window, "Binding message", new Rect(0.10f, 0.07f, 0.54f, 0.10f), "", 21, new Color(0.35f, 0.35f, 0.35f), TextAnchor.MiddleLeft);
        MakeImageButton(window, "Save", new Rect(0.72f, 0.065f, 0.20f, 0.13f), saveButtonSprite, "Save", SaveControls);

        infoWindow = MakeImage(CanvasTransform, "Vehicle info window", new Rect(0f, 0f, 1f, 1f), new Color(0f, 0f, 0f, 0.46f)).gameObject;
        RectTransform info = BuildPaperWindow(infoWindow.transform, "Vehicle info panel");
        infoTitle = MakeText(info, "Vehicle name", new Rect(0.12f, 0.76f, 0.76f, 0.15f), "", 62, Color.black);
        infoBody = MakeText(info, "Vehicle controls", new Rect(0.15f, 0.26f, 0.7f, 0.40f), "", 42, Color.black);
        MakeImageButton(info, "Back", new Rect(0.36f, 0.08f, 0.28f, 0.11f), backButtonSprite, "Back", () => infoWindow.SetActive(false));
    }

    private static Rect BackRect => new Rect(0.02f, 0.03f, 0.125f, 0.085f);
    private static Rect StartRect => new Rect(0.85f, 0.03f, 0.13f, 0.085f);

    private RectTransform BuildPaperWindow(Transform parent, string name)
    {
        RectTransform bounds = MakeRect(parent, name + " bounds", new Rect(0.225f, 0.225f, 0.55f, 0.55f));
        RectTransform window = MakePanel(bounds, name, new Rect(0f, 0f, 1f, 1f), Color.white, 30f, 4f).rectTransform;
        AspectRatioFitter fitter = window.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 1.38f;
        return window;
    }

    private VehiclePreview BuildVehicleView(RectTransform parent)
    {
        RectTransform frame = MakeRect(parent, "Vehicle preview", new Rect(0.28f, 0.285f, 0.44f, 0.36f));
        RectTransform vehicle = MakeRect(frame, "Complete vehicle", new Rect(0.5f, 0.5f, 0f, 0f));
        vehicle.pivot = new Vector2(0.5f, 0f);
        Image shadow = MakeImage(vehicle, "Vehicle shadow", new Rect(0.035f, -0.045f, 1.06f, 0.12f), Color.white);
        shadow.sprite = vehicleShadow;
        shadow.raycastTarget = false;
        shadow.enabled = vehicleShadow != null;
        MenuPanelGraphic contactShadow = MakePanel(vehicle, "Contact shadow", new Rect(0.07f, -0.035f, 1.05f, 0.06f), new Color(0f, 0f, 0f, 0.36f));
        contactShadow.Oval = true;
        contactShadow.raycastTarget = false;
        Image preview = AddPreview(vehicle, null, new Rect(0f, 0f, 1f, 1f));
        MakeImageButton(parent, "Previous vehicle", new Rect(0.028f, 0.39f, 0.065f, 0.12f), leftArrowSprite, "<", () => CycleVehicle(-1));
        MakeImageButton(parent, "Next vehicle", new Rect(0.91f, 0.39f, 0.065f, 0.12f), rightArrowSprite, ">", () => CycleVehicle(1));
        return new VehiclePreview { Frame = frame, Content = vehicle, Image = preview, Shadow = shadow };
    }

    private ScrollRect BuildVehicleTray(RectTransform parent, string name, bool draggable, List<GameObject> highlights)
    {
        RectTransform tray = MakePanel(parent, name, new Rect(0.20f, 0.025f, 0.58f, 0.105f), TrayColor, 9f).rectTransform;
        RectTransform viewport = MakeRect(tray, "Viewport", new Rect(0.006f, 0.015f, 0.988f, 0.97f));
        viewport.gameObject.AddComponent<RectMask2D>();
        int cells = Mathf.Max(VisibleVehicleCells, VehicleCount);
        RectTransform content = MakeRect(viewport, "Content", new Rect(0f, 0f, cells / (float)VisibleVehicleCells, 1f));
        content.pivot = new Vector2(0f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        ScrollRect scroll = tray.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        for (int i = 0; i < cells; i++)
        {
            if (i < VehicleCount) AddThumbnail(content, i, cells, draggable, highlights);
            else MakePanel(content, "Empty vehicle cell " + (i + 1), CellRect(i, cells), CellColor, 7f).raycastTarget = false;
        }
        return scroll;
    }

    private void AddThumbnail(RectTransform parent, int index, int cellCount, bool draggable, List<GameObject> highlights)
    {
        Button button = MakeRoundedButton(parent, "Vehicle " + index, CellRect(index, cellCount), CellColor, "", () => SelectVehicle(index), 7f);
        AddPreview(button.transform, GetVehiclePreview(index), new Rect(0.06f, 0.10f, 0.88f, 0.8f));
        MenuPanelGraphic glow = MakePanel(button.transform, "Selection glow", new Rect(0f, 0f, 1f, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.3f), 7f);
        glow.BorderWidth = 4f;
        glow.raycastTarget = false;
        MenuPanelGraphic border = MakePanel(glow.transform, "Selected border", new Rect(0.012f, 0.025f, 0.976f, 0.95f), Gold, 6f);
        border.BorderWidth = 1.8f;
        border.raycastTarget = false;
        highlights.Add(glow.gameObject);
        button.interactable = Prototype(index) != null;
        if (draggable) button.gameObject.AddComponent<VehicleDragItem>().Initialize(this, index);
    }

    private void CaptureResultsBackdrop()
    {
        Camera camera = Camera.main;
        if (camera == null) { resultsBackdropView.enabled = false; return; }
        int width = Mathf.Max(128, UnityEngine.Screen.width / 4);
        int height = Mathf.Max(128, UnityEngine.Screen.height / 4);
        if (resultsBackdrop == null || resultsBackdrop.width != width || resultsBackdrop.height != height)
        {
            if (resultsBackdrop != null) { resultsBackdrop.Release(); Destroy(resultsBackdrop); }
            resultsBackdrop = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Finished gameplay snapshot", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            resultsBackdrop.Create();
        }

        RenderMode previousMode = canvas.renderMode;
        Camera previousCamera = canvas.worldCamera;
        float previousDistance = canvas.planeDistance;
        try
        {
            // Include the gameplay HUD in the frozen background, then restore normal overlay UI.
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.01f, 1f);
            Canvas.ForceUpdateCanvases();
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                var request = new RenderPipeline.StandardRequest { destination = resultsBackdrop };
                if (!RenderPipeline.SupportsRenderRequest(camera, request)) { resultsBackdropView.enabled = false; return; }
                RenderPipeline.SubmitRenderRequest(camera, request);
            }
            else
            {
                RenderTexture previous = camera.targetTexture;
                try { camera.targetTexture = resultsBackdrop; camera.Render(); }
                finally { camera.targetTexture = previous; }
            }
        }
        finally
        {
            canvas.renderMode = previousMode;
            canvas.worldCamera = previousCamera;
            canvas.planeDistance = previousDistance;
            Canvas.ForceUpdateCanvases();
        }
        if (resultsBlurShader != null)
        {
            if (blurMaterial == null) blurMaterial = new Material(resultsBlurShader) { hideFlags = HideFlags.HideAndDontSave };
            blurMaterial.SetFloat("_BlurRadius", 1f);
            RenderTexture temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                // Repeated dense Gaussian passes avoid ghost edges from widely spaced samples.
                for (int pass = 0; pass < 4; pass++)
                {
                    Graphics.Blit(resultsBackdrop, temporary, blurMaterial, 0);
                    Graphics.Blit(temporary, resultsBackdrop, blurMaterial, 1);
                }
            }
            finally { RenderTexture.ReleaseTemporary(temporary); }
        }
        resultsBackdropView.texture = resultsBackdrop;
        resultsBackdropView.enabled = true;
    }

    private void OnDestroy()
    {
        if (resultsBackdrop != null) { resultsBackdrop.Release(); Destroy(resultsBackdrop); }
        if (blurMaterial != null) Destroy(blurMaterial);
    }

    private RectTransform Panel(Screen screen, Sprite background, bool opaque = true)
    {
        Image image = MakeImage(CanvasTransform, screen.ToString(), new Rect(0f, 0f, 1f, 1f),
            opaque ? (background != null ? Color.white : new Color(0.19f, 0.23f, 0.28f)) : Color.clear);
        image.sprite = background;
        image.raycastTarget = opaque;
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

    private MenuPanelGraphic MakePanel(Transform parent, string name, Rect area, Color color, float radius = 10f, float roughness = 0f)
    {
        MenuPanelGraphic graphic = MakeRect(parent, name, area).gameObject.AddComponent<MenuPanelGraphic>();
        graphic.Radius = radius;
        graphic.Roughness = roughness;
        graphic.color = color;
        return graphic;
    }

    private Image AddPreview(Transform parent, Sprite sprite, Rect area)
    {
        Image image = MakeImage(parent, "Vehicle image", area, Color.white);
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
        label.fontStyle = FontStyle.Bold;
        label.color = color;
        label.alignment = anchor;
        label.raycastTarget = false;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 10;
        label.resizeTextMaxSize = size;
        label.supportRichText = false;
        return label;
    }

    private Button MakeImageButton(Transform parent, string name, Rect area, Sprite sprite, string fallbackText, UnityEngine.Events.UnityAction clicked)
    {
        if (sprite == null) return MakeRoundedButton(parent, name, area, Color.white, fallbackText, clicked);
        Image image = MakeImage(parent, name, area, Color.white);
        image.sprite = sprite;
        image.preserveAspect = true;
        return AddButton(image, clicked);
    }

    private Button MakeRoundedButton(Transform parent, string name, Rect area, Color color, string text,
        UnityEngine.Events.UnityAction clicked, float radius = 12f, float roughness = 0f, int fontSize = 29)
    {
        MenuPanelGraphic panel = MakePanel(parent, name, area, color, radius, roughness);
        Button button = AddButton(panel, clicked);
        if (!string.IsNullOrEmpty(text)) MakeText(panel.transform, "Label", new Rect(0.04f, 0.02f, 0.92f, 0.96f), text, fontSize, Color.black);
        return button;
    }

    private Button AddButton(Graphic graphic, UnityEngine.Events.UnityAction clicked)
    {
        Button button = graphic.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.97f, 0.88f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.55f);
        button.colors = colors;
        if (clicked != null) button.onClick.AddListener(clicked);
        return button;
    }

    private static Rect CellRect(int index, int count)
    {
        float width = 1f / Mathf.Max(1, count);
        return new Rect(index * width + 0.004f, 0.07f, width - 0.008f, 0.86f);
    }

    private static void Clear(Transform parent)
    {
        foreach (Transform child in parent)
        {
            child.gameObject.SetActive(false);
            child.name = "Removed " + child.name;
            Destroy(child.gameObject);
        }
    }
}
