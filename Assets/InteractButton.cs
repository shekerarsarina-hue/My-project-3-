using UnityEngine;
using UnityEngine.InputSystem;

public class InteractButton : MonoBehaviour
{
    [Header("Что включаем")]
    public GameObject platformToSpawn; // Сюда перетащи выключенный Plane

    [Header("Анимация нажатия кнопки")]
    public Transform buttonCap;        // Сюда перетащи верхний квадрат (ButtonCap)
    public float pressDepth = 0.08f;   // Насколько глубоко утопится кнопка при нажатии

    private bool isPlayerNear = false;
    private bool isPressed = false;
    private Vector3 initialCapPos;

    void Start()
    {
        if (buttonCap != null)
            initialCapPos = buttonCap.localPosition;

        // На всякий случай прячем платформу при запуске игры
        if (platformToSpawn != null)
            platformToSpawn.SetActive(false);
    }

    void Update()
    {
        // Если игрок стоит рядом, кнопка ещё не нажата и нажата клавиша E
        if (isPlayerNear && !isPressed && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            PressButton();
        }
    }

    void PressButton()
    {
        isPressed = true;

        // Утапливаем верхний квадрат вниз
        if (buttonCap != null)
            buttonCap.localPosition = initialCapPos - new Vector3(0f, pressDepth, 0f);

        // Включаем платформу (Plane)
        if (platformToSpawn != null)
            platformToSpawn.SetActive(true);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            isPlayerNear = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            isPlayerNear = false;
    }
}
