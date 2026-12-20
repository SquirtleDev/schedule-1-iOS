using UnityEngine;
using UnityEngine.AI;

// Run after NavMeshSurface registers its data and before normal NPC behaviour.
// Pooled customers may be parked outside the map until their first assignment.
[DefaultExecutionOrder(-90)]
public sealed class DeviceAgent : MonoBehaviour
{
    NavMeshAgent agent;
    bool bound;
    int phase;
    void OnEnable()
    {
        if (!agent) agent=GetComponent<NavMeshAgent>();
        phase=(GetInstanceID() & int.MaxValue)%10;
        if(!bound) TryBind();
    }
    void Update()
    {
        if(!bound && Time.frameCount%10==phase) TryBind();
    }
    void TryBind()
    {
        if(agent.enabled && agent.isOnNavMesh) { bound=true; enabled=false; return; }
        var filter=new NavMeshQueryFilter {agentTypeID=agent.agentTypeID,areaMask=agent.areaMask};
        if(!NavMesh.SamplePosition(transform.position,out var hit,Mathf.Max(1f,agent.height),filter)) return;
        if(!agent.enabled) agent.enabled=true;
        if(!agent.isOnNavMesh && !agent.Warp(hit.position)) return;
        bound=agent.isOnNavMesh;
        if(bound) enabled=false;
    }
}
