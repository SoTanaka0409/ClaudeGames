using UnityEngine;
using UnityEngine.EventSystems;

namespace SkyCrossing.UI
{
    /// <summary>やわらかいボタンの動き。乗せる 1.04倍／押す 0.95倍／はなして弾む。時間が止まっていても、実時間で動く。</summary>
    public sealed class SoftButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private bool over, down;
        private float bounceStart = -10f;
        private float scale = 1f;

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) { down = false; bounceStart = Time.unscaledTime; }

        private void OnDisable()
        {
            over = down = false;
            scale = 1f;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float target = down ? 0.95f : over ? 1.04f : 1f;
            float since = Time.unscaledTime - bounceStart;
            if (since >= 0f && since < 0.18f && !down)
            {
                target = 1f + 0.06f * Mathf.Sin(since / 0.18f * Mathf.PI);   // 1.0 → 1.06 → 1.0
                scale = target;
            }
            else
            {
                scale = Mathf.MoveTowards(scale, target, Time.unscaledDeltaTime * 3f);
            }
            transform.localScale = Vector3.one * scale;
        }
    }
}
