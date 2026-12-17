using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class MinecraftInventory : MonoBehaviour
{
    [Header("Настройки UI")]
    public GameObject panel;           // Панель инвентаря
    public Image cursorIcon;           // Картинка, которая летает за мышкой при перетаскивании
    public List<MinecraftSlot> slots;  // Список всех слотов

    // То, что сейчас "в руке" (привязано к мышке)
    private Sprite heldIcon;
    private int heldAmount;

    void Start()
    {
        panel.SetActive(false);
        cursorIcon.gameObject.SetActive(false);
        cursorIcon.raycastTarget = false; // Важно, чтобы картинка под мышкой не мешала кликать по слотам!
    }

    void Update()
    {
        // Открыть / закрыть на I или E
        if (Keyboard.current != null && (Keyboard.current.iKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
        {
            panel.SetActive(!panel.activeSelf);
        }

        // Если предмет взят мышкой — двигаем иконку за курсором
        if (cursorIcon.gameObject.activeSelf && Mouse.current != null)
        {
            cursorIcon.transform.position = Mouse.current.position.ReadValue();
        }
    }

    // Подбор предмета
    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Item"))
        {
            Sprite icon = other.GetComponent<SpriteRenderer>()?.sprite;
            if (AddItem(icon, 1))
            {
                Destroy(other.gameObject);
            }
        }
    }

    // Логика стаков (максимум 64)
    public bool AddItem(Sprite icon, int count)
    {
        // 1. Сначала ищем слот с таким же предметом, где меньше 64 штук
        foreach (var slot in slots)
        {
            if (slot.itemIcon == icon && slot.amount < 64)
            {
                slot.amount += count;
                slot.UpdateSlotUI();
                return true;
            }
        }

        // 2. Если такого нет — кладём в первый пустой слот
        foreach (var slot in slots)
        {
            if (slot.itemIcon == null)
            {
                slot.itemIcon = icon;
                slot.amount = count;
                slot.UpdateSlotUI();
                return true;
            }
        }

        return false; // Инвентарь полностью забит
    }

    // Логика перекладывания мышкой как в Minecraft
    public void HandleSlotClick(MinecraftSlot clickedSlot)
    {
        // Если в руке пусто -> забираем стак из ячейки
        if (heldIcon == null && clickedSlot.itemIcon != null)
        {
            heldIcon = clickedSlot.itemIcon;
            heldAmount = clickedSlot.amount;

            clickedSlot.itemIcon = null;
            clickedSlot.amount = 0;
        }
        // Если в руке есть предмет, а ячейка пустая -> кладём туда
        else if (heldIcon != null && clickedSlot.itemIcon == null)
        {
            clickedSlot.itemIcon = heldIcon;
            clickedSlot.amount = heldAmount;

            heldIcon = null;
            heldAmount = 0;
        }
        // Если в руке и в ячейке одинаковые предметы -> объединяем стак
        else if (heldIcon != null && clickedSlot.itemIcon == heldIcon)
        {
            int total = clickedSlot.amount + heldAmount;
            if (total <= 64)
            {
                clickedSlot.amount = total;
                heldIcon = null;
                heldAmount = 0;
            }
            else
            {
                clickedSlot.amount = 64;
                heldAmount = total - 64;
            }
        }
        // Если в руке и в ячейке разные предметы -> меняем их местами
        else if (heldIcon != null && clickedSlot.itemIcon != null)
        {
            Sprite tempIcon = clickedSlot.itemIcon;
            int tempAmount = clickedSlot.amount;

            clickedSlot.itemIcon = heldIcon;
            clickedSlot.amount = heldAmount;

            heldIcon = tempIcon;
            heldAmount = tempAmount;
        }

        clickedSlot.UpdateSlotUI();
        UpdateCursor();
    }

    void UpdateCursor()
    {
        if (heldIcon != null && heldAmount > 0)
        {
            cursorIcon.sprite = heldIcon;
            cursorIcon.gameObject.SetActive(true);
        }
        else
        {
            cursorIcon.gameObject.SetActive(false);
        }
    }
}
