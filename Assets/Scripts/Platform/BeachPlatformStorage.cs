using System;
using System.Runtime.InteropServices;
using UnityEngine;

public sealed class BeachPlatformStorage : IBeachStorage
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern string BeachStorageRead(string key);
    [DllImport("__Internal")] private static extern int BeachStorageWrite(string key, string value);
#endif
    public bool TryRead(string key, out string value)
    {
        value = null;
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // First byte is a success marker, including for a missing (empty) key.
            string result = BeachStorageRead(key);
            if (string.IsNullOrEmpty(result) || result[0] != '1') return false;
            value = result.Substring(1);
#else
            value = PlayerPrefs.GetString(key, "");
#endif
            return true;
        }
        catch (Exception e) { Debug.LogWarning("Beach save read failed: " + e.GetType().Name); return false; }
    }
    public bool TryWrite(string key, string value)
    {
        try
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return BeachStorageWrite(key, value) == 1;
#else
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
            return true;
#endif
        }
        catch (Exception e) { Debug.LogWarning("Beach save write failed: " + e.GetType().Name); return false; }
    }
}
