using UnityEngine;

namespace VAArcticWorld30
{
    [DisallowMultipleComponent]
    public sealed class ArcticWorldRoot : MonoBehaviour
    {
        public float widthMetres = 30000f;
        public float walkableAngle = 55f;
        public int climbingLayer = -1;
        // Retained for saved flat prefabs. Rolling hills use terrainVariant.
        public bool isFlatVariant;
        // Empty on the older mountain and flat prefabs, so they are never
        // mistaken for the current rolling-hills terrain during an upgrade.
        public string terrainVariant = "";
        public Vector3 playerStart;
        [TextArea] public string notes = "30000 x 30000 metres. Rounded snowy hills and gentle valleys with slopes below 18 degrees. Static collision remains at full resolution; render detail changes with distance.";
    }
}
