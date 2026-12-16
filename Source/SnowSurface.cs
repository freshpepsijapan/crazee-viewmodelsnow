using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Crazee.ViewmodelSnow
{
    internal sealed class SnowSurface : IDisposable
    {
        internal const string Label = "crazee-viewmodelsnow.Surface";
        internal readonly Renderer Source;
        internal readonly Mesh Original;
        internal readonly bool Weapon;
        internal CarriedSnow.Entry Item;
        internal GameObject Root;
        internal bool Stowed;
        internal int Generation;
        internal bool Attempted;
        private bool cached;
        private string cacheKey;
        private string CacheKey
        {
            get
            {
                if (cacheKey == null)
                    cacheKey = (Stowed ? "slot/" : "hands/") + Original.GetInstanceID() + "/" + Source.name;
                return cacheKey;
            }
        }
        internal bool CanRestore { get { return Item != null && Original && Source && Item.Layers.ContainsKey(CacheKey); } }
        private GameObject holder;
        private Renderer overlay;
        private Mesh mesh;
        private Color[] colors;
        private byte[] slope;
        private int lastLevel = -1, lastBrightness = -1;

        internal SnowSurface(Renderer source, Mesh original, bool weapon)
        {
            Source = source;
            Original = original;
            Weapon = weapon;
        }

        internal static Mesh SourceMesh(Renderer renderer)
        {
            var skin = renderer as SkinnedMeshRenderer;
            if (skin) return skin.sharedMesh;
            var filter = renderer.GetComponent<MeshFilter>();
            return filter ? filter.sharedMesh : null;
        }

        internal bool Visible
        {
            get
            {
                return Source && Source.enabled && Source.gameObject.activeInHierarchy &&
                    Source.isVisible && !Source.forceRenderingOff &&
                    Source.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
            }
        }

        internal bool Show(bool show, int level, int brightness)
        {
            if (!overlay || !mesh) return false;
            bool visible = show && level > 0 && Visible;
            if (visible && (level != lastLevel || brightness != lastBrightness))
            {
                FillColors(colors, slope, level, brightness);
                mesh.colors = colors;
                lastBrightness = brightness;
                lastLevel = level;
            }
            if (visible && holder.layer != Source.gameObject.layer) holder.layer = Source.gameObject.layer;
            if (overlay.enabled != visible) overlay.enabled = visible;
            return visible;
        }

        internal static void FillColors(Color[] dst, byte[] mask, int level, int brightness)
        {
            float rgb = brightness / 100f;
            for (int i = 0; i < dst.Length; ++i)
            {
                float alpha = ((mask[i] * level + 50) / 100) / 255f;
                dst[i] = new Color(rgb, rgb, rgb, alpha);
            }
        }

        internal static bool Opaque(Material material)
        {
            if (!material || !material.shader || material.renderQueue > 2500) return false;
            string name = (material.name + " " + material.shader.name).ToLowerInvariant();
            return !name.Contains("glass") && !name.Contains("lens") && !name.Contains("reticle")
                && !name.Contains("collimator") && !name.Contains("scopeview") && !name.Contains("visor")
                && !name.Contains("transparent") && !name.Contains("decal") && !name.Contains("emissive")
                && !name.Contains("eyeball") && !name.Contains("eyelash") && !name.Contains("hair");
        }

        private static void CopyBuffers(Mesh src, Mesh dst)
        {
            dst.SetVertexBufferParams(src.vertexCount, src.GetVertexAttributes());
            for (int stream = 0; stream < src.vertexBufferCount; ++stream)
            {
                using (GraphicsBuffer data = src.GetVertexBuffer(stream))
                {
                    int size = checked(src.GetVertexBufferStride(stream) * src.vertexCount);
                    if (data == null || size > 32000000 || data.count * data.stride < size)
                        throw new InvalidOperationException("Unsupported vertex stream");
                    byte[] bytes = new byte[size];
                    data.GetData(bytes);
                    dst.SetVertexBufferData(bytes, 0, 0, size, stream);
                }
            }
            using (GraphicsBuffer indices = src.GetIndexBuffer())
            {
                if (indices == null || indices.count > 3000000)
                    throw new InvalidOperationException("Unsupported index stream");
                dst.SetIndexBufferParams(indices.count, src.indexFormat);
                if (src.indexFormat == IndexFormat.UInt16)
                {
                    var buffer = new ushort[indices.count];
                    indices.GetData(buffer);
                    dst.SetIndexBufferData(buffer, 0, 0, buffer.Length);
                }
                else
                {
                    var buffer = new int[indices.count];
                    indices.GetData(buffer);
                    dst.SetIndexBufferData(buffer, 0, 0, buffer.Length);
                }
            }
            dst.subMeshCount = src.subMeshCount;
            for (int i = 0; i < src.subMeshCount; ++i)
                dst.SetSubMesh(i, src.GetSubMesh(i), MeshUpdateFlags.DontRecalculateBounds);
            dst.bounds = src.bounds;
        }

        private static byte[] CaptureMask(Mesh pose, Transform transform, Vector3 upAxis)
        {
            Vector3[] normals = pose.normals;
            if (normals.Length == 0 || normals.Length != pose.vertexCount)
                throw new InvalidOperationException("Missing surface normals");
            var mask = new byte[normals.Length];
            Matrix4x4 normalBasis = transform.worldToLocalMatrix.transpose;
            for (int i = 0; i < normals.Length; ++i)
            {
                float up = Vector3.Dot(normalBasis.MultiplyVector(normals[i]).normalized, upAxis);
                mask[i] = (byte)(SnowMath.Slope(up) * 255f + 0.5f);
            }
            return mask;
        }

        private static Vector2[] Map(Mesh mesh, Mesh pose, Transform transform, List<int> triangles)
        {
            const float repeatsPerMetre = 2.4f;
            Vector3[] positions = pose.vertices;
            Matrix4x4 basis = transform.localToWorldMatrix;
            var uv = mesh.uv;
            if (uv.Length == positions.Length)
            {
                double area = 0, mapped = 0;
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
                    Vector3 u = basis.MultiplyVector(positions[b]-positions[a]);
                    Vector3 v = basis.MultiplyVector(positions[c]-positions[a]);
                    Vector2 s = uv[b]-uv[a], t = uv[c]-uv[a];
                    area += Vector3.Cross(u,v).magnitude;
                    mapped += Math.Abs(s.x*t.y - s.y*t.x);
                }
                float scale = (float)Math.Sqrt(area / mapped) * repeatsPerMetre;
                if (scale > 0.0001f && scale < 500f)
                {
                    for (int i = 0; i < uv.Length; ++i) uv[i] *= scale;
                    return uv;
                }
            }
            uv = new Vector2[positions.Length];
            for (int i = 0; i < positions.Length; ++i)
            {
                Vector3 p = basis.MultiplyVector(positions[i]);
                uv[i] = new Vector2(p.x, p.z) * repeatsPerMetre;
            }
            return uv;
        }

        internal bool Build(Material snow, Vector3 upAxis)
        {
            Attempted = true;
            var skin = Source as SkinnedMeshRenderer;
            Material[] materials = Source.sharedMaterials;
            var slots = new List<int>();
            for (int i = 0; i < Math.Min(Original.subMeshCount, materials.Length); ++i)
                if (Opaque(materials[i]) && Original.GetTopology(i) == MeshTopology.Triangles)
                    slots.Add(i);
            if (slots.Count == 0) return false;

            Mesh pose = null;
            bool complete = false;
            try
            {
                CarriedSnow.Layer saved;
                if (Item != null && Item.Layers.TryGetValue(CacheKey, out saved) && saved.Mesh)
                {
                    mesh = saved.Mesh;
                    colors = saved.Colors;
                    slope = saved.Mask;
                    cached = true;
                    Attach(snow, skin);
                    complete = true;
                    return true;
                }
                if (Original.isReadable) mesh = Object.Instantiate(Original);
                else
                {
                    mesh = new Mesh();
                    CopyBuffers(Original, mesh);
                    if (skin)
                    {
                        mesh.bindposes = Original.bindposes;
                        var counts = Original.GetBonesPerVertex();
                        var weights = Original.GetAllBoneWeights();
                        if (counts.Length == Original.vertexCount && weights.Length != 0)
                            mesh.SetBoneWeights(counts, weights);
                    }
                }
                mesh.name = Label;
                mesh.hideFlags = HideFlags.DontSave;
                if (skin)
                {
                    if (mesh.bindposes.Length == 0 || mesh.GetBonesPerVertex().Length == 0)
                        throw new InvalidOperationException("No skin weights");
                    pose = new Mesh();
                    skin.BakeMesh(pose, false);
                    if (pose.vertexCount != mesh.vertexCount)
                        throw new InvalidOperationException("Skin vertex count changed");
                }

                byte[] mask = CaptureMask(pose ? pose : mesh, Source.transform, upAxis);
                var kept = new List<int>();
                foreach (int slot in slots)
                {
                    var triangles = mesh.GetTriangles(slot);
                    for (int i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                        if (mask[a] == 0 && mask[b] == 0 && mask[c] == 0) continue;
                        kept.Add(a);
                        kept.Add(b);
                        kept.Add(c);
                    }
                }
                if (kept.Count == 0) return false;
                Vector2[] uv = Map(mesh, pose ? pose : mesh, Source.transform, kept);
                colors = new Color[mask.Length];
                slope = mask;
                Vector3[] vertices = mesh.vertices, normals = mesh.normals;
                if (normals.Length != vertices.Length) return false;
                Vector3 scale = Source.transform.lossyScale;
                float offset = 0.00035f / Mathf.Max(0.001f, Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                for (int i = 0; i < vertices.Length; ++i) vertices[i] += normals[i] * offset;
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.colors = colors;
                mesh.subMeshCount = 1;
                mesh.SetTriangles(kept, 0, false);
                mesh.bounds = Original.bounds;

                Attach(snow, skin);
                if (Item != null && Item.Layers.Count < 160)
                {
                    Item.Layers[CacheKey] = new CarriedSnow.Layer { Mesh = mesh, Mask = slope, Colors = colors };
                    cached = true;
                }
                complete = true;
                return true;
            }
            finally
            {
                if (pose) Object.Destroy(pose);
                if (!complete) Dispose();
            }
        }

        private void Attach(Material snow, SkinnedMeshRenderer skin)
        {
            holder = new GameObject(Label);
            holder.hideFlags = HideFlags.DontSave;
            holder.layer = Source.gameObject.layer;
            holder.SetActive(false);
            holder.transform.SetParent(Source.transform, false);
            if (skin)
            {
                var copy = holder.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = mesh;
                copy.bones = skin.bones;
                copy.rootBone = skin.rootBone;
                copy.localBounds = skin.localBounds;
                copy.quality = skin.quality;
                for (int i = 0; i < mesh.blendShapeCount; ++i)
                    copy.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
                overlay = copy;
            }
            else
            {
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                overlay = holder.AddComponent<MeshRenderer>();
            }
            overlay.shadowCastingMode = ShadowCastingMode.Off;
            overlay.receiveShadows = false;
            overlay.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            overlay.sharedMaterial = snow;
            holder.SetActive(true);
        }

        public void Dispose()
        {
            if (overlay) overlay.enabled = false;
            if (holder) Object.Destroy(holder);
            if (mesh && !cached) Object.Destroy(mesh);
            holder = null;
            overlay = null;
            mesh = null;
            colors = null;
            slope = null;
        }
    }
}
