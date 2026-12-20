using UnityEngine;
using ScheduleOne.Vehicles;

// Stock drift FX only play on a slide. Add a distance-based trail at the
// rear contact patches on unpaved terrain, independent of wheel slip.
[RequireComponent(typeof(LandVehicle))]
public sealed class RoadDust : MonoBehaviour
{
    LandVehicle car;
    WheelCollider[] wheels;
    ParticleSystem dust;
    Material material;
    float distance;
    void Awake()
    {
        car=GetComponent<LandVehicle>();
        wheels=GetComponentsInChildren<WheelCollider>(true);
        var shader=Resources.Load<Shader>("DeviceParticles");
        if(!shader || wheels.Length==0) { enabled=false; return; }
        material=new Material(shader);
        var host=new GameObject("Rear tire dust");
        host.transform.SetParent(transform,false);
        dust=host.AddComponent<ParticleSystem>();
        dust.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=dust.main;
        main.playOnAwake=false;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=64;
        main.startSize=new ParticleSystem.MinMaxCurve(.25f,.68f);
        main.startLifetime=new ParticleSystem.MinMaxCurve(.42f,.85f);
        main.startColor=new Color(.83f,.62f,.42f,.48f);
        var emission=dust.emission;
        emission.enabled=false;
        var shape=dust.shape;
        shape.enabled=false;
        var color=dust.colorOverLifetime;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
        color.color=gradient;
        color.enabled=true;
        host.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
        dust.Play();
    }
    void LateUpdate()
    {
        if(!car.LocalPlayerIsDriver || !car.Rb || WorldLoading.Active) return;
        float speed=car.Rb.velocity.magnitude;
        if(speed<2.5f) return;
        distance+=speed*Time.deltaTime;
        if(distance<.45f) return;
        distance%=.45f;
        foreach(var wheel in wheels)
        {
            if(!wheel || transform.InverseTransformPoint(wheel.transform.position).z>=car.Rb.centerOfMass.z ||
                !wheel.GetGroundHit(out var hit) || !(hit.collider is TerrainCollider)) continue;
            var puff=new ParticleSystem.EmitParams {
                position=hit.point+hit.normal*.09f,
                velocity=hit.normal*.58f-car.Rb.velocity*.05f
            };
            dust.Emit(puff,1);
        }
    }
    void OnDestroy() { if(material) Destroy(material); }
}
