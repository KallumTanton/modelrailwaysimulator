using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ModelRailway
{
    /// <summary>Represents Placement Button data and behavior.</summary>
    public sealed class PlacementButton : MonoBehaviour, IPointerDownHandler
    {
        /// <summary>Begin for this placement Button.</summary>
        public Action begin;

        /// <summary>Updates on Pointer Down for placement Button.</summary>
        /// <param name="data">Pointer Event Data value supplied as data.</param>
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left)
                begin?.Invoke();
        }
    }
}
