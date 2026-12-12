using System.IO;
using ScheduleOne.Instancing;
using UnityEngine;
using UnityEngine.Rendering;

// URP Lit accepts matrix batches directly. The original indirect draw used
// a custom structured buffer that the recovered material no longer reads.
public sealed class WorldForest : MonoBehaviour
{
    class Batch
    {
        public InstanceObjectData source;
        public Matrix4x4[] matrices = new Matrix4x4[1023];
        public int count;
        public void Flush(bool shadows)
        {
            if (count==0) return;
            Graphics.DrawMeshInstanced(source.Mesh,0,source.Material,matrices,count,null,
                shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,true,0,null,LightProbeUsage.Off);
            count=0;
        }
    }
    readonly Batch[] batches = new Batch[3];
    Vector3[] positions;
    Matrix4x4[] transforms;
    Matrix4x4[] distant;
    InstancingManager manager;
    void Start()
    {
        manager=GetComponent<InstancingManager>();
        string[] levels={"LOD0","LOD1","Billboard"};
        for(int i=0;i<3;i++)
        {
            var data=Resources.Load<InstanceObjectData>("instancing/InstanceData_TreeInstance_"+levels[i]);
            if (!data || !data.Mesh || !data.Material || !data.Material.enableInstancing || !SystemInfo.supportsInstancing)
            {
                Debug.LogError("WORLD missing instanced pine "+levels[i]);
                enabled=false;
                return;
            }
            batches[i]=new Batch { source=data };
        }
        var file=Resources.Load<TextAsset>("instancing/PineTransforms");
        if (!file || file.bytes.Length!=2604*32) throw new InvalidDataException("Pine transforms");
        positions=new Vector3[2604];
        distant=new Matrix4x4[positions.Length];
        transforms=new Matrix4x4[positions.Length];
        using(var reader=new BinaryReader(new MemoryStream(file.bytes)))
        for(int i=0;i<positions.Length;i++)
        {
            positions[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            float scale=reader.ReadSingle();
            var rotation=new Quaternion(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            transforms[i]=Matrix4x4.TRS(positions[i],rotation,Vector3.one*scale);
            distant[i]=Matrix4x4.TRS(positions[i]+batches[2].source.PositionOffset,rotation,Vector3.one*scale);
        }
        Debug.Log("WORLD restored pines "+positions.Length);
    }
    void LateUpdate()
    {
        var camera=Camera.main;
        if(!camera || positions==null) return;
        manager.DisableInstancing();
        var eye=camera.transform.position;

        for(int i=0;i<positions.Length;i++)
        {
            Vector3 offset=positions[i]-eye;
            float d=offset.sqrMagnitude;
            if(d>1000000) continue;
            int level=d<2500 ? 0 : d<10201 ? 1 : 2;
            var batch=batches[level];
            batch.matrices[batch.count++]=level==2 ? distant[i] : transforms[i];
            if (batch.count==batch.matrices.Length) batch.Flush(level!=2);
        }
        for(int i=0;i<3;i++) batches[i].Flush(i!=2);
    }
}
