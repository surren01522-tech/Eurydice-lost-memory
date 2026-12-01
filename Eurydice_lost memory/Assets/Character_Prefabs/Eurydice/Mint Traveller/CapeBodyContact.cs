using System;
using System.Collections.Generic;
using UnityEngine;

namespace Eurydice.Art
{
    // The short shoulder mantle wraps around the chest. The long panel hangs behind
    // the traveller, so its contact direction must remain backwards during a turn.
    internal sealed class CapeBodyContact
    {
        private const int Width = 48;
        private const int Height = 48;
        private const int Sectors = 24;
        private const float Cell = .035f;
        private const float EmptyDepth = 4f;
        private readonly SkinnedMeshRenderer body, cloth;
        private readonly int[] samples;
        private readonly Mesh preview, working;
        private readonly Mesh pose = new Mesh { name = "Traveller contact pose" };
        private readonly List<Vector3> bodyVertices;
        private readonly Vector3[] rest, result, lastOffset;
        private readonly Vector2[] uv;
        private readonly BoneWeight[] weights;
        private readonly Transform[] bones;
        private readonly Matrix4x4[] bind, skin;
        private readonly float[] back = new float[Width * Height];
        private readonly Vector2[] normals = new Vector2[Sectors];
        private readonly float[] support = new float[Sectors * Height];
        private readonly float[] paddedSupport = new float[Sectors * Height];

