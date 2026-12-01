using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class GameFlowUI
{
    [Header("Shift animation selector")]
    [Tooltip("Optional preview overrides. Otherwise the catalog's Hypercar and Supercar are used.")]
    [SerializeField] private Vehicle shiftPreviewFrom;
    [SerializeField] private Vehicle shiftPreviewTo;
    [SerializeField, Range(.5f, 1f)] private float shiftPopupScale = .75f;
    [SerializeField, Range(.5f, .85f)] private float shiftCardWidth = .67f;
    [SerializeField, Range(.02f, .2f)] private float shiftCardGap = .10f;
    [SerializeField] private Color shiftSelectionColor = new Color(.22f, .81f, 1f);

    private GameObject shiftWindow;
    private ScrollRect shiftScroll;
    private readonly List<GameObject> shiftOutlines = new List<GameObject>();
    private readonly List<Text> shiftStates = new List<Text>();
    private readonly List<MenuPanelGraphic> shiftBadges = new List<MenuPanelGraphic>();

    public void OpenShiftSelection()
    {
        if (CurrentScreen != Screen.Configuration) return;
        CloseControls(); infoWindow.SetActive(false);
        shiftWindow.SetActive(true); shiftWindow.transform.SetAsLastSibling();
        RefreshShiftSelection();
        Canvas.ForceUpdateCanvases();
        ScrollToShift(VehicleTransitionSelection.SelectedIndex);
    }

    private void CloseShiftSelection()
    {
        if (shiftWindow != null) shiftWindow.SetActive(false);
    }

    private Vehicle ShiftPreviewVehicle(string prefabName)
    {
        foreach (GameObject prefab in stage.AvailableVehicles)
            if (prefab != null && prefab.name == prefabName) return prefab.GetComponent<Vehicle>();
        return null;
    }

    private void BuildShiftSelection()
    {
        shiftWindow = MakeImage(CanvasTransform, "Shift animation selection", new Rect(0, 0, 1, 1), new Color(.025f, .04f, .055f, .86f)).gameObject;
        shiftWindow.SetActive(false);
        RectTransform modal = MakeRect(shiftWindow.transform, "Popup content", new Rect(0, 0, 1, 1));
        modal.localScale = Vector3.one * shiftPopupScale;

        RectTransform tray = MakePanel(modal, "Animation carousel", new Rect(.05f, .18f, .90f, .60f), new Color(.72f, .75f, .77f), 20f).rectTransform;
        RectTransform viewport = MakeRect(tray, "Viewport", new Rect(0, .025f, 1, .95f));
        viewport.gameObject.AddComponent<RectMask2D>();
        int count = VehicleTransitionSelection.Styles.Length;
        const float padding = .055f;
        float width = count * shiftCardWidth + (count - 1) * shiftCardGap + padding * 2;
        RectTransform content = MakeRect(viewport, "Animation cards", new Rect(0, 0, width, 1));
        content.pivot = new Vector2(0, .5f); content.offsetMin = content.offsetMax = Vector2.zero;
        shiftScroll = tray.gameObject.AddComponent<VehicleTrayScrollRect>();
        shiftScroll.viewport = viewport; shiftScroll.content = content;
        shiftScroll.horizontal = true; shiftScroll.vertical = false;
        shiftScroll.movementType = ScrollRect.MovementType.Clamped; shiftScroll.scrollSensitivity = 60;
        Vehicle from = shiftPreviewFrom != null ? shiftPreviewFrom : ShiftPreviewVehicle("Hypercar");
        Vehicle to = shiftPreviewTo != null ? shiftPreviewTo : ShiftPreviewVehicle("Supercar");
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var style = VehicleTransitionSelection.Styles[i];
            var effect = style.Load();
            float x = (padding + i * (shiftCardWidth + shiftCardGap)) / width;
            Button card = MakeRoundedButton(content, style.Name, new Rect(x, .055f, shiftCardWidth / width, .89f), Color.white, "", () =>
            {
                VehicleTransitionSelection.Select(index); RefreshShiftSelection(); ScrollToShift(index);
            }, 22f);
            ColorBlock cardColors = card.colors;
            cardColors.highlightedColor = cardColors.normalColor;
            card.colors = cardColors;
            card.interactable = effect != null;
            var glow = MakePanel(card.transform, "Cyan selection glow", new Rect(-.008f, -.014f, 1.016f, 1.028f), new Color(shiftSelectionColor.r, shiftSelectionColor.g, shiftSelectionColor.b, .23f), 26f);
            glow.BorderWidth = 10f; glow.raycastTarget = false;
            var outline = MakePanel(glow.transform, "Selection outline", new Rect(.008f, .014f, .984f, .972f), shiftSelectionColor, 22f);
            outline.BorderWidth = 3f; outline.raycastTarget = false;
            shiftOutlines.Add(glow.gameObject);
            MakeText(card.transform, "Animation name", new Rect(.065f, .80f, .87f, .12f), style.Name, 34, new Color(.07f, .09f, .12f));
            RawImage preview = MakeRect(card.transform, "Live Hypercar to Supercar", new Rect(.04f, .22f, .92f, .56f)).gameObject.AddComponent<RawImage>();
            preview.raycastTarget = false;
            if (from != null && to != null && effect != null)
                preview.gameObject.AddComponent<TransitionCardPreview>().Configure(preview, from, to, effect, i);
            else
                MakeText(card.transform, "Preview unavailable", new Rect(.1f, .35f, .8f, .2f), "Preview unavailable", 22, Color.gray);
            var description = MakeText(card.transform, "Description", new Rect(.06f, .145f, .88f, .065f), style.Description, 20, new Color(.35f, .40f, .45f));
            description.fontStyle = FontStyle.Normal;
            var badge = MakePanel(card.transform, "Selection badge", new Rect(.34f, .035f, .32f, .085f), shiftSelectionColor, 16f);
            badge.raycastTarget = false; shiftBadges.Add(badge);
            shiftStates.Add(MakeText(badge.transform, "Selection state", new Rect(.05f, .02f, .9f, .96f), "", 18, new Color(.07f, .17f, .22f)));
        }
        MakeImageButton(modal, "Back", new Rect(.07f, .06f, .14f, .08f), backButtonSprite, "Back", CloseShiftSelection);
    }

    private void RefreshShiftSelection()
    {
        for (int i = 0; i < shiftOutlines.Count; i++)
        {
            bool selected = i == VehicleTransitionSelection.SelectedIndex;
            shiftOutlines[i].SetActive(selected);
            shiftStates[i].text = selected ? "SELECTED" : "SELECT";
            shiftBadges[i].color = selected ? shiftSelectionColor : new Color(.90f, .93f, .94f);
        }
    }

    private void ScrollToShift(int index)
    {
        shiftScroll.StopMovement();
        shiftScroll.horizontalNormalizedPosition = index / (float)Mathf.Max(1, VehicleTransitionSelection.Styles.Length - 1);
    }
}
