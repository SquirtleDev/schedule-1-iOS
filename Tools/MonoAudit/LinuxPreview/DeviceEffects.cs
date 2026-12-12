using UnityEngine;
using UnityEngine.VFX;

// Keep the serialized game component, exposed properties and spawner events.
// Render the resulting emission with a bounded pool of native Unity particles.
public sealed class DeviceEffects : MonoBehaviour
{
    VisualEffect source;
    ParticleSystem particles;
    static Material material;
    string effect;
    bool water, rain, burst;
    float fraction;
    VFXSpawnerState state;
    static readonly int spawn=Shader.PropertyToID("Spawn system");
    void Awake()
    {
        source=GetComponent<VisualEffect>();
        if(!source || !source.visualEffectAsset) { enabled=false; return; }
        effect=source.visualEffectAsset.name;
        state=new VFXSpawnerState();
    }
    void OnDestroy() { state?.Dispose(); }
    void Prepare()
    {
        if(!material) material=new Material(Resources.Load<Shader>("DeviceParticles"));
        var go=new GameObject("Mobile "+effect);
        go.transform.SetParent(transform,false);
        particles=go.AddComponent<ParticleSystem>();
        particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=particles.main;
        main.playOnAwake=false;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.maxParticles=256;
        main.startLifetime=new ParticleSystem.MinMaxCurve(.6f,1.4f);
        main.startSize=new ParticleSystem.MinMaxCurve(.08f,.18f);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.5f,1.7f);
        main.startColor=new Color(1,.38f,.06f,1);
        var emission=particles.emission;
        emission.enabled=false;
        var shape=particles.shape;
        shape.shapeType=ParticleSystemShapeType.Cone;
        shape.rotation=new Vector3(-90,0,0);
        shape.radius=.28f;
        shape.angle=25;
        var r=go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial=material;
        rain=effect=="Rain";
        water=rain || effect=="UmbrellaDrips";
        burst=effect=="Beerpong_Splash" || effect.StartsWith("Lightning");
        if(water)
        {
            main.maxParticles=rain?1500:90;
            main.startSpeed=rain?19:3;
            main.startSize=rain?.044f:.025f;
            main.startLifetime=rain?1f:.5f;
            main.startColor=new Color(.65f,.8f,1,.65f);
            shape.shapeType=ParticleSystemShapeType.Box;
            shape.rotation=new Vector3(90,0,0);
            shape.scale=rain?new Vector3(22,22,1):new Vector3(1,1,.1f);
            r.renderMode=ParticleSystemRenderMode.Stretch;
            r.velocityScale=.025f;
            r.lengthScale=1;
        }
        else if(burst)
        {
            main.startColor=effect=="Beerpong_Splash"?new Color(1,.8f,.45f):new Color(.75f,.86f,1);
            main.startSpeed=new ParticleSystem.MinMaxCurve(1.3f,4);
            main.startLifetime=.5f;
            main.gravityModifier=1;
            shape.angle=68;
            shape.radius=.05f;
        }
        else if(effect=="Burnout" || effect=="WeatherLightningClouds")
        {
            main.startSize=effect=="Burnout"?1.2f:14;
            main.startColor=new Color(.64f,.67f,.72f,.28f);
            main.startSpeed=.7f;
        }
        else if(effect=="Partygoers")
        {
            main.startColor=new ParticleSystem.MinMaxGradient(Color.magenta,Color.cyan);
            main.gravityModifier=.6f;
            main.startSpeed=4;
            shape.angle=50;
        }
        var fade=particles.colorOverLifetime;
        fade.enabled=true;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.55f),new GradientAlphaKey(0,1)});
        fade.color=gradient;
        particles.Play();
    }
    void LateUpdate()
    {
        if(!source || !source.isActiveAndEnabled || source.pause || !source.HasSystem(spawn)) return;
        source.GetSpawnSystemInfo(spawn,state);
        if(!state.playing && state.spawnCount<=0) return;
        if(!particles) Prepare();
        float amount=state.spawnCount;
        if(rain)
        {
            var camera=Camera.main;
            if(!camera) return;
            particles.transform.position=camera.transform.position+Vector3.up*10;
            float strength=source.HasFloat("RainStrength") ? source.GetFloat("RainStrength") : 1;
            amount=Mathf.Clamp01(strength)*1350*Time.deltaTime;
        }
        else if(effect=="Burnout" && source.HasFloat("EmissionRate"))
            amount=source.GetFloat("EmissionRate")*Time.deltaTime;
        fraction+=Mathf.Clamp(amount,0,burst?56:64);
        int n=(int)fraction;
        if(n>0) { particles.Emit(n); fraction-=n; }
    }
}
