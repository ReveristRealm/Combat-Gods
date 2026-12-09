using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Marks a world object for the corner mini map. Markers register themselves while enabled,
    /// so objects in additively loaded scenes (village, loops, ruins) show up without wiring,
    /// and a pickup's icon disappears as soon as the pickup is disabled or destroyed.
    /// </summary>
    public sealed class MiniMapMarker : MonoBehaviour
    {
        public enum Kind { Bell, Well, Herb, Custom }

        private static readonly List<MiniMapMarker> active = new List<MiniMapMarker>();
        public static IReadOnlyList<MiniMapMarker> Active => active;

        [SerializeField] private Kind kind = Kind.Custom;
        [Tooltip("Only used when Kind is Custom.")]
        [SerializeField] private Color customColor = Color.white;
        [Tooltip("Keep the icon on the map rim when the object is out of range.")]
        [SerializeField] private bool pinToEdge = true;

        public Kind MarkerKind => kind;
        public bool PinToEdge => pinToEdge;
        public Vector3 Position => transform.position;

        public Color MarkerColor
        {
            get
            {
                switch (kind)
                {
                    case Kind.Bell: return new Color(0.92f, 0.70f, 0.22f, 1f);
                    case Kind.Well: return new Color(0.30f, 0.62f, 0.95f, 1f);
                    case Kind.Herb: return new Color(0.45f, 0.88f, 0.38f, 1f);
                    default: return customColor;
                }
            }
        }

        /// <summary>Set the kind from code, e.g. when a script adds the marker at runtime.</summary>
        public void Configure(Kind newKind, bool pin)
        {
            kind = newKind;
            pinToEdge = pin;
        }

        /// <summary>Adds a marker to the object if it doesn't have one yet.</summary>
        public static MiniMapMarker Ensure(GameObject go, Kind kind, bool pinToEdge)
        {
            var marker = go.GetComponent<MiniMapMarker>();
            if (!marker)
            {
                marker = go.AddComponent<MiniMapMarker>();
                marker.Configure(kind, pinToEdge);
            }
            return marker;
        }

        private void OnEnable()
        {
            if (!active.Contains(this))
                active.Add(this);
        }

        private void OnDisable() => active.Remove(this);
    }
}
