using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 自动接线动画（Unity 2021 兼容版）：
/// 1. 把 Assets/Animations 下的 fbx 强制导入为 Humanoid（关键：只有 Humanoid 片段
///    才能通过 Avatar 重定向到主角那套完全不同的骨架）
/// 2. 按 fbx 文件名匹配 Idle / Walk / Run 片段
/// 3. 生成 Speed 混合树 AnimatorController
/// 4. 挂到主角 Animator（Avatar = 主角自己的 Humanoid Avatar）并保存场景
/// </summary>
public static class AnimationSetup
{
    const string CtrlPath = "Assets/Animations/BokChoyAnimator.controller";
    const string LogPath = "Library/anims.log";

    [InitializeOnLoadMethod]
    static void Init()
    {
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Tools/连接角色动画")]
    public static void RunMenu() { Run(); }

    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var sb = new StringBuilder();
        try
        {
            // —— 阶段 1：把 Assets/Animations 下所有 fbx 强制设为 Humanoid ——
            string[] animFbxFiles = Directory.GetFiles("Assets/Animations", "*.fbx", SearchOption.AllDirectories);
            foreach (var fbx in animFbxFiles)
            {
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (imp == null) continue;

                bool changed = false;
                if (imp.animationType != ModelImporterAnimationType.Human)
                {
                    sb.AppendLine(fbx + " animationType: " + imp.animationType + " -> Human");
                    imp.animationType = ModelImporterAnimationType.Human;
                    changed = true;
                }
                if (!imp.importAnimation)
                {
                    imp.importAnimation = true;
                    changed = true;
                }
                if (changed) imp.SaveAndReimport();

                // 重导入后校验 Humanoid 骨架是否识别成功
                imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                sb.AppendLine("  " + Path.GetFileName(fbx) + " type=" + imp.animationType +
                              " sourceAvatar=" + (imp.sourceAvatar != null ? imp.sourceAvatar.name : "NULL") +
                              " humanoidOK=" + (imp.sourceAvatar != null && imp.sourceAvatar.isHuman));
            }
            AssetDatabase.Refresh();

            // —— 阶段 2：扫 AnimationClip（按 fbx 文件名匹配，Clip 名都是 mixamo.com） ——
            sb.AppendLine("--- searching clips ---");
            AnimationClip idle = FindClip(sb, "idle");
            AnimationClip walk = FindClip(sb, "walk");
            AnimationClip run = FindClip(sb, "run", "jog", "sprint");

            sb.AppendLine("FINAL idle=" + ClipPath(idle));
            sb.AppendLine("FINAL walk=" + ClipPath(walk));
            sb.AppendLine("FINAL run=" + ClipPath(run));

            if (walk == null)
            {
                sb.AppendLine("result=no-walk-clip-skip");
                File.WriteAllText(LogPath, sb.ToString());
                Debug.LogWarning("[AnimationSetup] walk clip not found\n" + sb);
                return;
            }

            // Humanoid 重定向的前提：片段必须是 HumanMotion
            if (!walk.isHumanMotion)
            {
                sb.AppendLine("RESULT=WARN clip-not-humanmotion (重定向不会生效)");
            }

            // —— 阶段 3：找主角 + Avatar ——
            var playerGo = Object.FindObjectOfType<BokChoyPlayer>();
            if (playerGo == null)
            {
                sb.AppendLine("result=no-player-skip");
                File.WriteAllText(LogPath, sb.ToString());
                return;
            }
            Avatar playerAvatar = GetPlayerAvatar(playerGo.gameObject, sb);

            // —— 阶段 4：全新重建 AnimatorController ——
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath) != null)
                AssetDatabase.DeleteAsset(CtrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);

            ctrl.parameters = new AnimatorControllerParameter[0];
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctrl.layers[0].stateMachine;

            var bt = new BlendTree();
            AssetDatabase.AddObjectToAsset(bt, ctrl);
            bt.name = "Locomotion";
            bt.blendType = BlendTreeType.Simple1D;
            bt.blendParameter = "Speed";
            bt.useAutomaticThresholds = false;
            bt.AddChild(idle != null ? idle : walk, 0f);
            bt.AddChild(walk, 1f);
            if (run != null) bt.AddChild(run, 1.4f);

