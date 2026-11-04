using System;
using UnityEngine;
using UnityEngine.EventSystems;
namespace ModelRailway
{
    public sealed class PlacementButton : MonoBehaviour, IPointerDownHandler
    {
        public Action begin;
        public void OnPointerDown(PointerEventData data) { if(data.button==PointerEventData.InputButton.Left)begin?.Invoke(); }
    }
}

