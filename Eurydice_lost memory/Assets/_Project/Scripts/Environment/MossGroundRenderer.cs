using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Eurydice.Gameplay.Environment
{
    [Flags]
    public enum MossFaces { None = 0, Top = 1, Bottom = 2, Left = 4, Right = 8, Front = 16, Back = 32 }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class MossGroundRenderer : MonoBehaviour
    {
        private const string PreviewName = "Moss Surface Preview";

        [Header("Target Faces")]
        [SerializeField] private MossFaces faces = MossFaces.Top;
        [SerializeField, Min(0f)] private float surfaceOffset = 0.025f;
        [Header("Short Grass")]
        [SerializeField, Range(0f, 40f)] private float bladesPerSquareMeter = 7f;
        [SerializeField, Range(0, 20000)] private int maximumBladeCount = 3000;
        [SerializeField, Range(0.01f, 0.25f)] private float bladeHeight = 0.075f;
        [SerializeField] private int seed = 7281;
        [Header("Appearance")]
        [SerializeField, HideInInspector] private Shader mossShader;
        [Tooltip("이끼가 짙은 부분과 풀잎 뿌리 쪽의 색입니다.")]
        [SerializeField] private Color mossDark = new(0.055f, 0.22f, 0.035f, 1f);
        [Tooltip("이끼가 밝은 부분과 풀잎 끝의 색입니다.")]
        [SerializeField] private Color mossLight = new(0.34f, 0.58f, 0.12f, 1f);
        [Tooltip("0은 지정한 색 그대로, 1은 씬의 조명과 그림자를 전부 반영합니다.")]
        [SerializeField, Range(0f, 1f)] private float lightInfluence = 0.85f;
        [SerializeField, Range(0f, 0.1f)] private float windStrength = 0.025f;

        private GameObject _preview;
        private Mesh _mesh;
        private Material _material;
        private (Mesh source, MossFaces faces, float offset, float density, int limit, float height, int seed, Vector3 scale) _builtFor;

        private readonly struct SurfaceTriangle
        {
            public readonly int A, B, C;
            public readonly Vector3 Normal;
            public readonly float Area;

            public SurfaceTriangle(int a, int b, int c, Vector3 normal, float area)
            {
                A = a;
                B = b;
                C = c;
                Normal = normal;
                Area = area;
            }
        }

        private void Reset() => mossShader = Shader.Find("Eurydice/URP Moss Ground Sway");
        private void OnEnable() => Rebuild();

#if UNITY_EDITOR
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= RefreshAfterEdit;
            UnityEditor.EditorApplication.delayCall += RefreshAfterEdit;
        }

        private void RefreshAfterEdit()
        {
            if (this != null && isActiveAndEnabled && !UnityEditor.EditorUtility.IsPersistent(this))
                Refresh(false);
        }
#endif

        [ContextMenu("Rebuild Moss On Selected Faces")]
        public void Rebuild() => Refresh(true);

        private void Refresh(bool forceGeometry)
        {
            MeshFilter source = GetComponent<MeshFilter>();
            if (source == null || source.sharedMesh == null) { ClearPreview(); return; }
            Shader shader = mossShader != null ? mossShader : Shader.Find("Eurydice/URP Moss Ground Sway");
            if (shader == null) return;

#if !UNITY_EDITOR
            if (!source.sharedMesh.isReadable)
            {
                ClearPreview();
                Debug.LogWarning($"Enable Read/Write on '{source.sharedMesh.name}' to build surface moss in a player build.", this);
                return;
            }
#endif
            EnsurePreview();
            EnsureMaterial(shader);
            var geometry = (source.sharedMesh, faces, surfaceOffset, bladesPerSquareMeter, maximumBladeCount, bladeHeight, seed, transform.lossyScale);
            if (forceGeometry || _mesh == null || geometry != _builtFor)
            {
                DestroyObject(_mesh);
                _mesh = BuildMesh(source.sharedMesh);
                _mesh.name = "Object Moss Surface Mesh";
                _mesh.hideFlags = HideFlags.DontSave;
                _preview.GetComponent<MeshFilter>().sharedMesh = _mesh;
                _builtFor = geometry;
            }
            MeshRenderer renderer = _preview.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        private void EnsurePreview()
        {
            if (_preview != null) return;
            Transform existing = transform.Find(PreviewName);
            if (existing != null) _preview = existing.gameObject;
            else
            {
                _preview = new GameObject(PreviewName);
                _preview.transform.SetParent(transform, false);
            }
            _preview.hideFlags = HideFlags.DontSave;
            if (_preview.GetComponent<MeshFilter>() == null) _preview.AddComponent<MeshFilter>();
            if (_preview.GetComponent<MeshRenderer>() == null) _preview.AddComponent<MeshRenderer>();
        }

        private void EnsureMaterial(Shader shader)
        {
            if (_material == null)
                _material = new Material(shader) { name = "Object Moss Preview", hideFlags = HideFlags.DontSave };
            _material.SetColor("_MossDark", mossDark);
            _material.SetColor("_MossLight", mossLight);
            _material.SetFloat("_LightInfluence", lightInfluence);
            _material.SetFloat("_NoiseScale", 0.65f);
            _material.SetFloat("_WindStrength", windStrength);
            _material.SetFloat("_WindSpeed", 1.1f);
        }

        private Mesh BuildMesh(Mesh source)
        {
#if UNITY_EDITOR
            using var meshData = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(source);
#else
            using var meshData = Mesh.AcquireReadOnlyMeshData(source);
#endif
            Mesh.MeshData data = meshData[0];
            using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            data.GetVertices(positions);
            bool hasNormals = data.HasVertexAttribute(VertexAttribute.Normal);
            if (hasNormals)
                data.GetNormals(normals);

            List<SurfaceTriangle> surfaces = CollectTriangles(data, positions);
            var vertices = new List<Vector3>();
            var surfaceNormals = new List<Vector3>();
            var colors = new List<Color32>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var random = new System.Random(seed);
            float totalArea = 0f;
            foreach (SurfaceTriangle surface in surfaces)
                totalArea += surface.Area;

            int bladeTotal = Mathf.Min(maximumBladeCount, Mathf.RoundToInt(totalArea * bladesPerSquareMeter));
            float coveredArea = 0f;
            int bladesAdded = 0;
            foreach (SurfaceTriangle surface in surfaces)
            {
                Vector3 a = positions[surface.A];
                Vector3 b = positions[surface.B];
                Vector3 c = positions[surface.C];
                Vector3 normalA = hasNormals ? normals[surface.A] : surface.Normal;
                Vector3 normalB = hasNormals ? normals[surface.B] : surface.Normal;
                Vector3 normalC = hasNormals ? normals[surface.C] : surface.Normal;

                int start = vertices.Count;
                vertices.Add(a + WorldNormalOffset(normalA, surfaceOffset));
                vertices.Add(b + WorldNormalOffset(normalB, surfaceOffset));
                vertices.Add(c + WorldNormalOffset(normalC, surfaceOffset));
                surfaceNormals.Add(normalA); surfaceNormals.Add(normalB); surfaceNormals.Add(normalC);
                colors.Add(Color.clear); colors.Add(Color.clear); colors.Add(Color.clear);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);

                coveredArea += surface.Area;
                int bladeTarget = Mathf.Min(bladeTotal, Mathf.RoundToInt(coveredArea / totalArea * bladeTotal));
                while (bladesAdded < bladeTarget)
                {
                    float u = (float)random.NextDouble();
                    float v = (float)random.NextDouble();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    Vector3 normal = (normalA * (1f - u - v) + normalB * u + normalC * v).normalized;
                    if (normal.sqrMagnitude < 0.001f) normal = surface.Normal;
                    Vector3 root = a + (b - a) * u + (c - a) * v + WorldNormalOffset(normal, surfaceOffset + 0.002f);
                    Vector3 bladeUp = WorldNormalOffset(normal, 1f);
                    Vector3 worldNormal = transform.TransformVector(bladeUp).normalized;
                    Vector3 worldEdge = transform.TransformVector(b - a);
                    Vector3 tangent = Vector3.ProjectOnPlane(worldEdge, worldNormal).normalized;
                    if (tangent.sqrMagnitude < 0.001f)
                        tangent = Vector3.Cross(worldNormal, Mathf.Abs(worldNormal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 worldSide = Quaternion.AngleAxis((float)random.NextDouble() * 180f, worldNormal) * tangent;
                    Vector3 side = transform.InverseTransformVector(worldSide);
                    float height = bladeHeight * Mathf.Lerp(0.55f, 1.35f, (float)random.NextDouble());
                    float width = height * Mathf.Lerp(0.07f, 0.13f, (float)random.NextDouble());
                    AddBlade(vertices, colors, uvs, triangles, root, side, bladeUp, width, height);
                    // Shade both sides of a thin blade with the normal of its supporting surface.
                    for (int corner = 0; corner < 4; corner++) surfaceNormals.Add(normal);
                    bladesAdded++;
                }
            }

            Mesh mesh = new() { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetNormals(surfaceNormals); mesh.SetColors(colors); mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
        }

        private List<SurfaceTriangle> CollectTriangles(Mesh.MeshData data, NativeArray<Vector3> positions)
        {
            var surfaces = new List<SurfaceTriangle>();
            for (int submesh = 0; submesh < data.subMeshCount; submesh++)
            {
                SubMeshDescriptor descriptor = data.GetSubMesh(submesh);
                if (descriptor.topology != MeshTopology.Triangles)
                    continue;

                using var indices = new NativeArray<int>(descriptor.indexCount, Allocator.Temp);
                data.GetIndices(indices, submesh);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                    Vector3 ab = positions[b] - positions[a];
                    Vector3 ac = positions[c] - positions[a];
                    Vector3 normal = Vector3.Cross(ab, ac).normalized;
                    if ((faces & GetFace(normal)) == MossFaces.None)
                        continue;

                    float area = Vector3.Cross(transform.TransformVector(ab), transform.TransformVector(ac)).magnitude * 0.5f;
                    if (area > 0.000001f)
                        surfaces.Add(new SurfaceTriangle(a, b, c, normal, area));
                }
            }
            return surfaces;
        }

        private static MossFaces GetFace(Vector3 normal)
        {
            float x = Mathf.Abs(normal.x), y = Mathf.Abs(normal.y), z = Mathf.Abs(normal.z);
            if (y >= x && y >= z) return normal.y >= 0f ? MossFaces.Top : MossFaces.Bottom;
            if (x >= z) return normal.x >= 0f ? MossFaces.Right : MossFaces.Left;
            return normal.z >= 0f ? MossFaces.Front : MossFaces.Back;
        }

        private Vector3 WorldNormalOffset(Vector3 localNormal, float distance)
        {
            Vector3 worldNormal = transform.worldToLocalMatrix.transpose.MultiplyVector(localNormal).normalized;
            return transform.InverseTransformVector(worldNormal * distance);
        }

        private static void AddBlade(List<Vector3> vertices, List<Color32> colors, List<Vector2> uvs,
            List<int> triangles, Vector3 root, Vector3 sideDirection, Vector3 normal, float width, float height)
        {
            int start = vertices.Count; Vector3 side = sideDirection * width; Vector3 tip = normal * height;
            vertices.Add(root - side); vertices.Add(root + side);
            vertices.Add(root + side * 0.2f + tip); vertices.Add(root - side * 0.2f + tip);
            colors.Add(Color.clear); colors.Add(Color.clear); colors.Add(Color.white); colors.Add(Color.white);
            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }

        private void ClearPreview()
        {
            DestroyObject(_mesh); _mesh = null;
            if (_preview != null) DestroyObject(_preview);
            _preview = null;
        }

        private void OnDestroy() { ClearPreview(); DestroyObject(_material); _material = null; }

        private static void DestroyObject(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
        }
    }
}
