using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Pointer helper added at runtime by OrbitMenuController. Sits on each ring node (index >= 0)
/// and on the full-screen background (index = -1, drag surface only).
/// Click = select / activate, drag = spin the ring.
/// </summary>
public class OrbitNode : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [HideInInspector] public OrbitMenuController owner;
    [HideInInspector] public int index = -1;

    private bool dragged;

    public bool Hovered { get; private set; }

    private void OnDisable()
    {
        Hovered = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Hovered = true;
        if (owner != null && index >= 0) owner.NodeHovered(index);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Hovered = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        dragged = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (dragged)
        {
            dragged = false;
            return;
        }

        if (owner != null && index >= 0) owner.NodeClicked(index);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragged = true;
        if (owner != null) owner.BeginDrag();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (owner != null) owner.Drag(eventData.delta.x);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (owner != null) owner.EndDrag();
    }
}
