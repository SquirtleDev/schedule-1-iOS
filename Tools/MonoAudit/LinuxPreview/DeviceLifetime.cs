using UnityEngine;
using System.Collections.Generic;

// Runs before the managers' Awake methods, including on a second visit to Menu.
// Only reject an entire group if every persistent service has a living owner.
[DefaultExecutionOrder(-32000)]
public sealed class DeviceLifetime : MonoBehaviour
{
    static readonly Dictionary<System.Type,MonoBehaviour> owners=new Dictionary<System.Type,MonoBehaviour>();
    public MonoBehaviour[] services;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOwners()=>owners.Clear();

    void Awake()
    {
        if(services==null || services.Length==0) return;
        bool duplicate=true;
        foreach(var service in services)
        {
            if(!service || !owners.TryGetValue(service.GetType(),out var owner) || !owner ||
               owner==service || owner.gameObject.scene==gameObject.scene)
            {
                duplicate=false;
                break;
            }
        }
        if(duplicate)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        foreach(var service in services)
            if(service && (!owners.TryGetValue(service.GetType(),out var owner) || !owner))
                owners[service.GetType()]=service;
    }
    void OnDestroy()
    {
        if(services==null) return;
        foreach(var service in services)
            if(!ReferenceEquals(service,null) && owners.TryGetValue(service.GetType(),out var owner) &&
                ReferenceEquals(owner,service)) owners.Remove(service.GetType());
    }
}
