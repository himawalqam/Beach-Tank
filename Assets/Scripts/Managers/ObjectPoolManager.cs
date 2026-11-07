using System.Collections.Generic;
using UnityEngine;

public class ObjectPoolManager : MonoBehaviour
{
    // 单例模式：方便在任何脚本里直接调用
    public static ObjectPoolManager Instance { get; private set; }

    // 字典：通过物体的名字作为 Key，对应一个队列（池子）作为 Value
    private Dictionary<string, Queue<GameObject>> poolDictionary = new Dictionary<string, Queue<GameObject>>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
        /// 从对象池取出物体（完美替代 Instantiate）
        /// </summary>
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        string poolKey = prefab.name;
        // 如果字典里没有这个键，就建一个新池子
        if (!poolDictionary.ContainsKey(poolKey))
        {
            poolDictionary.Add(poolKey, new Queue<GameObject>());
        }
        // 如果池子里有备用物体，拿出来用
        while (poolDictionary[poolKey].Count > 0)
        {
            GameObject objToSpawn = poolDictionary[poolKey].Dequeue();
            if (objToSpawn == null) continue;
            objToSpawn.transform.position = position;
            objToSpawn.transform.rotation = rotation;
            objToSpawn.SetActive(true);
            return objToSpawn;
        }
        GameObject newObj = Instantiate(prefab, position, rotation);
        newObj.name = prefab.name;
        return newObj;
    }

    /// <summary>
        /// 回收物体到对象池（完美替代 Destroy）
        /// </summary>
    public void Despawn(GameObject obj) => Despawn(obj, int.MaxValue);

    public void Despawn(GameObject obj, int retainedLimit)
    {
        obj.SetActive(false);
        // 隐藏物体
        if (!poolDictionary.ContainsKey(obj.name))
        {
            poolDictionary.Add(obj.name, new Queue<GameObject>());
        }
        // 重新排队入池
        var queue = poolDictionary[obj.name];
        if (queue.Count < retainedLimit) queue.Enqueue(obj);
        else Destroy(obj);
    }
}
