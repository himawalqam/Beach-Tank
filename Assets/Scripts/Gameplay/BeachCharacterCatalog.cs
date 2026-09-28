using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Character Catalog")]
public sealed class BeachCharacterCatalog : ScriptableObject
{
    [Serializable] public sealed class Entry
    {
        public string id, title;
        public Sprite portrait;
        // Full compatible player prefab: PlayerController/Combat/Input/WaterRefuge + Animator rig.
        public GameObject playerPrefab;
        public bool isDefault;
        public bool Available => isDefault || BeachCharacterBinding.Compatible(playerPrefab);
    }
    public Entry[] characters;
    public Entry Find(string id) => Array.Find(characters, e => e.id == id);
}
