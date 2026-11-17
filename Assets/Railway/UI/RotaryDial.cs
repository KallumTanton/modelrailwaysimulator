using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ModelRailway
{
    /// <summary>Represents Rotary Dial data and behavior.</summary>
    public sealed class RotaryDial : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>Changed for this rotary Dial.</summary>
        public Action<double> changed;

        /// <summary>Stores started and ended for rotary Dial.</summary>
        public Action started,
            ended;

        /// <summary>Editing for this rotary Dial.</summary>
        bool editing;

        /// <summary>Pointer for this rotary Dial.</summary>
        public RectTransform pointer;

        /// <summary>Gets or sets value for rotary Dial.</summary>
        /// <value>Value for rotary Dial.</value>
        public double Value { get; private set; }

        /// <summary>Last Angle for this rotary Dial.</summary>
        float lastAngle;

        /// <summary>Returns angle from rotary Dial.</summary>
        /// <param name="e">Pointer Event Data value supplied as e.</param>
        /// <returns>The Angle float returned by this operation.</returns>
        float Angle(PointerEventData e)
        {
            var rect = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p);
            p -= rect.rect.center;
            return Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
        }

        /// <summary>Sets value.</summary>
        /// <param name="value">Numeric value supplied to this operation.</param>
        public void SetValue(double value)
        {
            Value = Math.Clamp(value, 0, 1);
            if (pointer)
                pointer.localRotation = Quaternion.Euler(0, 0, (float)(135 - 270 * Value));
        }

        /// <summary>Updates on Pointer Down for rotary Dial.</summary>
        /// <param name="e">Pointer Event Data value supplied as e.</param>
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left)
                return;
            editing = true;
            started?.Invoke();
            lastAngle = Angle(e);
            SetValue((Math.Clamp(lastAngle, -135, 135) + 135) / 270.0);
            changed?.Invoke(Value);
        }

        /// <summary>Updates on Drag for rotary Dial.</summary>
        /// <param name="e">Pointer Event Data value supplied as e.</param>
        public void OnDrag(PointerEventData e)
        {
            float angle = Angle(e);
            SetValue(Value + Mathf.DeltaAngle(lastAngle, angle) / 270.0);
            lastAngle = angle;
            changed?.Invoke(Value);
        }

        /// <summary>Updates on Pointer Up for rotary Dial.</summary>
        /// <param name="e">Pointer Event Data value supplied as e.</param>
        public void OnPointerUp(PointerEventData e)
        {
            if (editing)
            {
                editing = false;
                ended?.Invoke();
            }
        }

        /// <summary>Removes this component&apos;s listeners and input callbacks.</summary>
        void OnDisable()
        {
            if (editing)
            {
                editing = false;
                ended?.Invoke();
            }
        }
    }
}
