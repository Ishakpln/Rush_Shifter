using UnityEngine;
using UnityEngine.EventSystems;

public class VehicleSlotDropTarget : MonoBehaviour, IDropHandler
{
    private GameFlowUI owner;
    private int slotIndex;

    public void Initialize(GameFlowUI ui, int index)
    {
        owner = ui;
        slotIndex = index;
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (eventData.pointerDrag == null || owner == null) return;
        VehicleDragItem item = eventData.pointerDrag.GetComponent<VehicleDragItem>();
        if (item != null) owner.AssignVehicle(slotIndex, item.VehicleIndex);
    }
}
