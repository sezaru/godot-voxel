using System;

namespace GreedyVoxel
{
    /// <summary>
    /// Dense 3D grid of block IDs. 0 = air, >0 = solid material.
    /// Indexed as [x + SizeX * (y + SizeY * z)].
    /// </summary>
    public class VoxelVolume
    {
        public readonly int SizeX, SizeY, SizeZ;
        public readonly ushort[] Data;

        public VoxelVolume(int sx, int sy, int sz)
        {
            SizeX = sx;
            SizeY = sy;
            SizeZ = sz;
            Data = new ushort[sx * sy * sz];
        }

        private int Index(int x, int y, int z) => x + SizeX * (y + SizeY * z);

        public ushort Get(int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= SizeX || y >= SizeY || z >= SizeZ)
                return 0;
            return Data[Index(x, y, z)];
        }

        public void Set(int x, int y, int z, ushort type)
        {
            Data[Index(x, y, z)] = type;
        }

        public void Fill(ushort type)
        {
            Array.Fill(Data, type);
        }

        public void Clear()
        {
            Array.Clear(Data, 0, Data.Length);
        }

        public VoxelVolume Clone()
        {
            var copy = new VoxelVolume(SizeX, SizeY, SizeZ);
            Array.Copy(Data, copy.Data, Data.Length);
            return copy;
        }
    }
}
