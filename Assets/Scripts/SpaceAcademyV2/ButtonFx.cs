using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpaceAcademyV2
{
    // Hover / press scale + click sound for any Selectable
    // ---------------------------------------------------------------------
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public float hoverScale = 1.06f;
        public float pressScale = 0.94f;
        public bool silent;
        Vector3 baseScale = Vector3.one;
        bool hover, down;
        Selectable sel;

        void Awake() { baseScale = transform.localScale; sel = GetComponent<Selectable>(); }
        void OnDisable() { hover = down = false; transform.localScale = baseScale; }

        bool Active { get { return sel == null || sel.interactable; } }

        void Update()
        {
            float k = 1f;
            if (Active) k = down ? pressScale : (hover ? hoverScale : 1f);
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * k, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
        }

        public void OnPointerEnter(PointerEventData e) { hover = true; if (Active && !silent) Sfx.Play(Snd.Hover); }
        public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }
        public void OnPointerClick(PointerEventData e) { if (Active && !silent) Sfx.Play(Snd.Click); }
    }
}
