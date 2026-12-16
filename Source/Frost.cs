using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Crazee.ViewmodelSnow
{
    internal sealed class Frost : IDisposable
    {
        internal const string ShaderName = "Unlit/Transparent Colored";
        internal const string FileName = "Snow010A.bc3";
        private Texture2D texture;
        internal int Size { get { return texture ? texture.width : 0; } }

        internal static byte[] Read(string path, int size)
        {
            if (size != 4096 && size != 2048) throw new ArgumentOutOfRangeException("size");
            int offset = size == 4096 ? 0 : 4096 * 4096;
            int count = 0;
            for (int n = size; n > 0; n /= 2) count += Math.Max(16, n*n);
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length != offset + count) throw new InvalidDataException("Incorrect Snow010A.bc3 size");
                stream.Position = offset;
                var bytes = new byte[count];
                int pos = 0;
                while (pos < count)
                {
                    int read = stream.Read(bytes, pos, count - pos);
                    if (read == 0) throw new EndOfStreamException();
                    pos += read;
                }
                return bytes;
            }
        }

        internal void Select(string path, int size, Material shared)
        {
            if (Size == size) return;
            var bytes = Read(path, size);
            var next = new Texture2D(size, size, TextureFormat.DXT5, true, false);
            try
            {
                next.name = "crazee-viewmodelsnow.Snow010A." + size;
                next.hideFlags = HideFlags.HideAndDontSave;
                next.wrapMode = TextureWrapMode.Repeat;
                next.filterMode = FilterMode.Trilinear;
                next.anisoLevel = 12;
                next.mipMapBias = -0.35f;
                next.ignoreMipmapLimit = true;
                next.LoadRawTextureData(bytes);
                next.Apply(false, true);
                shared.mainTexture = next;
            }
            catch { Object.Destroy(next); throw; }
            if (texture) Object.Destroy(texture);
            texture = next;
        }

        public void Dispose()
        {
            if (texture) Object.Destroy(texture);
            texture = null;
        }
    }
}
