using Eurydice.Gameplay.Player;
using Eurydice.Gameplay.UI;
using UnityEngine;

namespace Eurydice.Gameplay.Interaction
{
    [DisallowMultipleComponent]
    public sealed class GardenChair : MonoBehaviour, IInteractable
    {
        [Tooltip("Player root when seated. Its forward axis faces the chair opening.")]
        [SerializeField] private Transform seatAnchor;
        [Tooltip("Place on walkable ground just in front of the chair.")]
        [SerializeField] private Transform standAnchor;
        [SerializeField] private GameObject cup;
        [SerializeField] private GameObject fruit;
        [SerializeField, Range(.08f, .5f)] private float blendTime = .15f;

        private enum Phase { Empty, Aligning, Sitting, Resting, Reacting, Standing }
        private static readonly int Sit = Animator.StringToHash("Base Layer.Chair-Sit");
        private static readonly int Idle = Animator.StringToHash("Base Layer.Chair-Idle");
        private static readonly int Stand = Animator.StringToHash("Base Layer.Chair-Stand");
        private static readonly int[] Reactions = {
            Animator.StringToHash("Base Layer.Chair-Talk1"), Animator.StringToHash("Base Layer.Chair-Drink"),
            Animator.StringToHash("Base Layer.Chair-Eat")
        };
        private Phase phase;
        private EurydicePlayerController occupant;
        private Animator animator;
        private AnimatorCullingMode previousCulling;
        private Transform hand, fingers, forearm;
        private GameObject held;
        private Quaternion entryRotation;
        private Vector3 entryPosition, exitPosition;
        private float alignTime;
        private int playing;
        private bool standQueued, exitBlocked;

        public bool CanInteract => isActiveAndEnabled && phase == Phase.Empty && seatAnchor && standAnchor;
        public string SeatedPrompt
        {
            get
            {
                if (exitBlocked) return "주변 공간을 비운 뒤 E로 일어서기";
                if (phase == Phase.Standing) return "일어서는 중";
                if (standQueued) return "잠시 후 일어서기";
                if (phase == Phase.Aligning || phase == Phase.Sitting) return "앉는 중";
                return "1 이야기하기   ·   2 차 마시기   ·   3 열매 먹기   ·   E 일어서기";
            }
        }

        public void Interact(PlayerInteractor actor)
        {
            if (!CanInteract || !actor || !actor.Player) return;
            var player = actor.Player;
            var visuals = player.CharacterAnimator;
            if (!visuals || !visuals.HasState(0, Sit) || !player.TakeSeat(this)) return;
            occupant = player;
            animator = visuals;
            previousCulling = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            fingers = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
            forearm = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
            entryPosition = player.transform.position;
            entryRotation = player.transform.rotation;
            standQueued = exitBlocked = false;
            alignTime = 0f;
            phase = Phase.Aligning;
        }

