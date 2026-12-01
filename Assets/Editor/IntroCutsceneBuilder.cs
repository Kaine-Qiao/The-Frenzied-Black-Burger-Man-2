using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一键搭建开场过场：
/// · 受害人卧室凶案现场（电视里播）
/// · 公寓门口警戒线（电视里播）
/// · 新闻联播排版演播室 → RenderTexture → 电视屏幕
/// · 主相机机位：贴屏幕 → 拉远到沙发背影
/// </summary>
public static class IntroCutsceneBuilder
{
    const string ScenePath = "Assets/场景/菠菜警官的家.unity";
    const string VictimModel = "Assets/模型/房屋/受害者住宅.fbx";
    const string HostModel = "Assets/素材文件夹/菠萝主持人/PineappleHost.fbx";
    const string LogPath = "Library/intro_build.log";
    const string MatDir = "Assets/材质/开场";

    static StringBuilder sb = new StringBuilder();

    // 由 IntroAutoBuild 在源码更新后自动调用，不再保留重复的手动 Tools 菜单。
    public static void Build()
    {
        sb = new StringBuilder();
        try
        {
            EnsureFolder("Assets/材质");
            EnsureFolder(MatDir);
            EnsureFolder("Assets/渲染纹理");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = GameObject.Find("开场过场");
            if (old != null) Object.DestroyImmediate(old);

            var rootGo = new GameObject("开场过场");
            var cinematicRoot = GameObject.Find("90_过场");
            if (cinematicRoot == null) cinematicRoot = new GameObject("90_过场");
            rootGo.transform.SetParent(cinematicRoot.transform, false);
            var root = rootGo.transform;

            // ================= 电视 =================
            Renderer tv = FindBiggestByName("TV");
            if (tv != null) sb.AppendLine("tv=" + tv.name + " bounds=" + tv.bounds.size + " center=" + tv.bounds.center);
            else sb.AppendLine("tv=NULL 使用占位电视");

            Vector3 tvCenter0 = tv != null ? tv.bounds.center : new Vector3(-2f, 0.29f, 5.18f);

            // ================= 沙发（自动识别，按尺寸 + 靠近电视） =================
            var seat = Object.FindObjectOfType<SofaSeat>();
            Vector3 markerPos = seat != null ? seat.transform.position : new Vector3(2.2f, 0.04f, 1.1f);

            Renderer sofa = null; float sofaScore = float.MaxValue;
            var cand = new StringBuilder();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                var b = r.bounds;
                if (b.size.y < 0.25f || b.size.y > 1.5f) continue;
                float w = Mathf.Max(b.size.x, b.size.z);
                float d = Mathf.Min(b.size.x, b.size.z);
                if (w < 1.1f || w > 3.4f || d < 0.45f || d > 1.8f) continue;
                float distTv = Vector3.Distance(new Vector3(b.center.x, 0f, b.center.z),
                                                new Vector3(tvCenter0.x, 0f, tvCenter0.z));
                if (distTv < 0.8f || distTv > 7f) continue;
                string n = r.name.ToLowerInvariant();
                bool nameHit = n.Contains("sofa") || n.Contains("couch");
                bool seatHit = n.Contains("seat") || n.Contains("bench");
                float score = (nameHit ? 0f : (seatHit ? 2f : 4f)) + distTv * 0.15f;
                cand.AppendLine("  sofa-cand " + r.name + " size=" + b.size +
                                " distTv=" + distTv.ToString("F2") + " score=" + score.ToString("F2"));
                if (score < sofaScore) { sofaScore = score; sofa = r; }
            }
            sb.AppendLine("--- sofa candidates ---\n" + cand);

            Vector3 sitPos; float sitYaw;
            if (sofa != null)
            {
                var b = sofa.bounds;
                Vector3 baseP = new Vector3(b.center.x, b.min.y + 0.45f, b.center.z);
                Vector3 toTv = tvCenter0 - baseP; toTv.y = 0f;
                if (toTv.sqrMagnitude < 0.01f) toTv = Vector3.forward;
                toTv.Normalize();
                sitPos = baseP + toTv * 0.10f;
                sitYaw = Mathf.Atan2(toTv.x, toTv.z) * Mathf.Rad2Deg;
                sb.AppendLine("sofa=" + sofa.name + " sitPos=" + sitPos + " yaw=" + sitYaw.ToString("F1"));
            }
            else
            {
                sitPos = seat != null ? seat.transform.position + seat.sitOffset : new Vector3(2.2f, 0.58f, 1.1f);
                sitYaw = seat != null ? seat.faceYaw : 0f;
                sb.AppendLine("sofa=NOT-FOUND 沿用旧座位 sitPos=" + sitPos);
            }

            // 同步 SofaSeat 交互点，保证游戏里按 E 也坐同一个位置
            if (seat != null)
            {
                seat.transform.position = new Vector3(sitPos.x, seat.transform.position.y, sitPos.z);
                seat.sitOffset = new Vector3(0f, sitPos.y - seat.transform.position.y, 0f);
                seat.faceYaw = sitYaw;
                EditorUtility.SetDirty(seat);
                sb.AppendLine("SofaSeat-synced offset=" + seat.sitOffset);
            }

            Vector3 tvCenter = tvCenter0;
            Bounds tvB = tv != null ? tv.bounds : new Bounds(tvCenter, new Vector3(1.1f, 0.65f, 0.08f));

            Vector3 dir = tvCenter - sitPos; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 perp = Vector3.Cross(Vector3.up, dir);
            float faceHalfW = Mathf.Abs(tvB.extents.x * perp.x) + Mathf.Abs(tvB.extents.z * perp.z);
            float alongHalfD = Mathf.Abs(tvB.extents.x * dir.x) + Mathf.Abs(tvB.extents.z * dir.z);
            float screenW = Mathf.Max(0.6f, faceHalfW * 1.8f);
            float screenH = Mathf.Max(0.34f, tvB.extents.y * 1.8f);
            // 沙发在房间内，电视可见屏幕必须位于柜体朝房间的一面，不能放到靠墙一侧。
            Vector3 screenCenter = tvCenter - dir * (alongHalfD + 0.012f);
            sb.AppendLine("screenW=" + screenW + " screenH=" + screenH + " screenCenter=" + screenCenter);

            // 电视屏幕（显示新闻 RenderTexture）
            var rtNews = RTAsset("Assets/渲染纹理/新闻画面.renderTexture", 1920, 1080);
            var rtFeed = RTAsset("Assets/渲染纹理/现场画面.renderTexture", 1280, 720);

            var matScreen = MatAsset("M_Screen", Color.white, "Unlit/Texture");
            matScreen.mainTexture = rtNews;

            var screenGo = Box(root, "TV_Screen", screenCenter, Quaternion.LookRotation(dir),
                               new Vector3(screenW, screenH, 0.012f), matScreen);
            sb.AppendLine("screen-created");

            // ================= 受害人现场舞台 =================
            var stage = new GameObject("受害者住宅舞台").transform;
            stage.SetParent(root, false);
            stage.position = new Vector3(400f, -400f, 0f);

            var victimModel = AssetDatabase.LoadAssetAtPath<GameObject>(VictimModel);
            if (victimModel == null)
            {
                AssetDatabase.ImportAsset(VictimModel, ImportAssetOptions.ForceSynchronousImport);
                victimModel = AssetDatabase.LoadAssetAtPath<GameObject>(VictimModel);
            }
            GameObject victim = null;
            if (victimModel != null)
            {
                victim = (GameObject)PrefabUtility.InstantiatePrefab(victimModel, stage);
                victim.transform.localPosition = Vector3.zero;
                foreach (var c in victim.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (var l in victim.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(l);
                sb.AppendLine("victim-home-instantiated");
            }
            else sb.AppendLine("victim-home-MISSING");

            // 找床：先按名称，再按床垫的水平尺寸和离地高度识别；绝不因识别失败删除用户住宅。
            Renderer bedR = null; float bestVol = 0f;
            if (victim != null)
            {
                foreach (var r in victim.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("bed") || n.Contains("mattress") || n.Contains("床"))
                    {
                        var b = r.bounds;
                        float v = b.size.x * b.size.y * b.size.z;
                        if (v > bestVol) { bestVol = v; bedR = r; }
                    }
                }
                if (bedR == null)
                {
                    float bestScore = float.MaxValue;
                    foreach (var r in victim.GetComponentsInChildren<Renderer>(true))
                    {
                        var b = r.bounds;
                        float w = Mathf.Max(b.size.x, b.size.z);
                        float d = Mathf.Min(b.size.x, b.size.z);
                        float floorOffset = b.min.y - stage.position.y;
                        if (w < 1.5f || w > 3.2f || d < 0.8f || d > 2.4f) continue;
                        if (b.size.y < 0.08f || b.size.y > 0.9f) continue;
                        if (floorOffset < 0.15f || floorOffset > 1.1f) continue;
                        float score = Mathf.Abs(w - 2.0f) + Mathf.Abs(d - 1.6f) + b.size.y;
                        if (score < bestScore) { bestScore = score; bedR = r; }
                    }
                }
            }

            Vector3 bedCenter; float bedTop; Bounds bedB;
            if (bedR != null)
            {
                bedB = bedR.bounds; bedCenter = bedB.center; bedTop = bedB.max.y;
                sb.AppendLine("bed=" + bedR.name + " size=" + bedB.size + " top=" + bedTop);
            }
            else
            {
                sb.AppendLine("bed=NOT-FOUND 保留用户住宅并补充兜底床");
                BuildFallbackBedroom(stage, out bedCenter, out bedTop, out bedB);
            }

            BuildCrimeScene(root, stage.position.y, bedCenter, bedTop,
                            bedB.size.x > bedB.size.z);

            // ================= 公寓门口 =================
            var doorRoot = new GameObject("公寓门口布景").transform;
            doorRoot.SetParent(root, false);
            doorRoot.position = stage.position + new Vector3(26f, 0f, 0f);
            Build公寓门口布景(doorRoot);

            // ================= 新闻演播室 =================
            var studio = new GameObject("新闻演播室").transform;
            studio.SetParent(root, false);
            studio.position = new Vector3(700f, -700f, 0f);
            var feedPanel = Build新闻演播室(studio, rtFeed);

            // ================= 相机 =================
            float fov = 42f;
            var camBed = NewCam("FeedCam_Bedroom", bedCenter + new Vector3(0.85f, 1.62f, -2.5f),
                                bedCenter + new Vector3(0f, 0.42f, 0f), fov, rtFeed);
            var camDoor = NewCam("FeedCam_Door", doorRoot.position + new Vector3(0f, 1.55f, -3.6f),
                                 doorRoot.position + new Vector3(0f, 1.28f, 0f), 40f, rtFeed);
            camDoor.enabled = false;
            var camNews = NewCam("Cam_News", studio.position + new Vector3(0f, 0.1f, -9.2f),
                                 studio.position + new Vector3(0f, 0.1f, 0f), 45f, rtNews);

            // ================= 主相机机位 =================
            float mainFov = 70f;
            float tvDist = (screenH * 0.5f) / Mathf.Tan(mainFov * 0.5f * Mathf.Deg2Rad) * 0.9f;
            var poseClose = new GameObject("机位_电视特写").transform;
            poseClose.SetParent(root, false);
            // 相机同样位于房间一侧，朝电视方向看；旧版 +dir 会把相机推到墙外。
            poseClose.position = screenCenter - dir * tvDist;
            poseClose.rotation = Quaternion.LookRotation(dir);

            var poseBack = new GameObject("机位_沙发背影").transform;
            poseBack.SetParent(root, false);
            Vector3 backPos = sitPos + Vector3.up * 1.28f - dir * 2.35f;
            Vector3 backTarget = sitPos + Vector3.up * 0.58f + dir * 1.45f;
            poseBack.position = backPos;
            poseBack.rotation = Quaternion.LookRotation(backTarget - backPos);
            sb.AppendLine("tvDist=" + tvDist + " poseClose=" + poseClose.position + " poseBack=" + backPos);

            // ================= 导演 =================
            var director = rootGo.AddComponent<IntroDirector>();
            director.player = Object.FindObjectOfType<BokChoyPlayer>();
            director.feedCamBedroom = camBed;
            director.feedCamDoor = camDoor;
            director.newsCam = camNews;
            director.feedPanel = feedPanel;
            director.poseTvClose = poseClose;
            director.poseSofaBack = poseBack;
            director.sitPosition = sitPos;
            director.sitYaw = sitYaw;
            director.feedPanelFullPos = new Vector3(0f, 0.10f, 1.0f);
            director.feedPanelFullSize = new Vector3(2.1f, 2.1f, 1f);
            sb.AppendLine("director.player=" + (director.player != null ? "OK" : "NULL"));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            sb.AppendLine("result=OK");
            File.WriteAllText(LogPath, sb.ToString());
            Debug.Log("[开场过场] 完成\n" + sb);
        }
        catch (System.Exception e)
        {
            sb.AppendLine("FAIL " + e);
            File.WriteAllText(LogPath, sb.ToString());
            Debug.LogError("[开场过场] " + e);
        }
    }

