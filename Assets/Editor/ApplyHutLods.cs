using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Applies static distance LODs to the original high-poly scene instances.
/// Source FBX/GLB assets remain unchanged and retain the close-up detail.
/// </summary>
public static class ApplyPerformanceLods
{
    private sealed class LodAssetSet
    {
        public readonly string label;
        public readonly string sourcePath;
        public readonly string lod1Path;
        public readonly string lod2Path;
        public readonly string childPrefix;

        public LodAssetSet(string label, string sourcePath, string lod1Path, string lod2Path, string childPrefix)
        {
            this.label = label;
            this.sourcePath = sourcePath;
            this.lod1Path = lod1Path;
            this.lod2Path = lod2Path;
            this.childPrefix = childPrefix;
        }
    }

    private static readonly LodAssetSet[] AssetSets =
    {
        new LodAssetSet(
            "hut",
            "Assets/ImportedModels/Huts/hut.glb",
            "Assets/ImportedModels/Huts/hut_LOD1.glb",
            "Assets/ImportedModels/Huts/hut_LOD2.glb",
            "Hut"),
        new LodAssetSet(
            "the hut",
            "Assets/ImportedModels/Huts/the_hut.glb",
            "Assets/ImportedModels/PerformanceLODs/the_hut_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/the_hut_LOD2.glb",
            "TheHut"),
        new LodAssetSet(
            "human skeleton",
            "Assets/ImportedModels/sm_human_skeleton.fbx",
            "Assets/ImportedModels/PerformanceLODs/skeleton_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/skeleton_LOD2.glb",
            "Skeleton"),
        new LodAssetSet(
            "dead body",
            "Assets/ImportedModels/DeadBody/tripo_pbr_model_9d7dafdd-b19b-451a-8a41-ad9546b5f966.fbx",
            "Assets/ImportedModels/PerformanceLODs/dead_body_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/dead_body_LOD2.glb",
            "DeadBody"),
        new LodAssetSet(
            "dead dog",
            "Assets/ImportedModels/DeadDog/6eb89cdd-f2e7-4fb9-8626-35d3527d095c_0.fbx",
            "Assets/ImportedModels/PerformanceLODs/dead_dog_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/dead_dog_LOD2.glb",
            "DeadDog")
    };

    [MenuItem("Tools/Performance/Apply Static Model LODs to Open Scene")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before applying the performance LODs.");
            return;
        }

        var sceneRoots = scene.GetRootGameObjects();
        int totalUpdated = 0;
        foreach (var set in AssetSets)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(set.sourcePath);
            var lod1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(set.lod1Path);
            var lod2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(set.lod2Path);
            if (!source || !lod1Asset || !lod2Asset)
            {
                Debug.LogError($"LOD assets for {set.label} are not imported yet. Wait for Unity to finish importing, then run this menu command again.");
                continue;
            }

            var targets = sceneRoots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
                .Where(instanceRoot => instanceRoot &&
                    PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot) == set.sourcePath)
                .Distinct()
                .ToList();

            foreach (var root in targets)
                ApplyToInstance(root, set, lod1Asset, lod2Asset);

            totalUpdated += targets.Count;
            Debug.Log($"Applied distance LODs to {targets.Count} {set.label} instance(s).");
        }

        if (totalUpdated == 0)
        {
            Debug.LogError("No supported model instances were found in the active scene.");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Applied distance LODs to {totalUpdated} model instances. Save GameEnvironment to keep the changes.");
    }

    private static void ApplyToInstance(GameObject root, LodAssetSet set, GameObject lod1Asset, GameObject lod2Asset)
    {
        Undo.RegisterFullObjectHierarchyUndo(root, "Apply Static Model LODs");

        // Capture original materials before removing or adding any LOD renderers.
        var sourceRenderers = root.GetComponentsInChildren<Renderer>(true)
            .Where(r => !IsGeneratedLod(r.transform, root.transform))
            .ToArray();

        var previousGroup = root.GetComponent<LODGroup>();
        if (previousGroup)
            Undo.DestroyObjectImmediate(previousGroup);

        var lod1Name = set.childPrefix + "_LOD1";
        var lod2Name = set.childPrefix + "_LOD2";
        RemoveGeneratedChild(root.transform, lod1Name);
        RemoveGeneratedChild(root.transform, lod2Name);

        var lod1 = AddAlignedChild(root.transform, lod1Asset, lod1Name);
        var lod2 = AddAlignedChild(root.transform, lod2Asset, lod2Name);
        CopySourceMaterials(sourceRenderers, root.transform, lod1.transform);
        CopySourceMaterials(sourceRenderers, root.transform, lod2.transform);

        var baseRenderers = sourceRenderers.Where(r => r).ToArray();
        var group = Undo.AddComponent<LODGroup>(root);
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        group.SetLODs(new[]
        {
            new LOD(0.25f, baseRenderers),
            new LOD(0.08f, lod1.GetComponentsInChildren<Renderer>(true)),
            new LOD(0.02f, lod2.GetComponentsInChildren<Renderer>(true)),
            new LOD(0.005f, System.Array.Empty<Renderer>())
        });
        group.RecalculateBounds();
        EditorUtility.SetDirty(root);
    }

    private static GameObject AddAlignedChild(Transform parent, GameObject asset, string childName)
    {
        var child = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        Undo.RegisterCreatedObjectUndo(child, "Add Static Model LOD");
        child.name = childName;
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        foreach (var collider in child.GetComponentsInChildren<Collider>(true))
            Undo.DestroyObjectImmediate(collider);
        return child;
    }

    private static void RemoveGeneratedChild(Transform root, string childName)
    {
        var child = root.Find(childName);
        if (child)
            Undo.DestroyObjectImmediate(child.gameObject);
    }

    private static bool IsGeneratedLod(Transform item, Transform root)
    {
        for (var current = item; current && current != root; current = current.parent)
            if (current.name.EndsWith("_LOD1") || current.name.EndsWith("_LOD2"))
                return true;
        return false;
    }

    private static void CopySourceMaterials(Renderer[] sourceRenderers, Transform sourceRoot, Transform lodRoot)
    {
        var sourceByPath = sourceRenderers.ToDictionary(r => RelativePath(sourceRoot, r.transform));
        var fallbackMaterials = sourceRenderers
            .SelectMany(r => r.sharedMaterials)
            .Where(material => material)
            .Distinct()
            .ToArray();

        foreach (var renderer in lodRoot.GetComponentsInChildren<Renderer>(true))
        {
            var path = RelativePath(lodRoot, renderer.transform);
            if (sourceByPath.TryGetValue(path, out var sourceRenderer) && sourceRenderer.sharedMaterials.Length > 0)
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
            else if (fallbackMaterials.Length > 0)
                renderer.sharedMaterials = new[] { fallbackMaterials[0] };
        }
    }

    private static string RelativePath(Transform root, Transform item)
    {
        var parts = new Stack<string>();
        for (var current = item; current && current != root; current = current.parent)
            parts.Push(current.name);
        return string.Join("/", parts);
    }
}
