using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>一次性整理当前场景根层级，保持所有对象世界坐标不变。</summary>
[InitializeOnLoad]
public static class SceneOrganization
{
    const string Flag = "Library/scene_organization_v1.done";

    static SceneOrganization()
    {
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (File.Exists(Flag) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.WriteAllText(Flag, "1");
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != "Assets/场景/菠菜警官的家.unity") return;

        var systems = Group(scene, "00_系统");
        var player = Group(scene, "01_主角");
        var environment = Group(scene, "02_房屋环境");
        var furniture = Group(scene, "03_家具");
        var interactables = Group(scene, "04_交互物");
        var lighting = Group(scene, "05_灯光");
        var cameras = Group(scene, "06_相机");
        var cinematic = Group(scene, "90_过场");

        var names = new System.Collections.Generic.Dictionary<string, string>
        {
            { "HOME_ROOT", "房屋总根" }, { "BokChoyPlayer", "菠菜警官" },
            { "Player", "菠菜警官" }, { "SofaSeat", "沙发座位" },
            { "MoonLight", "月光" }, { "IntroCutscene", "开场过场" },
            { "VictimStage", "受害者住宅舞台" }, { "NewsStudio", "新闻演播室" },
            { "DoorSet", "公寓门口布景" }, { "Pose_TVClose", "机位_电视特写" },
            { "Pose_SofaBack", "机位_沙发背影" }, { "TV Screen", "电视屏幕" }
        };
        foreach (var go in Object.FindObjectsOfType<GameObject>())
            if (names.TryGetValue(go.name, out var chineseName)) go.name = chineseName;

        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == systems || go == player || go == environment || go == furniture ||
                go == interactables || go == lighting || go == cameras || go == cinematic) continue;

            Transform target = systems.transform;
            if (go.name == "房屋总根" || go.name == "PolicemanHome") target = environment.transform;
            else if (go.GetComponentInChildren<BokChoyPlayer>(true) != null) target = player.transform;
            else if (go.name == "开场过场") target = cinematic.transform;
            else if (go.GetComponentInChildren<SofaSeat>(true) != null ||
                     go.GetComponentInChildren<HingeDoor>(true) != null) target = interactables.transform;
            else if (go.GetComponentInChildren<Light>(true) != null) target = lighting.transform;
            else if (go.GetComponentInChildren<Camera>(true) != null) target = cameras.transform;
            else if (go.GetComponentInChildren<Renderer>(true) != null) target = furniture.transform;

            go.transform.SetParent(target, true); // true：不改变世界坐标、旋转与缩放表现
        }

        // 过场内部也按用途归类；构建器下次自动重建时会保持清晰层级。
        var intro = GameObject.Find("开场过场");
        if (intro != null)
        {
            var poses = Child(intro.transform, "相机机位");
            foreach (var t in intro.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent != intro.transform) continue;
                if (t.name.StartsWith("机位_")) t.SetParent(poses, true);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[SceneOrganization] 场景层级整理完成，所有对象保持世界坐标。");
    }

    static GameObject Group(Scene scene, string name)
    {
        var old = GameObject.Find(name);
        if (old != null) return old;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    static Transform Child(Transform parent, string name)
    {
        var old = parent.Find(name);
        if (old != null) return old;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }
}