    // ==================== 兜底卧室（模型里找不到床时） ====================
    static void BuildFallbackBedroom(Transform stage, out Vector3 bedCenter, out float bedTop, out Bounds bedB)
    {
        var matFloor = MatAsset("M_Floor", new Color(0.16f, 0.14f, 0.12f), "Unlit/Color");
        var matWall = MatAsset("M_RoomWall", new Color(0.26f, 0.24f, 0.22f), "Unlit/Color");
        var matSheet = MatAsset("M_Sheet", new Color(0.62f, 0.60f, 0.58f), "Unlit/Color");
        var matFrame = MatAsset("M_BedFrame", new Color(0.20f, 0.13f, 0.09f), "Unlit/Color");
        var matPillow = MatAsset("M_Pillow", new Color(0.85f, 0.84f, 0.80f), "Unlit/Color");

        var g = new GameObject("FallbackBedroom").transform;
        g.SetParent(stage, false);
        g.localPosition = Vector3.zero;

        Box(g, "Floor", new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(7f, 0.1f, 7f), matFloor);
        Box(g, "WallBack", new Vector3(0f, 1.3f, 3.4f), Quaternion.identity, new Vector3(7f, 2.6f, 0.1f), matWall);
        Box(g, "WallLeft", new Vector3(-3.4f, 1.3f, 0f), Quaternion.identity, new Vector3(0.1f, 2.6f, 7f), matWall);
        Box(g, "WallRight", new Vector3(3.4f, 1.3f, 0f), Quaternion.identity, new Vector3(0.1f, 2.6f, 7f), matWall);

        Box(g, "BedFrame", new Vector3(0f, 0.18f, 0f), Quaternion.identity, new Vector3(1.72f, 0.36f, 2.16f), matFrame);
        Box(g, "Mattress", new Vector3(0f, 0.44f, 0f), Quaternion.identity, new Vector3(1.64f, 0.22f, 2.08f), matSheet);
        Box(g, "Pillow", new Vector3(0f, 0.60f, 0.72f), Quaternion.identity, new Vector3(0.66f, 0.14f, 0.34f), matPillow);
        Box(g, "Blanket", new Vector3(0f, 0.57f, -0.30f), Quaternion.identity, new Vector3(1.58f, 0.08f, 1.24f), matSheet);

        bedCenter = stage.position + new Vector3(0f, 0.5f, 0f);
        bedTop = stage.position.y + 0.62f;
        bedB = new Bounds(bedCenter, new Vector3(1.72f, 0.62f, 2.16f));
    }

