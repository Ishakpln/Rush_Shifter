using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(BackgroundMusic))]
public partial class GameFlowUI : MonoBehaviour
{
    public enum Screen { Garage, Levels, Configuration, Gameplay, Results, Paused }

    [Header("Menu backgrounds")]
    [SerializeField] private Sprite garageBackground;
    [SerializeField] private Sprite levelSelectionBackground;
    [SerializeField] private Sprite configurationBackground;

    [Header("Garage and configuration vehicle preview")]
    [SerializeField] private Sprite vehicleShadow;

    [Header("UI artwork")]
    [SerializeField] private Font menuFont;
    [SerializeField] private Sprite backButtonSprite;
    [SerializeField] private Sprite startButtonSprite;
    [SerializeField] private Sprite leftArrowSprite;
    [SerializeField] private Sprite rightArrowSprite;
    [SerializeField] private Sprite controlsButtonSprite;
    [SerializeField] private Sprite infoButtonSprite;
    [SerializeField] private Sprite saveButtonSprite;
    [SerializeField] private Sprite garageButtonSprite;
    [SerializeField] private Sprite restartButtonSprite;
    [SerializeField] private Sprite filledStarSprite;
    [SerializeField] private Sprite emptyStarSprite;
    [SerializeField] private Sprite levelLockSprite;
    [SerializeField] private Shader resultsBlurShader;

    private sealed class VehiclePreview
    {
        public RawImage Image;
        public RectTransform Shadow;
        public RectTransform Background;
    }
    private GarageVehiclePreview livePreview;

    private static readonly Color TrayColor = new Color(0.075f, 0.09f, 0.10f, 0.72f);
    private static readonly Color CellColor = new Color(0.045f, 0.055f, 0.06f, 0.75f);
    private static readonly Color Gold = new Color(1f, 0.72f, 0.19f);
    private static readonly KeyCode[] Keys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
    private const int LevelTileCount = 15;
    private const int VisibleVehicleCells = 7;
    private const int ConfigurationColumns = 4;
    private const int ConfigurationRows = 4;
    private const int LoadoutColumns = 5;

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
    private readonly List<Button> gameplaySlotButtons = new List<Button>();
    private readonly Dictionary<Enum, Text> bindingLabels = new Dictionary<Enum, Text>();
    private readonly Image[] resultStars = new Image[3];

