using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 一次性把主角接入“菠菜警官的家”场景，编译完成后自动执行
/// </summary>
public static class GameSetup
{
    const string ScenePath = "Assets/Scenes/PolicemanHome.unity";
    const string ModelPath = "Assets/Models/Characters/BokChoyOfficer_Game.fbx";
    const string DoneFlag = "Library/gamesetup.done";
    const string LogPath = "Library/gamesetup.log";

    [InitializeOnLoadMethod]
    static void Init()
    {
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (File.Exists(DoneFlag)) return;
        File.WriteAllText(DoneFlag, "1");

        var sb = new StringBuilder();
        try
        {
            if (!File.Exists(ScenePath))
            {
                HomeSceneBuilder.Build();
                sb.AppendLine("scene-built");
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var old = GameObject.Find("Player");
            if (old != null) Object.DestroyImmediate(old);

            Object.DestroyImmediate(GameObject.Find("BokChoyPlayer"));

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) throw new System.Exception("找不到模型 " + ModelPath);

            var spawn = FindDeep("SPAWN_Player");
            Vector3 pos = spawn != null ? spawn.position : new Vector3(2.7f, 0.1f, 8.4f);
            pos.y = 0.05f;

            var go = (GameObject)Object.Instantiate(model, pos, Quaternion.Euler(0f, 180f, 0f));
            go.name = "BokChoyPlayer";
            go.tag = "Player";

            var cc = go.GetComponent<CharacterController>();
            if (cc == null) cc = go.AddComponent<CharacterController>();
            cc.height = 1.78f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.89f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;

            foreach (var oldCam in Object.FindObjectsOfType<Camera>())
                Object.DestroyImmediate(oldCam.gameObject);

            var player = go.AddComponent<BokChoyPlayer>();

            var seat = new GameObject("SofaSeat");
            seat.transform.position = new Vector3(2.2f, 0.04f, 1.1f);
            seat.transform.rotation = Quaternion.identity;
            var sofa = seat.AddComponent<SofaSeat>();
            sofa.player = player;
            sofa.sitOffset = new Vector3(0f, 0.54f, 0f);
            sofa.faceYaw = 0f;

            sb.AppendLine("player-spawned " + pos);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                sb.AppendLine("bone|" + Path(t));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            File.WriteAllText(LogPath, "OK\n" + sb);
            Debug.Log("[GameSetup] 完成\n" + sb);
        }
        catch (System.Exception e)
        {
            File.WriteAllText(LogPath, "FAIL\n" + e);
            Debug.LogError("[GameSetup] 失败 " + e);
        }
    }

    static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            p = t.name + "/" + p;
        }
        return p;
    }

    static Transform FindDeep(string name)
    {
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t.name == name) return t;
        return null;
    }
}
