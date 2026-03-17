using System;
using UnityEngine;

public enum ItemRarity { normal, gold, whohohohoh }

[CreateAssetMenu(fileName = "Item", menuName = "Scriptable Objects/Item")]
public class ItemSO : ScriptableObject
{
    public int id;
    public string customName;
    public ItemRarity itemRarity;
    public Sprite sprite;
}
