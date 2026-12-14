using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GridRobot {

// The robot's imported T-pose is centred on the hips. All distances and
// rotations below are in robot space, with the origin on the floor.
sealed class RobotPose
{
    public const float RunStride = 4.2f;
    public const float WalkStride = 1.76f;
    public const float TurnStride = 145; // degrees

    public struct Gait
    {
        public float Stride, Run, Walk, Turn, Pivot;
        public float Drive, Vertical, Air, Landing, Guard;
        public int Lead;

        public readonly float Idle => 1 - Run - Walk - Mathf.Abs(Pivot);
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    static class RunCycle
    {
        // From right foot contact to left foot contact. The lowest point
        // follows the plant and the highest point is well after toe-off.
        public static readonly AnimationCurve Height = new(
            new Keyframe(0, 1.02f, -1.3f, -1.3f),
            new Keyframe(0.105f, 0.936f),
            new Keyframe(0.38f, 1.09f),
            new Keyframe(0.5f, 1.02f, -1.3f, -1.3f));

        // In support the foot travels at exactly ground speed. Match that
        // velocity on both ends of the airborne arc, including across the seam.
        const float ToeOff = 0.875f / RunStride;
        const float Contact = 0.35f;
        static readonly AnimationCurve Reach = new(
            new Keyframe(ToeOff, Contact - RunStride * ToeOff, -RunStride, -RunStride),
            new Keyframe(0.34f, -0.73f),
            new Keyframe(0.7f, 0.035f, 3.6f, 3.6f),
            new Keyframe(0.91f, 0.505f),
            new Keyframe(1, Contact, -RunStride, -RunStride));

        public static readonly AnimationCurve Lift = new(
            new Keyframe(ToeOff, 0, 1.7f, 1.7f),
            new Keyframe(0.53f, 0.395f),
            new Keyframe(0.705f, 0.314f, -0.55f, -0.55f),
            new Keyframe(0.88f, 0.145f, -1.8f, -1.8f),
            new Keyframe(1, 0, -0.7f, -0.7f));

        public static readonly AnimationCurve Pitch = new(
            new Keyframe(0, 0, 90, 90),
            new Keyframe(0.08f, 5),
            new Keyframe(0.12f, 5),
            new Keyframe(0.35f, 79),
            new Keyframe(0.65f, 63, -180, -180),
            new Keyframe(0.915f, -8),
            new Keyframe(1, 0, 90, 90));

        public static float Position(float t)
          => t < ToeOff ? Contact - RunStride * t : Reach.Evaluate(t);
    }

    readonly struct Punch
    {
        public readonly int Side;
        public readonly float Load, Drive, Extend, Arc;

        public Punch(int side, float t)
        {
            Side = side;
            Load = Ease(0, 0.2f, t) * Ease(0.38f, 0.21f, t);
            Drive = Ease(0.18f, 0.36f, t) * Ease(0.91f, 0.5f, t);
            Extend = Ease(0.26f, 0.4f, t) * Ease(0.77f, 0.52f, t);
            Arc = side < 0 ? Ease(0.12f, 0.29f, t) * Ease(0.42f, 0.29f, t) : 0;
        }
    }

    readonly struct Joint
    {
        public readonly Transform Node;
        readonly Quaternion _rest;

        public Joint(Animator animator, Bone bone)
        {
            Node = animator.GetBoneTransform(bone);
            _rest = Quaternion.Inverse(animator.transform.rotation) * Node.rotation;
        }

        public void Rotate(Quaternion basis, Quaternion offset)
          => Node.rotation = basis * offset * _rest;
    }

    readonly Transform _root;
    readonly float _skin;
    readonly Joint _hips, _chest, _head;
    readonly Side _left, _right;

    public RobotPose(Animator animator)
    {
        _root = animator.transform;
        _skin = animator.GetComponent<CharacterController>().skinWidth;
        _hips = new Joint(animator, Bone.Hips);
        _chest = new Joint(animator, Bone.Chest);
        _head = new Joint(animator, Bone.Head);
        _left = new Side(animator, -1);
        _right = new Side(animator, 1);
    }

    static float Ease(float a, float b, float t)
      => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    public void Apply(in Gait gait, int side, float punchTime)
    {
        var basis = _root.rotation;
        var run = gait.Run;
        var walk = gait.Walk;
        var air = gait.Air;
        var pivot = Mathf.Abs(gait.Pivot);
        var idle = gait.Idle;
        var breath = Mathf.Sin(Time.time * 2.1f) * idle;
        var landing = gait.Landing;
        var punch = new Punch(side, punchTime);
        var tuck = Ease(11, 3, gait.Vertical) * Ease(-10, -2, gait.Vertical);
        var fall = Ease(1, -9, gait.Vertical);

        // The pelvis leads the shoulders. Keep the head on the travel line.
        var phase = gait.Stride * 2 * Mathf.PI;
        var step = Mathf.Sin(phase);
        var swing = Mathf.Cos(phase + 0.65f);
        var sway = (0.035f * swing * run + 0.075f * step * (walk + pivot)) * (1 - air);
        var hipYaw = -16 * swing * run + 10 * Mathf.Cos(phase) * walk + 9 * idle;
        var chestYaw = 23 * Mathf.Cos(phase + 0.4f) * run - 14 * Mathf.Cos(phase) * walk + 14 * idle;
        hipYaw = Mathf.Lerp(hipYaw, -17 * gait.Lead, air) + side * (15 * punch.Load - 25 * punch.Drive);
        chestYaw = Mathf.Lerp(chestYaw, gait.Lead * (31 - 17 * fall), air);
        chestYaw = Mathf.Lerp(chestYaw, 8, gait.Guard) + side * 32 * punch.Load;
        chestYaw += (side > 0 ? -62 : 42) * punch.Drive;

        var lean = 8 + 20 * run - 6 * walk + 23 * gait.Drive;
        lean = Mathf.Lerp(lean, 13 + 18 * tuck - 7 * fall, air);
        lean += 31 * landing + 5 * punch.Load + (21 - 13 * run) * punch.Drive;
        var bank = -gait.Turn * (5 + 13 * run) + side * (13 * punch.Drive - 11 * punch.Load);
        bank += 7 * swing * run * (1 - air) - 10 * air * gait.Lead;

        var height = 1.04f + 0.01f * breath - 0.09f * Mathf.Abs(gait.Drive);
        height += run * (RunCycle.Height.Evaluate(gait.Stride % 0.5f) - 1.04f);
        height -= (0.09f - 0.065f * step * step) * walk + 0.045f * pivot;
        height = Mathf.Lerp(height, 1.04f, air) - (0.25f - 0.1f * run) * landing;
        height -= 0.045f * gait.Guard + 0.095f * punch.Load + 0.065f * punch.Drive;

        var shift = sway + side * (0.13f * punch.Load - 0.08f * punch.Drive);
        var reach = -0.045f * idle * (1 - air) + 0.09f * gait.Drive - 0.13f * landing;
        reach += (0.23f * punch.Drive - 0.09f * punch.Load) * (1 - 0.7f * run);
        _hips.Node.position = _root.TransformPoint(shift, height - _skin, reach);
        _hips.Rotate(basis, Quaternion.Euler(lean * 0.3f, hipYaw, -55 * sway));
        _chest.Rotate(basis, Quaternion.Euler(lean + breath, 0, bank) * Quaternion.Euler(0, chestYaw, 0));
        _head.Rotate(basis, Quaternion.Euler(lean * 0.34f - 2, 23 * gait.Turn + chestYaw * 0.09f, bank * 0.42f));

        _left.Leg(_root, _skin, gait, tuck, fall, punch);
        _right.Leg(_root, _skin, gait, tuck, fall, punch);
        _left.Arm(basis, gait, swing, breath, fall, punch);
        _right.Arm(basis, gait, swing, breath, fall, punch);
    }

    sealed class Side
    {
        readonly int _side;
        readonly Joint _thigh, _shin, _foot, _arm, _forearm;
        readonly Vector3 _upper, _lower;

        public Side(Animator animator, int side)
        {
            _side = side;
            var left = side < 0;
            _thigh = new Joint(animator, left ? Bone.LeftUpperLeg : Bone.RightUpperLeg);
            _shin = new Joint(animator, left ? Bone.LeftLowerLeg : Bone.RightLowerLeg);
            _foot = new Joint(animator, left ? Bone.LeftFoot : Bone.RightFoot);
            _arm = new Joint(animator, left ? Bone.LeftUpperArm : Bone.RightUpperArm);
            _forearm = new Joint(animator, left ? Bone.LeftLowerArm : Bone.RightLowerArm);
            var inverse = Quaternion.Inverse(animator.transform.rotation);
            _upper = inverse * (_shin.Node.position - _thigh.Node.position);
            _lower = inverse * (_foot.Node.position - _shin.Node.position);

            // Curl from fingertip to knuckle while the palms still face down.
            var first = left ? Bone.LeftIndexProximal : Bone.RightIndexProximal;
            for (var i = 11; i >= 0; i--)
            {
                var finger = animator.GetBoneTransform(first + i);
                finger.Rotate(animator.transform.forward, -side * (i % 3 == 1 ? 87 : 70), Space.World);
            }
            var thumb = left ? Bone.LeftThumbProximal : Bone.RightThumbProximal;
            for (var i = 2; i >= 0; i--)
            {
                var joint = animator.GetBoneTransform(thumb + i);
                joint.Rotate(animator.transform.right, 30, Space.World);
                joint.Rotate(animator.transform.forward, side * 9, Space.World);
            }
        }

        public void Arm(Quaternion basis, in Gait gait, float swing, float breath,
                        float fall, in Punch punch)
        {
            // Drive the elbow past the ribs, opening it on the backswing.
            var back = _side * swing;
            var walk = _side * Mathf.Cos(2 * Mathf.PI * gait.Stride) * gait.Walk;
            var lift = -16 - 10 * _side + breath + 29 * walk;
            var bend = 47 - 8 * _side + 20 * gait.Walk;
            var spread = 19 + 6 * gait.Walk;
            lift = Mathf.Lerp(lift, -16 - 60 * back, gait.Run);
            bend = Mathf.Lerp(bend, 78 - 26 * back, gait.Run);
            spread = Mathf.Lerp(spread, 23 + 8 * back, gait.Run);

            // Reach up with the opposite arm, open out for balance on descent.
            var front = _side != gait.Lead;
            lift = Mathf.Lerp(lift, front ? 65 - 63 * fall : -84 + 31 * fall, gait.Air);
            bend = Mathf.Lerp(bend, front ? 82 - 32 * fall : 31, gait.Air);
            spread = Mathf.Lerp(spread, (front ? 17 : 32) + 31 * fall, gait.Air);
            lift -= 37 * gait.Landing;
            spread += 19 * gait.Landing;

            // Alternate a straight right with a sweeping left. Bring the
            // other elbow back to keep the rotation visible from behind.
            var active = _side == punch.Side;
            var load = active ? punch.Load : 0;
            var hit = active ? punch.Extend : 0;
            var pull = active ? 0 : punch.Drive;
            lift = Mathf.Lerp(lift, 19 - 9 * _side, gait.Guard) - 61 * load - 68 * pull;
            bend = Mathf.Lerp(bend, 114, gait.Guard) - 17 * load - 26 * pull;
            spread = Mathf.Lerp(spread, 24, gait.Guard) + 24 * load + 23 * pull;

            // Clear the rising knee on the way past the hip.
            var inward = Mathf.Lerp(-4, 12 * Ease(0, -0.95f, back) - 7, gait.Run);
            inward = Mathf.Lerp(inward, 20, gait.Guard) - 17 * (load + pull);
            var hook = _side < 0;
            var arc = active ? punch.Arc : 0;
            lift = Mathf.Lerp(lift, hook ? 91 : 99, hit);
            bend = Mathf.Lerp(bend, hook ? 13 : 6, hit);
            spread = Mathf.Lerp(spread, hook ? 49 : 6, hit) + 32 * arc;
            inward = Mathf.Lerp(inward, hook ? 51 : 3, hit) - 25 * arc;
            var down = Quaternion.Euler(0, 0, _side * (spread - 90));
            var elbow = Quaternion.Euler(0, 0, -_side * (90 + inward));
            _arm.Rotate(basis, Quaternion.Euler(-lift, 0, 0) * down);
            _forearm.Rotate(basis, Quaternion.Euler(-lift - bend, 0, 0) * elbow *
                                    Quaternion.Euler((hook ? 33 : 82) * hit, 0, 0));
        }

        public void Leg(Transform root, float skin, in Gait gait, float tuck,
                        float fall, in Punch punch)
        {
            var t = _side > 0 ? gait.Stride : Mathf.Repeat(gait.Stride + 0.5f, 1);
            var run = gait.Run;
            var walk = gait.Walk;
            var pivot = Mathf.Abs(gait.Pivot);
            var idle = gait.Idle;
            var air = gait.Air;

            // The back step lands toe first. Turn about the supporting foot.
            var runZ = RunCycle.Position(t);
            var support = t - 0.28f - Ease(0.56f, 1, t);
            var lift = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.56f, 1, t));
            var turn = -TurnStride * support * gait.Pivot;
            var x = _side * (0.205f - 0.105f * run + 0.05f * lift * pivot);
            var z = runZ * run + WalkStride * support * walk;
            z -= _side * (0.15f * idle + 0.205f * Mathf.Sin(turn * Mathf.Deg2Rad));
            var y = RunCycle.Lift.Evaluate(t) * run + lift * (0.15f * walk + 0.125f * pivot);
            var pitch = 5 + run * (RunCycle.Pitch.Evaluate(t) - 5);
            pitch += walk * (24 * Ease(0.18f, 0, t) - 13 * Ease(0.43f, 0.6f, t) + 37 * Ease(0.7f, 1, t));
            var yaw = _side * (12 - 10 * run) + 0.62f * turn;

            // Keep the lead foot planted and push off the rear toes.
            if (_side > 0)
            {
                var push = punch.Drive * idle;
                pitch += 30 * push;
                yaw -= 22 * push;
                x += 0.1f * push;
                z += 0.045f * push;
            }

            var lead = _side == gait.Lead;
            x = Mathf.Lerp(x, _side * (lead ? 0.17f : 0.25f), air);
            y = Mathf.Lerp(y, lead ? 0.31f + 0.22f * tuck - 0.28f * fall
                                    : 0.09f + 0.24f * tuck - 0.06f * fall, air);
            z = Mathf.Lerp(z, lead ? 0.32f - 0.13f * tuck : -0.62f + 0.28f * fall, air);
            pitch = Mathf.Lerp(pitch, lead ? 16 + 20 * tuck - 13 * fall : 67 - 24 * fall, air);
            yaw = Mathf.Lerp(yaw, _side * 10, air);

            // The boot is flat at 5 degrees. Use the heel or toe as the
            // support point so rolling the ankle doesn't bury the toe.
            var roll = (pitch - 5) * Mathf.Deg2Rad;
            var sole = _side > 0 ? 0.16f : 0.149f;
            y += sole * Mathf.Cos(roll) + (roll > 0 ? 0.26f : -0.095f) * Mathf.Sin(roll) - skin;

            // Leave room for the folded shin even when landing or punching
            // lowers the hips during the recovery part of a stride.
            var hip = root.InverseTransformPoint(_thigh.Node.position);
            var gap = hip.y - y;
            if (gap < 0.35f) y = hip.y - 0.25f - 0.1f * Mathf.Exp((gap - 0.35f) * 10);

            BendKnee(root.rotation, new Vector3(x, y, z) - hip, run);
            _foot.Rotate(root.rotation, Quaternion.Euler(pitch, yaw, 0));
        }

        void BendKnee(Quaternion basis, Vector3 delta, float run)
        {
            // Soften the last few centimetres to avoid snapping into lockout.
            var d = delta.magnitude;
            var limit = _upper.magnitude + _lower.magnitude;
            const float soft = 0.055f;
            if (d > limit - soft) d = limit - soft * Mathf.Exp((limit - soft - d) / soft);

            // Two-link IK. Keep the knee forward of the hip-to-ankle line.
            var axis = delta.normalized;
            var along = (d * d + _upper.sqrMagnitude - _lower.sqrMagnitude) / (2 * d);
            var radius = Mathf.Sqrt(Mathf.Max(0, _upper.sqrMagnitude - along * along));
            var outward = _side * (0.18f - 0.125f * run);
            var pole = Vector3.ProjectOnPlane(new Vector3(outward, 0, 1), axis).normalized;
            var knee = axis * along + pole * radius;
            _thigh.Rotate(basis, Quaternion.FromToRotation(_upper, knee));
            _shin.Rotate(basis, Quaternion.FromToRotation(_lower, axis * d - knee));
        }
    }
}

} // namespace GridRobot
