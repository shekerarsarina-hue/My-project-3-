using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class MinecraftSlot : MonoBehaviour, IPointerClickHandler
{
    public Sprite itemIcon;
    public int amount;

    private Image iconImage;
    private TextMeshProUGUI countText;

    void Awake()
    {
        iconImage = transform.Find("Icon").GetComponent<Image>();
        countText = transform.Find("Count").GetComponent<TextMeshProUGUI>();
        UpdateSlotUI();
    }

    // Обновляем картинку и цифру в ячейке
    public void UpdateSlotUI()
    {
        if (itemIcon != null && amount > 0)
        {
            iconImage.sprite = itemIcon;
            iconImage.enabled = true;
            countText.text = amount > 1 ? amount.ToString() : ""; // Если 1 штука — цифру не пишем, как в Майнкрафте
        }
        else
        {
            itemIcon = null;
            amount = 0;
            iconImage.enabled = false;
            countText.text = "";
        }
    }

    // Обработка клика мышкой (взять/положить/поменять местами)
    public void OnPointerClick(PointerEventData eventData)
    {
       MinecraftInventory inv = FindAnyObjectByType<MinecraftInventory>();

        if (inv != null)
        {
            inv.HandleSlotClick(this);
        }
    }
}
