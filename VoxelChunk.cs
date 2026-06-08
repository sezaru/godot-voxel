using Godot;
using System.Threading.Tasks;

namespace GreedyVoxel
{
    /// <summary>
    /// Node3D that owns a VoxelVolume and keeps a greedy-meshed MeshInstance3D in sync.
    /// Drop into any scene. Set Volume and call Rebuild() (or RebuildAsync() for worlds).
    ///
    /// Usage:
    ///   var chunk = new VoxelChunk();
    ///   chunk.Volume = TerrainGenerator.Generate(opts);
    ///   AddChild(chunk);
    ///   await chunk.RebuildAsync();
    /// </summary>
    public partial class VoxelChunk : Node3D
    {
        [Export] public bool AutoCollision { get; set; } = true;

        private VoxelVolume    _volume;
        private MeshInstance3D _meshInstance;
        private StaticBody3D   _body;
        private StandardMaterial3D _material;

        // Custom palette — null falls back to BlockPalette.Colors.
        public Color[] Palette { get; set; } = null;

        public VoxelVolume Volume
        {
            get => _volume;
            set
            {
                _volume = value;
                if (IsInsideTree()) Rebuild();
            }
        }

        public override void _Ready()
        {
            _material = new StandardMaterial3D();
            _material.VertexColorUseAsAlbedo = true;

            _meshInstance = new MeshInstance3D();
            _meshInstance.MaterialOverride = _material;
            AddChild(_meshInstance);

            if (AutoCollision)
            {
                _body = new StaticBody3D();
                AddChild(_body);
            }

            if (_volume != null)
                Rebuild();
        }

        // --- Block manipulation -----------------------------------------

        public ushort GetBlock(int x, int y, int z) =>
            _volume?.Get(x, y, z) ?? 0;

        public void SetBlock(int x, int y, int z, ushort type)
        {
            _volume?.Set(x, y, z, type);
        }

        // --- Mesh rebuild -----------------------------------------------

        /// <summary>
        /// Synchronous rebuild — blocks the main thread. OK for small volumes (items, characters).
        /// </summary>
        public void Rebuild()
        {
            if (_volume == null || _meshInstance == null) return;

            var palette = Palette ?? BlockPalette.Colors;
            var mesh = GreedyMesher.BuildMesh(_volume, palette);
            ApplyMesh(mesh);
        }

        /// <summary>
        /// Async rebuild — quad generation runs on a thread pool thread, only Godot API calls
        /// happen on the main thread. Use for chunk-sized volumes (worlds).
        /// </summary>
        public async Task RebuildAsync()
        {
            if (_volume == null || _meshInstance == null) return;

            var palette  = Palette ?? BlockPalette.Colors;
            var snapshot = _volume; // capture; caller may swap volume while we run

            var (quads, _) = await Task.Run(() => GreedyMesher.GetQuads(snapshot));

            // Resumed on Godot main thread (Godot 4.2+ sync context).
            var mesh = GreedyMesher.QuadsToMesh(quads, palette);
            ApplyMesh(mesh);
        }

        // --- Stats -------------------------------------------------------

        /// <summary>
        /// Returns (facesBefore, facesAfter) without building a mesh — useful for benchmarking.
        /// </summary>
        public (int before, int after) GetReductionStats()
        {
            if (_volume == null) return (0, 0);
            var (quads, stats) = GreedyMesher.GetQuads(_volume);
            return (stats.FacesBefore, stats.QuadCount);
        }

        // --- Internal ---------------------------------------------------

        private void ApplyMesh(ArrayMesh mesh)
        {
            _meshInstance.Mesh = mesh;

            if (AutoCollision && _body != null)
            {
                foreach (Node child in _body.GetChildren())
                    child.QueueFree();

                if (mesh.GetSurfaceCount() > 0)
                {
                    var col = new CollisionShape3D();
                    col.Shape = mesh.CreateTrimeshShape();
                    _body.AddChild(col);
                }
            }
        }
    }
}
