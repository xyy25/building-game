using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>把 UGUI 的按下事件转成回调；WebGL 的鼠标锁定请求在按下时发起更可靠。</summary>
public sealed class PointerDownTrigger : MonoBehaviour, IPointerDownHandler
{
    public Action Pressed;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            Pressed?.Invoke();
    }
}
