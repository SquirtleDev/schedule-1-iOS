using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

public static class StockMenuMetalProbe
{
    private static readonly Dictionary<string, string> PassNames = new Dictionary<string, string>
    {
        { "Universal Render Pipeline/Lit", "ForwardLit" },
        { "Universal Render Pipeline/Unlit", "Unlit" },
        { "Universal Render Pipeline/Particles/Unlit", "ForwardLit" },
        { "Universal Render Pipeline/Particles/Simple Lit", "ForwardLit" },
        { "TextMeshPro/Distance Field", null },
        { "TextMeshPro/Distance Field Overlay", null }
    };

    [Serializable]
    private sealed class Manifest
    {
        public Source[] shaders = null;
    }

    [Serializable]
    private sealed class Source
    {
        public string guid = null;
        public string shaderAsset = null;
        public string shaderName = null;
        public MaterialInput[] materials = null;
    }

    [Serializable]
    private sealed class MaterialInput
    {
        public string path = null;
        public string[] keywords = null;
    }

    public static bool Verify(string manifestPath)
    {
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
        int shaderCount = 0;
        int materialCount = 0;
        int stages = 0;
        int failures = 0;
        int bindings = 0;
        int materialAssets = 0;
        int shaderIdentities = 0;
        foreach (var source in manifest.shaders)
        {
            if (!PassNames.ContainsKey(source.shaderName) || source.materials.Length == 0)
                throw new InvalidDataException("Unexpected entry in the stock shader test manifest.");
            materialCount += source.materials.Length;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(source.shaderAsset);
            if (shader == null || shader.name != source.shaderName)
            {
                failures++;
                continue;
            }
            shaderCount++;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shader, out string guid, out long fileId) &&
                guid == source.guid && fileId == 4800000)
                shaderIdentities++;
            bindings += source.materials.Count(input =>
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(input.path);
                if (material != null)
                    materialAssets++;
                return material != null && material.shader == shader;
            });
            var variants = source.materials.Select(input => input.keywords.OrderBy(keyword => keyword).ToArray())
                .GroupBy(keywords => string.Join(" ", keywords), StringComparer.Ordinal)
                .Select(matches => matches.First());
            var pass = FindPass(shader);
            if (pass == null)
            {
                failures++;
                continue;
            }
            foreach (var keywords in variants)
            {
                foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    var result = pass.CompileVariant(stage, keywords, ShaderCompilerPlatform.Metal, BuildTarget.iOS);
                    stages++;
                    if (!result.Success || result.ShaderData == null || result.ShaderData.Length == 0)
                        failures++;
                }
            }
        }
        Debug.Log($"PRIVATE_MENU_STOCK_METAL shaders={shaderCount} materials={materialCount} bound={bindings} stages={stages} failures={failures}");
        Debug.Log($"PRIVATE_MENU_STOCK_ASSET_IDENTITIES shaders={shaderIdentities} materials={materialAssets}");
        return shaderCount == PassNames.Count && shaderIdentities == shaderCount &&
            materialCount == 94 && bindings == materialCount &&
            stages > 0 && failures == 0;
    }

    public static bool VerifySerializedParticle(string manifestPath)
    {
        var source = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath)).shaders.Single();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(source.shaderAsset);
        int passes = 0;
        int bindings = 0;
        var knownPasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Universal Forward", "DepthNormalsOnly", "ShadowCaster", "GBuffer"
        };
        var observedPasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool identity = shader != null && shader.name == source.shaderName &&
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shader, out string guid, out long fileId) &&
            guid == source.guid && fileId == 4800000;
        if (identity)
        {
            var data = ShaderUtil.GetShaderData(shader);
            if (data != null)
                for (int index = 0; index < data.SerializedSubshaderCount; index++)
                {
                    var subshader = data.GetSerializedSubshader(index);
                    passes += subshader.PassCount;
                    for (int pass = 0; pass < subshader.PassCount; pass++)
                        observedPasses.Add(subshader.GetPass(pass).Name);
                }
            bindings = source.materials.Count(input =>
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(input.path);
                return material != null && material.shader == shader;
            });
        }
        Debug.Log($"PRIVATE_MENU_PARTICLE_METAL identity={(identity ? 1 : 0)} passes={passes} bound={bindings}");
        foreach (var pass in knownPasses.OrderBy(name => name))
            Debug.Log($"PRIVATE_MENU_PARTICLE_PASS {pass} present={(observedPasses.Contains(pass) ? 1 : 0)}");
        if (identity)
        {
            // Pass names can change during reconstruction; the LightMode tag identifies the pass role.
            var knownModes = new HashSet<string>(StringComparer.Ordinal)
            {
                "UniversalForward", "DepthNormalsOnly", "DepthNormals", "ShadowCaster", "UniversalGBuffer",
                "DepthOnly", "Meta", "SRPDefaultUnlit", "Universal2D", "UniversalForwardOnly"
            };
            var lightMode = new UnityEngine.Rendering.ShaderTagId("LightMode");
            for (int pass = 0; pass < shader.passCount; pass++)
            {
                string mode = shader.FindPassTagValue(pass, lightMode).name;
                if (string.IsNullOrEmpty(mode)) mode = "[none]";
                else if (!knownModes.Contains(mode)) mode = "[other]";
                Debug.Log($"PRIVATE_MENU_PARTICLE_LIGHTMODE index={pass} mode={mode}");
            }
        }
        return identity && bindings == 2;
    }

    private static ShaderData.Pass FindPass(Shader shader)
    {
        var data = ShaderUtil.GetShaderData(shader);
        string passName = PassNames[shader.name];
        for (int sub = 0; sub < data.SerializedSubshaderCount; sub++)
        {
            var subshader = data.GetSerializedSubshader(sub);
            for (int index = 0; index < subshader.PassCount; index++)
            {
                var pass = subshader.GetPass(index);
                if ((passName == null || pass.Name == passName) &&
                    pass.HasShaderStage(ShaderType.Vertex) && pass.HasShaderStage(ShaderType.Fragment))
                    return pass;
            }
        }
        return null;
    }
}
