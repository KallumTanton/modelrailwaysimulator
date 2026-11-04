using System;
using UnityEngine;
using UnityEngine.EventSystems;
namespace ModelRailway
{
    public sealed class RotaryDial : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public Action<double> changed;
        public RectTransform pointer;
        public double Value { get; private set; }
        float lastAngle;
        float Angle(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera,out var p);
            return Mathf.Atan2(p.x,p.y)*Mathf.Rad2Deg;
        }
        public void SetValue(double value){Value=Math.Clamp(value,0,1);if(pointer)pointer.localRotation=Quaternion.Euler(0,0,(float)(135-270*Value));}
        public void OnPointerDown(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            lastAngle=Angle(e);SetValue((Math.Clamp(lastAngle,-135,135)+135)/270.0);changed?.Invoke(Value);
        }
        public void OnDrag(PointerEventData e)
        {
            float angle=Angle(e);SetValue(Value+Mathf.DeltaAngle(lastAngle,angle)/270.0);lastAngle=angle;changed?.Invoke(Value);
        }
    }
}

