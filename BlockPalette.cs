using Godot;

namespace GreedyVoxel
{
    public enum BlockType : ushort
    {
        Air   = 0,
        Water = 1,
        Sand  = 2,
        Grass = 3,
        Dirt  = 4,
        Rock  = 5,
        Snow  = 6,
    }

    /// <summary>
    /// Default vertex-color palette indexed by block type ID.
    /// Extend or replace with your own Color[] for custom blocks.
    /// </summary>
    public static class BlockPalette
    {
        public static Color[] Colors = new Color[]
        {
            new Color(0f,    0f,    0f),    // 0 Air (unused)
            new Color(0.16f, 0.43f, 0.7f), // 1 Water
            new Color(0.86f, 0.79f, 0.52f),// 2 Sand
            new Color(0.32f, 0.6f,  0.26f),// 3 Grass
            new Color(0.45f, 0.33f, 0.22f),// 4 Dirt
            new Color(0.5f,  0.5f,  0.52f),// 5 Rock
            new Color(0.95f, 0.96f, 0.98f),// 6 Snow
        };
    }
}
