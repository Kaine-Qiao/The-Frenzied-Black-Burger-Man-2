using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 包菜警官主角控制器：第一人称 + 程序化待机/行走/坐下
/// 步态：正弦相位驱动，髋部起伏+侧摆+四肢协调，为后续接 Humanoid 动画做铺垫
/// 骨骼优先用 Humanoid 标准名（hips/Spine/Chest/LeftUpperLeg/...），失败回退 Rigify DEF 名
/// </summary>
public class BokChoyPlayer : MonoBehaviour
{
    public float walkSpeed = 2.0f;
    public float runSpeed = 3.8f;
    public float eyeHeight = 1.72f;
    public float mouseSensitivity = 2.0f;

    [Header("步态调节")]
    public float walkHz = 1.7f;          // 行走步频（每秒完整周期）
    public float runHz = 2.5f;           // 跑步步频
    public float thighAmp = 22f;         // 大腿前后摆幅度（度）
    public float runThighAmp = 34f;
    public float kneeAmp = 48f;          // 膝盖弯曲幅度
    public float footLift = 0.08f;       // 髋部上下起伏（米）
    public float hipSway = 0.05f;        // 髋部左右侧摆（米）
    public float hipYaw = 4f;            // 髋部左右扭转（度）
    public float spineLean = 3f;         // 上身前倾（度）
    public float spineTwist = 5f;        // 上身相对髋的反向扭转（度）
    public float armSwing = 16f;         // 手臂前后摆
    public float elbowBend = 20f;        // 肘部弯曲

    const int SelfLayer = 8;             // PlayerSelf：第一人称相机剔除，防夹头
    const float IdleThreshold = 0.06f;   // 速度低于此值视为待机（Animator 模式下回退到绑定姿态）

    CharacterController cc;
    Camera cam;
    Transform cameraRig;                 // 独立相机挂载点，只受本脚本控制
    Animator animator;
    bool useAnimator;
    float yaw, pitch = 0f;
    readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
    readonly Dictionary<Transform, Vector3> restPos = new Dictionary<Transform, Vector3>();

    Transform hips, spine, chest, neck, head;
    Transform armL, armR, foreL, foreR;
    Transform legL, legR, shinL, shinR, footL, footR;

