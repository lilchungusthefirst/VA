using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Inventory : MonoBehaviour
{
    private InputSystem_Actions controls;
    
    public GameObject hotBarObject;
    public GameObject inventorySlotParent;
    public bool invOpen = false;

    private List<slot> inventorySlots = new List<slot>();
    private List<slot> hotBarSlots = new List<slot>();
    private List<slot> allSlots = new List<slot>();

    public item_behaviour woodItem;
    public item_behaviour axeItem;

    private void Awake()
    {
        inventorySlots.AddRange(inventorySlotParent.GetComponentsInChildren<slot>());
        hotBarSlots.AddRange(hotBarObject.GetComponentsInChildren<slot>());
        inventorySlotParent.SetActive(invOpen);
        GetComponent<RawImage>().enabled = invOpen;
        allSlots.AddRange(inventorySlots);
        allSlots.AddRange(hotBarSlots);
        controls = new InputSystem_Actions();
        controls.Enable();
    }
    private void Update()
    {
        if (controls.Pbody.Tab.WasPressedThisFrame())
        {
            invOpen = !invOpen;
            inventorySlotParent.SetActive(invOpen);
            GetComponent<RawImage>().enabled = invOpen;
            Debug.Log("inv open");
        }
            if (controls.Pbody.pickup.WasPressedThisFrame())
            {
                AddItem(woodItem, 1);
                Debug.Log("Added item successfully!");
            }
    }

    public void AddItem(item_behaviour itemToAdd, int amount)
    {
        int remaining = amount;

        // 1. Try filling existing stacks
        foreach (slot slot in allSlots)
        {
            if (slot.HasItem() && slot.GetItem() == itemToAdd)
            {
                int currentAmount = slot.GetAmount();
                int maxStack = itemToAdd.maxStack;

                if (currentAmount < maxStack)
                {
                    int spaceLeft = maxStack - currentAmount;
                    int amountToAdd = Mathf.Min(spaceLeft, remaining);

                    slot.SetItem(itemToAdd, currentAmount + amountToAdd);
                    remaining -= amountToAdd;

                    if (remaining <= 0)
                    {
                        return;
                    }
                }
            }
        }

        // 2. Place remainder in empty slots
        foreach (slot slot in allSlots)
        {
            if (!slot.HasItem())
            {
                int amountToPlace = Mathf.Min(itemToAdd.maxStack, remaining);
                slot.SetItem(itemToAdd, amountToPlace);
                remaining -= amountToPlace;

                if (remaining <= 0)
                {
                    return;
                }
            }
        }

        if (remaining > 0)
        {
            Debug.Log("Inventory is full, could not add " + remaining + " of " + itemToAdd.itemName);
        }
    }
}