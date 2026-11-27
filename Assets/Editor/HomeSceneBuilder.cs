using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 一键把 Blender 导出的房子搭进 Unity 场景：
/// 碰撞体 / 开关门 / 夜景灯光 / 第一人称测试角色
/// </summary>
public static class HomeSceneBuilder
{
    const string ModelPath = "Assets/Models/Home/PolicemanHome.fbx";
    const string ScenePath = "Assets/Scenes/PolicemanHome.unity";

    static readonly HashSet<string> DoorNames = new HashSet<string>
    {
        "DOOR_Front", "DOOR_Master", "DOOR_Bath", "DOOR_Kid", "DOOR_Laundry", "DOOR_GarageInterior"
    };

    [MenuItem("Tools/疯狂黑堡客/搭建菠菜警官的家")]
    public static void Build()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            Debug.LogError("[HomeSceneBuilder] 缺少模型 " + ModelPath);
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("HOME_ROOT");
        var house = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        house.transform.localPosition = Vector3.zero;

        SetupCollidersAndDoors(house);
        SetupLights(house);
        SetupPlayer(house);
        SetupEnvironmentLighting();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        Debug.Log("[HomeSceneBuilder] 场景已生成：" + ScenePath);
    }

    static void SetupCollidersAndDoors(GameObject house)
    {
        foreach (var mf in house.GetComponentsInChildren<MeshFilter>())
        {
            var go = mf.gameObject;
            if (mf.sharedMesh == null || go.GetComponent<Collider>() != null)
                continue;

            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;

            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null && renderer.sharedMaterial != null &&
                renderer.sharedMaterial.name.Contains("Glass"))
            {
                MakeTransparent(renderer.sharedMaterial);
            }

            if (DoorNames.Contains(go.name))
            {
                mc.convex = true;
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                go.AddComponent<HingeDoor>();
            }
        }
    }

    static void SetupLights(GameObject house)
    {
        var moonGo = new GameObject("MoonLight");
        var moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.65f, 1f);
        moon.intensity = 0.22f;
        moon.shadows = LightShadows.Soft;
        moonGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

        AddPointLight(house, "LGT_Living", new Color(1f, 0.80f, 0.58f), 1.6f, 8f);
        AddPointLight(house, "LGT_Kitchen", new Color(1f, 0.82f, 0.60f), 1.5f, 7.5f);
        AddPointLight(house, "LGT_Corridor", new Color(1f, 0.78f, 0.55f), 1.0f, 6f);
        AddPointLight(house, "LGT_Master", new Color(1f, 0.76f, 0.52f), 1.2f, 7f);
        AddPointLight(house, "LGT_Bath", new Color(0.92f, 0.95f, 1f), 1.0f, 4.5f);
        AddPointLight(house, "LGT_Kid", new Color(1f, 0.78f, 0.58f), 1.2f, 7f);
        AddPointLight(house, "LGT_Laundry", new Color(0.88f, 0.92f, 1f), 0.7f, 4.5f);
        AddPointLight(house, "LGT_Garage", new Color(0.85f, 0.88f, 0.75f), 0.9f, 6.5f);
        AddPointLight(house, "LGT_Porch", new Color(1f, 0.85f, 0.60f), 1.1f, 6f);
        AddPointLight(house, "LGT_TV", new Color(0.35f, 0.55f, 1f), 0.5f, 3.5f);
    }

    static void AddPointLight(GameObject house, string markerName, Color color, float intensity, float range)
    {
        var marker = FindDeep(house.transform, markerName);
        if (marker == null)
            return;

        var light = marker.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.85f;
    }

    static void SetupPlayer(GameObject house)
    {
        var spawn = FindDeep(house.transform, "SPAWN_Player");
        Vector3 pos = spawn != null ? spawn.position : new Vector3(2.7f, 0.1f, 8.4f);
        pos += Vector3.up * 0.12f;

        var player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = pos;
        player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.32f;
        cc.slopeLimit = 50f;

        var pivot = new GameObject("CameraPivot");
        pivot.transform.SetParent(player.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 1.62f, 0f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(pivot.transform, false);

        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 200f;
        cam.fieldOfView = 65f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.012f, 0.018f, 0.035f);

        camGo.AddComponent<AudioListener>();

        var controller = player.AddComponent<FirstPersonController>();
        controller.cameraPivot = pivot.transform;
    }

    static void SetupEnvironmentLighting()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.06f, 0.09f);
        RenderSettings.skybox = null;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.05f);
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name)
            return root;
        foreach (Transform child in root)
        {
            var found = FindDeep(child, name);
            if (found != null)
                return found;
        }
        return null;
    }

    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Mode", 3f);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = 3000;

        var c = m.color;
        c.a = 0.25f;
        m.color = c;
        EditorUtility.SetDirty(m);
    }
}
