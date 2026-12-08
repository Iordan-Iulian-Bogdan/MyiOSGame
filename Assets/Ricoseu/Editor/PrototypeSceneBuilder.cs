using System.Text;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace Ricoseu.EditorTools
{
    /// <summary>
    /// Builds Assets/Ricoseu/Scenes/Ricoseu.unity from the AR Mobile template scene: removes the
    /// template's place-an-object tools, adds the game, and creates the materials it uses.
    /// Re-running it rebuilds the scene from scratch.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        const string Root = "Assets/Ricoseu";
        const string ScenePath = Root + "/Scenes/Ricoseu.unity";
        const string MaterialDir = Root + "/Materials";
        const string TemplateScene = "Assets/Scenes/SampleScene.unity";
        const string OcclusionMaterial = "Assets/MobileARTemplateAssets/Materials/OcclusionMaterial.mat";

        [MenuItem("Ricoseu/Build Prototype Scene")]
        public static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new StringBuilder();
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialDir);

            var lineMaterial = TransparentUnlit("FX_Line");
            var bodyMaterial = Lit("Drone_Body", new Color(0.8f, 0.84f, 0.88f), 0.85f, 0.82f);
            var eyeMaterial = Emissive("Drone_Eye", new Color(1f, 0.68f, 0.12f));
            var coverMaterial = Lit("Cover_Gunmetal", new Color(0.2f, 0.22f, 0.24f), 0.6f, 0.45f);
            var deflectorMaterial = Lit("Deflector_Plate", new Color(0.55f, 0.62f, 0.68f), 0.9f, 0.7f);
            var occlusion = AssetDatabase.LoadAssetAtPath<Material>(OcclusionMaterial);
            if (occlusion == null) log.AppendLine("WARNING: template occlusion material not found");

            var template = EditorSceneManager.OpenScene(TemplateScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(template, ScenePath, true);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // The template's tap-to-place UI and spawner would swallow taps meant for firing.
            DestroyRoot("UI", log);
            var origin = Object.FindAnyObjectByType<XROrigin>();
            DestroyChild(origin.transform, "Camera Offset/Object Spawner", log);
            DestroyChild(origin.transform, "Camera Offset/Screen Space Ray Interactor", log);

            var planeManager = origin.GetComponent<ARPlaneManager>();
            EnsurePlaneCollider(planeManager, log);

            var camera = origin.Camera;
            var gun = camera.gameObject.AddComponent<PlayerGun>();
            var hitbox = new GameObject("Player Hitbox");
            hitbox.transform.SetParent(camera.transform, false);
            hitbox.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            var hitboxCollider = hitbox.AddComponent<SphereCollider>();
            hitboxCollider.radius = 0.2f;
            var player = hitbox.AddComponent<PlayerHealth>();
            gun.ownHitbox = hitboxCollider;

            var game = new GameObject("Ricoseu");
            var fx = game.AddComponent<FxLibrary>();
            fx.lineMaterial = lineMaterial;
            fx.droneBodyMaterial = bodyMaterial;
            fx.droneEyeMaterial = eyeMaterial;
            fx.coverMaterial = coverMaterial;
            fx.deflectorMaterial = deflectorMaterial;
            fx.occlusionMaterial = occlusion;

            var coverObject = new GameObject("Cover");
            coverObject.transform.SetParent(game.transform, false);
            var covers = coverObject.AddComponent<CoverManager>();
            covers.planeManager = planeManager;

            var manager = game.AddComponent<GameManager>();
            manager.PlayerCamera = camera;
            manager.Covers = covers;
            manager.Gun = gun;
            manager.Player = player;

            var hud = new GameObject("HUD");
            hud.transform.SetParent(game.transform, false);
            hud.AddComponent<Hud>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            log.AppendLine($"Built {ScenePath} and set it as the only scene in the build.");
            return log.ToString();
        }

        static void EnsurePlaneCollider(ARPlaneManager planeManager, StringBuilder log)
        {
            var prefab = planeManager.planePrefab;
            if (prefab == null)
            {
                log.AppendLine("WARNING: ARPlaneManager has no plane prefab");
                return;
            }
            if (prefab.GetComponent<MeshCollider>() != null)
            {
                log.AppendLine($"Plane prefab '{prefab.name}' already has a MeshCollider.");
                return;
            }
            var path = AssetDatabase.GetAssetPath(prefab);
            var contents = PrefabUtility.LoadPrefabContents(path);
            contents.AddComponent<MeshCollider>();
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            log.AppendLine($"Added a MeshCollider to plane prefab {path} so bullets bounce off detected surfaces.");
        }

        static void DestroyRoot(string name, StringBuilder log)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            Object.DestroyImmediate(go);
            log.AppendLine($"Removed template object '{name}'.");
        }

        static void DestroyChild(Transform parent, string path, StringBuilder log)
        {
            var child = parent.Find(path);
            if (child == null) return;
            Object.DestroyImmediate(child.gameObject);
            log.AppendLine($"Removed template object '{path}'.");
        }

        static Material TransparentUnlit(string name)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetColor("_BaseColor", Color.white);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Emissive(string name, Color glow)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", new Color(0.1f, 0.08f, 0.05f));
            m.SetFloat("_Smoothness", 0.9f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow * 4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material LoadOrCreate(string name, string shaderName)
        {
            var path = $"{MaterialDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException($"Shader '{shaderName}' not found");
            var material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
