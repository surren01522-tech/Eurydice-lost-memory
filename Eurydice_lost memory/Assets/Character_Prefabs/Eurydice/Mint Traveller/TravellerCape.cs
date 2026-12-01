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
        private float lift, swing, phase, armOpening;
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
            lift = swing = armOpening = 0f;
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
                clothMotion?.ResetMotion();
            }
            Vector3 velocity = traveller.InverseTransformDirection(step / dt);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float targetLift = Mathf.Clamp01(speed / 5.3f) * 15f + Mathf.Clamp(-velocity.y, -3f, 4f);
            if (movement && movement.State == PlayerState.Glide) targetLift = 27f;
            bool seated = movement && movement.State == PlayerState.Seated;
            if (seated) targetLift = Mathf.Max(targetLift, 15f);
            float response = 1f - Mathf.Exp(-6f * dt);
            lift = Mathf.Lerp(lift, targetLift * movementLift, response);
            float targetSwing = Mathf.Clamp(turn / dt * .038f - velocity.x * 1.3f, -11f, 11f);
            swing = Mathf.Lerp(swing, targetSwing * turnSway, response);
            phase = Mathf.Repeat(phase + dt * (2.5f + Mathf.Min(speed, 6f) * .53f), Mathf.PI * 20f);
            bool airborne = movement && (movement.State == PlayerState.Jump || movement.State == PlayerState.Glide || movement.State == PlayerState.Fall);
            if (clothMotion)
            {
                float gust = Mathf.Sin(phase * 1.3f) + .55f * Mathf.Sin(phase * 2.1f + .7f);
                Vector3 localWind = new Vector3(breeze * (2.6f * Mathf.Sin(phase * .7f) + gust),
                    breeze * (1.4f + 1.8f * gust), -breeze * (3.5f + 4.4f * gust) - Mathf.Min(speed, 7f) * movementLift);
                Vector3 wind = traveller.TransformDirection(localWind) - Physics.gravity * .73f;
                float exposure = seated ? .34f : Mathf.Lerp(.36f, 1f, Mathf.Clamp01(speed / 4.5f));
                if (airborne) exposure = Mathf.Max(exposure, .78f);
                clothMotion.Step(wind, clothFlutter * exposure, seated, dt);
            }
            for (int i = 0; i < clothBones.Length; i++)
            {
                int row = i % 3;
                float side = i / 3 - 1f;
                float wave = Mathf.Sin(phase - row * .83f + side * .53f);
                float pitch = lift * (.54f - row * .085f) + breeze * wave * (.9f + row * .88f);
                float roll = swing * (.46f - row * .075f) + breeze * Mathf.Sin(phase * .8f - row * .7f) * row * .46f;
                clothBones[i].localRotation = rest[i] * Quaternion.Euler(pitch, 0f, roll);
            }
            bool clearArms = airborne || seated;
            armOpening = Mathf.MoveTowards(armOpening, clearArms ? 1f : 0f, dt * (clearArms ? 12f : 5f));
            contact?.Update(dt, bodyClearance, armOpening, clothMotion);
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
