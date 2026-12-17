using UnityEngine;
using UnityEngine.Rendering;

namespace CharacterController
{
    public class PlayerLegs : MonoBehaviour
    {
        [Tooltip("Body renderer whose material and layer the legs copy (the Capsule). It moves down with the hips when crouching.")]
        public Renderer body;

        [Header("Shape")]
        public float hipHeight = 1f;
        public float hipHalfWidth = 0.1f;
        [Tooltip("Hip to ankle, split in two equal parts (thigh and shin).")]
        public float legLength = 0.94f;
        public float legThickness = 0.13f;
        public float footHalfWidth = 0.13f;
        public float footWidth = 0.11f;
        public float footLength = 0.26f;
        [Tooltip("Also the height of the foot block.")]
        public float ankleHeight = 0.07f;
        public float footForward = 0.06f;

        [Header("Gait")]
        [Tooltip("Meters per step = base + perSpeed * speed. Crouch 1.5 m/s ~ 1.1 m (1.4 steps/s), walk 3 m/s ~ 1.45 m (2 steps/s), sprint 5 m/s ~ 1.95 m (2.6 steps/s).")]
        public float baseStepLength = 0.7f;
        public float stepLengthPerSpeed = 0.25f;
        public float footLift = 0.12f;
        [Tooltip("How far the hips may drop so the feet still reach the ground on long strides.")]
        public float maxHipDrop = 0.1f;
        [Tooltip("Below this speed (m/s) the legs stop walking.")]
        public float minSpeed = 0.3f;

        const float HalfPi = Mathf.PI * 0.5f;

        struct Leg { public Transform thigh, shin, foot; public float side; }

        Leg left, right;
        FirstPersonController fpc;
        SnowFootprints snow;
        Vector3 lastPos;
        Vector3 bodyStart;
        Vector3 moveDir = Vector3.forward;
        float phase, amount, stepLength;

        void Awake()
        {
            fpc = GetComponent<FirstPersonController>();
            snow = GetComponent<SnowFootprints>();

            Transform root = new GameObject("Legs").transform;
            root.SetParent(transform, false);
            root.gameObject.layer = body ? body.gameObject.layer : gameObject.layer;
            left = BuildLeg(root, -1f, "L");
            right = BuildLeg(root, 1f, "R");

            if (snow)
            {
                snow.useAnimationEvents = true;
                snow.leftFoot = left.foot;
                snow.rightFoot = right.foot;
            }

            lastPos = transform.position;
            stepLength = baseStepLength;
            if (body) bodyStart = body.transform.localPosition;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 delta = transform.InverseTransformDirection(transform.position - lastPos);
            lastPos = transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > 1f) dist = 0f;

            bool walking = fpc.isGrounded && !(fpc.CurrentState is PlayerSlidingState) && dist > minSpeed * dt;
            amount = Mathf.MoveTowards(amount, walking ? 1f : 0f, dt * 4f);

            int plantedStep = -1;
            if (walking)
            {
                moveDir = delta / dist;
                stepLength = Mathf.Lerp(stepLength, baseStepLength + stepLengthPerSpeed * dist / dt, dt * 5f);
                int before = StepIndex(phase);
                phase += dist / stepLength * Mathf.PI;
                int after = StepIndex(phase);
                if (after != before) plantedStep = after;
                phase = Mathf.Repeat(phase, 2f * Mathf.PI);
            }

            float heightRatio = Mathf.Clamp01(fpc.characterController.height / fpc.standingCharacterControllerHeight);
            float hipY = hipHeight * heightRatio;
            if (body) body.transform.localPosition = bodyStart + Vector3.down * (hipHeight - hipY);

            Vector3 leftAnkle = AnkleTarget(left, phase);
            Vector3 rightAnkle = AnkleTarget(right, phase + Mathf.PI);
            float drop = Mathf.Clamp(Mathf.Max(HipDrop(left, leftAnkle, hipY), HipDrop(right, rightAnkle, hipY)), 0f, maxHipDrop);
            Pose(left, leftAnkle, hipY - drop);
            Pose(right, rightAnkle, hipY - drop);

            if (plantedStep >= 0)
            {
                bool leftFoot = plantedStep % 2 == 0;
                fpc.PlayFootstep();
                if (snow) snow.Footstep(leftFoot ? "Left" : "Right");
            }
        }

        static int StepIndex(float p) => Mathf.FloorToInt((p - HalfPi) / Mathf.PI);

        Vector3 AnkleTarget(Leg leg, float p)
        {
            float t = Mathf.Repeat(p - HalfPi, 2f * Mathf.PI) / Mathf.PI;
            float half = stepLength * 0.5f * amount;
            float along, lift = 0f;
            if (t < 1f)
            {
                along = Mathf.Lerp(half, -half, t);
            }
            else
            {
                t -= 1f;
                along = Mathf.Lerp(-half, half, Mathf.SmoothStep(0f, 1f, t));
                lift = footLift * amount * Mathf.Sin(t * Mathf.PI);
            }
            return new Vector3(leg.side * footHalfWidth, ankleHeight + lift, 0f) + moveDir * along;
        }

        float HipDrop(Leg leg, Vector3 ankle, float hipY)
        {
            float reach = legLength * 0.98f;
            float flatSqr = new Vector2(ankle.x - leg.side * hipHalfWidth, ankle.z).sqrMagnitude;
            return hipY - (ankle.y + Mathf.Sqrt(Mathf.Max(0f, reach * reach - flatSqr)));
        }

        void Pose(Leg leg, Vector3 ankle, float hipY)
        {
            Vector3 hip = new Vector3(leg.side * hipHalfWidth, hipY, 0f);
            Vector3 toAnkle = ankle - hip;
            Vector3 dir = toAnkle.normalized;
            float d = Mathf.Clamp(toAnkle.magnitude, 0.01f, legLength * 0.999f);
            ankle = hip + dir * d;

            float bone = legLength * 0.5f;
            float bend = Mathf.Sqrt(Mathf.Max(0f, bone * bone - d * d * 0.25f));
            Vector3 knee = hip + dir * (d * 0.5f) + Vector3.ProjectOnPlane(Vector3.forward, dir).normalized * bend;

            Segment(leg.thigh, hip, knee);
            Segment(leg.shin, knee, ankle);
            leg.foot.localPosition = ankle + new Vector3(0f, -ankleHeight * 0.5f, footForward);
        }

        void Segment(Transform t, Vector3 from, Vector3 to)
        {
            Vector3 v = to - from;
            t.localPosition = from + v * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, v);
            t.localScale = new Vector3(legThickness, (v.magnitude + legThickness * 0.5f) * 0.5f, legThickness);
        }

        Leg BuildLeg(Transform root, float side, string suffix)
        {
            Leg leg = new Leg
            {
                side = side,
                thigh = Part(PrimitiveType.Capsule, root, "Thigh" + suffix),
                shin = Part(PrimitiveType.Capsule, root, "Shin" + suffix),
                foot = Part(PrimitiveType.Cube, root, "Foot" + suffix),
            };
            leg.foot.localScale = new Vector3(footWidth, ankleHeight, footLength);
            return leg;
        }

        Transform Part(PrimitiveType type, Transform root, string partName)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>());
            go.name = partName;
            go.layer = root.gameObject.layer;
            Renderer r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            if (body) r.sharedMaterial = body.sharedMaterial;
            go.transform.SetParent(root, false);
            return go.transform;
        }
    }
}
