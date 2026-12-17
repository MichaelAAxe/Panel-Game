using UnityEngine;

namespace PanelGame
{
    /// <summary>Attached to anything the player can click; Target is a Terminal, Conductor, BreakerSlot or a string tag.</summary>
    public sealed class Clickable : MonoBehaviour
    {
        public object Target;
        public string Tooltip;
    }
}
