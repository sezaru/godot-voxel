using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GreedyVoxel
{
    /// <summary>
    /// Grid-based chunk orchestrator. Manages load/unload and async terrain generation.
    /// Add to a scene and call GenerateTerrainChunk(coord) to populate chunks.
    ///
    /// Chunk grid coordinates (Vector3I) map to world positions:
    ///   position = coord * (ChunkSizeX, ChunkSizeY, ChunkSizeZ)
    /// </summary>
    public partial class ChunkManager : Node3D
    {
        [Export] public int ChunkSizeX { get; set; } = 16;
        [Export] public int ChunkSizeY { get; set; } = 128;
        [Export] public int ChunkSizeZ { get; set; } = 16;
        [Export] public int Seed       { get; set; } = 42;

        // Exposed so callers can inject a custom palette for all managed chunks.
        public Color[] Palette { get; set; } = null;

        private readonly Dictionary<Vector3I, VoxelChunk> _chunks = new();

        // --- Chunk lifecycle --------------------------------------------

        public VoxelChunk GetChunk(Vector3I coord) =>
            _chunks.TryGetValue(coord, out var c) ? c : null;

        public VoxelChunk GetOrCreateChunk(Vector3I coord)
        {
            if (_chunks.TryGetValue(coord, out var existing))
                return existing;

            var chunk = new VoxelChunk { AutoCollision = true };
            if (Palette != null) chunk.Palette = Palette;
            chunk.Position = new Vector3(
                coord.X * ChunkSizeX,
                coord.Y * ChunkSizeY,
                coord.Z * ChunkSizeZ);
            AddChild(chunk);
            _chunks[coord] = chunk;
            return chunk;
        }

        public void UnloadChunk(Vector3I coord)
        {
            if (!_chunks.TryGetValue(coord, out var chunk)) return;
            chunk.QueueFree();
            _chunks.Remove(coord);
        }

        public void UnloadAll()
        {
            foreach (var coord in new List<Vector3I>(_chunks.Keys))
                UnloadChunk(coord);
        }

        // --- Terrain generation -----------------------------------------

        /// <summary>
        /// Generate terrain at coord synchronously. OK for single chunks or editor tools.
        /// </summary>
        public VoxelChunk GenerateTerrainChunk(Vector3I coord)
        {
            var chunk = GetOrCreateChunk(coord);
            chunk.Volume = TerrainGenerator.Generate(MakeTerrainOptions(coord));
            chunk.Rebuild();
            return chunk;
        }

        /// <summary>
        /// Generate terrain at coord asynchronously. Quad computation runs off main thread.
        /// </summary>
        public async Task<VoxelChunk> GenerateTerrainChunkAsync(Vector3I coord)
        {
            var chunk = GetOrCreateChunk(coord);
            var opts  = MakeTerrainOptions(coord);

            // TerrainGenerator.Generate needs FastNoiseLite (Godot Object) on main thread.
            chunk.Volume = TerrainGenerator.Generate(opts);

            // Greedy mesh computation runs on thread pool.
            await chunk.RebuildAsync();
            return chunk;
        }

        /// <summary>
        /// Generate a rectangular grid of terrain chunks around origin.
        /// All chunks mesh in parallel via async tasks.
        /// </summary>
        public async Task GenerateTerrainGridAsync(int radiusX, int radiusZ, int yLayer = 0)
        {
            var tasks = new List<Task>();
            for (int cx = -radiusX; cx <= radiusX; cx++)
                for (int cz = -radiusZ; cz <= radiusZ; cz++)
                    tasks.Add(GenerateTerrainChunkAsync(new Vector3I(cx, yLayer, cz)));
            await Task.WhenAll(tasks);
        }

        // --- Custom volume ----------------------------------------------

        /// <summary>
        /// Set a pre-built volume at coord (characters, structures, etc.) and rebuild mesh.
        /// </summary>
        public async Task<VoxelChunk> SetVolumeAsync(Vector3I coord, VoxelVolume vol)
        {
            var chunk = GetOrCreateChunk(coord);
            chunk.Volume = vol;
            await chunk.RebuildAsync();
            return chunk;
        }

        // --- Internal ---------------------------------------------------

        private TerrainOptions MakeTerrainOptions(Vector3I coord) => new TerrainOptions
        {
            Size       = ChunkSizeX,
            Height     = ChunkSizeY,
            // Unique seed per chunk so adjacent chunks differ.
            Seed       = Seed + coord.X * 73856093 ^ coord.Z * 19349663,
            Scale      = 0.04f,
            WaterLevel = 0.32f,
        };
    }
}
