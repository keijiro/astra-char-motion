using UnityEngine;
using UnityEngine.InputSystem;

namespace GridRobot {

[RequireComponent(typeof(CharacterController), typeof(Animator))]
public sealed class RobotController : MonoBehaviour
{
    // Movement

    [field:SerializeField, Min(0.1f)] public float RunSpeed { get; set; } = 4.5f;
    [field:SerializeField, Min(0.1f)] public float BackSpeed { get; set; } = 1.6f;
    [field:SerializeField, Min(0)] public float TurnSpeed { get; set; } = 160;
    [field:SerializeField, Min(0)] public float JumpHeight { get; set; } = 2.35f;

    const float Gravity = 24;
    const float PunchDuration = 0.46f;

    CharacterController _body;
    RobotPose _pose;
    float _speed, _vertical, _turn;
    RobotPose.Gait _gait;
    float _landing;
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

        Move(turn, forward, keys?.zKey.wasPressedThisFrame == true, dt);
        UpdateGait(dt);
        UpdatePunch(keys, dt);
        _pose.Apply(_gait, _punchSide, _punchTime / PunchDuration);
    }

    void Move(int turn, int forward, bool jump, float dt)
    {
        _turn = Mathf.MoveTowards(_turn, turn, dt * 10);
        transform.Rotate(0, _turn * TurnSpeed * dt, 0);

        var grounded = _body.isGrounded;
        var target = forward > 0 ? RunSpeed : forward * BackSpeed;
        _speed = Mathf.MoveTowards(_speed, target, dt * (grounded ? 28 : 12));

        if (grounded && jump)
            _vertical = Mathf.Sqrt(2 * Gravity * JumpHeight);
        else if (grounded)
            _vertical = -2;

        var velocity = transform.forward * _speed + Vector3.up * (_vertical - Gravity * dt / 2);
        var flags = _body.Move(velocity * dt);
        _vertical -= Gravity * dt;
        if ((flags & CollisionFlags.Above) != 0) _vertical = Mathf.Min(0, _vertical);

        if (!grounded && _body.isGrounded && _vertical < -3) _landing = 1;
    }

    void UpdateGait(float dt)
    {
        _gait.Turn = _turn;
        _gait.Vertical = _vertical;
        _landing = Mathf.MoveTowards(_landing, 0, dt * 3.8f);
        _gait.Landing = Mathf.Sin(_landing * Mathf.PI);
        _gait.Air = Mathf.MoveTowards(_gait.Air, _body.isGrounded ? 0 : 1, dt * 9);

        // Use actual travel so the feet come to rest at walls.
        var speed = Vector3.Dot(_body.velocity, transform.forward);
        _gait.Run = Mathf.MoveTowards(_gait.Run, Mathf.Clamp01(speed / RunSpeed), dt * 8);
        _gait.Walk = Mathf.MoveTowards(_gait.Walk, Mathf.Clamp01(-speed / BackSpeed), dt * 8);
        var pivot = _turn * (1 - Mathf.Clamp01(_gait.Run + _gait.Walk));
        _gait.Pivot = Mathf.MoveTowards(_gait.Pivot, pivot, dt * 7);
        var cadence = _gait.Run * RunSpeed / RobotPose.RunStride +
                      _gait.Walk * BackSpeed / RobotPose.WalkStride +
                      Mathf.Abs(_gait.Pivot) * 1.4f;
        _gait.Stride = Mathf.Repeat(_gait.Stride + cadence * dt * (1 - _gait.Air), 1);
    }

    void UpdatePunch(Keyboard keys, float dt)
    {
        _punchTime += dt;
        if (keys?.xKey.wasPressedThisFrame == true) _punchQueued = true;
        if (_punchTime >= PunchDuration && (_punchQueued || keys?.xKey.isPressed == true))
        {
            _punchTime = 0;
            _punchSide = -_punchSide;
            _punchQueued = false;
        }
    }
}

} // namespace GridRobot
