using UnityEngine;

/// <summary>Marks something the player built in the Free Farm and knows its footprint.</summary>
public class PlacedObject : MonoBehaviour
{
    public BuildItem Item { get; private set; }
    public int Uid { get; private set; }
    public int Rotation { get; set; }
    /// <summary>Came with the land (trees, flowers): removing it gives no money back.</summary>
    public bool Free { get; set; }
    /// <summary>Upgrade pads: the stock (StockArea) or crop plot (Field) this pad upgrades.</summary>
    public Component LinkTarget { get; set; }
    public Rect Footprint { get; private set; }

    public void Init(BuildItem item, int uid, int rotation)
    {
        Item = item;
        Uid = uid;
        Rotation = rotation;
        RefreshFootprint();
    }

    public void RefreshFootprint()
    {
        Footprint = FreeFarmManager.FootprintAt(Item, transform.position, Rotation);
    }
}
