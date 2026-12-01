using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>只读场景审计：导出所有渲染物体的实际坐标和包围盒，不修改场景。</summary>
[InitializeOnLoad]
public static class ScenePlacementAudit
{
    static ScenePlacementAudit()
    {
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        const string flag = "Library/placement_audit.running";
        if (File.Exists(flag)) return;
        File.WriteAllText(flag, "1");
        var sb = new StringBuilder();
        sb.AppendLine("scene=" + UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path);
        int count = 0;
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            if (!r.gameObject.activeInHierarchy) continue;
            var t = r.transform;
            var b = r.bounds;
            sb.AppendLine(string.Format(
                "{0}|{1}|pos={2}|rot={3}|scale={4}|center={5}|size={6}|min={7}|max={8}",
                Path(t), r.name, V(t.position), V(t.eulerAngles), V(t.lossyScale),
                V(b.center), V(b.size), V(b.min), V(b.max)));
            count++;
        }
        sb.Insert(0, "rendererCount=" + count + "\n");
        File.WriteAllText("Library/placement.log", sb.ToString());
        File.Delete(flag);
        Debug.Log("[ScenePlacementAudit] 导出 " + count + " 个 Renderer 到 Library/placement.log");
    }

    static string V(Vector3 v)
    {
        return string.Format("({0:F3},{1:F3},{2:F3})", v.x, v.y, v.z);
    }

    static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
