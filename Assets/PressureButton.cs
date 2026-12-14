using UnityEngine;
using UnityEngine.InputSystem;

public class PressureButton : MonoBehaviour
{
    [Header("Главное (перетащи сюда объекты)")]
    public Transform player;                 // Перетащи сюда своего скелета
    public Transform buttonTop;              // Верхняя часть кнопки, которая вдавливается
    public GameObject[] platesToAppear;      // Плиты, которые появятся

    [Header("Настройки")]
    public float interactDistance = 2.5f;    // На каком расстоянии от кнопки срабатывает E
    public float pressDepth = 0.08f;         // Насколько глубоко вдавливается кнопка
    public bool canToggle = false;           // Можно ли нажать E повторно, чтобы выключить
    public Color pressedColor = Color.green; // Цвет кнопки после нажатия

    private Vector3 initialPos;
    private Vector3 pressedPos;
    private bool isActivated = false;
    private Renderer buttonRenderer;

    void Start()
    {
        if (buttonTop == null)
            buttonTop = transform;

        initialPos = buttonTop.localPosition;
        pressedPos = initialPos - new Vector3(0f, pressDepth, 0f);
        buttonRenderer = buttonTop.GetComponent<Renderer>();

        // Автоматически ищем скелета на сцене, если забыла перетащить в поле Player
        if (player == null)
        {
           SkeletonMovement skeleton = FindAnyObjectByType<SkeletonMovement>();

            if (skeleton != null)
                player = skeleton.transform;
        }

        // Прячем плиты при старте игры
        SetPlatesActive(false);
    }

    void Update()
    {
        // Плавное вдавливание кнопки
        Vector3 targetPos = isActivated ? pressedPos : initialPos;
        buttonTop.localPosition = Vector3.Lerp(buttonTop.localPosition, targetPos, Time.deltaTime * 10f);

        if (player == null || Keyboard.current == null) return;

        // Проверяем расстояние от скелета до кнопки
        float distance = Vector3.Distance(transform.position, player.position);

        if (distance <= interactDistance && Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (!isActivated)
            {
                isActivated = true;
                SetPlatesActive(true);
                if (buttonRenderer != null)
                    buttonRenderer.material.color = pressedColor;
            }
            else if (canToggle)
            {
                isActivated = false;
                SetPlatesActive(false);
            }
        }
    }

    void SetPlatesActive(bool state)
    {
        if (platesToAppear == null) return;

        foreach (GameObject plate in platesToAppear)
        {
            if (plate != null)
                plate.SetActive(state);
        }
    }
}
