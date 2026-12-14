using UnityEngine;
using UnityEngine.InputSystem; // Подключаем новую систему ввода

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Цель")]
    public Transform target;

    [Header("Настройки зума (колесико мыши)")]
    public float distance = 7.0f;
    public float minDistance = 2.0f;
    public float maxDistance = 15.0f;
    public float zoomSpeed = 0.02f; // Для New Input System значение меньше, так как скролл выдает числа ~120

    [Header("Настройки вращения (ЛКМ)")]
    public float xSpeed = 15.0f;
    public float ySpeed = 15.0f;
    public float yMinLimit = -20f;
    public float yMaxLimit = 80f;

    [Header("Плавность")]
    public float smoothTime = 0.1f;

    private float x = 0.0f;
    private float y = 0.0f;
    private float targetDistance;
    private Vector3 currentVelocity;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        x = angles.y;
        y = angles.x;
        targetDistance = distance;
    }

    void LateUpdate()
    {
        // Проверяем, что цель назначена и мышь подключена
        if (target == null || Mouse.current == null) return;

        // 1. Вращение при зажатой левой кнопке мыши (New Input System)
        if (Mouse.current.leftButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            x += mouseDelta.x * xSpeed * 0.02f;
            y -= mouseDelta.y * ySpeed * 0.02f;

            y = ClampAngle(y, yMinLimit, yMaxLimit);
        }

        // 2. Приближение и отдаление колесиком мыши (New Input System)
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (scroll != 0.0f)
        {
            targetDistance -= scroll * zoomSpeed;
            targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
        }

        distance = Mathf.Lerp(distance, targetDistance, Time.deltaTime * 10f);

        // 3. Расчет новой позиции и поворота
        Quaternion rotation = Quaternion.Euler(y, x, 0);
        Vector3 targetPosition = target.position + Vector3.up * 1.5f;
        Vector3 desiredPosition = rotation * new Vector3(0.0f, 0.0f, -distance) + targetPosition;

        transform.rotation = rotation;
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime);
    }

    private static float ClampAngle(float angle, float min, float max)
    {
        if (angle < -360F) angle += 360F;
        if (angle > 360F) angle -= 360F;
        return Mathf.Clamp(angle, min, max);
    }
}



