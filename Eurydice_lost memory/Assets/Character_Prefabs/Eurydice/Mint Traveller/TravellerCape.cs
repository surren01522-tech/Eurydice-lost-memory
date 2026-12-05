using Eurydice.Gameplay.Player;
using UnityEngine;

namespace Eurydice.Art
{
    [DefaultExecutionOrder(110)]
    public sealed class TravellerCape : MonoBehaviour
    {
        [Tooltip("Three chains from the left shoulder to the right, each ordered from shoulder to hem.")]
        [SerializeField] private Transform[] clothBones;
        [SerializeField] private SkinnedMeshRenderer body;
        [Tooltip("Undeformed cloth before the shoulder fit and movement are applied.")]
        [SerializeField] private Mesh relaxedDrape;
        [SerializeField, HideInInspector] private int[] contactIndices;
        [SerializeField, Range(.012f, .055f)] private float bodyClearance = .025f;
        [SerializeField, Range(0f, 2f)] private float breeze = 1f;
        [SerializeField, Range(0f, 1.5f)] private float movementLift = 1f;
        [SerializeField, Range(0f, 1.5f)] private float turnSway = 1f;
        [SerializeField] private CapeClothMotion clothMotion;
        [Tooltip("Amount of simulated fabric motion below the shoulders.")]
        [SerializeField, Range(0f, 1.5f)] private float clothFlutter = 1f;
        private Quaternion[] rest;
        private Transform traveller;
        private EurydicePlayerController movement;
        private Vector3 previousPosition;
        private float previousYaw;
        // The shoulder responds first. Each lower fold follows the one above it.
        private readonly Vector3[] foldAngles = new Vector3[3];
        private float phase, armOpening, glideSpread;
        private CapeBodyContact contact;

        private void Awake()
        {
            movement = GetComponentInParent<EurydicePlayerController>();
            traveller = movement ? movement.transform : transform.root;
            rest = new Quaternion[clothBones.Length];
            for (int i = 0; i < rest.Length; i++)
                rest[i] = clothBones[i].localRotation;
            bool fitted = body && contactIndices != null && contactIndices.Length > 0;
            if (fitted || clothMotion)
                contact = new CapeBodyContact(fitted ? body : null, GetComponent<SkinnedMeshRenderer>(),
                    contactIndices, fitted ? relaxedDrape : null);
        }

        private void OnEnable()
        {
            previousPosition = traveller.position;
            previousYaw = traveller.eulerAngles.y;
            System.Array.Clear(foldAngles, 0, foldAngles.Length);
            armOpening = 0f;
            glideSpread = 0f;
            clothMotion?.ResetMotion();
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 step = traveller.position - previousPosition;
            float yaw = traveller.eulerAngles.y;
            float turn = Mathf.DeltaAngle(previousYaw, yaw);
            previousPosition = traveller.position;
            previousYaw = yaw;
            // Respawns should place the cloth at the new shoulder, without a velocity impulse.
            if (step.sqrMagnitude > 1f)
            {
                step = Vector3.zero;
                turn = 0f;
                System.Array.Clear(foldAngles, 0, foldAngles.Length);
                clothMotion?.ResetMotion();
            }
            Vector3 velocity = traveller.InverseTransformDirection(step / dt);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float targetLift = Mathf.Clamp01(speed / 5.3f) * 8.5f + Mathf.Clamp(-velocity.y * .55f, -2f, 2.5f);
            bool gliding = movement && movement.State == PlayerState.Glide;
            glideSpread = Mathf.MoveTowards(glideSpread, gliding ? 1f : 0f, dt * (gliding ? 3.7f : 4.8f));
            if (gliding) targetLift = 19f;
            bool seated = movement && movement.State == PlayerState.Seated;
            if (seated) targetLift = 0f;
            float lean = Mathf.Asin(Mathf.Clamp(Vector3.Dot(transform.forward, Vector3.down), 0f, 1f)) * Mathf.Rad2Deg;
            float hang = Mathf.Min(lean, 32f) * (seated ? .65f : .38f);
            float targetSwing = Mathf.Clamp(turn / dt * .038f - velocity.x, -12f, 12f);
            Vector3 angles = new Vector3(targetLift * movementLift - hang, 0f, targetSwing * turnSway);
            for (int row = 0; row < foldAngles.Length; row++)
            {
                float follow = 1f - Mathf.Exp(-(10f - row * 2f) * dt);
                foldAngles[row] = Vector3.Lerp(foldAngles[row], angles, follow);
                angles = foldAngles[row];
            }
            phase = Mathf.Repeat(phase + dt * (1.6f + Mathf.Min(speed, 6f) * .31f), Mathf.PI * 20f);
            bool airborne = movement && (movement.State == PlayerState.Jump || movement.State == PlayerState.Glide || movement.State == PlayerState.Fall);
            if (clothMotion)
            {
                float gust = Mathf.Sin(phase * .9f) + .38f * Mathf.Sin(phase * 1.7f + .7f);
                Vector3 localWind = new Vector3(breeze * (1.9f * Mathf.Sin(phase * .7f) + gust),
                    breeze * (.6f + .8f * gust), -breeze * (2.2f + 2f * gust) - Mathf.Min(speed, 7f) * .65f * movementLift);
                Vector3 wind = traveller.TransformDirection(localWind) - Physics.gravity * .59f;
                float exposure = seated ? .32f : Mathf.Lerp(.32f, .85f, Mathf.Clamp01(speed / 4.5f));
                if (airborne) exposure = Mathf.Max(exposure, .74f);
                clothMotion.Step(wind, clothFlutter * exposure, seated, dt);
            }
            for (int i = 0; i < clothBones.Length; i++)
            {
                int row = i % 3;
                float side = i / 3 - 1f;
                float wave = Mathf.Sin(phase - row * .9f + side * .7f);
                float pitch = foldAngles[row].x * (.46f - row * .07f) + breeze * wave * (.28f + row * .64f);
                float roll = foldAngles[row].z * (.34f + row * .05f) + breeze * Mathf.Sin(phase * .8f - row * .7f) * row * .35f;
                clothBones[i].localRotation = rest[i] * Quaternion.Euler(pitch, 0f, roll);
            }
            float opening = airborne || seated ? 1f : 0f;
            armOpening = Mathf.MoveTowards(armOpening, opening, dt * (opening > armOpening ? 12f : 5f));
            float hemFreedom = airborne ? 1f : Mathf.Lerp(.15f, .78f, Mathf.Clamp01(speed / 5.3f));
            contact?.SetDrape(movement ? movement.CurrentChair : null, hemFreedom, dt);
            contact?.Update(dt, bodyClearance, armOpening, glideSpread, clothMotion);
        }

        private void OnDisable()
        {
            if (rest == null) return;
            for (int i = 0; i < rest.Length; i++)
                if (clothBones[i]) clothBones[i].localRotation = rest[i];
        }

        private void OnDestroy() => contact?.Dispose();
    }
}
