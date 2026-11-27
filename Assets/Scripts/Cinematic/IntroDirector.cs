using UnityEngine;

/// <summary>
/// 开场过场导演：
/// 1) 电视里播受害人卧室的凶案现场（慢推镜）
/// 2) 切到公寓门口（警戒线）
/// 3) 画面缩小成新闻联播排版（左主持 / 右现场 / 下标题）
/// 4) 主相机从电视屏幕拉远，露出客厅与菠菜警官的背影
/// 5) 他起身，相机回到第一人称，交出控制权
/// </summary>
public class IntroDirector : MonoBehaviour
{
    [Header("引用")]
    public BokChoyPlayer player;
    public Camera feedCamBedroom;   // 卧室现场（渲染到 RT_Feed）
    public Camera feedCamDoor;      // 公寓门口（渲染到 RT_Feed）
    public Camera newsCam;          // 新闻演播室（渲染到 RT_News）
    public Transform feedPanel;     // 新闻画面里的“现场画面”面板（做排版收缩动画）
    public Transform poseTvClose;   // 主相机贴着电视屏幕
    public Transform poseSofaBack; // 主相机在沙发后方

    [Header("沙发座位")]
    public Vector3 sitPosition;
    public float sitYaw;

    [Header("现场面板“满屏”姿态（开场时填满整个新闻画面）")]
    public Vector3 feedPanelFullPos = Vector3.zero;
    public Vector3 feedPanelFullSize = Vector3.one;

    [Header("时间轴（秒）")]
    public float tBedroom = 9f;     // 卧室现场时长
    public float tDoor = 5f;        // 门口时长
    public float tZoom = 1.8f;      // 收缩成新闻排版的时长
    public float tHold = 3.6f;      // 新闻排版停留
    public float tPullBack = 7f;    // 主相机拉远
    public float tToEye = 2.4f;     // 起身后相机回到眼睛

    Vector3 feedPanelWidePos;
    Vector3 feedPanelWideSize;

    float t;
    float T1, T2, T3, T4, T5, T6;
    bool cutDone, stood;
    Transform rig;

    void Start()
    {
        if (player == null) { enabled = false; return; }

        // 中文字体（运行时加载系统字体，避免字体资源无法序列化）
        var font = Font.CreateDynamicFontFromOSFont("Microsoft YaHei", 64);
        if (font != null)
        {
            foreach (var tm in GetComponentsInChildren<TextMesh>(true))
            {
                tm.font = font;
                var mr = tm.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = font.material;
            }
        }

        player.ForceSit(sitPosition, Quaternion.Euler(0f, sitYaw, 0f));
        player.SetCinematicMode(true);

        rig = player.CameraRig;
        if (rig != null && poseTvClose != null)
            rig.SetPositionAndRotation(poseTvClose.position, poseTvClose.rotation);

        if (feedCamBedroom != null) feedCamBedroom.enabled = true;
        if (feedCamDoor != null) feedCamDoor.enabled = false;
        if (newsCam != null) newsCam.enabled = true;

        if (feedPanel != null)
        {
            feedPanelWidePos = feedPanel.localPosition;
            feedPanelWideSize = feedPanel.localScale;
            // 开场先让现场画面填满整个新闻画面
            feedPanel.localPosition = feedPanelFullPos;
            feedPanel.localScale = feedPanelFullSize;
        }

        T1 = tBedroom;                 // 切门口
        T2 = T1 + tDoor;               // 开始收缩成新闻排版
        T3 = T2 + tZoom;               // 排版完成
        T4 = T3 + tHold;               // 开始拉远
        T5 = T4 + tPullBack;           // 起身
        T6 = T5 + 0.4f + tToEye;       // 交还控制

        t = 0f;
    }

    void Update()
    {
        if (player == null) return;

        // 按 Esc 跳过过场
        if (Input.GetKeyDown(KeyCode.Escape)) { Skip(); return; }

        t += Time.deltaTime;

        // 1 → 2：切镜头
        if (!cutDone && t >= T1)
        {
            cutDone = true;
            if (feedCamBedroom != null) feedCamBedroom.enabled = false;
            if (feedCamDoor != null) feedCamDoor.enabled = true;
        }

        // 2 → 3：现场画面收缩，露出新闻联播排版
        if (feedPanel != null && t >= T2)
        {
            float k = Smooth(Mathf.Clamp01((t - T2) / tZoom));
            feedPanel.localScale = Vector3.Lerp(feedPanelFullSize, feedPanelWideSize, k);
            feedPanel.localPosition = Vector3.Lerp(feedPanelFullPos, feedPanelWidePos, k);
        }

        // 4：主相机从电视屏幕拉远
        if (rig != null && poseTvClose != null && poseSofaBack != null && t >= T4)
        {
            float k = Smooth(Mathf.Clamp01((t - T4) / tPullBack));
            rig.SetPositionAndRotation(
                Vector3.Lerp(poseTvClose.position, poseSofaBack.position, k),
                Quaternion.Slerp(poseTvClose.rotation, poseSofaBack.rotation, k));
        }

        // 5：起身
        if (!stood && t >= T5)
        {
            stood = true;
            player.StandUpNow();
        }

        // 5 → 6：相机滑到眼睛
        if (stood && rig != null && poseSofaBack != null && t >= T5 + 0.4f)
        {
            float k = Smooth(Mathf.Clamp01((t - (T5 + 0.4f)) / tToEye));
            Vector3 eye = player.transform.position + Vector3.up * player.eyeHeight
                          + player.transform.forward * 0.12f;
            Quaternion eyeRot = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            rig.SetPositionAndRotation(
                Vector3.Lerp(poseSofaBack.position, eye, k),
                Quaternion.Slerp(poseSofaBack.rotation, eyeRot, k));
        }

        if (t >= T6)
        {
            player.SetCinematicMode(false);
            enabled = false;
        }
    }

    static float Smooth(float x) { return x * x * (3f - 2f * x); }

    /// <summary>跳过过场，直接进入游戏</summary>
    public void Skip()
    {
        if (!enabled || player == null) return;
        if (!stood) { stood = true; player.StandUpNow(); }
        player.SetCinematicMode(false);
        enabled = false;
    }
}