    // ==================== 犯罪现场 ====================
    static void BuildCrimeScene(Transform root, float floorY, Vector3 bedCenter, float bedTop, bool bedLongInX)
    {
        var g = new GameObject("CrimeScene").transform;
        g.SetParent(root, false);
        g.position = Vector3.zero;

        // 粉笔人形轮廓（躺在床面上）
        var chalk = new GameObject("ChalkOutline").transform;
        chalk.SetParent(g, false);
        chalk.position = new Vector3(bedCenter.x, bedTop + 0.02f, bedCenter.z);
        chalk.rotation = Quaternion.Euler(-90f, bedLongInX ? 90f : 0f, 0f);

        var matChalk = MatAsset("M_Chalk", new Color(0.95f, 0.95f, 0.95f, 1f), "Unlit/Color");
        // 头
        var head = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i <= 14; i++)
        {
            float a = i / 14f * Mathf.PI * 2f;
            head.Add(new Vector3(Mathf.Cos(a) * 0.12f, 0.70f + Mathf.Sin(a) * 0.12f, 0f));
        }
        ChalkLine(chalk, "head", head, matChalk);
        ChalkLine(chalk, "torsoL", new System.Collections.Generic.List<Vector3> { new Vector3(-0.21f, 0.58f, 0f), new Vector3(-0.14f, 0.06f, 0f) }, matChalk);
        ChalkLine(chalk, "torsoR", new System.Collections.Generic.List<Vector3> { new Vector3(0.21f, 0.58f, 0f), new Vector3(0.14f, 0.06f, 0f) }, matChalk);
        ChalkLine(chalk, "armL", new System.Collections.Generic.List<Vector3> { new Vector3(-0.21f, 0.58f, 0f), new Vector3(-0.42f, 0.30f, 0f) }, matChalk);
        ChalkLine(chalk, "armR", new System.Collections.Generic.List<Vector3> { new Vector3(0.21f, 0.58f, 0f), new Vector3(0.42f, 0.30f, 0f) }, matChalk);
        ChalkLine(chalk, "legL", new System.Collections.Generic.List<Vector3> { new Vector3(-0.11f, 0.06f, 0f), new Vector3(-0.19f, -0.55f, 0f) }, matChalk);
        ChalkLine(chalk, "legR", new System.Collections.Generic.List<Vector3> { new Vector3(0.11f, 0.06f, 0f), new Vector3(0.19f, -0.55f, 0f) }, matChalk);

