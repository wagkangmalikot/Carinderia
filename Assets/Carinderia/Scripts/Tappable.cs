using System;
using UnityEngine;

namespace Carinderia
{
    /// <summary>Put on any world object the player can tap.</summary>
    public class Tappable : MonoBehaviour
    {
        public Action onTap;
        public void Tap() => onTap?.Invoke();
    }
}
