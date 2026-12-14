using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace GridRobot {

// The robot's imported T-pose is centred on the hips. All distances and
// rotations below are in robot space, with the origin on the floor.
sealed class RobotPose
{
    public const float RunStride = 2.5f;
    public const float WalkStride = 1.28f;

    public struct Gait
    {
        public float Stride, Run, Walk, Turn, Pivot;
        public float Vertical, Air, Landing;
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

    public void Apply(in Gait gait, int side, float punch)
    {
        var basis = _root.rotation;
        var run = gait.Run;
        var walk = gait.Walk;
        var air = gait.Air;
        var breath = Mathf.Sin(Time.time * 2.6f);
        var step = Mathf.Cos((gait.Stride - 0.14f) * 2 * Mathf.PI);
        var bounce = 1 - step * step;
        var sway = step * (walk + Mathf.Abs(gait.Pivot)) * (1 - air);
        var swing = Mathf.Cos((gait.Stride + 0.02f) * 2 * Mathf.PI) * (run - walk) * (1 - air);
        var tuck = Ease(10, 2, gait.Vertical) * Ease(-10, -3, gait.Vertical);

        // Wind up, drive the shoulder forward, then ease back into the gait.
        var guard = Ease(0, 0.23f, punch) * Ease(1, 0.52f, punch);
        var strike = Ease(0.21f, 0.43f, punch) * Ease(0.84f, 0.51f, punch);
        var twist = side * (22 * guard - 67 * strike);
        var lean = 13 * run - 4 * walk + 11 * air + 18 * gait.Landing + 17 * strike;
        var bank = -gait.Turn * (4 + 8 * run) + side * (10 * strike - 5 * guard);
        var height = 1.08f + 0.008f * breath;
        height += (run * (0.095f * bounce - 0.094f) - walk * 0.045f * bounce) * (1 - air);
        height -= 0.18f * gait.Landing + 0.075f * guard;

        var shift = 0.046f * sway + side * 0.055f * (guard - 2 * strike);
        var reach = -0.03f - 0.08f * gait.Landing + 0.14f * strike;
        _hips.Node.position = _root.TransformPoint(shift, height - _skin, reach);
        _hips.Rotate(basis, Quaternion.Euler(lean * 0.22f, -9 * swing + twist * 0.35f, 3 * sway));
        _chest.Rotate(basis, Quaternion.Euler(lean + breath, 13 * swing + twist, bank - 4 * sway));
        _head.Rotate(basis, Quaternion.Euler(lean * 0.3f - 2, 19 * gait.Turn + twist * 0.16f, bank * 0.45f));

        _left.Leg(_root, _skin, gait, tuck);
        _right.Leg(_root, _skin, gait, tuck);
        _left.Arm(basis, -swing, gait, breath, tuck, side, guard, strike);
        _right.Arm(basis, swing, gait, breath, tuck, side, guard, strike);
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
                finger.Rotate(animator.transform.forward, -side * (i % 3 == 1 ? 70 : 50), Space.World);
            }
            var thumb = left ? Bone.LeftThumbProximal : Bone.RightThumbProximal;
            for (var i = 2; i >= 0; i--)
            {
                var joint = animator.GetBoneTransform(thumb + i);
                joint.Rotate(animator.transform.right, 30, Space.World);
                joint.Rotate(animator.transform.forward, side * 9, Space.World);
            }
        }

        public void Arm(Quaternion basis, float swing, in Gait gait, float breath,
                        float tuck, int punchSide, float guard, float strike)
        {
            // Swing opposite the stepping leg. Flex the elbow independently.
            var lift = -10 - 8 * gait.Run - swing * (25 + 17 * gait.Run) + 2 * breath;
            var bend = 21 + 65 * gait.Run + 12 * gait.Walk - 8 * swing;
            var spread = 13 + 3 * gait.Run + 27 * gait.Landing;
            lift = Mathf.Lerp(lift, -(19 + 32 * tuck) * _side, gait.Air);
            bend = Mathf.Lerp(bend, 35 + 28 * tuck, gait.Air);
            spread += (42 - 20 * tuck) * gait.Air;

            var hit = _side == punchSide ? strike : 0;
            lift = Mathf.Lerp(lift, _side == punchSide ? -34 : 20, guard);
            bend = Mathf.Lerp(bend, 107, guard);
            spread = Mathf.Lerp(spread, 30, guard);
            spread = Mathf.Lerp(spread, 19, hit);
            lift = Mathf.Lerp(lift, 83, hit);
            bend = Mathf.Lerp(bend, 6, hit);
            var yaw = -_side * (guard * 28 - hit * 29);
            var plane = basis * Quaternion.Euler(0, yaw, 0);
            var down = Quaternion.Euler(0, 0, _side * (spread - 90));
            _arm.Rotate(plane, Quaternion.Euler(-lift, 0, 0) * down);
            _forearm.Rotate(plane, Quaternion.Euler(-lift - bend, 0, 0) * down *
                                   Quaternion.Euler(52 * hit, 0, 0));
        }

        public void Leg(Transform root, float skin, in Gait gait, float tuck)
        {
            var t = _side > 0 ? gait.Stride : Mathf.Repeat(gait.Stride + 0.5f, 1);
            var run = gait.Run;
            var walk = gait.Walk;
            var air = gait.Air;

            // One cycle starts at contact. During support the ankle travels
            // backwards at ground speed, then the heel lifts for recovery.
            var recovery = Mathf.InverseLerp(0.32f, 1, t);
            var heel = Mathf.Sin(Mathf.PI * Mathf.Pow(recovery, 0.72f));
            var roll = Ease(0.17f, 0.43f, t) * Ease(0.83f, 0.53f, t);
            var runZ = 0.34f - RunStride * (Mathf.Min(t, 0.32f) - 0.32f * Ease(0.39f, 0.93f, t));
            var walkZ = -0.36f + WalkStride * (Mathf.Min(t, 0.56f) - 0.56f * Ease(0.56f, 1, t));
            var lift = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.56f, 1, t));
            var step = Mathf.Cos(2 * Mathf.PI * t);
            var x = _side * (0.15f - 0.05f * run);
            var y = run * (0.20f * roll + 0.19f * heel) +
                    lift * (0.125f * walk + 0.11f * Mathf.Abs(gait.Pivot));
            var z = runZ * run + walkZ * walk - 0.095f * step * _side * gait.Pivot;
            var pitch = 5 + run * (52 * roll - 10 * heel) - walk * 12 * lift;
            var yaw = _side * (8 - 6 * run) + 19 * step * gait.Pivot;

            var lead = _side > 0;
            y = Mathf.Lerp(y, lead ? 0.12f + 0.33f * tuck : 0.12f + 0.23f * tuck, air);
            y += 0.16f - skin;
            z = Mathf.Lerp(z, lead ? 0.22f : -0.36f, air);
            pitch = Mathf.Lerp(pitch, lead ? 9 : 48, air);

            // Two-link IK. Place the knee on the forward-facing side of the
            // hip-to-ankle line and keep the sole independent of shin angle.
            var hip = root.InverseTransformPoint(_thigh.Node.position);
            var delta = new Vector3(x, y, z) - hip;
            var axis = delta.normalized;
            var d = Mathf.Min(delta.magnitude, _upper.magnitude + _lower.magnitude - 0.001f);
            var along = (d * d + _upper.sqrMagnitude - _lower.sqrMagnitude) / (2 * d);
            var radius = Mathf.Sqrt(Mathf.Max(0, _upper.sqrMagnitude - along * along));
            var pole = Vector3.ProjectOnPlane(new Vector3(0.18f * _side, 0, 1), axis).normalized;
            var knee = axis * along + pole * radius;
            _thigh.Rotate(root.rotation, Quaternion.FromToRotation(_upper, knee));
            _shin.Rotate(root.rotation, Quaternion.FromToRotation(_lower, axis * d - knee));
            _foot.Rotate(root.rotation, Quaternion.Euler(pitch, yaw, 0));
        }
    }
}

} // namespace GridRobot