            var state = sm.AddState("Locomotion");
            state.motion = bt;
            sm.defaultState = state;

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            // —— 阶段 5：挂到主角 Animator ——
            var anim = playerGo.GetComponent<Animator>();
            if (anim == null) anim = playerGo.gameObject.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;
            if (playerAvatar != null)
            {
                anim.avatar = playerAvatar;
                sb.AppendLine("avatar=assigned:" + playerAvatar.name + " human=" + playerAvatar.isHuman);
            }
            else
            {
                sb.AppendLine("avatar=NULL (重定向会失败)");
            }

            EditorUtility.SetDirty(playerGo.gameObject);
            var scene = playerGo.gameObject.scene;
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);   // 保存，防止 Play 前重载丢失
                sb.AppendLine("scene-saved=" + scene.path);
            }

            sb.AppendLine("result=assigned-to-player");
            File.WriteAllText(LogPath, sb.ToString());
            Debug.Log("[AnimationSetup] OK\n" + sb);
        }
        catch (System.Exception e)
        {
            File.WriteAllText(LogPath, "FAIL\n" + e);
            Debug.LogError("[AnimationSetup] " + e);
        }
    }

    static AnimationClip FindClip(StringBuilder sb, params string[] keywords)
    {
        string[] allFbx = Directory.GetFiles("Assets/Animations", "*.fbx", SearchOption.TopDirectoryOnly);
        foreach (var fbx in allFbx)
        {
            string fbxNameNoExt = Path.GetFileNameWithoutExtension(fbx).ToLower();
            bool fbxMatch = false;
            foreach (var k in keywords) if (fbxNameNoExt.Contains(k.ToLower())) { fbxMatch = true; break; }
            if (!fbxMatch) continue;

            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx))
            {
                var c = a as AnimationClip;
                if (c == null) continue;
                if (c.name.StartsWith("__preview__")) continue;

                sb.AppendLine("  CLIP " + Path.GetFileName(fbx) + "/" + c.name +
                              " len=" + c.length + " human=" + c.isHumanMotion + " legacy=" + c.legacy);
                // 取时长最长的那个（有些 fbx 里会有一个 None 的空片段）
                if (c.length > 0.01f) return c;
            }
        }
        return null;
    }

    static string ClipPath(AnimationClip c)
    {
        return c == null ? "NULL" : c.name + "(human=" + c.isHumanMotion + ",len=" + c.length + ")";
    }

    static Avatar GetPlayerAvatar(GameObject playerGo, StringBuilder sb)
    {
        // 1) 优先从主角模型本体拿 Humanoid Avatar（Humanoid 片段只能重定向到 Humanoid Avatar）
        string modelPath = "";
        var src = PrefabUtility.GetCorrespondingObjectFromSource(playerGo);
        if (src != null) modelPath = AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(modelPath)) modelPath = AssetDatabase.GetAssetPath(playerGo);

        if (!string.IsNullOrEmpty(modelPath) && modelPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
        {
            var imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (imp != null)
            {
                if (imp.animationType != ModelImporterAnimationType.Human)
                {
                    sb.AppendLine("player-model: " + imp.animationType + " -> Human");
                    imp.animationType = ModelImporterAnimationType.Human;
                    imp.SaveAndReimport();
                    imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
                }
                if (imp.sourceAvatar != null)
                {
                    sb.AppendLine("avatar=player-model:" + imp.sourceAvatar.name +
                                  " human=" + imp.sourceAvatar.isHuman);
                    return imp.sourceAvatar;
                }
                sb.AppendLine("player-model sourceAvatar=NULL path=" + modelPath);
            }
        }

        // 2) 退回 Animator 上已有的（但必须 isHuman）
        var anim = playerGo.GetComponent<Animator>();
        if (anim != null && anim.avatar != null && anim.avatar.isHuman)
        {
            sb.AppendLine("avatar=from-animator:" + anim.avatar.name);
            return anim.avatar;
        }

        sb.AppendLine("avatar=NONE-FOUND（重定向不会生效）");
        return null;
    }
}
