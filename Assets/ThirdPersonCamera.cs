using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Цель (перетащи сюда персонажа)")]
    public Transform target;
    public Vector3 targetOffset = new Vector3(0f, 1.5f, 0f);

    [Header("Зум (колесико мыши)")]
    public float distance = 5.0f;
    public float minDistance = 2.0f;
    public float maxDistance = 12.0f;
    public float zoomSpeed = 0.01f;

    [Header("Вращение мышью")]
    public float mouseSensitivity = 0.05f;
    public float yMinLimit = -20f;
    public float yMaxLimit = 75f;

    [Header("Плавность")]
    public float positionSmoothTime = 0.12f;
    public float rotationSmoothSpeed = 12f; // Чем меньше число, тем плавнее и мягче поворот

    [Header("Кнопка освобождения курсора (для нажатия кнопок UI)")]
    public Key toggleCursorKey = Key.LeftAlt;

    private float yaw;
    private float pitch;
    private float smoothYaw;
    private float smoothPitch;
    private float targetDistance;
    private Vector3 currentVelocity;
    private bool isCursorFree = false;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = smoothYaw = angles.y;
        pitch = smoothPitch = angles.x;
        targetDistance = distance;

        SetCursorState(false);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current[toggleCursorKey].wasPressedThisFrame)
        {
            SetCursorState(!isCursorFree);
        }
    }

    void LateUpdate()
    {
        if (target == null || Mouse.current == null) return;

        // 1. Считываем движение мыши
        if (!isCursorFree)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            yaw += mouseDelta.x * mouseSensitivity;
            pitch -= mouseDelta.y * mouseSensitivity;
            pitch = Mathf.Clamp(pitch, yMinLimit, yMaxLimit);
        }

        // Плавно подтягиваем углы поворота к целевым
        smoothYaw = Mathf.LerpAngle(smoothYaw, yaw, Time.deltaTime * rotationSmoothSpeed);
        smoothPitch = Mathf.LerpAngle(smoothPitch, pitch, Time.deltaTime * rotationSmoothSpeed);

        // 2. Плавный зум колесиком
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (scroll != 0f)
        {
            targetDistance -= scroll * zoomSpeed;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }
        distance = Mathf.Lerp(distance, targetDistance, Time.deltaTime * 8f);

        // 3. Расчет позиции и поворота
        Quaternion rotation = Quaternion.Euler(smoothPitch, smoothYaw, 0f);
        Vector3 focusPoint = target.position + targetOffset;
        Vector3 desiredPosition = focusPoint - (rotation * Vector3.forward * distance);

        transform.rotation = rotation;
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, positionSmoothTime);
    }

    public void SetCursorState(bool free)
    {
        isCursorFree = free;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }
}
