using UnityEngine;

/// <summary>
/// 角色根节点以脚底为原点；相机是固定局部位置 (0, 1, 0) 的子节点。
/// 角色只做 XZ 平面的移动，允许走出地图。
/// </summary>
public sealed class FirstPersonPlayer : MonoBehaviour
{
    private static readonly Vector3 EyeOffset = new Vector3(0f, 1f, 0f);
    private const float InitialPitch = 35f; // 略向下看，保证小地图在开局时可见。Unity 中正的 X 轴旋转是俯视。

    [SerializeField] private Camera viewCamera;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float mouseSensitivity = 2.2f;
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;

    private float _yaw;
    private float _pitch;

    public Camera ViewCamera => viewCamera;
    public float Yaw => _yaw;
    public float Pitch => _pitch;

    private void Awake()
    {
        if (viewCamera == null)
            viewCamera = GetComponentInChildren<Camera>(true);

        EnforceCameraMount();
    }

    private void EnforceCameraMount()
    {
        if (viewCamera == null) return;

        viewCamera.transform.SetParent(transform, false);
        viewCamera.transform.localPosition = EyeOffset;
        viewCamera.transform.localRotation = Quaternion.identity;
        viewCamera.transform.localScale = Vector3.one;
    }

    public void ResetToSpawn(Vector2Int spawnCell)
    {
        transform.position = new Vector3(spawnCell.x + 0.5f, 0f, spawnCell.y + 0.5f);
        transform.rotation = Quaternion.identity;
        _yaw = 0f;
        _pitch = InitialPitch;
        if (viewCamera != null)
            viewCamera.transform.localPosition = EyeOffset;
        ApplyRotation();
    }

    /// <summary>接收 Input Manager 的鼠标轴增量；不依赖帧率，也不乘 deltaTime。</summary>
    public void AddMouseLook(float mouseX, float mouseY)
    {
        _yaw = Mathf.Repeat(_yaw + mouseX * mouseSensitivity, 360f);
        _pitch = Mathf.Clamp(_pitch - mouseY * mouseSensitivity, minPitch, maxPitch);
        ApplyRotation();
    }

    /// <summary>用于重置、自动化验证或将来别的视角入口。</summary>
    public void SetLookAngles(float yaw, float pitch)
    {
        _yaw = Mathf.Repeat(yaw, 360f);
        _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        ApplyRotation();
    }

    /// <summary>移动量相对当前水平朝向；只改 X、Z，Y 固定为 0。</summary>
    public void Move(Vector2 input, float deltaTime)
    {
        Vector3 move = Vector3.zero;
        Quaternion heading = Quaternion.Euler(0f, _yaw, 0f);

        if (input.sqrMagnitude > 0f)
        {
            Vector3 forward = heading * Vector3.forward;
            Vector3 right = heading * Vector3.right;
            move = forward * input.y + right * input.x;
            if (move.sqrMagnitude > 1f) move.Normalize();
        }

        if (move.sqrMagnitude <= 0f) return;

        Vector3 position = transform.position + move * moveSpeed * deltaTime;
        position.y = 0f;
        transform.position = position;
    }

    private void ApplyRotation()
    {
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        if (viewCamera != null)
            viewCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    private void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        mouseSensitivity = Mathf.Max(0f, mouseSensitivity);
        if (maxPitch < minPitch) maxPitch = minPitch;
    }
}
