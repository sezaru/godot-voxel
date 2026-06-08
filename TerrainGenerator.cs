using Godot;
using System;

namespace GreedyVoxel
{
    public struct TerrainOptions
    {
        public int   Size;       // width & depth in voxels
        public int   Height;     // max Y voxels
        public int   Seed;
        public float Scale;      // noise frequency (default 0.04)
        public float WaterLevel; // fraction of Height (default 0.32)
    }

    public static class TerrainGenerator
    {
        /// <summary>
        /// Generate a heightmap terrain VoxelVolume using Godot's FastNoiseLite (FBM Perlin).
        /// Matches the paper's test scenario: water/sand/grass/dirt/rock/snow by altitude.
        /// Must be called on the main Godot thread (FastNoiseLite is a Godot Object).
        /// </summary>
        public static VoxelVolume Generate(TerrainOptions opts)
        {
            float scale     = opts.Scale      == 0f ? 0.04f : opts.Scale;
            float waterFrac = opts.WaterLevel == 0f ? 0.32f : opts.WaterLevel;
            int waterLevel  = (int)(opts.Height * waterFrac);

            var noise = new FastNoiseLite();
            noise.Seed             = opts.Seed;
            noise.NoiseType        = FastNoiseLite.NoiseTypeEnum.Perlin;
            noise.Frequency        = scale;
            noise.FractalOctaves   = 5;
            noise.FractalGain      = 0.5f;
            noise.FractalLacunarity = 2.0f;
            noise.FractalType      = FastNoiseLite.FractalTypeEnum.Fbm;

            var vol = new VoxelVolume(opts.Size, opts.Height, opts.Size);

            for (int z = 0; z < opts.Size; z++)
            {
                for (int x = 0; x < opts.Size; x++)
                {
                    // GetNoise2D returns -1..1 → remap to 0..1.
                    float n = (noise.GetNoise2D(x, z) + 1f) * 0.5f;
                    int   h = Math.Clamp((int)(n * opts.Height), 1, opts.Height - 1);

                    for (int y = 0; y <= h; y++)
                        vol.Set(x, y, z, BlockAt(y, h, opts.Height, waterLevel));

                    if (h < waterLevel)
                        for (int y = h + 1; y <= waterLevel; y++)
                            vol.Set(x, y, z, (ushort)BlockType.Water);
                }
            }

            return vol;
        }

        private static ushort BlockAt(int y, int surface, int height, int waterLevel)
        {
            float snowLine = height * 0.78f;
            float rockLine = height * 0.58f;

            if (y < surface - 2)          return (ushort)BlockType.Rock;
            if (y >= snowLine)             return (ushort)BlockType.Snow;
            if (y >= rockLine)             return (ushort)BlockType.Rock;
            if (surface <= waterLevel + 1) return (ushort)BlockType.Sand;
            if (y == surface)              return (ushort)BlockType.Grass;
            return (ushort)BlockType.Dirt;
        }
    }
}
