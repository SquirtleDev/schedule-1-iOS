using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Nightshift.UnityYard.Editor
{
    public static class PrototypeBuild
    {
        private const string OutputAssets = "Assets/Generated";
        private const string ScenePath = OutputAssets + "/DispatchYard.unity";

        [Serializable] private sealed class SurfaceList { public Surface[] surfaces = null; }
        [Serializable] private sealed class Surface
        {
            public string slot = null;
            public float[] color = null;
            public float metal = 0;
            public float rough = 0;
            public float[] points = null;
            public float[] normals = null;
            public int[] indices = null;
        }

        [InitializeOnLoadMethod]
        private static void GenerateOnFirstOpen()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                    !SceneManager.GetActiveScene().isDirty &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                    GenerateAndValidate();
            };
        }

        [MenuItem("Nightshift/Generate and Validate Dispatch Yard")]
        public static void GenerateInEditor()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                GenerateAndValidate();
        }

        public static void GenerateAndValidate()
        {
            RequireEditor();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(OutputAssets))
                AssetDatabase.DeleteAsset(OutputAssets);
            AssetDatabase.CreateFolder("Assets", "Generated");

            Shader standard = Shader.Find("Standard");
            if (standard == null) throw new BuildFailedException("The Built-in Render Pipeline Standard shader is unavailable.");

            Material wall = MakeMaterial("Wall", new Color32(90, 122, 125, 255));
            Material floor = MakeMaterial("Floor", new Color32(104, 91, 77, 255));
            Material ceiling = MakeMaterial("Ceiling", new Color32(46, 64, 70, 255));
            Material metal = MakeMaterial("Hardware", new Color32(46, 79, 83, 255), 0.35f);
            Material cream = MakeMaterial("Cream", new Color32(227, 208, 153, 255));
            Material green = MakeMaterial("Filter", new Color32(78, 191, 135, 255));
            Material orange = MakeMaterial("Cell", new Color32(235, 143, 61, 255));
            Material glass = MakeMaterial("Window", new Color32(127, 185, 205, 255));

            Piece("Interior concrete slab", new Vector3(0, -0.18f, 0), new Vector3(14, 0.35f, 12), floor);
            Piece("Rear wall", new Vector3(0, 1.65f, 5.9f), new Vector3(14, 3.3f, 0.2f), wall);
            Piece("West wall", new Vector3(-6.9f, 1.65f, 0), new Vector3(0.2f, 3.3f, 12), wall);
            Piece("Entrance wall", new Vector3(0, 1.65f, -5.9f), new Vector3(14, 3.3f, 0.2f), wall);
            Piece("East wall lower", new Vector3(6.9f, 0.61f, 0), new Vector3(0.2f, 1.22f, 12), wall);
            Piece("East wall upper", new Vector3(6.9f, 2.94f, 0), new Vector3(0.2f, 0.72f, 12), wall);
            Piece("East window", new Vector3(6.91f, 1.94f, 0), new Vector3(0.025f, 1.41f, 11.9f), glass)
                .GetComponent<MeshRenderer>().enabled = false;
            Piece("Ceiling", new Vector3(0, 3.33f, 0), new Vector3(14, 0.2f, 12), ceiling);
            for (int i = -5; i <= 5; i += 2)
            {
                Piece("Ceiling joist", new Vector3(i, 3.14f, 0), new Vector3(0.15f, 0.18f, 11.6f), metal);
                Piece("Window mullion", new Vector3(6.86f, 1.94f, i), new Vector3(0.17f, 1.43f, 0.095f), metal);
            }
            Piece("Yard pavement", new Vector3(13.8f, -0.22f, 0), new Vector3(14, 0.39f, 18), floor);
            Piece("Yard fence base", new Vector3(18f, 0.22f, 0), new Vector3(0.33f, 0.44f, 16.2f), metal);
            for (int z = -7; z <= 7; z++)
                Piece("Fence upright", new Vector3(18, 1.1f, z), new Vector3(0.12f, 1.8f, 0.08f), metal);

            LoadModel("RelayBench", new Vector3(-3.8f, 0, 3.7f), 180, 1.15f);
            LoadModel("RelayBench", new Vector3(3.6f, 0, 3.7f), 180, 1.15f);
            Piece("Storage shelves", new Vector3(-5.6f, 1.1f, -1), new Vector3(0.72f, 2.2f, 2.4f), metal);
            for (int i = 0; i < 5; i++)
                Piece("Shelf lip", new Vector3(-5.21f, 0.28f + (0.39f * i), -1), new Vector3(0.12f, 0.06f, 2.35f), cream, false);
            LoadModel("UtilityPickup", new Vector3(11.25f, 0, 0), 95, 1.0f);
            LoadModel("CoastalFir", new Vector3(16, 0, -4.5f), 45, 1.06f);
            LoadModel("CoastalFir", new Vector3(16, 0, 4.9f), 100, 1.14f);

            SupplyAt("filter", Supply.Filter, new Vector3(-3.1f, 1.09f, 0.35f), green, cream);
            SupplyAt("power cell", Supply.Cell, new Vector3(3.13f, 1.09f, 0.35f), orange, cream);

            GameObject delivery = Piece("Dispatch locker", new Vector3(0, 0.86f, 4.35f), new Vector3(1.2f, 1.75f, 0.67f), metal);
            delivery.AddComponent<YardObject>().ConfigureLocker();
            Piece("Locker indicator", new Vector3(0, 1.37f, 3.995f), new Vector3(0.56f, 0.13f, 0.03f), green, false);
            Piece("Dispatch path stripe", new Vector3(0, 0.014f, 2.45f), new Vector3(0.31f, 0.02f, 2.05f), cream, false);

            var sun = new GameObject("Afternoon sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color32(255, 225, 180, 255);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(32, -100, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.46f, 0.49f);
            foreach (float position in new[] { -3.0f, 2.8f })
            {
                Piece("Ceiling light", new Vector3(0, 3.013f, position), new Vector3(4.15f, 0.055f, 0.16f), cream, false);
                var light = new GameObject("Warm overhead fill").AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 7.4f;
                light.intensity = 1.25f;
                light.color = new Color32(255, 224, 175, 255);
                light.transform.position = new Vector3(0, 2.90f, position);
            }

            GameObject player = new GameObject("Player");
            player.layer = 2;
            player.transform.position = new Vector3(0, 0.07f, -3.9f);
            var body = player.AddComponent<CharacterController>();
            body.height = 1.78f;
            body.radius = 0.29f;
            body.center = new Vector3(0, 0.89f, 0);
            body.stepOffset = 0.25f;
            var camera = new GameObject("Eye").AddComponent<Camera>();
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0, 1.63f, 0);
            camera.fieldOfView = 68;
            camera.farClipPlane = 80;
            camera.nearClipPlane = 0.065f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(154, 187, 202, 255);
            camera.tag = "MainCamera";
            player.AddComponent<YardPlayer>().Configure(camera);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new BuildFailedException("Writing the generated yard scene failed.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            string[] dependencies = AssetDatabase.GetDependencies(ScenePath, true);
            int models = dependencies.Count(path => path.EndsWith(".asset", StringComparison.Ordinal) &&
                AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Mesh));
            if (models < 10 || player.GetComponent<CharacterController>() == null ||
                UnityEngine.Object.FindObjectsOfType<YardObject>().Length != 3)
                throw new BuildFailedException("The scene is missing model or gameplay references.");
            Debug.Log("DISPATCH_YARD_VALIDATED: " + models + " mesh dependencies and three interactable objects.");
        }

        public static void ExportIOS()
        {
            GenerateAndValidate();
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new BuildFailedException("Install the iOS Build Support module for Unity 2022.3.62f2.");

            PlayerSettings.companyName = "Nightshift Market";
            PlayerSettings.productName = "Dispatch Yard";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, "com.nightshiftmarket.dispatchyard");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });
            PlayerSettings.SetArchitecture(BuildTargetGroup.iOS, 1);

            string destination = ReadArgument("-customBuildPath") ?? ReadArgument("-yardExportPath") ?? "Build/iOS";
            Directory.CreateDirectory(Path.GetFullPath(destination));
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = BuildTarget.iOS,
                locationPathName = destination,
                options = BuildOptions.StrictMode
            });
            if (build.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Unity iOS export: " + build.summary.result + ".");
            if (!File.Exists(Path.Combine(destination, "Unity-iPhone.xcodeproj", "project.pbxproj")))
                throw new BuildFailedException("Unity reported success without the expected Xcode project.");
            Debug.Log("DISPATCH_YARD_XCODE_EXPORTED: " + Path.GetFullPath(destination));
        }

        private static void RequireEditor()
        {
            if (!string.Equals(Application.unityVersion, "2022.3.62f2", StringComparison.Ordinal))
                throw new BuildFailedException("This project requires Unity 2022.3.62f2, got " + Application.unityVersion + ".");
        }

        private static string ReadArgument(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        private static GameObject Piece(string name, Vector3 position, Vector3 scale, Material surface, bool collider = true)
        {
            var result = GameObject.CreatePrimitive(PrimitiveType.Cube);
            result.name = name;
            result.transform.position = position;
            result.transform.localScale = scale;
            result.GetComponent<MeshRenderer>().sharedMaterial = surface;
            if (!collider) UnityEngine.Object.DestroyImmediate(result.GetComponent<BoxCollider>());
            return result;
        }

        private static void SupplyAt(string name, Supply item, Vector3 position, Material highlight, Material trim)
        {
            Piece(name + " stand", new Vector3(position.x, 0.43f, position.z), new Vector3(0.68f, 0.86f, 0.72f), trim);
            var supply = Piece(name, position, new Vector3(0.45f, 0.40f, 0.43f), highlight);
            supply.AddComponent<YardObject>().ConfigurePickup(item, name);
        }

        private static Material MakeMaterial(string name, Color color, float metallic = 0, float gloss = 0.28f)
        {
            string path = OutputAssets + "/" + name + ".mat";
            var cached = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (cached != null) return cached;
            var material = new Material(Shader.Find("Standard")) { color = color, name = name };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", gloss);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void LoadModel(string name, Vector3 position, float yaw, float scale)
        {
            string sourcePath = "Assets/YardModels/" + name + ".json";
            TextAsset source = AssetDatabase.LoadAssetAtPath<TextAsset>(sourcePath);
            if (source == null) throw new BuildFailedException("Asset import did not produce a TextAsset: " + sourcePath);
            SurfaceList model = JsonUtility.FromJson<SurfaceList>("{\"surfaces\":" + source.text + "}");
            if (model?.surfaces == null || model.surfaces.Length == 0)
                throw new BuildFailedException("Model has no mesh surfaces: " + sourcePath);
            GameObject parent = new GameObject(name);
            parent.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            parent.transform.localScale = Vector3.one * scale;

            for (int i = 0; i < model.surfaces.Length; i++)
            {
                Surface s = model.surfaces[i];
                if (s.points == null || s.normals == null || s.indices == null || s.color == null
                    || s.points.Length == 0 || s.points.Length % 3 != 0 || s.normals.Length != s.points.Length
                    || s.indices.Length == 0 || s.indices.Length % 3 != 0 || s.color.Length != 3
                    || s.indices.Any(n => n < 0 || n >= s.points.Length / 3))
                    throw new BuildFailedException("Invalid mesh data in " + sourcePath + ", surface " + i + ".");

                string key = name + "-" + i;
                string meshPath = OutputAssets + "/" + key + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (mesh == null)
                {
                    mesh = new Mesh { name = key, indexFormat = s.points.Length / 3 > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.vertices = ToUnity(s.points);
                    mesh.normals = ToUnity(s.normals);
                    int[] faces = (int[])s.indices.Clone();
                    for (int j = 0; j < faces.Length; j += 3)
                        (faces[j + 1], faces[j + 2]) = (faces[j + 2], faces[j + 1]);
                    mesh.triangles = faces;
                    mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, meshPath);
                }

                var node = new GameObject(s.slot);
                node.transform.SetParent(parent.transform, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                node.AddComponent<MeshRenderer>().sharedMaterial = MakeMaterial(key,
                    new Color(s.color[0], s.color[1], s.color[2]), s.metal * 0.55f, 1 - s.rough);
            }
            if (name == "RelayBench")
            {
                var obstacle = parent.AddComponent<BoxCollider>();
                obstacle.center = new Vector3(0, 0.78f, 0);
                obstacle.size = new Vector3(1.93f, 1.55f, 0.89f);
            }
        }

        private static Vector3[] ToUnity(float[] data)
        {
            var vertices = new Vector3[data.Length / 3];
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = new Vector3(data[i * 3], data[i * 3 + 1], -data[i * 3 + 2]);
            return vertices;
        }
    }
}
