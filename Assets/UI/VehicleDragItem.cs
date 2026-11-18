using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class VehicleDragItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public int VehicleIndex { get; private set; }
    private GameFlowUI owner;
    private RectTransform ghost;

    public void Initialize(GameFlowUI ui, int index)
    {
        owner = ui;
        VehicleIndex = index;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner == null) return;
        var image = new GameObject("Dragged vehicle", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        ghost = image.rectTransform;
        ghost.SetParent(owner.CanvasTransform, false);
        ghost.sizeDelta = new Vector2(150f, 70f);
        image.sprite = owner.GetVehiclePreview(VehicleIndex);
        image.preserveAspect = true;
        image.raycastTarget = false;
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            owner.CanvasTransform, eventData.position, eventData.pressEventCamera, out Vector2 point))
            ghost.anchoredPosition = point;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (ghost != null) Destroy(ghost.gameObject);
    }

    private void OnDisable()
    {
        if (ghost != null) Destroy(ghost.gameObject);
    }
}
