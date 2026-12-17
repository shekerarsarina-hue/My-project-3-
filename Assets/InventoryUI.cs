using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem; // Добавили новую систему ввода

public class InventoryUI : MonoBehaviour
{
    public GameObject inventoryPanel;
    public Transform slotsParent;
    public GameObject slotPrefab;

    private void Start()
    {
        InventoryManager.Instance.OnInventoryChanged += UpdateUI;
        inventoryPanel.SetActive(false);
    }

    private void Update()
    {
        // Проверяем нажатие клавиши I через новую систему
        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
        {
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
            if (inventoryPanel.activeSelf) UpdateUI();
        }
    }

    private void UpdateUI()
    {
        foreach (Transform child in slotsParent)
        {
            Destroy(child.gameObject);
        }

        foreach (ItemData item in InventoryManager.Instance.items)
        {
            GameObject slot = Instantiate(slotPrefab, slotsParent);
            Image icon = slot.transform.Find("Icon").GetComponent<Image>();
            icon.sprite = item.icon;
        }
    }
}
