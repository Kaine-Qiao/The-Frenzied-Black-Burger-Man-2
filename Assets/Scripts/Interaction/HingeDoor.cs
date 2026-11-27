using UnityEngine;

/// <summary>
/// 铰链门：绕垂直轴旋转开关，交互由 FirstPersonController 调用 Toggle()
/// </summary>
public class HingeDoor : MonoBehaviour
{
    public float openAngle = 100f;
    public float openSpeed = 220f;
    public bool invert = false;
    public bool startOpen = false;

    Quaternion _closedRot;
    Vector3 _axisParent;
    float _current;
    bool _targetOpen;

    void Awake()
    {
        _closedRot = transform.localRotation;
        _axisParent = transform.parent != null
            ? transform.parent.InverseTransformDirection(Vector3.up)
            : Vector3.up;
        _targetOpen = startOpen;
        _current = startOpen ? (invert ? -openAngle : openAngle) : 0f;
        Apply();
    }

    public void Toggle()
    {
        _targetOpen = !_targetOpen;
    }

    void Update()
    {
        float target = _targetOpen ? (invert ? -openAngle : openAngle) : 0f;
        if (Mathf.Abs(_current - target) > 0.01f)
        {
            _current = Mathf.MoveTowards(_current, target, openSpeed * Time.deltaTime);
            Apply();
        }
    }

    void Apply()
    {
        transform.localRotation = Quaternion.AngleAxis(_current, _axisParent) * _closedRot;
    }
}