        public CapeBodyContact(SkinnedMeshRenderer body, SkinnedMeshRenderer cloth, int[] samples, Mesh relaxedDrape)
        {
            this.body = body;
            this.cloth = cloth;
            this.samples = samples;

            preview = cloth.sharedMesh;
            Mesh source = relaxedDrape ? relaxedDrape : preview;
            working = UnityEngine.Object.Instantiate(source);
            working.name = "Fitted traveller mantle";
            working.MarkDynamic();
            cloth.sharedMesh = working;
            for (int i = 0; i < Sectors; i++)
            {
                float angle = i * Mathf.PI * 2f / Sectors;
                normals[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            }
            rest = source.vertices;
            uv = source.uv;
            weights = source.boneWeights;
            bind = source.bindposes;
            bones = cloth.bones;
            skin = new Matrix4x4[bones.Length];
            bodyVertices = new List<Vector3>(body ? body.sharedMesh.vertexCount : 0);
            result = new Vector3[rest.Length];
            lastOffset = new Vector3[rest.Length];
        }

        public void Update(float dt, float clearance, float armOpening, CapeClothMotion motion)
        {
            Matrix4x4 local = cloth.transform.worldToLocalMatrix;
            if (body)
                BuildContactMap(local * body.transform.localToWorldMatrix, armOpening > .05f ? 3 : 1);
            for (int i = 0; i < bones.Length; i++)
                skin[i] = local * bones[i].localToWorldMatrix * bind[i];
            float release = Mathf.Exp(-16f * dt);
            for (int i = 0; i < rest.Length; i++)
            {
                BoneWeight w = weights[i];
                Matrix4x4 transform = skin[w.boneIndex0];
                for (int n = 0; n < 16; n++)
                    transform[n] = skin[w.boneIndex0][n] * w.weight0 + skin[w.boneIndex1][n] * w.weight1
                                 + skin[w.boneIndex2][n] * w.weight2 + skin[w.boneIndex3][n] * w.weight3;
                Vector3 flutter = motion ? motion.Offset(uv[i]) : Vector3.zero;
                if (!body)
                {
                    result[i] = rest[i] + transform.inverse.MultiplyVector(flutter);
                    continue;
                }
                Vector3 pos = transform.MultiplyPoint3x4(rest[i]) + flutter;
                // The forward corners roll back over the shoulders as the arms lift for flight.
                float side = Mathf.Abs(uv[i].x * 2f - 1f);
                Vector3 drape = pos;
                drape.z -= armOpening * side * side * Mathf.SmoothStep(0f, 1f, uv[i].y) * .19f;
                float gap = clearance + armOpening * .014f;
                Vector3 correction = Project(drape, uv[i].y, gap) - pos;
                // Enter contact immediately. Release the previous correction smoothly.
                if (Vector3.Dot(lastOffset[i], correction) >= 0f && lastOffset[i].sqrMagnitude > correction.sqrMagnitude)
                {
                    correction = Vector3.Lerp(correction, lastOffset[i], release);
                    // A returning fold can meet a moving sleeve.
                    correction = Project(pos + correction, uv[i].y, gap) - pos;
                }
                lastOffset[i] = correction;
                result[i] = rest[i] + transform.inverse.MultiplyVector(correction + flutter);
            }
            working.vertices = result;
            working.RecalculateNormals();
        }

        private static int Row(float y) => Mathf.FloorToInt((y + 1.24f) / Cell);
        private static int Column(float x) => Mathf.FloorToInt(x / Cell + Width * .5f);
        private void BuildContactMap(Matrix4x4 toCloth, int padding)
        {
            Array.Fill(back, EmptyDepth);
            Array.Clear(support, 0, support.Length);
            body.BakeMesh(pose);
            pose.GetVertices(bodyVertices);
            foreach (int i in samples)
            {
                Vector3 p = toCloth.MultiplyPoint3x4(bodyVertices[i]);
                int x = Column(p.x), y = Row(p.y);
                if ((uint)x >= Width || (uint)y >= Height) continue;
                int depthIndex = y * Width + x;
                back[depthIndex] = Mathf.Min(back[depthIndex], p.z);
                if (p.y < -.56f) continue;
                // Supporting planes form a convex cross-section around both sleeves.
                // This also covers the space between a raised forearm and the torso.
                for (int k = 0; k < Sectors; k++)
                {
                    int index = y * Sectors + k;
                    support[index] = Mathf.Max(support[index], normals[k].x * p.x + normals[k].y * p.z);
                }
            }
            for (int y = 0; y < Height; y++)
                for (int k = 0; k < Sectors; k++)
                {
                    float extent = 0f;
                    for (int j = Mathf.Max(0, y-padding); j <= Mathf.Min(Height-1, y+padding); j++)
                        extent = Mathf.Max(extent, support[j*Sectors+k]);
                    paddedSupport[y*Sectors+k] = extent;
                }
        }

        private Vector3 Project(Vector3 p, float top, float gap)
        {
            int row = Row(p.y);
            if (row < 1 || row >= Height - 1) return p;
            if (top > .53f)
            {
                var direction = new Vector2(p.x, p.z);
                float distance = direction.magnitude;
                if (distance < .001f) return p;
                direction /= distance;
                // Taper the safety margin at the neckline so the mantle sits against the collar.
                float attach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.80f, .99f, top));
                float collarGap = Mathf.Lerp(gap, Mathf.Min(gap, .006f), attach);
                float boundary = float.PositiveInfinity;
                for (int k = 0; k < Sectors; k++)
                {
                    float facing = Vector2.Dot(direction, normals[k]);
                    if (facing <= .05f) continue;
                    float extent = paddedSupport[row*Sectors+k];
                    boundary = Mathf.Min(boundary, (extent + collarGap) / facing);
                }
                float reach = Mathf.Lerp(Mathf.Max(distance, boundary), boundary, attach);
                p.x = direction.x * reach;
                p.z = direction.y * reach;
                if (top > .62f || p.z > -.04f) return p;
            }
            int col = Column(p.x);
            if (col < 1 || col >= Width - 1) return p;
            float depth = EmptyDepth;
            for (int y = row - 1; y <= row + 1; y++)
                for (int x = col - 1; x <= col + 1; x++)
                    depth = Mathf.Min(depth, back[y * Width + x]);
            if (depth < EmptyDepth) p.z = Mathf.Min(p.z, depth - gap);
            return p;
        }

        public void Dispose()
        {
            if (cloth) cloth.sharedMesh = preview;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(working);
                UnityEngine.Object.Destroy(pose);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(working);
                UnityEngine.Object.DestroyImmediate(pose);
            }
        }
    }
}