    float moveBlend, phase, seatBlend;
    bool seated;
    bool cinematic;                      // 过场模式：交还相机控制权给 IntroDirector
    Vector3 seatPos;
    Quaternion seatRot;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        // 若已挂好 Animator 与动画片段，交给动画驱动（未来接 Mixamo/类魂战斗动画走这里）
        animator = GetComponent<Animator>();
        useAnimator = animator != null && animator.runtimeAnimatorController != null;
        if (useAnimator) animator.applyRootMotion = false;

        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            rest[t] = t.localRotation;
            restPos[t] = t.localPosition;
        }

        // —— 骨骼匹配：Humanoid 名优先，回退 Rigify DEF 名 ——
        hips = F("hips", "Hips", "DEF-spine");
        spine = F("Spine", "spine", "DEF-spine.001");
        chest = F("Chest", "chest", "UpperChest", "DEF-spine.003");
        neck = F("Neck", "neck");
        head = F("Head", "head", "DEF-spine.006", "DEF-spine.005");
        armL = F("LeftUpperArm", "DEF-upper_arm.L.001", "DEF-upper_arm.L");
        armR = F("RightUpperArm", "DEF-upper_arm.R.001", "DEF-upper_arm.R");
        foreL = F("LeftLowerArm", "DEF-forearm.L.001", "DEF-forearm.L");
        foreR = F("RightLowerArm", "DEF-forearm.R.001", "DEF-forearm.R");
        legL = F("LeftUpperLeg", "DEF-thigh.L.001", "DEF-thigh.L");
        legR = F("RightUpperLeg", "DEF-thigh.R.001", "DEF-thigh.R");
        shinL = F("LeftLowerLeg", "DEF-shin.L.001", "DEF-shin.L");
        shinR = F("RightLowerLeg", "DEF-shin.R.001", "DEF-shin.R");
        footL = F("LeftFoot", "DEF-foot.L");
        footR = F("RightFoot", "DEF-foot.R");

        // 诊断日志：确认骨骼匹配 + 各骨 rest 朝向，便于调轴向
        var sb = new StringBuilder();
        sb.AppendLine("hips=" + N(hips) + " rest=" + RE(hips));
        sb.AppendLine("spine=" + N(spine) + " rest=" + RE(spine));
        sb.AppendLine("chest=" + N(chest) + " rest=" + RE(chest));
        sb.AppendLine("head=" + N(head) + " rest=" + RE(head));
        sb.AppendLine("legL=" + N(legL) + " rest=" + RE(legL));
        sb.AppendLine("legR=" + N(legR) + " rest=" + RE(legR));
        sb.AppendLine("shinL=" + N(shinL) + " rest=" + RE(shinL));
        sb.AppendLine("shinR=" + N(shinR) + " rest=" + RE(shinR));
        sb.AppendLine("footL=" + N(footL) + " rest=" + RE(footL));
        sb.AppendLine("footR=" + N(footR) + " rest=" + RE(footR));
        sb.AppendLine("armL=" + N(armL) + " rest=" + RE(armL));
        sb.AppendLine("armR=" + N(armR) + " rest=" + RE(armR));
        File.WriteAllText("Library/walkbones.log", sb.ToString());

        // —— 把自身身体 mesh 放进 PlayerSelf 层，第一人称相机剔除该层 ——
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.gameObject.layer = SelfLayer;

        // —— 第一人称相机：独立 rig，挂在角色根节点下（Animator 不会碰它） ——
        foreach (var oldCam in GetComponentsInChildren<Camera>(true))
            Destroy(oldCam.gameObject);
        cameraRig = new GameObject("CameraRig").transform;
        cameraRig.SetParent(transform, false);
        cameraRig.localPosition = new Vector3(0f, eyeHeight, 0.12f);
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(cameraRig, false);
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 250f;
        cam.cullingMask &= ~(1 << SelfLayer);   // 不渲染自己的身体，避免向下看夹头
        camGo.AddComponent<AudioListener>();

        yaw = transform.eulerAngles.y;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDestroy()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    static string N(Transform t) { return t == null ? "NULL" : t.name; }
    string RE(Transform t)
    {
        if (t == null || !rest.ContainsKey(t)) return "-";
        var e = rest[t].eulerAngles;
        return string.Format("({0:F1},{1:F1},{2:F1})", e.x, e.y, e.z);
    }

    Transform F(params string[] names)
    {
        foreach (var n in names)
            foreach (var kv in rest)
                if (kv.Key.name == n) return kv.Key;
        return null;
    }

    void Update()
    {
        if (cinematic) return;   // 过场期间完全交给 IntroDirector 驱动

        // —— 鼠标视角：pitch（上下）在 Update 里先更新 ——
        // yaw（左右/根节点旋转）放到 LateUpdate，避开 Animator 可能的覆盖
        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * mouseSensitivity, -80f, 80f);
        if (cameraRig != null) cameraRig.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        if (seated)
        {
            if (animator != null) animator.enabled = false;   // 坐下用程序化姿态，关掉动画避免打架
            seatBlend = Mathf.MoveTowards(seatBlend, 1f, Time.deltaTime * 4f);
            if (Input.GetKeyDown(KeyCode.E)) StandUp();
            ApplySeatPose();
            return;
        }

        seatBlend = Mathf.MoveTowards(seatBlend, 0f, Time.deltaTime * 4f);

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        Vector3 dir = (fwd * v + right * h);
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        bool running = Input.GetKey(KeyCode.LeftShift) && v > 0.1f;
        float speed = running ? runSpeed : walkSpeed;

        Vector3 vel = dir * speed;
        vel.y = cc.isGrounded ? -2f : vel.y - 20f * Time.deltaTime;
        cc.Move(vel * Time.deltaTime);

        bool moving = dir.sqrMagnitude > 0.01f;
        moveBlend = Mathf.Lerp(moveBlend, moving ? (running ? 1.25f : 1f) : 0f, Time.deltaTime * 8f);
        float hz = Mathf.Lerp(walkHz, runHz, Mathf.Clamp01((moveBlend - 1f) / 0.25f));
        phase += Time.deltaTime * hz * Mathf.PI * 2f;

        if (useAnimator)
        {
            // 动画全权驱动：混合树按 Speed 在 Idle(0) → Walk(1) → Run(1.25) 间混合
            if (animator != null) { animator.enabled = true; animator.SetFloat("Speed", moveBlend); }
        }
        else
        {
            ApplyWalkPose();
        }
    }

    /// <summary>正弦相位步态：左右腿相差半个周期，髋部起伏/侧摆，上身反向扭转保持平衡</summary>
    void ApplyWalkPose()
    {
        float m = Mathf.Clamp01(moveBlend);
        float idle = (1f - m) * Mathf.Sin(Time.time * 1.3f);

        float thigh = Mathf.Lerp(thighAmp, runThighAmp, Mathf.Clamp01((moveBlend - 1f) / 0.25f));
        float pL = phase;
        float pR = phase + Mathf.PI;

        // —— 腿：大腿前后摆 + 膝盖在前摆时弯曲抬脚 ——
        float sL = Mathf.Sin(pL);
        float sR = Mathf.Sin(pR);
        R(legL, sL * thigh, 0f, 0f);
        R(legR, sR * thigh, 0f, 0f);
        // 膝盖弯曲：腿向前摆时弯（抬脚过地），蹬地时伸直
        R(shinL, Mathf.Max(0f, sL) * kneeAmp, 0f, 0f);
        R(shinR, Mathf.Max(0f, sR) * kneeAmp, 0f, 0f);
        // 脚：抵消大腿摆动，尽量保持水平，再略带背屈
        R(footL, -sL * thigh * 0.5f + Mathf.Max(0f, sL) * 15f, 0f, 0f);
        R(footR, -sR * thigh * 0.5f + Mathf.Max(0f, sR) * 15f, 0f, 0f);

        // —— 髋部：上下起伏（每周期两次最低点）+ 左右侧摆（重心移到支撑腿）+ 微扭转 ——
        if (hips != null)
        {
            float bob = Mathf.Cos(phase * 2f) * footLift * m;       // 双脚都过中点时最高
            float sway = Mathf.Sin(phase) * hipSway * m;             // 左右移重心
            float yawH = Mathf.Sin(phase) * hipYaw * m;
            hips.localPosition = restPos[hips] + new Vector3(sway, bob, 0f);
            R(hips, 0f, yawH, 0f);
        }

        // —— 上身：前倾 + 与髋反向扭转（走路的自然对侧联动），待机时呼吸 ——
        R(spine, spineLean * m + idle * 1.0f, 0f, 0f);
        R(chest, 0f, -Mathf.Sin(phase) * spineTwist * m, 0f);
        if (neck != null) R(neck, -idle * 0.5f, 0f, 0f);
        if (head != null) R(head, -spineLean * 0.3f * m - idle * 0.6f, 0f, 0f);

        // —— 手臂：与对侧腿反向摆动，肘部微屈 ——
        R(armL, -sR * armSwing * m + idle * 1.2f, 0f, 6f);
        R(armR, -sL * armSwing * m + idle * 1.2f, 0f, -6f);
        R(foreL, -elbowBend * (0.4f + 0.6f * m), 0f, 0f);
        R(foreR, -elbowBend * (0.4f + 0.6f * m), 0f, 0f);
    }

    void LateUpdate()
    {
        // —— 根节点 yaw 旋转放 Animator 之后执行，保证覆盖动画可能写的 root rotation ——
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        // 仅程序化模式下，待机时还原绑定姿态；Animator 模式由混合树（含 Idle）接管，不能覆盖
        if (!useAnimator && !seated && moveBlend < IdleThreshold)
            RestoreRest();
    }

    void RestoreRest()
    {
        foreach (var kv in rest) kv.Key.localRotation = kv.Value;
        if (hips != null && restPos.ContainsKey(hips)) hips.localPosition = restPos[hips];
    }

    void ApplySeatPose()
    {
        if (seatBlend < 1f)
        {
            transform.position = Vector3.Lerp(transform.position, seatPos, Time.deltaTime * 6f);
            transform.rotation = Quaternion.Slerp(transform.rotation, seatRot, Time.deltaTime * 6f);
        }
        R(legL, -82f, 0f, 4f);
        R(legR, -82f, 0f, -4f);
        R(shinL, 76f, 0f, 0f);
        R(shinR, 76f, 0f, 0f);
        R(armL, 12f, 0f, 8f);
        R(armR, 12f, 0f, -8f);
        R(foreL, -32f, 0f, 0f);
        R(foreR, -32f, 0f, 0f);
        if (hips != null) hips.localPosition = restPos[hips];
    }

    void R(Transform t, float x, float y, float z)
    {
        if (t == null) return;
        Quaternion q;
        rest.TryGetValue(t, out q);
        t.localRotation = q * Quaternion.Euler(x, y, z);
    }

    public void SitAt(Vector3 pos, Quaternion rot)
    {
        seatPos = pos + Vector3.up * 0.02f;
        seatRot = rot;
        seated = true;
    }

    void StandUp()
    {
        seated = false;
        if (animator != null) animator.enabled = true;
        transform.position = seatPos + transform.forward * 0.55f + Vector3.up * 0.15f;
    }

    public bool IsSeated { get { return seated; } }

    // ===== 供开场过场（IntroDirector）使用的接口 =====

    public Transform CameraRig { get { return cameraRig; } }
    public bool IsCinematic { get { return cinematic; } }

    /// <summary>进入/退出过场：进入时把相机从角色身上摘下，退出时装回眼睛位置</summary>
    public void SetCinematicMode(bool on)
    {
        cinematic = on;
        if (on)
        {
            if (cameraRig != null) cameraRig.SetParent(null, true);
            // 过场要看得到角色本体，临时把身体层加回相机
            if (cam != null) cam.cullingMask |= (1 << SelfLayer);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            if (cameraRig != null)
            {
                cameraRig.SetParent(transform, false);
                cameraRig.localPosition = new Vector3(0f, eyeHeight, 0.12f);
                cameraRig.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            if (cam != null) cam.cullingMask &= ~(1 << SelfLayer);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    /// <summary>立刻坐到指定位置（不带动画过渡），供过场开场使用</summary>
    public void ForceSit(Vector3 pos, Quaternion rot)
    {
        seated = true;
        seatBlend = 1f;
        seatPos = pos;
        seatRot = rot;
        transform.position = pos;
        yaw = rot.eulerAngles.y;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (animator != null) animator.enabled = false;
        ApplySeatPose();
    }

    /// <summary>立刻起身（过场结尾调用）</summary>
    public void StandUpNow()
    {
        StandUp();
    }
}
