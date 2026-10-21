using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Beach/Character Catalog")]
public sealed class BeachCharacterCatalog : ScriptableObject
{
    public const string DefaultId = "casual";
    public const int DefaultIndex = 5;

    [Serializable]
    public sealed class Entry
    {
        public string id;
        public string title;
        public Sprite portrait;

        // Full compatible player prefab: PlayerController/Combat/Input/WaterRefuge + Animator rig.
        public GameObject playerPrefab;
        public bool isDefault;
        [TextArea]
        public string specialty;
        public float healthMultiplier = 1f;
        public float movementMultiplier = 1f;
        public float reloadMultiplier = 1f;
        public float recoilMultiplier = 1f;
        public float dashCooldown = 3.5f;
        public float novaCooldown = 10f;
        public string dashTitle = "冲刺";
        public string novaTitle = "潮汐";
        public float novaRadius = 8f;
        public float novaDamageMultiplier = 1f;
        public float novaProtection = 0.4f;
        public int bonusCoins;

        public bool Retired => id == "default" || id == "summer" || id == "tide";

        public bool Available => !Retired && (isDefault || BeachCharacterBinding.Compatible(playerPrefab));
    }

    public Entry[] characters;

    public Entry Find(string id) => Array.Find(characters, e => e.id == id && !e.Retired);
}
