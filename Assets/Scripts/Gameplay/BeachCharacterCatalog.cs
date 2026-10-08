using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Character Catalog")]
public sealed class BeachCharacterCatalog : ScriptableObject
{
    public const string DefaultId = "casual";
    public const int DefaultIndex = 5;
    [Serializable] public sealed class Entry
    {
        public string id, title;
        public Sprite portrait;
        // Full compatible player prefab: PlayerController/Combat/Input/WaterRefuge + Animator rig.
        public GameObject playerPrefab;
        public bool isDefault;
        [TextArea] public string specialty;
        public float healthMultiplier = 1f, movementMultiplier = 1f, reloadMultiplier = 1f, recoilMultiplier = 1f;
        public float dashCooldown = 3.5f, novaCooldown = 10f;
        public string dashTitle = "冲刺", novaTitle = "潮汐";
        public float novaRadius = 8f, novaDamageMultiplier = 1f, novaProtection = 0.4f;
        public int bonusCoins;
        public bool Retired => id == "default" || id == "summer" || id == "tide";
        public bool Available => !Retired && (isDefault || BeachCharacterBinding.Compatible(playerPrefab));
    }
    public Entry[] characters;
    public Entry Find(string id) => Array.Find(characters, e => e.id == id && !e.Retired);
}