    private Text timerLabel, resultsTime, bindingMessage, infoTitle, infoBody;
    private Text resultsTitle, lowDurabilityLabel, gameplayMessage;
    private Text garageVehicleName, garageVehicleDescription;
    private MenuPanelGraphic durabilityFill;
    private MenuPanelGraphic progressFill;
    private Text progressLabel, speedLabel;
    private GameObject resultsStars;
    private VehiclePreview garagePreview, configurationPreview;
    private Button garageStart, configurationStart, controlsButton;
    private RectTransform levelContainer, slotContainer, gameplaySlots, bindingRows;
    private ScrollRect garageScroll, configurationScroll;
    private GameObject controlsWindow, infoWindow;
    private RawImage resultsBackdropView, pauseBackdropView;
    private Text pauseTime;
    private RenderTexture resultsBackdrop;
    private Material blurMaterial;
    private Dictionary<Enum, KeyCode> draftBindings;
    private int selectedVehicleIndex, selectedLevelIndex = -1, editingVehicleIndex = -1;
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
        if (CurrentScreen == Screen.Gameplay)
        {
            int stars = manager.CurrentLevel.GetStars(manager.ElapsedTime);
            timerLabel.text = $"Time: {manager.ElapsedTime:0.00}s   Stars: {stars}/3";
            float progress = manager.LevelProgress;
            progressFill.rectTransform.anchorMax = new Vector2(progress, 1f);
            progressFill.enabled = progress > 0f;
            progressLabel.text = $"{progress * 100f:0}%";
            speedLabel.text = $"{manager.CurrentSpeedKmh:0} km/h";
            for (int i = 0; i < gameplaySlotImages.Count; i++)
            {
                bool available = stage.IsSlotAvailable(i);
                gameplaySlotImages[i].color = i == stage.CurrentVehicleIndex ? Gold : available ? Color.white : Color.gray;
                gameplaySlotButtons[i].interactable = available;
            }
            float fraction = stage.CurrentVehicle != null ? stage.CurrentVehicle.DurabilityPercentage : 0f;
            durabilityFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            durabilityFill.enabled = fraction > 0f;
            lowDurabilityLabel.enabled = fraction < 0.1f && Mathf.Repeat(Time.unscaledTime, 0.7f) < 0.4f;
            gameplayMessage.text = stage.VisibleMessage;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (waitingForAction != null) CancelKeyCapture();
            else if (garageWindow != null && garageWindow.activeSelf) CloseGarageSelection();
            else if (shiftWindow.activeSelf) CloseShiftSelection();
            else if (controlsWindow.activeSelf) CloseControls();
            else if (infoWindow.activeSelf) infoWindow.SetActive(false);
            else if (CurrentScreen == Screen.Gameplay) manager.PauseLevel();
            else if (CurrentScreen == Screen.Paused) manager.ContinueLevel();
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
        // The demo is the only playable entry. Numbered tiles are permanent
        // UI placeholders, independent of progress or additional level assets.
        if (index != 0 || levels == null || levels.Length == 0 || levels[0] == null) return;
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
        gameplaySlotButtons.Clear();
        float trayWidth = Mathf.Clamp(stage.RunSlots.Count * .056f, .3f, .56f);
        gameplaySlots.anchorMin = new Vector2(.5f - trayWidth * .5f, gameplaySlots.anchorMin.y);
        gameplaySlots.anchorMax = new Vector2(.5f + trayWidth * .5f, gameplaySlots.anchorMax.y);
        for (int i = 0; i < stage.RunSlots.Count; i++)
        {
            int slot = i;
            GameObject prefab = stage.RunSlots[i];
            Button button = MakeRoundedButton(gameplaySlots, "Run slot " + (i + 1),
                CellRect(i, stage.RunSlots.Count), Color.white, "", () => stage.SelectVehicle(slot), 7f);
            button.interactable = prefab != null;
            gameplaySlotImages.Add(button.targetGraphic);
            gameplaySlotButtons.Add(button);
            Vehicle prototype = prefab != null ? prefab.GetComponent<Vehicle>() : null;
            AddPreview(button.transform, livePreview.GetIcon(prototype), new Rect(0.06f, 0.24f, 0.88f, 0.7f));
            MakeText(button.transform, "Slot number", new Rect(0f, 0f, 1f, 0.24f), (i + 1).ToString(), 17, Color.black);
        }
    }

    public void ShowResults(float seconds, int stars)
    {
        CaptureResultsBackdrop();
        SetScreen(Screen.Results);
        resultsTitle.text = "Finished";
        resultsStars.SetActive(true);
        resultsTime.text = $"Time: {seconds:0.00}";
        for (int i = 0; i < resultStars.Length; i++)
            resultStars[i].sprite = i < stars ? filledStarSprite : emptyStarSprite;
    }

    public void ShowGameOver(float seconds)
    {
        CaptureResultsBackdrop();
        SetScreen(Screen.Results);
        resultsTitle.text = "Game Over";
        resultsTime.text = $"Time: {seconds:0.00}";
        resultsStars.SetActive(false);
    }

    public void ShowPause(float seconds)
    {
        CaptureResultsBackdrop(pauseBackdropView);
        SetScreen(Screen.Paused);
        pauseTime.text = $"Time: {seconds:0.00}";
    }

    public void ResumeGameplay() => SetScreen(Screen.Gameplay);

