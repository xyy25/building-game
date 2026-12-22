using UnityEngine;

/// <summary>格子线框的显示辅助：切换共享材质，不创建额外几何体。</summary>
[DisallowMultipleComponent]
public sealed class CellOutlineView : MonoBehaviour
{
    private LineRenderer[] _lines;

    private LineRenderer[] Lines
    {
        get
        {
            if (_lines == null)
                _lines = GetComponentsInChildren<LineRenderer>(true);
            return _lines;
        }
    }

    public void SetMaterial(Material material)
    {
        if (material == null) return;
        foreach (LineRenderer line in Lines)
            line.sharedMaterial = material;
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
    }
}
