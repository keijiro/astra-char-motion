using UnityEngine;

namespace GridRobot {

// Third-person camera that trails behind the target
public sealed class FollowCamera : MonoBehaviour
{
    // Public properties

    [field:SerializeField] public Transform Target { get; set; }
    [field:SerializeField] public float Distance { get; set; } = 5;
    [field:SerializeField] public float Height { get; set; } = 1.6f;
    [field:SerializeField] public float LookHeight { get; set; } = 1.3f;
    [field:SerializeField] public float YawSmoothTime { get; set; } = 0.35f;
    [field:SerializeField] public float PositionSmoothTime { get; set; } = 0.08f;
    [field:SerializeField] public float CollisionRadius { get; set; } = 0.25f;

    // Private members

    float _yaw, _yawVelocity, _distance;
    Vector3 _pivot, _pivotVelocity;

    // MonoBehaviour implementation

    void Start()
    {
        _yaw = Target.eulerAngles.y;
        _pivot = Target.position;
        _distance = Distance;
    }

    void LateUpdate()
    {
        if (Target == null) return;

        _yaw = Mathf.SmoothDampAngle(_yaw, Target.eulerAngles.y, ref _yawVelocity, YawSmoothTime);
        _pivot = Vector3.SmoothDamp(_pivot, Target.position, ref _pivotVelocity, PositionSmoothTime);

        var look = _pivot + Vector3.up * LookHeight;
        var forward = Quaternion.Euler(0, _yaw, 0) * Vector3.forward;
        var offset = Vector3.up * (Height - LookHeight) - forward * Distance;

        // Pull the camera in front of walls
        var dist = offset.magnitude;
        foreach (var hit in Physics.SphereCastAll(look, CollisionRadius, offset / dist, dist))
            if (!hit.transform.IsChildOf(Target)) dist = Mathf.Min(dist, hit.distance);

        // When backed against a wall, trade horizontal distance for height.
        // Ease down again after clearing the obstacle.
        _distance = Mathf.Min(dist, _distance + Time.deltaTime * 6);
        var clearance = Mathf.Min(2.6f, offset.magnitude);
        var rise = Mathf.SmoothStep(clearance, 0, _distance / clearance);
        transform.position = look + offset.normalized * _distance + Vector3.up * rise;
        transform.LookAt(look + forward * (rise * 0.15f));
    }
}

} // namespace GridRobot
