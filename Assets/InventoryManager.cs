using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance;
    public List<ItemData> items = new List<ItemData>();
    public int maxSlots = 12;

    // Событие для обновления UI
    public event Action OnInventoryChanged;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    public bool AddItem(ItemData item)
    {
        if (items.Count >= maxSlots)
        {
            Debug.Log("Инвентарь полон!");
            return false;
        }

        items.Add(item);
        OnInventoryChanged?.Invoke(); // Обновляем UI
        return true;
    }

    public void RemoveItem(ItemData item)
    {
        items.Remove(item);
        OnInventoryChanged?.Invoke();
    }
}
