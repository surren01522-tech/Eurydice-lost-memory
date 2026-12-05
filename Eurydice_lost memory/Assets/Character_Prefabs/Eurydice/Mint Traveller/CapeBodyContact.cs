using System;
using System.Collections.Generic;
using Eurydice.Gameplay.Interaction;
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
        private CapeClothMotion boundCloth;
        private CapeClothMotion.SurfacePoint[] surfacePoints;
        private readonly BoneWeight[] weights;
        private readonly Transform[] bones;
        private readonly Matrix4x4[] bind, skin;
        private readonly float[] back = new float[Width * Height];
        private readonly Vector2[] normals = new Vector2[Sectors];
        private readonly float[] support = new float[Sectors * Height];
        private readonly float[] paddedSupport = new float[Sectors * Height];
        private readonly float[] backProfile = new float[Height];
        private GardenChair chair;
        private BoxCollider seat;
        private float seatedWeight;
        private float freeHem = .15f;
        private Matrix4x4 clothToSeat, seatToCloth;
        private Vector3 seatCenter, seatHalfSize;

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

        public void SetDrape(GardenChair current, float hemFreedom, float dt)
        {
            freeHem = Mathf.Lerp(freeHem, hemFreedom, 1f - Mathf.Exp(-6f * dt));
            seatedWeight = Mathf.MoveTowards(seatedWeight, current ? 1f : 0f, dt * 4f);
            if (current && current != chair)
            {
                chair = current;
                seat = current.GetComponent<BoxCollider>();
            }
            else if (!current && seatedWeight == 0f)
            {
                chair = null;
                seat = null;
            }
        }

        public void Update(float dt, float clearance, float armOpening, float glideSpread, CapeClothMotion motion)
        {
            if (motion && motion != boundCloth)
            {
                boundCloth = motion;
                surfacePoints = Array.ConvertAll(uv, motion.BindPoint);
            }
            Matrix4x4 local = cloth.transform.worldToLocalMatrix;
            if (body)
            {
                BuildContactMap(local * body.transform.localToWorldMatrix, armOpening > .05f && seatedWeight < .8f ? 3 : 1);
                BuildBackProfile();
                if (seatedWeight > 0f && seat)
                {
                    clothToSeat = seat.transform.worldToLocalMatrix * cloth.transform.localToWorldMatrix;
                    seatToCloth = clothToSeat.inverse;
                    seatCenter = seat.center;
                    seatHalfSize = seat.size * .5f;
                }
            }
            for (int i = 0; i < bones.Length; i++)
                skin[i] = local * bones[i].localToWorldMatrix * bind[i];
            float release = Mathf.Exp(-16f * dt);
            for (int i = 0; i < rest.Length; i++)
            {
                BoneWeight w = weights[i];
                Matrix4x4 transform = BlendSkin(w);
                Vector3 flutter = motion ? motion.DisplacementAt(surfacePoints[i]) : Vector3.zero;
                // Open the lower panels from the shoulder line, leaving the collar attached.
                float hem = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.1f, .93f, 1f - uv[i].y));
                float across = Mathf.Clamp(rest[i].x / .29f, -1f, 1f);
                float wing = hem * glideSpread;
                Vector3 sail = new Vector3(across * .53f, .04f + .23f * across * across,
                    -.25f - .20f * (1f - across * across)) * wing;
                if (!body)
                {
                    result[i] = rest[i] + transform.inverse.MultiplyVector(flutter + sail);
                    continue;
                }
                Vector3 pos = transform.MultiplyPoint3x4(rest[i]) + flutter;
                // The forward corners roll back over the shoulders as the arms lift for flight.
                float side = Mathf.Abs(uv[i].x * 2f - 1f);
                Vector3 drape = pos;
                float sleeve = armOpening * side * side * Mathf.SmoothStep(0f, 1f, uv[i].y);
                if (seatedWeight > 0f)
                    sleeve *= Mathf.Lerp(1f, Mathf.SmoothStep(.12f, 1f, Mathf.InverseLerp(-.045f, .09f, pos.z)), seatedWeight);
                drape.z -= sleeve * .19f;
                float gap = clearance + armOpening * .014f * Mathf.Lerp(1f, side * side, seatedWeight);
                drape = HangAgainstBack(drape, uv[i], flutter, gap);
                drape += sail;
                Vector3 correction = Project(drape, uv[i].y, gap) - pos;
                // Enter contact immediately. Release the previous correction smoothly.
                if (Vector3.Dot(lastOffset[i], correction) >= 0f && lastOffset[i].sqrMagnitude > correction.sqrMagnitude)
                {
                    correction = Vector3.Lerp(correction, lastOffset[i], release);
                    // A returning fold can meet a moving sleeve.
                    correction = Project(pos + correction, uv[i].y, gap) - pos;
                }
                if (seatedWeight > 0f && seat)
                    correction = ClearSeat(pos + correction) - pos;
                lastOffset[i] = correction;
                Vector3 offset = correction + flutter;
                result[i] = offset.sqrMagnitude > 0f ? rest[i] + transform.inverse.MultiplyVector(offset) : rest[i];
            }
            working.vertices = result;
            working.RecalculateNormals();
        }

        private Matrix4x4 BlendSkin(BoneWeight w)
        {
            Matrix4x4 a = skin[w.boneIndex0];
            if (w.weight0 == 1f) return a;
            Matrix4x4 b = skin[w.boneIndex1], c = skin[w.boneIndex2], d = skin[w.boneIndex3];
            // Skinning transforms are affine. The homogeneous row is always (0, 0, 0, 1).
            Matrix4x4 blended = Matrix4x4.identity;
            for (int row = 0; row < 3; row++)
                blended.SetRow(row, a.GetRow(row) * w.weight0 + b.GetRow(row) * w.weight1
                    + c.GetRow(row) * w.weight2 + d.GetRow(row) * w.weight3);
            return blended;
        }

        private static int Row(float y) => Mathf.FloorToInt((y + 1.24f) / Cell);
        private static int Column(float x) => Mathf.FloorToInt(x / Cell + Width * .5f);

        private void BuildBackProfile()
        {
            // Follow the animated torso down the centre, so a gesturing elbow cannot lift the entire cape.
            float last = EmptyDepth;
            for (int y = Height - 1; y >= 0; y--)
            {
                float depth = EmptyDepth;
                for (int x = Width/2 - 3; x <= Width/2 + 2; x++)
                    depth = Mathf.Min(depth, back[y * Width + x]);
                if (depth < EmptyDepth)
                {
                    // Follow the hip as the legs stride or fold onto the chair.
                    last = y < Row(-.38f) ? Mathf.Min(depth, last + .002f) : depth;
                }
                backProfile[y] = last;
            }
        }

        private Vector3 HangAgainstBack(Vector3 p, Vector2 texcoord, Vector3 flutter, float gap)
        {
            float length = Mathf.Clamp01(1f - texcoord.y);
            float side = texcoord.x * 2f - 1f;
            float start = .035f + .10f * side * side;
            float fit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, start + .215f, length));
            if (fit == 0f) return p;
            float h = Mathf.Clamp((p.y + 1.24f) / Cell - .5f, 0f, Height-1f);
            int row = Mathf.Min((int)h, Height-2);
            if (backProfile[row] == EmptyDepth || backProfile[row+1] == EmptyDepth) return p;
            float backDepth = Mathf.Lerp(backProfile[row], backProfile[row+1], h-row);
            // Leave room for the existing gathers and for a little flutter at the free edge.
            float ease = gap + .003f + length * .014f + .006f * Mathf.Cos(side * Mathf.PI * 3f);
            float target = backDepth - ease + side * side * .055f + flutter.z * .65f;
            // Keep the upper back close. Motion releases the free edge progressively toward the hem.
            float hem = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .98f, length));
            float follow = 1f - (1f - seatedWeight) * freeHem * hem;
            float inward = Mathf.Max(0f, target - p.z) * fit * follow;
            p.z += inward;
            p.y -= Mathf.Min(.105f, inward * .38f) * length;
            return p;
        }

        private Vector3 ClearSeat(Vector3 p)
        {
            Vector3 q = clothToSeat.MultiplyPoint3x4(p) - seatCenter;
            Vector3 half = seatHalfSize;
            const float margin = .027f;
            float rear = -half.z - margin;
            if (q.y >= half.y + .16f || q.z <= rear || q.z > half.z + .12f) return p;
            // Ease the whole strip around one continuous rear edge, including triangles between samples.
            float across = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half.x + margin, half.x + .10f, Mathf.Abs(q.x)));
            float down = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(half.y + margin, half.y + .16f, q.y));
            q.z = Mathf.Lerp(q.z, rear, across * down);
            return seatToCloth.MultiplyPoint3x4(q + seatCenter);
        }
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
                float heightInRow = (p.y + 1.24f) / Cell - row;
                for (int k = 0; k < Sectors; k++)
                {
                    float facing = Vector2.Dot(direction, normals[k]);
                    if (facing <= .05f) continue;
                    // Blend adjacent sleeve contours without cutting inside either end of this cell.
                    int index = row * Sectors + k;
                    float middle = paddedSupport[index];
                    float lower = Mathf.Max(middle, paddedSupport[index - Sectors]);
                    float upper = Mathf.Max(middle, paddedSupport[index + Sectors]);
                    float extent = Mathf.Lerp(lower, upper, heightInRow);
                    extent = Mathf.Lerp(extent, middle, attach);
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
