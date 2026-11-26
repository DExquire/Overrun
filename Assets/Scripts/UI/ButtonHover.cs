using UnityEngine;
using UnityEngine.EventSystems;

namespace Overrun.UI
{
    /// <summary>Small juicy scale-up on hover / squash on press for every generated button.</summary>
    public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        float target = 1f;
        float current = 1f;

        public void OnPointerEnter(PointerEventData e) { target = 1.06f; }
        public void OnPointerExit(PointerEventData e) { target = 1f; }
        public void OnPointerDown(PointerEventData e) { target = 0.94f; }
        public void OnPointerUp(PointerEventData e) { target = 1.04f; }

        void OnDisable()
        {
            target = 1f;
            current = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            if (Mathf.Abs(current - target) < 0.001f) return;
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            transform.localScale = Vector3.one * current;
        }
    }
}