        // 物证立牌
        var matCard = MatAsset("M_Evidence", new Color(1f, 0.85f, 0.1f), "Unlit/Color");
        Vector3[] spots = {
            new Vector3(0.95f, 0f, 0.55f),
            new Vector3(-0.82f, 0f, 0.20f),
            new Vector3(0.45f, 0f, -0.82f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            Vector3 p = new Vector3(bedCenter.x + spots[i].x, floorY + 0.09f, bedCenter.z + spots[i].z);
            var cardRoot = new GameObject("Evidence_" + (i + 1)).transform;
            cardRoot.SetParent(g, false);
            cardRoot.position = p;
            cardRoot.rotation = Quaternion.Euler(-52f, 25f * i, 0f);

            Box(cardRoot, "Card", Vector3.zero, Quaternion.identity,
                new Vector3(0.24f, 0.17f, 0.012f), matCard);
            Text3D(cardRoot, "Num", (i + 1).ToString(), 0.075f, Color.black,
                   new Vector3(0f, 0.0f, 0.012f), Quaternion.identity, TextAnchor.MiddleCenter);
        }

        // 两名警察
        var matUniform = MatAsset("M_Uniform", new Color(0.09f, 0.13f, 0.26f), "Unlit/Color");
        var matSkin = MatAsset("M_Skin", new Color(0.85f, 0.68f, 0.55f), "Unlit/Color");
        Police(g, "Officer_A", new Vector3(bedCenter.x + 1.45f, floorY, bedCenter.z + 0.75f), 30f, matUniform, matSkin);
        Police(g, "Officer_B", new Vector3(bedCenter.x - 1.30f, floorY, bedCenter.z - 0.60f), -140f, matUniform, matSkin);

        // 现场灯
        VarLight(g, "CSI_Spot", new Vector3(bedCenter.x, floorY + 2.55f, bedCenter.z), Quaternion.Euler(90f, 0f, 0f),
                 new Color(1f, 0.96f, 0.88f), 3.2f, 9f, LightType.Spot, 75f);
        VarLight(g, "CSI_Fill", new Vector3(bedCenter.x - 2.2f, floorY + 1.9f, bedCenter.z - 1.6f), Quaternion.Euler(55f, 35f, 0f),
                 new Color(0.75f, 0.82f, 1f), 1.4f, 8f, LightType.Point, 60f);
    }