        private void Update()
        {
            if (phase == Phase.Empty || GameOverlay.IsPaused) return;
            if (!occupant || !animator || !animator.isActiveAndEnabled) { Release(); return; }
            if (phase == Phase.Aligning)
            {
                alignTime += Time.deltaTime;
                float t = Mathf.SmoothStep(0, 1, alignTime / .33f);
                occupant.transform.SetPositionAndRotation(Vector3.Lerp(entryPosition, standAnchor.position, t),
                    Quaternion.Slerp(entryRotation, seatAnchor.rotation, t));
                if (t >= 1f) Play(Sit, Phase.Sitting);
                return;
            }

            Transform root = occupant.transform;
            if (phase == Phase.Resting || phase == Phase.Reacting)
                root.SetPositionAndRotation(seatAnchor.position, seatAnchor.rotation);
            if (phase == Phase.Resting) return;

            AnimatorStateInfo state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != playing) return;
            float progress = Mathf.Clamp01(state.normalizedTime);
            if (phase == Phase.Sitting)
                root.position = Vector3.Lerp(standAnchor.position, seatAnchor.position, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .84f, progress)));
            else if (phase == Phase.Standing)
                root.position = Vector3.Lerp(seatAnchor.position, exitPosition, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, .94f, progress)));

            if (progress < .985f) return;
            if (phase == Phase.Standing) { Release(); return; }
            PutAway();
            Play(Idle, Phase.Resting);
            if (standQueued) RequestStand();
        }

        private void Play(int state, Phase next)
        {
            playing = state;
            phase = next;
            animator.CrossFadeInFixedTime(state, blendTime, 0, 0f);
        }

        public void React(int number)
        {
            if ((phase != Phase.Resting && phase != Phase.Reacting) || number < 1 || number > Reactions.Length) return;
            int state = Reactions[number - 1];
            if (!animator.HasState(0, state) || (phase == Phase.Reacting && playing == state)) return;
            exitBlocked = false;
            PutAway();
            held = number == 2 ? cup : number == 3 ? fruit : null;
            if (held && hand)
            {
                PlaceInHand();
                held.SetActive(true);
            }
            Play(state, Phase.Reacting);
        }

        private void LateUpdate()
        {
            if (held && hand) PlaceInHand();
        }

        private void PlaceInHand()
        {
            Vector3 reach = fingers ? fingers.position - hand.position : Vector3.zero;
            if (reach.sqrMagnitude < .0001f && forearm) reach = hand.position - forearm.position;
            Vector3 palm = hand.position + reach.normalized * .075f;
            Vector3 forward = occupant.transform.forward;
            float height = Vector3.Dot(hand.position - seatAnchor.position, Vector3.up);
            float tip = held == cup ? Mathf.SmoothStep(0f, 45f, Mathf.InverseLerp(.85f, 1.13f, height)) : 0f;
            Quaternion rotation = occupant.transform.rotation * Quaternion.Euler(-tip, 0f, 0f);
            held.transform.SetPositionAndRotation(palm + forward * .045f + Vector3.up * .025f, rotation);
        }

        public void RequestStand()
        {
            if (phase == Phase.Empty || phase == Phase.Standing) return;
            if (phase == Phase.Aligning || phase == Phase.Sitting) { standQueued = true; return; }
            standQueued = false;
            if (!FindExit(out exitPosition)) { exitBlocked = true; return; }
            exitBlocked = false;
            PutAway();
            Play(Stand, Phase.Standing);
        }

        private bool FindExit(out Vector3 position)
        {
            return CanStand(standAnchor.position, out position)
                || CanStand(standAnchor.position + seatAnchor.right * .65f, out position)
                || CanStand(standAnchor.position - seatAnchor.right * .65f, out position)
                || CanStand(entryPosition, out position);
        }

        private bool CanStand(Vector3 target, out Vector3 position)
        {
            var motor = occupant.GetComponent<CharacterController>();
            int mask = Physics.AllLayers;
            for (int layer = 0; layer < 32; layer++)
                if (Physics.GetIgnoreLayerCollision(occupant.gameObject.layer, layer)) mask &= ~(1 << layer);
            position = target;
            if (!Physics.Raycast(target + Vector3.up * .32f, Vector3.down, out var floor, .79f, mask, QueryTriggerInteraction.Ignore)) return false;
            position.y = floor.point.y + .015f;
            Vector3 centre = position + occupant.transform.TransformVector(motor.center);
            float radius = motor.radius * Mathf.Max(Mathf.Abs(occupant.transform.lossyScale.x), Mathf.Abs(occupant.transform.lossyScale.z));
            Vector3 axis = Vector3.up * Mathf.Max(0f, motor.height * Mathf.Abs(occupant.transform.lossyScale.y) * .5f - radius);
            return !Physics.CheckCapsule(centre - axis, centre + axis, radius * .96f, mask, QueryTriggerInteraction.Ignore);
        }

        private void PutAway()
        {
            if (held) held.SetActive(false);
            held = null;
        }

        private void OnDisable() { if (phase != Phase.Empty) Release(); }

        public void Release()
        {
            if (phase == Phase.Empty) return;
            Vector3 exit = phase == Phase.Standing ? exitPosition : entryPosition;
            if (occupant && phase != Phase.Standing && standAnchor && seatAnchor && FindExit(out var clear)) exit = clear;
            phase = Phase.Empty;
            PutAway();
            if (animator) animator.cullingMode = previousCulling;
            if (occupant) occupant.LeaveSeat(this, exit);
            occupant = null;
            animator = null;
            hand = fingers = forearm = null;
        }
    }
}
