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
        public readonly string lod0Path;
        public readonly float lod0Transition;
        public readonly float lod1Transition;
        public readonly float lod2Transition;
        public readonly float cullTransition;

        public LodAssetSet(
            string label,
            string sourcePath,
            string lod1Path,
            string lod2Path,
            string childPrefix,
            float lod0Transition = 0.25f,
            float lod1Transition = 0.08f,
            float lod2Transition = 0.02f,
            float cullTransition = 0.005f,
            string lod0Path = null)
        {
            this.label = label;
            this.sourcePath = sourcePath;
            this.lod1Path = lod1Path;
            this.lod2Path = lod2Path;
            this.childPrefix = childPrefix;
            this.lod0Path = lod0Path;
            this.lod0Transition = lod0Transition;
            this.lod1Transition = lod1Transition;
            this.lod2Transition = lod2Transition;
            this.cullTransition = cullTransition;
        }
    }

    private static readonly LodAssetSet[] AssetSets =
    {
        new LodAssetSet(
            "hut",
            "Assets/ImportedModels/Huts/hut.glb",
            "Assets/ImportedModels/PerformanceLODs/hut_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/hut_LOD2.glb",
            "Hut",
            0.45f,
            0.18f,
            0.06f,
            0.015f,
            "Assets/ImportedModels/PerformanceLODs/hut_LOD0.glb"),
        new LodAssetSet(
            "the hut",
            "Assets/ImportedModels/Huts/the_hut.glb",
            "Assets/ImportedModels/PerformanceLODs/the_hut_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/the_hut_LOD2.glb",
            "TheHut",
            0.25f,
            0.08f,
            0.02f,
            0.005f),
        new LodAssetSet(
            "dead body",
            "Assets/ImportedModels/DeadBody/tripo_pbr_model_9d7dafdd-b19b-451a-8a41-ad9546b5f966.fbx",
            "Assets/ImportedModels/PerformanceLODs/dead_body_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/dead_body_LOD2.glb",
            "DeadBody",
            0.65f,
            0.25f,
            0.08f,
            0.02f),
        new LodAssetSet(
            "dead dog",
            "Assets/ImportedModels/DeadDog/6eb89cdd-f2e7-4fb9-8626-35d3527d095c_0.fbx",
            "Assets/ImportedModels/PerformanceLODs/dead_dog_LOD1.glb",
            "Assets/ImportedModels/PerformanceLODs/dead_dog_LOD2.glb",
            "DeadDog",
            0.65f,
            0.25f,
            0.08f,
            0.02f)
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
            var lod0Asset = string.IsNullOrEmpty(set.lod0Path)
                ? null
                : AssetDatabase.LoadAssetAtPath<GameObject>(set.lod0Path);
            var lod1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(set.lod1Path);
            var lod2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(set.lod2Path);
            if (!source || (set.lod0Path != null && !lod0Asset) || !lod1Asset || !lod2Asset)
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
                ApplyToInstance(root, set, lod0Asset, lod1Asset, lod2Asset);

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

    [MenuItem("Tools/Performance/Restore Custom Skeletons in Open Scene")]
    public static void RestoreCustomSkeletons()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before restoring the custom skeletons.");
            return;
        }

        const string sourcePath = "Assets/ImportedModels/sm_human_skeleton.fbx";
        const string prefix = "Skeleton";
        // Snapshot targets before removing generated children. Mutating a Unity
        // hierarchy while LINQ is lazily enumerating its Transforms can leave
        // destroyed Transform references in the iterator.
        var skeletonRoots = scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<Transform>(true))
            .Where(t => t)
            .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
            .Where(instanceRoot => instanceRoot &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot) == sourcePath)
            .Distinct()
            .ToList();

        int restored = 0;
        foreach (var root in skeletonRoots)
        {
            Undo.RegisterFullObjectHierarchyUndo(root, "Restore Custom Skeleton");

            var lodGroup = root.GetComponent<LODGroup>();
            if (lodGroup)
                Undo.DestroyObjectImmediate(lodGroup);

            RemoveGeneratedChild(root.transform, prefix + "_LOD0");
            RemoveGeneratedChild(root.transform, prefix + "_LOD1");
            RemoveGeneratedChild(root.transform, prefix + "_LOD2");
            RemoveGeneratedChild(root.transform, prefix + "_Combined");

            // The merged LOD setup disabled these source renderers. Re-enable the
            // remaining source meshes so removed/repositioned scene pieces stay authoritative.
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)
                         .Where(r => !IsGeneratedLod(r.transform, root.transform)))
                renderer.enabled = true;

            EditorUtility.SetDirty(root);
            restored++;
        }

        if (restored == 0)
        {
            Debug.Log("No skeleton instances from the original FBX were found in the open scene.");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Restored {restored} custom skeleton instance(s). Save GameEnvironment to keep the changes.");
    }

    [MenuItem("Tools/Performance/Enable WebGL Static Batching for Custom Skeletons")]
    public static void EnableCustomSkeletonStaticBatching()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before enabling skeleton batching.");
            return;
        }

        const string sourcePath = "Assets/ImportedModels/sm_human_skeleton.fbx";
        var skeletonRoots = scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<Transform>(true))
            .Where(t => t)
            .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
            .Where(instanceRoot => instanceRoot &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot) == sourcePath)
            .Distinct()
            .ToList();

        int batchedMeshes = 0;
        foreach (var root in skeletonRoots)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var meshObject = filter.gameObject;
                if (IsGeneratedLod(meshObject.transform, root.transform) ||
                    !meshObject.GetComponent<MeshRenderer>())
                    continue;

                var flags = GameObjectUtility.GetStaticEditorFlags(meshObject);
                GameObjectUtility.SetStaticEditorFlags(meshObject, flags | StaticEditorFlags.BatchingStatic);
                PrefabUtility.RecordPrefabInstancePropertyModifications(meshObject);
                EditorUtility.SetDirty(meshObject);
                batchedMeshes++;
            }
        }

        if (batchedMeshes == 0)
        {
            Debug.Log("No custom skeleton mesh renderers were found in the open scene.");
            return;
        }

        // Static batching must be enabled for the target player too; this does not
        // change batching for the Editor or other build targets.
        PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.WebGL, true);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Enabled WebGL static batching for {batchedMeshes} custom skeleton meshes across {skeletonRoots.Count} instance(s). Save GameEnvironment before building.");
    }

    private static void ApplyToInstance(
        GameObject root,
        LodAssetSet set,
        GameObject lod0Asset,
        GameObject lod1Asset,
        GameObject lod2Asset)
    {
        Undo.RegisterFullObjectHierarchyUndo(root, "Apply Static Model LODs");

        // Capture original materials before removing or adding any LOD renderers.
        var sourceRenderers = root.GetComponentsInChildren<Renderer>(true)
            .Where(r => !IsGeneratedLod(r.transform, root.transform))
            .ToArray();

        var previousGroup = root.GetComponent<LODGroup>();
        if (previousGroup)
            Undo.DestroyObjectImmediate(previousGroup);

        var lod0Name = set.childPrefix + "_LOD0";
        var lod1Name = set.childPrefix + "_LOD1";
        var lod2Name = set.childPrefix + "_LOD2";
        RemoveGeneratedChild(root.transform, lod0Name);
        RemoveGeneratedChild(root.transform, lod1Name);
        RemoveGeneratedChild(root.transform, lod2Name);

        GameObject lod0 = null;
        if (lod0Asset)
        {
            lod0 = AddAlignedChild(root.transform, lod0Asset, lod0Name);
            CopySourceMaterials(sourceRenderers, root.transform, lod0.transform);
            Undo.RecordObjects(sourceRenderers, "Disable split source meshes for merged LOD0");
            foreach (var renderer in sourceRenderers)
                renderer.enabled = false;
        }

        var lod1 = AddAlignedChild(root.transform, lod1Asset, lod1Name);
        var lod2 = AddAlignedChild(root.transform, lod2Asset, lod2Name);
        CopySourceMaterials(sourceRenderers, root.transform, lod1.transform);
        CopySourceMaterials(sourceRenderers, root.transform, lod2.transform);

        var baseRenderers = lod0
            ? lod0.GetComponentsInChildren<Renderer>(true)
            : sourceRenderers.Where(r => r).ToArray();
        var group = Undo.AddComponent<LODGroup>(root);
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        group.SetLODs(new[]
        {
            new LOD(set.lod0Transition, baseRenderers),
            new LOD(set.lod1Transition, lod1.GetComponentsInChildren<Renderer>(true)),
            new LOD(set.lod2Transition, lod2.GetComponentsInChildren<Renderer>(true)),
            new LOD(set.cullTransition, System.Array.Empty<Renderer>())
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
            if (current.name.EndsWith("_LOD0") || current.name.EndsWith("_LOD1") ||
                current.name.EndsWith("_LOD2") || current.name.EndsWith("_Combined"))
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
