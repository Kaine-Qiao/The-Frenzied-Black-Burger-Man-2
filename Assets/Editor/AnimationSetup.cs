using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 自动接线动画（Unity 2021 兼容版）：
/// 把 Assets/Animations 下的 fbx 设为 Generic + Split Clips，
/// 生成 Speed 混合树 AnimatorController，挂到主角 Animator。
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
            // —— 阶段 1：把 Assets/Animations 下所有 fbx 设为 Generic + Split Clips ——
            string[] animFbxFiles = Directory.GetFiles("Assets/Animations", "*.fbx", SearchOption.AllDirectories);
            foreach (var fbx in animFbxFiles)
            {
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (imp == null) continue;
                bool changed = false;
                if (imp.animationType != ModelImporterAnimationType.Generic)
                {
                    sb.AppendLine(fbx + " animationType: " + imp.animationType + " -> Generic");
                    imp.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }
                // Unity 2021：用整数 Cast 绕过枚举名差异
                // 0=None, 1=Legacy(Split Into Multiple Clips), 2=Import
                int genVal = (int)imp.generateAnimations;
                if (genVal != 1)
                {
                    sb.AppendLine(fbx + " generateAnimations: " + genVal + " -> 1 (Legacy/Split)");
                    imp.generateAnimations = (ModelImporterGenerateAnimations)1;
                    changed = true;
                }
                if (changed) { imp.SaveAndReimport(); }
            }
            AssetDatabase.Refresh();

            // —— 阶段 2：扫 AnimationClip ——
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

            if (!AssetDatabase.IsValidFolder("Assets/Animations"))
                AssetDatabase.CreateFolder("Assets", "Animations");

            // —— 阶段 3：找主角 + Avatar ——
            var playerGo = Object.FindObjectOfType<BokChoyPlayer>();
            if (playerGo == null)
            {
                sb.AppendLine("result=no-player-skip");
                File.WriteAllText(LogPath, sb.ToString());
                return;
            }
            Avatar playerAvatar = GetPlayerAvatar(playerGo.gameObject, sb);

            // —— 阶段 4：每次全新重建 AnimatorController（旧的资产引用会乱，直接删干净） ——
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
            if (playerAvatar != null)
            {
                anim.avatar = playerAvatar;
                sb.AppendLine("avatar=assigned");
            }
            else
            {
                sb.AppendLine("avatar=NULL (重定向可能失败)");
            }

            EditorUtility.SetDirty(playerGo.gameObject);
            var scene = playerGo.gameObject.scene;
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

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
            var subs = AssetDatabase.LoadAllAssetsAtPath(fbx);
            int clipCount = 0;
            foreach (var a in subs)
            {
                var c = a as AnimationClip;
                if (c == null) continue;
                clipCount++;
                if (c.name.StartsWith("__preview__")) continue;

                // Mixamo "Without Skin" 导出的 Clip 名字全是 "mixamo.com"，
                // 只能靠所在 fbx 的文件名（Idle.fbx / Walking.fbx / Running.fbx）来区分
                string clipName = c.name.ToLower();
                bool nameMatch = false;
                foreach (var k in keywords) if (clipName.Contains(k.ToLower())) { nameMatch = true; break; }

                bool fbxMatch = false;
                foreach (var k in keywords) if (fbxNameNoExt.Contains(k.ToLower())) { fbxMatch = true; break; }

                sb.AppendLine("  SUBCLIP " + Path.GetFileName(fbx) + "/" + c.name +
                              " clipMatch=" + nameMatch + " fbxMatch=" + fbxMatch +
                              " len=" + c.length);

                if (nameMatch || fbxMatch) return c;
            }
            sb.AppendLine("  " + Path.GetFileName(fbx) + " clips=" + clipCount);
        }
        return null;
    }

    static string ClipPath(AnimationClip c) { return c == null ? "NULL" : c.name + "(legacy=" + c.legacy + ")"; }

    static Avatar GetPlayerAvatar(GameObject playerGo, StringBuilder sb)
    {
        // 先看根节点 Animator 上已有的 Avatar
        var anim = playerGo.GetComponent<Animator>();
        if (anim != null && anim.avatar != null)
        {
            sb.AppendLine("avatar=from-animator:" + anim.avatar.name);
            return anim.avatar;
        }
        // 再看 ModelImporter 的 sourceAvatar（Unity 2021 稳定可用）
        string modelPath = AssetDatabase.GetAssetPath(playerGo);
        if (string.IsNullOrEmpty(modelPath))
        {
            var go = PrefabUtility.GetCorrespondingObjectFromSource(playerGo);
            if (go != null) modelPath = AssetDatabase.GetAssetPath(go);
        }
        if (!string.IsNullOrEmpty(modelPath))
        {
            var imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (imp != null && imp.sourceAvatar != null)
            {
                sb.AppendLine("avatar=from-source:" + imp.sourceAvatar.name);
                return imp.sourceAvatar;
            }
        }
        sb.AppendLine("avatar=NONE-FOUND");
        return null;
    }
}
