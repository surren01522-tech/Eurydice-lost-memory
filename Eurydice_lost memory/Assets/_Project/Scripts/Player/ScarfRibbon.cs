using UnityEngine;

namespace Eurydice.Gameplay.Player
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class ScarfRibbon : MonoBehaviour
    {
        private const int Segments = 16;

        private static readonly Vector3 RibbonPivot = new Vector3(0f, 1.42f, 0f);

        [SerializeField] private MeshFilter ribbonMeshFilter;
        [SerializeField] private MeshFilter collarMeshFilter;
        [SerializeField] private Vector3 collarOffset = new Vector3(0f, 0.10f, 0f);
        [SerializeField] private Vector2 collarRadius = new Vector2(0.18f, 0.15f);
        [SerializeField, Min(0.01f)] private float collarThickness = 0.05f;
        [SerializeField, Min(0.05f)] private float length = 0.85f;
        [SerializeField, Min(0.02f)] private float width = 0.21f;
        [Tooltip("Optional attachment Transform. Assign a child under the neck to position the scarf with the Move tool.")]
        [SerializeField] private Transform attachmentPoint;
        [Tooltip("Offset from the neck in player-local meters. Positive X is right; negative Z is behind.")]
        [SerializeField] private Vector3 neckOffset = new Vector3(0.09f, -0.02f, -0.12f);
        [SerializeField, Range(0f, 70f)] private float idleAngle = 32f;
        [SerializeField, Range(-0.4f, 0.4f)] private float idleSideDrape = 0.24f;
        [SerializeField, Range(0f, 0.08f)] private float flutter = 0.035f;
        [Tooltip("How long the loose end takes to follow body rotation.")]
        [SerializeField, Range(0.05f, 0.5f)] private float turnFollowTime = 0.18f;

        private readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];
        private Transform neck;
        private Mesh mesh;
        private Mesh collarMesh;
        private const int CollarRing = 24;
        private const int CollarProfile = 8;
        private readonly Vector3[] collarVertices = new Vector3[CollarRing * CollarProfile];
        private Vector3 previousPosition;
        private Vector3 trailing;
        private float speed;
        private float flutterPhase;
        private float rollPhase;
        private float trailingYaw;

        private void OnEnable()
        {
            if (ribbonMeshFilter == null)
                return;

            Animator animator = GetComponent<Animator>();
            neck = FindNeck(animator);
            previousPosition = transform.position;
            trailingYaw = transform.eulerAngles.y;
            trailing = Vector3.zero;
            speed = 0f;
            flutterPhase = 0f;
            rollPhase = 0f;

            mesh = new Mesh { name = "Scarf quad strip", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                int vertex = i * 2;
                float v = (float)i / Segments;
                uv[vertex] = new Vector2(0f, v);
                uv[vertex + 1] = new Vector2(1f, v);
                if (i == Segments)
                    continue;

                int index = i * 6;
                triangles[index] = vertex;
                triangles[index + 1] = vertex + 2;
                triangles[index + 2] = vertex + 1;
                triangles[index + 3] = vertex + 1;
                triangles[index + 4] = vertex + 2;
                triangles[index + 5] = vertex + 3;
            }
            mesh.uv = uv;
            mesh.triangles = triangles;

            ribbonMeshFilter.sharedMesh = mesh;
            if (collarMeshFilter != null)
                CreateCollarMesh();
            UpdateMesh();
        }

        private void LateUpdate()
        {
            if (mesh == null)
                return;

            if (!Application.IsPlaying(gameObject))
            {
                neck = FindNeck(GetComponent<Animator>());
                UpdateMesh();
                return;
            }

            Vector3 displacement = transform.position - previousPosition;
            previousPosition = transform.position;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                Vector3 planarVelocity = displacement.sqrMagnitude < 4f
                    ? transform.InverseTransformDirection(Vector3.ProjectOnPlane(displacement, Vector3.up) / dt)
                    : Vector3.zero;
                planarVelocity.y = 0f;
                float response = 1f - Mathf.Exp(-5f * dt);
                float bodyYaw = transform.eulerAngles.y;
                if (displacement.sqrMagnitude >= 4f)
                    trailingYaw = bodyYaw;
                else
                    trailingYaw = Mathf.LerpAngle(trailingYaw, bodyYaw, 1f - Mathf.Exp(-dt / turnFollowTime));
                trailing = Vector3.Lerp(trailing, Vector3.ClampMagnitude(-planarVelocity * 0.04f, 0.15f), response);
                speed = Mathf.Lerp(speed, Mathf.Min(planarVelocity.magnitude, 7f), response);
                float frequency = Mathf.Lerp(2.5f, 5f, Mathf.Clamp01(speed / 5f));
                flutterPhase = Mathf.Repeat(flutterPhase + frequency * dt, 2f * Mathf.PI);
                rollPhase = Mathf.Repeat(rollPhase + frequency * 0.72f * dt, 2f * Mathf.PI);
            }
            UpdateMesh();
        }

        private void UpdateMesh()
        {
            if (collarMesh != null)
                UpdateCollarMesh();

            Vector3 anchor = GetRibbonAnchor();
            Matrix4x4 playerToRibbon = ribbonMeshFilter.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            Vector3 ribbonScale = ribbonMeshFilter.transform.localScale;
            float motion = Mathf.Clamp01(speed / 5f);
            float restingAngle = idleAngle * Mathf.Deg2Rad;
            float sideDrape = Mathf.Lerp(idleSideDrape, idleSideDrape * 0.25f, motion);
            float amplitude = flutter * Mathf.Lerp(0.55f, 1f, motion);
            float turnLag = Application.IsPlaying(gameObject)
                ? Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, trailingYaw), -38f, 38f)
                : 0f;

            for (int i = 0; i <= Segments; i++)
            {
                float t = (float)i / Segments;
                float loose = Mathf.InverseLerp(0.13f, 1f, t);
                float weight = loose * loose;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, 0.5f, t));
                float angle = Mathf.Lerp(restingAngle, 1.14f, motion * lift);
                float wave = Mathf.Sin(flutterPhase - t * 7f);
                float clearance = 0.07f * (1f - Mathf.Exp(-9f * t)) * (1f - t);
                Vector3 drape = new Vector3(
                    sideDrape * weight + trailing.x * weight + wave * amplitude * weight,
                    -Mathf.Cos(angle) * length * t + wave * amplitude * weight,
                    -Mathf.Sin(angle) * length * t - clearance + Mathf.Min(0f, trailing.z) * weight);
                float roll = Mathf.Sin(rollPhase - t * 5f) * 0.23f * weight;
                Quaternion followTurn = Quaternion.AngleAxis(turnLag * weight, Vector3.up);
                Vector3 center = anchor + playerToRibbon.MultiplyVector(followTurn * Vector3.Scale(drape, ribbonScale));
                Vector3 across = playerToRibbon.MultiplyVector(followTurn *
                    Vector3.Scale(new Vector3(Mathf.Cos(roll), Mathf.Sin(roll), 0f), ribbonScale));
                float widthScale = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, t * 4f));
                float halfWidth = width * 0.5f * widthScale * Mathf.Lerp(1f, 0.65f, t);
                vertices[i * 2] = center - across * halfWidth;
                vertices[i * 2 + 1] = center + across * halfWidth;
            }

            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static Transform FindNeck(Animator animator)
        {
            return animator != null && animator.avatar != null && animator.avatar.isValid && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.Neck)
                : null;
        }

        private void CreateCollarMesh()
        {
            collarMesh = new Mesh { name = "Scarf collar cloth", hideFlags = HideFlags.DontSave };
            collarMesh.MarkDynamic();
            collarMesh.vertices = collarVertices;
            var indices = new int[CollarRing * CollarProfile * 6];
            for (int ring = 0; ring < CollarRing; ring++)
            {
                for (int side = 0; side < CollarProfile; side++)
                {
                    int a = ring * CollarProfile + side;
                    int b = ((ring + 1) % CollarRing) * CollarProfile + side;
                    int c = ring * CollarProfile + (side + 1) % CollarProfile;
                    int d = ((ring + 1) % CollarRing) * CollarProfile + (side + 1) % CollarProfile;
                    int index = a * 6;
                    indices[index] = a;
                    indices[index + 1] = c;
                    indices[index + 2] = b;
                    indices[index + 3] = c;
                    indices[index + 4] = d;
                    indices[index + 5] = b;
                }
            }
            collarMesh.triangles = indices;
            collarMeshFilter.sharedMesh = collarMesh;
        }

        private void UpdateCollarMesh()
        {
            Vector3 center = GetCollarCenter();
            Matrix4x4 playerToCollar = collarMeshFilter.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            Vector3 collarScale = collarMeshFilter.transform.localScale;
            for (int ring = 0; ring < CollarRing; ring++)
            {
                float around = ring * (2f * Mathf.PI / CollarRing);
                float x = Mathf.Cos(around);
                float z = Mathf.Sin(around);
                for (int side = 0; side < CollarProfile; side++)
                {
                    float profile = side * (2f * Mathf.PI / CollarProfile);
                    float radius = Mathf.Cos(profile) * collarThickness;
                    Vector3 profileOffset = new Vector3(
                        x * (collarRadius.x + radius),
                        Mathf.Sin(profile) * collarThickness * 1.35f + x * 0.014f,
                        z * (collarRadius.y + radius));
                    collarVertices[ring * CollarProfile + side] =
                        playerToCollar.MultiplyPoint3x4(center + Vector3.Scale(profileOffset, collarScale));
                }
            }
            collarMesh.vertices = collarVertices;
            collarMesh.RecalculateNormals();
            collarMesh.RecalculateBounds();
        }

        private Vector3 GetCollarCenter()
        {
            Vector3 origin = neck != null ? transform.InverseTransformPoint(neck.position) : RibbonPivot;
            return origin + collarOffset;
        }

        private Vector3 GetRibbonAnchor()
        {
            Transform ribbonTransform = ribbonMeshFilter.transform;
            if (attachmentPoint != null)
                return ribbonTransform.InverseTransformPoint(attachmentPoint.position);

            if (collarMesh != null && collarMeshFilter != null)
            {
                Vector3 seamOffset = new Vector3(collarRadius.x * 0.3f, 0f, -collarRadius.y);
                Vector3 seam = GetCollarCenter() + Vector3.Scale(seamOffset, collarMeshFilter.transform.localScale);
                Vector3 worldSeam = transform.TransformPoint(seam);
                return ribbonTransform.InverseTransformPoint(worldSeam);
            }

            Vector3 origin = neck != null
                ? transform.InverseTransformPoint(neck.position)
                : RibbonPivot;
            return ribbonTransform.InverseTransformPoint(transform.TransformPoint(origin + neckOffset));
        }

        private void OnDisable()
        {
            ReleaseMesh(ribbonMeshFilter, mesh);
            ReleaseMesh(collarMeshFilter, collarMesh);
            mesh = null;
            collarMesh = null;
        }

        private void ReleaseMesh(MeshFilter filter, Mesh generatedMesh)
        {
            if (generatedMesh == null)
                return;
            if (filter != null && filter.sharedMesh == generatedMesh)
                filter.sharedMesh = null;
            if (Application.IsPlaying(gameObject))
                Destroy(generatedMesh);
            else
                DestroyImmediate(generatedMesh);
        }
    }
}
