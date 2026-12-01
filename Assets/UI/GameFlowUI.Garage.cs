using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class GameFlowUI
{
    private GameObject garageWindow;
    private ScrollRect garageStyleScroll;
    private readonly List<int> garageStyleIndices = new List<int>();
    private readonly List<GameObject> garageStyleOutlines = new List<GameObject>();
    private readonly List<Text> garageStyleStates = new List<Text>();

    public void OpenGarageSelection()
    {
        if (CurrentScreen != Screen.Garage) return;
        CloseShiftSelection(); CloseControls(); infoWindow.SetActive(false);
        RefreshGarageSelection();
        garageWindow.SetActive(true); garageWindow.transform.SetAsLastSibling();
        Canvas.ForceUpdateCanvases(); garageStyleScroll.StopMovement();
        int selected = garageStyleIndices.IndexOf(GarageSelection.SelectedIndex);
        garageStyleScroll.horizontalNormalizedPosition = Mathf.Max(0, selected) / (float)Mathf.Max(1, garageStyleIndices.Count - 1);
    }

    private void CloseGarageSelection()
    {
        if (garageWindow != null) garageWindow.SetActive(false);
    }

    public void SelectGarage(int index)
    {
        if (CurrentScreen != Screen.Garage || !GarageSelection.Select(index)) return;
        ApplyGarageBackground(); RefreshGarageSelection(); CloseGarageSelection();
    }

    private void ApplyGarageBackground()
    {
        panels[Screen.Garage].GetComponent<Image>().sprite = GarageSelection.Background(garageBackground);
        panels[Screen.Levels].GetComponent<Image>().sprite = GarageSelection.Background(levelSelectionBackground != null ? levelSelectionBackground : garageBackground);
        Sprite configured = GarageSelection.Background(configurationBackground != null ? configurationBackground : garageBackground);
        if (configurationPreview.Background != null) configurationPreview.Background.GetComponent<Image>().sprite = configured;
        else panels[Screen.Configuration].GetComponent<Image>().sprite = configured;
    }

    private void BuildGarageSelection()
    {
        garageWindow = MakeRect(CanvasTransform, "Garage selection", new Rect(0, 0, 1, 1)).gameObject;
        garageWindow.SetActive(false);
        var dim = MakeImage(garageWindow.transform, "Dismiss garage selection", new Rect(0, 0, 1, 1), new Color(.025f, .04f, .055f, .78f));
        var dismiss = AddButton(dim, CloseGarageSelection); dismiss.transition = Selectable.Transition.None;
        var modal = MakePanel(garageWindow.transform, "Garage selection panel", new Rect(.11f, .17f, .78f, .69f), Color.white, 22f, 3f).rectTransform;
        MakeText(modal, "Title", new Rect(.055f, .83f, .72f, .115f), "Garage", 36, Color.black, TextAnchor.MiddleLeft);
        MakeRoundedButton(modal, "Close", new Rect(.885f, .84f, .065f, .095f), new Color(.92f, .94f, .95f), "×", CloseGarageSelection, 10f, 0f, 30);
        var viewport = MakeRect(modal, "Garage options viewport", new Rect(.05f, .13f, .90f, .67f));
        viewport.gameObject.AddComponent<RectMask2D>();
        var styles = GarageSelection.Styles;
        for (int i = 0; i < styles.Length; i++) if (styles[i] != null && styles[i].Available) garageStyleIndices.Add(i);
        const float cardWidth = .48f, gap = .04f;
        float total = Mathf.Max(1f, garageStyleIndices.Count * cardWidth + Mathf.Max(0, garageStyleIndices.Count - 1) * gap);
        var content = MakeRect(viewport, "Garage options", new Rect(0, 0, total, 1));
        content.pivot = new Vector2(0, .5f); content.offsetMin = content.offsetMax = Vector2.zero;
        garageStyleScroll = viewport.gameObject.AddComponent<VehicleTrayScrollRect>();
        garageStyleScroll.viewport = viewport; garageStyleScroll.content = content;
        garageStyleScroll.horizontal = true; garageStyleScroll.vertical = false;
        garageStyleScroll.movementType = ScrollRect.MovementType.Clamped; garageStyleScroll.scrollSensitivity = 60;
        for (int i = 0; i < garageStyleIndices.Count; i++)
        {
            int index = garageStyleIndices[i]; var style = styles[index];
            var card = MakeRoundedButton(content, style.Name, new Rect(i * (cardWidth + gap) / total, .025f, cardWidth / total, .95f),
                new Color(.94f, .95f, .96f), "", () => SelectGarage(index), 14f);
            var colors = card.colors; colors.highlightedColor = colors.normalColor; card.colors = colors;
            var outline = MakePanel(card.transform, "Selected outline", new Rect(0, 0, 1, 1), new Color(.22f, .81f, 1f), 14f);
            outline.BorderWidth = 4f; outline.raycastTarget = false; garageStyleOutlines.Add(outline.gameObject);
            var preview = MakeImage(card.transform, "Garage preview", new Rect(.03f, .23f, .94f, .73f), Color.white);
            preview.sprite = style.Background; preview.preserveAspect = true; preview.raycastTarget = false;
            MakeText(card.transform, "Garage name", new Rect(.045f, .045f, .65f, .14f), style.Name, 26, Color.black, TextAnchor.MiddleLeft);
            garageStyleStates.Add(MakeText(card.transform, "Selection state", new Rect(.70f, .05f, .255f, .12f), "", 18, new Color(.04f, .47f, .60f)));
        }
    }

    private void RefreshGarageSelection()
    {
        int selected = GarageSelection.SelectedIndex;
        for (int i = 0; i < garageStyleIndices.Count; i++)
        {
            bool active = garageStyleIndices[i] == selected;
            garageStyleOutlines[i].SetActive(active); garageStyleStates[i].text = active ? "Selected" : "";
        }
    }
}
