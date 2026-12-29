using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SkyCrossing.UI
{
    /// <summary>マウスを乗せた・外した・ドラッグした、を知らせる小さな部品（装備画面の「変える前→変えた後」と、姿を回すのに使う）。</summary>
    public sealed class UiPointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IDragHandler
    {
        public Action Enter;
        public Action Exit;
        public Action<Vector2> Drag;

        public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
        public void OnPointerExit(PointerEventData e) => Exit?.Invoke();
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e.delta);
    }
}
