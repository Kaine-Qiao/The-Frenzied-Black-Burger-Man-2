using UnityEngine;

/// <summary>
/// 沙发座位：玩家靠近后按 E 坐下，再按 E 起身
/// </summary>
public class SofaSeat : MonoBehaviour
{
    public BokChoyPlayer player;
    public float useRange = 1.9f;
    public Vector3 sitOffset = new Vector3(0f, 0.56f, 0f);
    public float faceYaw = 0f;

    void Update()
    {
        if (player == null) return;
        if (player.IsSeated) return;

        float d = Vector3.Distance(
            new Vector3(player.transform.position.x, 0f, player.transform.position.z),
            new Vector3(transform.position.x, 0f, transform.position.z));

        if (d < useRange && Input.GetKeyDown(KeyCode.E))
        {
            player.SitAt(transform.position + sitOffset, Quaternion.Euler(0f, faceYaw, 0f));
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position + sitOffset, useRange);
    }
}
