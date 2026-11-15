using UnityEngine;

namespace VAArcticWorld30
{
    [DisallowMultipleComponent]
    public sealed class ArcticWorldRoot : MonoBehaviour
    {
        [Tooltip("Physical map width after the editor resize. Source meshes retain their original local coordinates.")]
        public float widthMetres = 30000f;
        public float walkableAngle = 55f;
        public int climbingLayer = -1;
        // Retained for saved flat prefabs. Rolling hills use terrainVariant.
        public bool isFlatVariant;
        // Empty on the older mountain and flat prefabs, so they are never
        // mistaken for the current rolling-hills terrain during an upgrade.
        public string terrainVariant = "";
        public Vector3 playerStart;
        [TextArea] public string notes = "Original terrain coordinates are retained for compatible upgrades. Use Resize Current World To 3 km to scale terrain, forest, lakes and paths together. Existing tree-size multipliers, slopes and geometry remain unchanged.";
    }
}