    static void Police(Transform parent, string name, Vector3 feetPos, float yaw, Material uni, Material skin)
    {
        var g = new GameObject(name).transform;
        g.SetParent(parent, false);
        g.position = feetPos;
        g.rotation = Quaternion.Euler(0f, yaw, 0f);

        var body = Prim(parent, name + "_Body", PrimitiveType.Capsule, g.position + Vector3.up * 0.92f,
                        g.rotation, new Vector3(0.36f, 0.92f, 0.36f), uni);
        body.transform.SetParent(g, true);
        body.transform.localPosition = new Vector3(0f, 0.92f, 0f);
        body.transform.localRotation = Quaternion.identity;

        var head = Prim(g, "Head", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity,
                        new Vector3(0.25f, 0.28f, 0.25f), skin);
        head.transform.localPosition = new Vector3(0f, 1.80f, 0f);

        var cap = Prim(g, "Cap", PrimitiveType.Cylinder, Vector3.zero, Quaternion.identity,
                       new Vector3(0.27f, 0.02f, 0.27f), uni);
        cap.transform.localPosition = new Vector3(0f, 1.94f, 0f);
    }

    // ==================== 公寓门口 ====================
    static void Build公寓门口布景(Transform root)
    {
        var matWall = MatAsset("M_Wall", new Color(0.35f, 0.33f, 0.30f), "Unlit/Color");
        var matDoor = MatAsset("M_Door", new Color(0.22f, 0.14f, 0.10f), "Unlit/Color");
        var matTape = MatAsset("M_Tape", new Color(1f, 0.82f, 0.05f), "Unlit/Color");

        Box(root, "Wall", new Vector3(0f, 1.4f, 0f), Quaternion.identity, new Vector3(4.4f, 2.8f, 0.28f), matWall);
        Box(root, "Door", new Vector3(0f, 1.03f, 0.17f), Quaternion.identity, new Vector3(1.02f, 2.06f, 0.07f), matDoor);
        Box(root, "FrameL", new Vector3(-0.57f, 1.08f, 0.19f), Quaternion.identity, new Vector3(0.10f, 2.16f, 0.10f), matDoor);
        Box(root, "FrameR", new Vector3(0.57f, 1.08f, 0.19f), Quaternion.identity, new Vector3(0.10f, 2.16f, 0.10f), matDoor);
        Box(root, "FrameT", new Vector3(0f, 2.19f, 0.19f), Quaternion.identity, new Vector3(1.24f, 0.10f, 0.10f), matDoor);
        Box(root, "Handle", new Vector3(0.36f, 1.02f, 0.23f), Quaternion.identity, new Vector3(0.06f, 0.06f, 0.14f), matTape);

        // 警戒线（两条交叉）
        Box(root, "Tape_1", new Vector3(0f, 1.28f, 0.26f), Quaternion.Euler(0f, 0f, 8f), new Vector3(2.35f, 0.11f, 0.01f), matTape);
        Box(root, "Tape_2", new Vector3(0f, 0.98f, 0.27f), Quaternion.Euler(0f, 0f, -6f), new Vector3(2.35f, 0.11f, 0.01f), matTape);

        Text3D(root, "DoorNum", "304", 0.14f, new Color(0.9f, 0.9f, 0.85f),
               new Vector3(0f, 2.42f, 0.16f), Quaternion.identity, TextAnchor.MiddleCenter);

        VarLight(root, "CorridorLight", new Vector3(0f, 2.7f, -1.2f), Quaternion.Euler(70f, 0f, 0f),
                 new Color(1f, 0.9f, 0.72f), 2.4f, 7f, LightType.Spot, 80f);
        VarLight(root, "Fill", new Vector3(-1.6f, 1.8f, -2.2f), Quaternion.Euler(60f, -20f, 0f),
                 new Color(0.6f, 0.7f, 1f), 0.9f, 6f, LightType.Point, 60f);
    }

