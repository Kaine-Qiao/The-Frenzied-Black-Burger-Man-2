using UnityEngine;

/// <summary>
/// 临时第一人称控制器（旧版 Input，用于验证场景动线；后续替换为 Input System 版本）
/// WASD 移动 / Shift 跑 / Space 跳 / E 交互 / Esc 解锁鼠标
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraPivot;
    public float walkSpeed = 2.4f;
    public float runSpeed = 4.2f;
    public float mouseSensitivity = 2.2f;
    public float gravity = -18f;
    public float jumpHeight = 1.0f;
    public float interactDistance = 2.5f;

    CharacterController _cc;
    float _pitch;
    Vector3 _vertical;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        SetCursorLocked(true);
    }

    void OnApplicationFocus(bool focused)
    {
        SetCursorLocked(focused);
    }

    void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            SetCursorLocked(false);
        else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            SetCursorLocked(true);

        float mx = Input.GetAxis("Mouse X") * mouseSensitivity;
        float my = Input.GetAxis("Mouse Y") * mouseSensitivity;
        transform.Rotate(0f, mx, 0f);
        _pitch = Mathf.Clamp(_pitch - my, -80f, 80f);
        if (cameraPivot != null)
            cameraPivot.localEulerAngles = new Vector3(_pitch, 0f, 0f);

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector3 dir = transform.right * h + transform.forward * v;
        if (dir.sqrMagnitude > 1f)
            dir.Normalize();

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;

        if (_cc.isGrounded && _vertical.y < 0f)
            _vertical.y = -2f;
        _vertical.y += gravity * Time.deltaTime;

        if (_cc.isGrounded && Input.GetKeyDown(KeyCode.Space))
            _vertical.y = Mathf.Sqrt(-2f * gravity * jumpHeight);

        _cc.Move((dir * speed + _vertical) * Time.deltaTime);

        if (Input.GetKeyDown(KeyCode.E))
            TryInteract();
    }

    void TryInteract()
    {
        if (cameraPivot == null)
            return;

        if (Physics.Raycast(cameraPivot.position, cameraPivot.forward, out RaycastHit hit, interactDistance))
        {
            var door = hit.collider.GetComponentInParent<HingeDoor>();
            if (door != null)
                door.Toggle();
        }
    }
}
