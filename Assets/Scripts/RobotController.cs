using UnityEngine;
using UnityEngine.InputSystem;

namespace GridRobot {

[RequireComponent(typeof(CharacterController), typeof(Animator))]
public sealed class RobotController : MonoBehaviour
{
    // Movement

    [field:SerializeField, Min(0.1f)] public float RunSpeed { get; set; } = 6.75f;
    [field:SerializeField, Min(0.1f)] public float BackSpeed { get; set; } = 2.4f;
    [field:SerializeField, Min(0)] public float TurnSpeed { get; set; } = 160;
    [field:SerializeField, Min(0)] public float JumpHeight { get; set; } = 2.35f;

    const float Gravity = 24;
    const float PunchDuration = 0.58f;

    CharacterController _body;
    RobotPose _pose;
    float _speed, _vertical, _turn;
    RobotPose.Gait _gait;
    float _landing, _momentum;
    float _punchTime = PunchDuration;
    int _punchSide = -1;
    bool _punchQueued;

    void Awake()
    {
        _body = GetComponent<CharacterController>();
        _pose = new RobotPose(GetComponent<Animator>());
    }

    void Update()
    {
        var dt = Time.deltaTime;
        if (dt <= 0) return;

        var keys = Keyboard.current;
        var turn = (keys?.rightArrowKey.isPressed == true ? 1 : 0) -
                   (keys?.leftArrowKey.isPressed == true ? 1 : 0);
        var forward = (keys?.upArrowKey.isPressed == true ? 1 : 0) -
                      (keys?.downArrowKey.isPressed == true ? 1 : 0);

        var travel = Move(turn, forward, keys?.zKey.wasPressedThisFrame == true, dt);
        UpdateGait(travel, dt);
        UpdatePunch(keys?.xKey.wasPressedThisFrame == true, keys?.xKey.isPressed == true, dt);
        _pose.Apply(_gait, _punchSide, _punchTime / PunchDuration);
    }

    float Move(int turn, int forward, bool jump, float dt)
    {
        _turn = Mathf.MoveTowards(_turn, turn, dt * 10);
        transform.Rotate(0, _turn * TurnSpeed * dt, 0);

        var grounded = _body.isGrounded;
        var target = forward > 0 ? RunSpeed : forward * BackSpeed;
        _speed = Mathf.MoveTowards(_speed, target, dt * (grounded ? 42 : 18));

        if (grounded && jump)
        {
            _landing = 0;
            _vertical = Mathf.Sqrt(2 * Gravity * JumpHeight);
        }
        else if (grounded)
            _vertical = -2;

        var velocity = transform.forward * _speed + Vector3.up * (_vertical - Gravity * dt / 2);
        var start = transform.position;
        var flags = _body.Move(velocity * dt);
        _vertical -= Gravity * dt;
        if ((flags & CollisionFlags.Above) != 0) _vertical = Mathf.Min(0, _vertical);

        if (!grounded && _body.isGrounded && _vertical < -3) _landing = 1;
        return Vector3.Dot(transform.position - start, transform.forward);
    }

    void UpdateGait(float travel, float dt)
    {
        _gait.Turn = _turn;
        var grounded = _body.isGrounded;
        // Hold the descent pose through contact. The ground snap velocity
        // would otherwise pull both knees back up during the landing blend.
        if (!grounded) _gait.Vertical = _vertical;

        if (!grounded && _gait.Air == 0)
        {
            // Keep the recovering knee in front all the way through the jump.
            var phase = Mathf.Repeat(_gait.Stride + 0.12f, 1);
            _gait.Lead = phase >= 0.5f ? 1 : -1;
        }
        _gait.Air = Mathf.MoveTowards(_gait.Air, grounded ? 0 : 1, dt * (grounded ? 14 : 8));

        _landing = Mathf.MoveTowards(_landing, 0, dt * 3);
        _gait.Landing = Mathf.SmoothStep(0, 1, Mathf.Min((1 - _landing) * 4, _landing / 0.75f));

        // Use actual travel so the feet come to rest at walls.
        var speed = travel / dt;
        // The left foot is already forward in the ready stance.
        if (grounded && _gait.Idle == 1 && _gait.Air == 0)
            _gait.Stride = speed > 0 ? 0.56f : 0.17f;

        _gait.Run = Mathf.MoveTowards(_gait.Run, Mathf.Clamp01(speed / RunSpeed), dt * 8);
        _gait.Walk = Mathf.MoveTowards(_gait.Walk, Mathf.Clamp01(-speed / BackSpeed), dt * 8);
        _gait.Pivot = _turn * (1 - Mathf.Clamp01(_gait.Run + _gait.Walk));

        // Pitch into acceleration and brace as the body comes to a stop.
        _momentum = Mathf.Lerp(_momentum, _gait.Run, 1 - Mathf.Exp(-7 * dt));
        _gait.Drive = _gait.Run - _momentum;

        if (_gait.Air == 1)
        {
            // Line up the next contact while the ground cycle is invisible.
            _gait.Stride = _gait.Lead > 0 ? 0 : 0.5f;
            return;
        }

        var stride = travel >= 0 ? RobotPose.RunStride : RobotPose.WalkStride;
        var advance = Mathf.Abs(travel) / stride + Mathf.Abs(_gait.Pivot) * TurnSpeed * dt / RobotPose.TurnStride;
        _gait.Stride = Mathf.Repeat(_gait.Stride + advance * (1 - _gait.Air), 1);
    }

    void UpdatePunch(bool pressed, bool held, float dt)
    {
        _punchTime += dt;
        _punchQueued |= pressed;
        var repeat = _punchQueued || held;
        if (_punchTime >= PunchDuration && repeat)
        {
            _punchTime = 0;
            _punchSide = -_punchSide;
            _punchQueued = false;
        }

        // Keep the guard up between consecutive blows.
        var guard = repeat || _punchTime < PunchDuration * 0.68f;
        _gait.Guard = Mathf.MoveTowards(_gait.Guard, guard ? 1 : 0, dt * (guard ? 10 : 5));
    }
}

} // namespace GridRobot