    // ==================== 新闻演播室 ====================
    static Transform Build新闻演播室(Transform root, RenderTexture rtFeed)
    {
        var matBack = MatAsset("M_NewsBack", new Color(0.05f, 0.09f, 0.19f), "Unlit/Color");
        var matDesk = MatAsset("M_NewsDesk", new Color(0.22f, 0.12f, 0.08f), "Unlit/Color");
        var matSuit = MatAsset("M_NewsSuit", new Color(0.11f, 0.12f, 0.16f), "Unlit/Color");
        var matShirt = MatAsset("M_NewsShirt", new Color(0.92f, 0.92f, 0.94f), "Unlit/Color");
        var matSkin = MatAsset("M_NewsSkin", new Color(0.88f, 0.72f, 0.60f), "Unlit/Color");
        var matHair = MatAsset("M_NewsHair", new Color(0.07f, 0.06f, 0.06f), "Unlit/Color");
        var matRed = MatAsset("M_NewsRed", new Color(0.62f, 0.08f, 0.10f), "Unlit/Color");
        var matFeed = MatAsset("M_Feed", Color.white, "Unlit/Texture");
        matFeed.mainTexture = rtFeed;

        Box(root, "Backdrop", new Vector3(0f, 0f, 6f), Quaternion.identity, new Vector3(25f, 14f, 0.1f), matBack);

        // 现场画面面板（开场时会放大到满屏）
        var feed = Box(root, "FeedPanel", new Vector3(2.5f, 0.5f, 2f), Quaternion.identity,
                       new Vector3(8.6f, 4.84f, 0.06f), matFeed);
        Box(root, "FeedBorder", new Vector3(2.5f, 0.5f, 2.04f), Quaternion.identity,
            new Vector3(8.9f, 5.1f, 0.03f), matBack);

        // 菠萝主持人（左）：使用与菠菜警官同画风的正式模型
        var hostAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HostModel);
        if (hostAsset == null)
        {
            AssetDatabase.ImportAsset(HostModel, ImportAssetOptions.ForceSynchronousImport);
            hostAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HostModel);
        }
        if (hostAsset != null)
        {
            var host = (GameObject)PrefabUtility.InstantiatePrefab(hostAsset, root);
            host.name = "菠萝主持人";
            host.transform.localPosition = new Vector3(-3.75f, -3.15f, 2.15f);
            host.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            host.transform.localScale = Vector3.one * 1.45f;
            // Blender 静态导出后，Body 保留旧骨骼空间，Head 使用 Z-up 网格。
            // 显式归一化两个子物体，避免父级旋转后身体躺倒、头身分离。
            var hostBody = host.transform.Find("Body");
            var hostHead = host.transform.Find("Head");
            if (hostBody != null)
            {
                hostBody.localPosition = Vector3.zero;
                hostBody.localRotation = Quaternion.Euler(270f, 0f, 0f);
            }
            if (hostHead != null) hostHead.localRotation = Quaternion.Euler(270f, 0f, 0f);
            foreach (var c in host.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }
        else
        {
            Debug.LogWarning("[开场过场] 找不到菠萝主持人模型：" + HostModel);
        }

        // 主播台
        Box(root, "Desk", new Vector3(-3.3f, -1.62f, 2.15f), Quaternion.identity, new Vector3(7.4f, 1.05f, 1.9f), matDesk);
        Box(root, "DeskTop", new Vector3(-3.3f, -1.06f, 2.15f), Quaternion.identity, new Vector3(7.6f, 0.10f, 2.0f), matBack);

        // 底部标题条
        Box(root, "HeadlineBar", new Vector3(0f, -3.62f, 5.6f), Quaternion.identity, new Vector3(15.4f, 1.02f, 0.1f), matRed);
        Text3D(root, "Headline", "室内凶杀案｜嫌疑人仍在逃", 0.095f, Color.white,
               new Vector3(0f, -3.60f, 5.52f), Quaternion.identity, TextAnchor.MiddleCenter);
        Text3D(root, "NewsSubtitle", "各位观众晚上好，欢迎收看黑堡客新闻。", 0.082f, Color.white,
               new Vector3(0f, -4.48f, 5.50f), Quaternion.identity, TextAnchor.MiddleCenter);

        // 台标 / LIVE
        Text3D(root, "Station", "黑堡客新闻", 0.11f, new Color(0.85f, 0.88f, 0.95f),
               new Vector3(-7.3f, 3.75f, 5.55f), Quaternion.identity, TextAnchor.MiddleLeft);
        Box(root, "LiveBadge", new Vector3(6.05f, 2.62f, 1.9f), Quaternion.identity, new Vector3(1.15f, 0.44f, 0.04f), matRed);
        Text3D(root, "LiveText", "LIVE", 0.085f, Color.white,
               new Vector3(6.05f, 2.62f, 1.87f), Quaternion.identity, TextAnchor.MiddleCenter);

        VarLight(root, "KeyLight", new Vector3(-2f, 4.2f, -4f), Quaternion.Euler(35f, -10f, 0f),
                 new Color(1f, 0.96f, 0.92f), 2.6f, 18f, LightType.Point, 60f);
        VarLight(root, "FillLight", new Vector3(5f, 2.5f, -3f), Quaternion.Euler(20f, 20f, 0f),
                 new Color(0.65f, 0.75f, 1f), 1.6f, 16f, LightType.Point, 60f);

        return feed.transform;
    }

    // ==================== 通用工具 ====================
    static Camera NewCam(string name, Vector3 pos, Vector3 lookAt, float fov, RenderTexture rt)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(lookAt - pos);
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
        cam.targetTexture = rt;
        cam.enabled = true;
        return cam;
    }

    static void ChalkLine(Transform parent, string name, System.Collections.Generic.List<Vector3> pts, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.positionCount = pts.Count;
        lr.SetPositions(pts.ToArray());
        lr.startWidth = 0.022f;
        lr.endWidth = 0.022f;
        lr.startColor = Color.white;
        lr.endColor = Color.white;
        lr.sharedMaterial = mat;
        lr.alignment = LineAlignment.TransformZ;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
    }

    static GameObject Box(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = size;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 worldPos, Quaternion worldRot, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = worldPos;
        go.transform.localRotation = worldRot;
        go.transform.localScale = size;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static TextMesh Text3D(Transform parent, string name, string text, float charSize, Color color,
                           Vector3 localPos, Quaternion localRot, TextAnchor anchor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = charSize;
        tm.anchor = anchor;
        tm.alignment = TextAlignment.Left;
        tm.color = color;

        // 编辑器里先给个内置字体，运行时 IntroDirector 会换成系统中文字体
        var builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (builtin != null)
        {
            tm.font = builtin;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = builtin.material;
        }
        return tm;
    }

    static void VarLight(Transform parent, string name, Vector3 localPos, Quaternion localRot,
                         Color color, float intensity, float range, LightType type, float spotAngle)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.spotAngle = spotAngle;
        l.shadows = LightShadows.None;
    }

    static Renderer FindBiggestByName(string key)
    {
        Renderer best = null; float bestVol = 0f;
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            if (r.name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            var b = r.bounds;
            float v = b.size.x * b.size.y * b.size.z;
            if (v > bestVol) { bestVol = v; best = r; }
        }
        return best;
    }

    static Material MatAsset(string name, Color c, string shader)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var sh = Shader.Find(shader);
            if (sh == null) sh = Shader.Find("Unlit/Color");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_Color")) m.color = c;
        EditorUtility.SetDirty(m);
        return m;
    }

    static RenderTexture RTAsset(string path, int w, int h)
    {
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt == null)
        {
            rt = new RenderTexture(w, h, 24);
            rt.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(rt, path);
        }
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.useMipMap = false;
        EditorUtility.SetDirty(rt);
        return rt;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int idx = path.LastIndexOf('/');
        string parent = path.Substring(0, idx);
        string leaf = path.Substring(idx + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
