using System;
using UnityEngine;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class Inventory : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
 public bool hovering;

 private item_behaviour heldItem;
 private int itemAmount;

 private Image iconImage;
 private TextMeshProUGUI amountText;

 private void Awake()
 {
  iconImage = transform.GetChild(0).GetComponent<Image>();
  amountText = transform.GetChild(1).GetComponent<TextMeshProUGUI>();
 }

 public item_behaviour GetItem()
 {
  return heldItem;
 }

 public int GetAmount()
 {
  return itemAmount;
 }

 public void SetItem(item_behaviour item, int amount = 1)
 {
  heldItem = item;
  itemAmount = amount;
  UpdateSlot();
  
 }

 public void UpdateSlot()
 {
  if (heldItem != null)
  {
   iconImage.enabled = true;
   iconImage.sprite = heldItem.icon;
   amountText.text = itemAmount.ToString();
  }
  else 
   {
   iconImage.enabled = false;
   amountText.text = "";
   }
 }

 public int addAmount(int amountToAdd)
 {
  itemAmount+= amountToAdd;
  UpdateSlot();
  return itemAmount;
 }

 public int removeAmount(int amountToRemove)
 {
  itemAmount-= amountToRemove;
  if (itemAmount <= 0)
  {
   clearSlot();
  }
  else
  {
  UpdateSlot(); 
  }
  return itemAmount;
 }

 public void clearSlot()
 {
  heldItem = null; 
  itemAmount = 0;
  UpdateSlot();
 }

 public bool hasItem()
 {
  return heldItem != null;
 }

 public void OnPointerEnter(PointerEventData eventData)
 {
  hovering = true;
 }

 public void OnPointerExit(PointerEventData eventData)
 {
  hovering = true;
 }
}



