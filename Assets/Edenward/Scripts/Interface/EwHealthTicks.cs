using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Notches on a player's health bar: a small one every 100 health and a large one every 1000, so
/// how much health someone has reads at a glance. On the display's own bar, the party frames and
/// the plates of friendly players. The marks are built ahead, and placed only when the bar's
/// largest health changes. Too many small ones to tell apart, and only the large ones show.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwHealthTicks : UdonSharpBehaviour
{
    [Tooltip("The small notches, one for each 100 health. Placed by their top left corner.")]
    public Image[] small;
    [Tooltip("The large notches, one for each 1000 health.")]
    public Image[] large;
    [Tooltip("The width of the bar the notches sit on, in its own units.")]
    public float width = 100f;
    [Tooltip("Small notches closer than this are not drawn.")]
    public float closest = 3f;

    private float shownMax = -1f;

    public void _Show(float max)
    {
        if (Mathf.Abs(max - shownMax) < 0.5f) return;
        shownMax = max;
        int smallCount = max > 0f ? Mathf.FloorToInt((max - 1f) / 100f) : 0;
        int largeCount = max > 0f ? Mathf.FloorToInt((max - 1f) / 1000f) : 0;
        bool crowded = max <= 0f || width * 100f / max < closest || (small != null && smallCount > small.Length);
        if (small != null)
        {
            for (int i = 0; i < small.Length; i++)
            {
                if (small[i] == null) continue;
                // a thousand gets a large notch in place of a small one
                bool on = !crowded && i < smallCount && (i + 1) % 10 != 0;
                if (small[i].gameObject.activeSelf != on) small[i].gameObject.SetActive(on);
                if (on) Place(small[i], width * (i + 1) * 100f / max);
            }
        }
        if (large != null)
        {
            for (int i = 0; i < large.Length; i++)
            {
                if (large[i] == null) continue;
                bool on = i < largeCount;
                if (large[i].gameObject.activeSelf != on) large[i].gameObject.SetActive(on);
                if (on) Place(large[i], width * (i + 1) * 1000f / max);
            }
        }
    }

    private void Place(Image mark, float x)
    {
        RectTransform rt = mark.rectTransform;
        Vector2 at = rt.anchoredPosition;
        at.x = x - rt.sizeDelta.x * 0.5f;
        rt.anchoredPosition = at;
    }
}
