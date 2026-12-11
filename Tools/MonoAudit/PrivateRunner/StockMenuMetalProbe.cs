using System;
using System.Collections.Generic;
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

    public static bool Verify(string scene)
    {
        var materials = AssetDatabase.GetDependencies(scene, false)
            .Where(path => path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            .Select(path => AssetDatabase.LoadAssetAtPath<Material>(path))
            .Where(material => material != null && material.shader != null &&
                PassNames.ContainsKey(material.shader.name) &&
                AssetDatabase.GetAssetPath(material.shader).EndsWith(".shader", StringComparison.Ordinal));
        int shaderCount = 0;
        int materialCount = 0;
        int stages = 0;
        int failures = 0;
        foreach (var group in materials.GroupBy(material => material.shader))
        {
            shaderCount++;
            materialCount += group.Count();
            var variants = group.Select(material => material.shaderKeywords.OrderBy(keyword => keyword).ToArray())
                .GroupBy(keywords => string.Join(" ", keywords), StringComparer.Ordinal)
                .Select(matches => matches.First());

            var pass = FindPass(group.Key);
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
        Debug.Log($"PRIVATE_MENU_STOCK_METAL shaders={shaderCount} materials={materialCount} stages={stages} failures={failures}");
        return shaderCount == PassNames.Count && materialCount == 94 && stages > 0 && failures == 0;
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