    public void OpenControls()
    {
        if (CurrentScreen != Screen.Configuration) return;
        CloseShiftSelection();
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
            (key >= KeyCode.Keypad1 && key <= KeyCode.Keypad9)) return false;
        Vehicle prototype = Prototype(selectedVehicleIndex);
        if (prototype == null) return false;
        Dictionary<Enum, KeyCode> profile = draftBindings != null && editingVehicleIndex == selectedVehicleIndex
            ? draftBindings : Profile(selectedVehicleIndex);
        if (!profile.ContainsKey(action)) return false;
        foreach (Vehicle.ActionDefinition definition in prototype.AvailableActions)
        {
            if (!definition.Id.Equals(action) && profile[definition.Id] == key)
            {
                message = BindingName(key) + " is already used for " + definition.Name + ".";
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
            lines.Add(definition.Name + "   " + BindingName(Profile(selectedVehicleIndex)[definition.Id]));
        infoBody.text = string.Join("\n\n", lines);
        infoWindow.SetActive(true);
    }

    public Sprite GetVehiclePreview(int index) => livePreview.GetIcon(Prototype(index));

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

    private void RefreshPreview()
    {
        Vehicle prototype = Prototype(selectedVehicleIndex);
        garageVehicleName.text = prototype != null ? prototype.DisplayName : string.Empty;
        garageVehicleDescription.text = prototype != null ? prototype.GarageDescription : string.Empty;
        VehiclePreview preview = CurrentScreen == Screen.Garage ? garagePreview
            : CurrentScreen == Screen.Configuration ? configurationPreview : null;
        livePreview.Show(preview?.Image, prototype, preview?.Shadow, CurrentScreen == Screen.Configuration, preview?.Background);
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
        if (scroll == configurationScroll)
        {
            int rows = Mathf.CeilToInt(VehicleCount / (float)ConfigurationColumns);
            if (rows <= ConfigurationRows) return;
            float topRow = (1f - scroll.verticalNormalizedPosition) * (rows - ConfigurationRows);
            int selectedRow = selectedVehicleIndex / ConfigurationColumns;
            if (selectedRow < topRow) topRow = selectedRow;
            else if (selectedRow + 1 > topRow + ConfigurationRows) topRow = selectedRow - ConfigurationRows + 1;
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(topRow / (rows - ConfigurationRows));
            scroll.StopMovement();
            return;
        }
        if (VehicleCount <= VisibleVehicleCells) return;
        scroll.horizontalNormalizedPosition = Mathf.Clamp01((selectedVehicleIndex - 3f) / (VehicleCount - VisibleVehicleCells));
    }

    private void RefreshSlots()
    {
        Clear(slotContainer);
        bool any = false;
        int[] slots = loadouts[SelectedLevel];
        int columns = Mathf.Min(LoadoutColumns, slots.Length);
        int rows = Mathf.CeilToInt(slots.Length / (float)LoadoutColumns);
        slotContainer.anchorMax = slotContainer.anchorMin + new Vector2(columns * .052f, rows * .105f);
        for (int i = 0; i < slots.Length; i++)
        {
            int index = slots[i];
            any |= index >= 0;
            float cellWidth = 1f / columns;
            float cellHeight = 1f / rows;
            float x = (i % LoadoutColumns) * cellWidth;
            float y = 1f - (i / LoadoutColumns + 1) * cellHeight;
            Button button = MakeRoundedButton(slotContainer, "Loadout slot " + (i + 1),
                new Rect(x + .05f * cellWidth, y + .25f * cellHeight, cellWidth * .9f, cellHeight * .72f),
                Color.white, "", () => SelectVehicle(index), 6f);
            button.gameObject.AddComponent<VehicleSlotDropTarget>().Initialize(this, i);
            AddPreview(button.transform, GetVehiclePreview(index), new Rect(0.04f, 0.08f, 0.92f, 0.84f));
            RectTransform badge = MakePanel(slotContainer, "Slot badge " + (i + 1),
                new Rect(x + .36f * cellWidth, y + .015f * cellHeight, cellWidth * .28f, cellHeight * .19f), Color.white, 100f).rectTransform;
            MakeText(badge, "Slot number", new Rect(0f, 0f, 1f, 1f), (i + 1).ToString(), 14, Color.black);
        }
        configurationStart.interactable = any;
    }

    private void RefreshLevels()
    {
        Clear(levelContainer);
        for (int i = 0; i < LevelTileCount; i++)
        {
            bool playable = i == 0 && levels != null && levels.Length > 0 && levels[0] != null;
            string title = i == 0 ? "Demo" : i.ToString();
            RectTransform space = MakeRect(levelContainer, "Level cell " + title,
                new Rect(.065f + i % 5 * .185f, .72f - i / 5 * .32f, .13f, .21f));
            RectTransform card = MakeRect(space, "Card", new Rect(0, 0, 1, 1));
            var fit = card.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1.12f;
            Button button = MakeRoundedButton(card, "Level " + title, new Rect(0, 0, 1, 1),
                new Color(.95f, .95f, .95f), title, playable ? () => SelectLevel(0) : (UnityEngine.Events.UnityAction)null,
                14f, 3f, i == 0 ? 52 : 64);
            if (!playable) button.transition = Selectable.Transition.None;
            button.interactable = playable;
            if (i == 0)
            {
                button.GetComponentInChildren<Text>().rectTransform.localRotation = Quaternion.Euler(0, 0, 35);
                // Clip the diagonal ribbon to the same rough paper outline as the card.
                button.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                Image ribbon = MakeImage(button.transform, "Free ribbon", new Rect(.15f, .155f, 1.3f, .21f), Color.red);
                ribbon.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                ribbon.raycastTarget = false;
                Text free = MakeText(button.transform, "Free label", new Rect(.58f, .15f, .43f, .22f), "Free", 24, Color.white);
                free.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            if (!playable)
            {
                // Fade the paper and number together; keep the overlaid lock clear.
                var faded = button.gameObject.AddComponent<CanvasGroup>();
                faded.alpha = .42f;
                faded.interactable = false;
                faded.blocksRaycasts = false;
                Image icon = MakeImage(card, "Permanently locked", new Rect(.53f, .045f, .43f, .47f), Color.white);
                icon.sprite = levelLockSprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = levelLockSprite != null;
            }
        }
    }

    private void BeginKeyCapture(Enum action)
    {
        CancelKeyCapture();
        waitingForAction = action;
        waitingFrame = Time.frameCount;
        bindingLabels[action].text = "...";
        bindingMessage.text = "Press a key or mouse button. Escape cancels.";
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
        foreach (KeyValuePair<Enum, Text> pair in bindingLabels) pair.Value.text = BindingName(profile[pair.Key]);
    }

    private static string BindingName(KeyCode key) => key == KeyCode.Mouse0 ? "Left click"
        : key == KeyCode.Mouse1 ? "Right click" : key.ToString();

    private void SetScreen(Screen screen)
    {
        CloseGarageSelection();
        CloseShiftSelection();
        CloseControls();
        infoWindow.SetActive(false);
        CurrentScreen = screen;
        if (backgroundMusic == null) backgroundMusic = GetComponent<BackgroundMusic>();
        if (backgroundMusic != null)
            backgroundMusic.SetGarage(screen != Screen.Gameplay);
        foreach (KeyValuePair<Screen, GameObject> panel in panels) panel.Value.SetActive(panel.Key == screen);
        RefreshPreview();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        Canvas.ForceUpdateCanvases();
    }

    private void BuildUI()
    {
        livePreview = GetComponent<GarageVehiclePreview>();
        if (livePreview == null) livePreview = gameObject.AddComponent<GarageVehiclePreview>();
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

        RectTransform garage = Panel(Screen.Garage, GarageSelection.Background(garageBackground));
        RectTransform selection = Panel(Screen.Levels, GarageSelection.Background(levelSelectionBackground != null ? levelSelectionBackground : garageBackground));
        RectTransform configuration = Panel(Screen.Configuration, GarageSelection.Background(configurationBackground != null ? configurationBackground : garageBackground));
        RectTransform gameplay = Panel(Screen.Gameplay, null, false);
        RectTransform results = Panel(Screen.Results, null, false);
        RectTransform paused = Panel(Screen.Paused, null, false);

        garagePreview = BuildVehicleView(garage);
        configurationPreview = BuildVehicleView(configuration, true);
        RectTransform vehicleDetails = MakePanel(garage, "Selected vehicle details", new Rect(.19f, .72f, .62f, .17f),
            new Color(.045f, .055f, .06f, .78f), 12f).rectTransform;
        vehicleDetails.GetComponent<Graphic>().raycastTarget = false;
        garageVehicleName = MakeText(vehicleDetails, "Vehicle name", new Rect(.035f, .66f, .93f, .25f), "", 28, Color.white);
        garageVehicleDescription = MakeText(vehicleDetails, "Vehicle description", new Rect(.045f, .12f, .91f, .49f),
            "", 21, Color.white, TextAnchor.MiddleLeft);
        garageVehicleDescription.fontStyle = FontStyle.Normal;
        garageVehicleDescription.horizontalOverflow = HorizontalWrapMode.Wrap;
        garageVehicleDescription.verticalOverflow = VerticalWrapMode.Truncate;
        MakeRoundedButton(garage, "Garage", new Rect(.205f, .165f, .11f, .07f), Color.white, "Garage", OpenGarageSelection, 12f, 4f);
        Button garageBack = MakeImageButton(garage, "Back", BackRect, backButtonSprite, "Back", null);
        garageBack.interactable = false;
        ColorBlock backColors = garageBack.colors;
        backColors.disabledColor = Color.white;
        garageBack.colors = backColors;
        garageStart = MakeImageButton(garage, "Start", StartRect, startButtonSprite, "Start", ShowLevelSelection);
        MakeImageButton(garage, "Vehicle info", new Rect(0.74f, 0.165f, 0.045f, 0.07f), infoButtonSprite, "i", OpenVehicleInfo);
        garageScroll = BuildVehicleTray(garage, "Vehicle thumbnails", false, garageHighlights);
        configurationScroll = BuildConfigurationGrid(configuration);

        MakeImageButton(selection, "Back", BackRect, backButtonSprite, "Back", ShowGarage);
        levelContainer = MakePanel(selection, "Level button container", new Rect(.1885f, .145f, .623f, .82f),
            new Color(0.32f, 0.33f, 0.33f), 40f, 5f).rectTransform;

        MakeImageButton(configuration, "Back", BackRect, backButtonSprite, "Back", ShowLevelSelection);
        configurationStart = MakeImageButton(configuration, "Start", StartRect, startButtonSprite, "Start", () => StartConfiguredLevel());
        slotContainer = MakePanel(configuration, "Level vehicle slots", new Rect(.55f, .59f, .26f, .105f), TrayColor, 5f).rectTransform;
        controlsButton = MakeImageButton(configuration, "Vehicle controls", new Rect(.55f, .095f, .10f, .055f),
            controlsButtonSprite, "Controls", OpenControls);
        MakeRoundedButton(configuration, "Shift", new Rect(.665f, .095f, .10f, .055f), Color.white, "Shift", OpenShiftSelection, 14f, 3f, 25);

        timerLabel = MakeText(gameplay, "Run timer", new Rect(0.015f, 0.9f, 0.24f, 0.08f), "Time: 0.00s", 24, Color.white, TextAnchor.MiddleLeft);
        timerLabel.fontStyle = FontStyle.Normal;
        timerLabel.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        RectTransform progressBar = MakePanel(gameplay, "Level progress background", new Rect(.285f, .928f, .50f, .022f),
            new Color(.48f, .48f, .48f, .9f), 100f).rectTransform;
        progressBar.GetComponent<Graphic>().raycastTarget = false;
        progressFill = MakePanel(progressBar, "Level progress fill", new Rect(0, 0, 0, 1), Color.white, 100f);
        progressFill.raycastTarget = false;
        progressLabel = MakeText(gameplay, "Level progress percentage", new Rect(.445f, .855f, .18f, .06f), "0%", 28, Color.white);
        progressLabel.fontStyle = FontStyle.Normal;
        progressLabel.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
        speedLabel = MakeText(gameplay, "Current speed", new Rect(.79f, .02f, .185f, .075f), "0 km/h", 36, Color.white, TextAnchor.LowerRight);
        speedLabel.fontStyle = FontStyle.Normal;
        speedLabel.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
        gameplaySlots = MakePanel(gameplay, "Equipped vehicle slots", new Rect(0.35f, 0.02f, 0.3f, 0.085f), TrayColor, 8f).rectTransform;
        RectTransform durabilityBar = MakePanel(gameplay, "Durability background", new Rect(0.35f, 0.125f, 0.3f, 0.037f),
            new Color(0.44f, 0.44f, 0.44f), 100f).rectTransform;
        durabilityBar.GetComponent<Graphic>().raycastTarget = false;
        durabilityFill = MakePanel(durabilityBar, "Durability", new Rect(0f, 0f, 1f, 1f), new Color(0.57f, 0.12f, 0.13f), 100f);
        durabilityFill.raycastTarget = false;
        lowDurabilityLabel = MakeText(gameplay, "Low durability warning", new Rect(0.3f, 0.17f, 0.4f, 0.055f), "Low durability!", 30, new Color(1f, 0.2f, 0.15f));
        lowDurabilityLabel.enabled = false;
        gameplayMessage = MakeText(gameplay, "Gameplay message", new Rect(0.2f, 0.24f, 0.6f, 0.06f), "", 28, Color.white);
        gameplayMessage.gameObject.AddComponent<Shadow>().effectColor = Color.black;
        Button pauseButton = MakeRoundedButton(gameplay, "Pause", new Rect(.935f, .91f, .045f, .065f),
            Color.white, "", manager.PauseLevel, 10f, 3f);
        MakeImage(pauseButton.transform, "Pause bar left", new Rect(.32f, .23f, .12f, .54f), Color.black).raycastTarget = false;
        MakeImage(pauseButton.transform, "Pause bar right", new Rect(.56f, .23f, .12f, .54f), Color.black).raycastTarget = false;

        resultsBackdropView = MakeRect(results, "Blurred gameplay", new Rect(0f, 0f, 1f, 1f)).gameObject.AddComponent<RawImage>();
        resultsBackdropView.raycastTarget = false;
        MakeImage(results, "Results tint", new Rect(0f, 0f, 1f, 1f), new Color(0.21f, 0.20f, 0.20f, 0.62f));
        resultsTitle = MakeText(results, "Result title", new Rect(0.25f, 0.68f, 0.5f, 0.12f), "Finished", 56, Color.white);
        resultsTime = MakeText(results, "Completion time", new Rect(0.25f, 0.61f, 0.5f, 0.07f), "", 27, Color.white);
        resultsTime.fontStyle = FontStyle.Normal;
        RectTransform starRow = MakeRect(results, "Stars", new Rect(0.37f, 0.43f, 0.26f, 0.15f));
        resultsStars = starRow.gameObject;
        for (int i = 0; i < 3; i++)
        {
            resultStars[i] = MakeImage(starRow, "Star " + (i + 1), new Rect(i / 3f + 0.018f, 0f, 0.297f, 1f), Color.white);
            resultStars[i].sprite = emptyStarSprite;
            resultStars[i].preserveAspect = true;
            resultStars[i].raycastTarget = false;
        }
        MakeImageButton(results, "Garage", new Rect(0.37f, 0.255f, 0.11f, 0.08f), garageButtonSprite, "Garage", manager.ReturnToGarage);
        MakeImageButton(results, "Restart", new Rect(0.52f, 0.255f, 0.11f, 0.08f), restartButtonSprite, "Restart", manager.RestartLevel);

        pauseBackdropView = MakeRect(paused, "Blurred gameplay", new Rect(0f, 0f, 1f, 1f)).gameObject.AddComponent<RawImage>();
        pauseBackdropView.raycastTarget = false;
        MakeImage(paused, "Pause tint", new Rect(0f, 0f, 1f, 1f), new Color(.21f, .20f, .20f, .62f));
        MakeText(paused, "Pause title", new Rect(.25f, .68f, .5f, .12f), "Paused", 56, Color.white);
        pauseTime = MakeText(paused, "Paused time", new Rect(.25f, .61f, .5f, .07f), "", 27, Color.white);
        pauseTime.fontStyle = FontStyle.Normal;
        MakeRoundedButton(paused, "Garage", new Rect(.25f, .34f, .14f, .08f), Color.white, "Garage", manager.ReturnToGarage, 14f, 4f);
        MakeRoundedButton(paused, "Retry", new Rect(.43f, .34f, .14f, .08f), Color.white, "Retry", manager.RestartLevel, 14f, 4f);
        MakeRoundedButton(paused, "Continue", new Rect(.61f, .34f, .14f, .08f), Color.white, "Continue", manager.ContinueLevel, 14f, 4f);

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
        BuildShiftSelection();
        BuildGarageSelection();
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

    private VehiclePreview BuildVehicleView(RectTransform parent, bool configuration = false)
    {
        RectTransform backdrop = null;
        if (configuration && parent.TryGetComponent<Image>(out var panel) && panel.sprite != null)
        {
            Image background = MakeImage(parent, "Garage background", new Rect(0, 0, 1, 1), Color.white);
            background.sprite = panel.sprite;
            background.raycastTarget = false;
            backdrop = background.rectTransform;
            panel.sprite = null;
            panel.color = new Color(.19f, .23f, .28f);
        }
        // The preview floor is 15% up this frame, just above the garage buttons and slots.
        Rect frameRect = new Rect(0.17f, 0.15f, 0.66f, 0.72f);
        RectTransform frame = MakeRect(parent, "Vehicle preview", frameRect);
        RectTransform shadowBounds = MakeRect(frame, "Vehicle shadow bounds", new Rect(0.5f, 0.11f, 0f, 0.07f));
        Image shadow = MakeImage(shadowBounds, "Vehicle shadow", new Rect(0f, 0f, 1f, 1f), Color.white);
        shadow.sprite = vehicleShadow;
        shadow.raycastTarget = false;
        shadow.enabled = vehicleShadow != null;
        MenuPanelGraphic contactShadow = MakePanel(shadowBounds, "Contact shadow", new Rect(0.0625f, 0.143f, 0.875f, 0.571f), new Color(0f, 0f, 0f, 0.36f));
        contactShadow.Oval = true;
        contactShadow.raycastTarget = false;
        // Render across the whole menu so large vehicles can extend beyond the
        // central frame. The frame still defines zoom, shadows and landing height.
        RawImage preview = MakeRect(frame, "Live vehicle", new Rect(-frameRect.x / frameRect.width,
            -frameRect.y / frameRect.height, 1f / frameRect.width, 1f / frameRect.height)).gameObject.AddComponent<RawImage>();
        preview.maskable = false;
        preview.raycastTarget = false;
        if (!configuration)
        {
            MakeImageButton(parent, "Previous vehicle", new Rect(0.028f, 0.39f, 0.065f, 0.12f), leftArrowSprite, "<", () => CycleVehicle(-1));
            MakeImageButton(parent, "Next vehicle", new Rect(0.91f, 0.39f, 0.065f, 0.12f), rightArrowSprite, ">", () => CycleVehicle(1));
        }
        return new VehiclePreview { Image = preview, Shadow = shadowBounds, Background = backdrop };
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
        ScrollRect scroll = tray.gameObject.AddComponent<VehicleTrayScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        for (int i = 0; i < cells; i++)
        {
            if (i < VehicleCount) AddThumbnail(content, i, CellRect(i, cells), draggable, highlights);
            else MakePanel(content, "Empty vehicle cell " + (i + 1), CellRect(i, cells), CellColor, 7f).raycastTarget = false;
        }
        return scroll;
    }

    private ScrollRect BuildConfigurationGrid(RectTransform parent)
    {
        RectTransform tray = MakePanel(parent, "Draggable vehicles", new Rect(.55f, .165f, .43f, .41f), TrayColor, 9f).rectTransform;
        RectTransform viewport = MakeRect(tray, "Viewport", new Rect(.004f, .01f, .992f, .98f));
        viewport.gameObject.AddComponent<RectMask2D>();
        int rows = Mathf.Max(ConfigurationRows, Mathf.CeilToInt(VehicleCount / (float)ConfigurationColumns));
        RectTransform content = MakeRect(viewport, "Content", new Rect(0, 1f - rows / (float)ConfigurationRows, 1, rows / (float)ConfigurationRows));
        content.pivot = new Vector2(0, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        ScrollRect scroll = tray.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35f;
        for (int i = 0; i < rows * ConfigurationColumns; i++)
        {
            var area = new Rect((i % ConfigurationColumns + .025f) / ConfigurationColumns,
                1f - (i / ConfigurationColumns + .95f) / rows, .95f / ConfigurationColumns, .90f / rows);
            if (i < VehicleCount) AddThumbnail(content, i, area, true, configurationHighlights);
            else MakePanel(content, "Empty vehicle cell " + (i + 1), area, CellColor, 7f).raycastTarget = false;
        }
        scroll.verticalNormalizedPosition = 1f;
        return scroll;
    }

    private void AddThumbnail(RectTransform parent, int index, Rect area, bool draggable, List<GameObject> highlights)
    {
        Button button = MakeRoundedButton(parent, "Vehicle " + index, area, CellColor, "", () => SelectVehicle(index), 7f);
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

    private void CaptureResultsBackdrop(RawImage backdropView = null)
    {
        RawImage view = backdropView != null ? backdropView : resultsBackdropView;
        Camera camera = Camera.main;
        if (camera == null) { view.enabled = false; return; }
        BackgroundCamera backgroundCamera = camera.GetComponent<BackgroundCamera>();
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
        RenderTexture previousTarget = camera.targetTexture;
        try
        {
            // The Overlay's native pixel rect must match the stack's offscreen
            // target too, so camera-space HUD clipping uses the snapshot size.
            camera.targetTexture = resultsBackdrop;
            // Include the gameplay HUD in the frozen background, then restore normal overlay UI.
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Max(camera.nearClipPlane + 0.01f, 1f);
            Canvas.ForceUpdateCanvases();
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                if (backgroundCamera == null || !backgroundCamera.CaptureSnapshot(resultsBackdrop))
                {
                    var request = new RenderPipeline.StandardRequest { destination = resultsBackdrop };
                    if (!RenderPipeline.SupportsRenderRequest(camera, request)) { view.enabled = false; return; }
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
            }
            else
            {
                camera.Render();
            }
        }
        finally
        {
            camera.targetTexture = previousTarget;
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
        view.texture = resultsBackdrop;
        view.enabled = true;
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
