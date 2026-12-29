using UnityEngine;

namespace Tidewall.Game
{
    /// <summary>Holds the generated meshes in one binary file, which is far smaller than Unity's text format.</summary>
    [PreferBinarySerialization]
    public sealed class MeshLibrary : ScriptableObject { }
}
