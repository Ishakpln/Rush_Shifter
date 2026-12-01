using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Treat a vertical wheel as previous/next along the horizontal vehicle tray.
public sealed class VehicleTrayScrollRect : ScrollRect
{
    public override void OnScroll(PointerEventData eventData)
    {
        Vector2 original = eventData.scrollDelta;
        if (Mathf.Abs(original.y) > Mathf.Abs(original.x))
            eventData.scrollDelta = new Vector2(original.y, 0f);
        base.OnScroll(eventData);
        eventData.scrollDelta = original;
    }
}
