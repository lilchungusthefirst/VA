using UnityEngine;
[CreateAssetMenu(fileName = "Item", menuName = "NewItem")]
public class item_behaviour : ScriptableObject
{
  public string itemName;
  public Sprite icon;
  public int maxStack;
  public GameObject iPrefrab;
  public GameObject handHeld;

}
