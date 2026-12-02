using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds generated distance LODs to the original hut instances in GameEnvironment.
/// The source hut asset is never modified; each LOD is an aligned child copy.
/// </summary>
public static class ApplyHutLods
{
    private const string SourcePath = "Assets/ImportedModels/Huts/hut.glb";
    private const string Lod1Path = "Assets/ImportedModels/Huts/hut_LOD1.glb";
    private const string Lod2Path = "Assets/ImportedModels/Huts/hut_LOD2.glb";

    [MenuItem("Tools/Performance/Apply Hut LODs to Open Scene")]
    public static void Apply()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
        var lod1Asset = AssetDatabase.LoadAssetAtPath<GameObject>(Lod1Path);
        var lod2Asset = AssetDatabase.LoadAssetAtPath<GameObject>(Lod2Path);
        if (!source || !lod1Asset || !lod2Asset)
        {
            Debug.LogError("Hut LOD assets are missing. Wait for Unity to import the GLBs, then run this command again.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before applying the hut LODs.");
            return;
        }

        var roots = scene.GetRootGameObjects();
        var targets = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
            .Where(instanceRoot => instanceRoot &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instanceRoot) == SourcePath)
            .Distinct()
            .ToList();
        if (targets.Count == 0)
        {
            Debug.LogError("No instances of hut.glb were found in the active scene.");
            return;
        }

        foreach (var root in targets)
        {
            Undo.RegisterFullObjectHierarchyUndo(root, "Apply Hut LODs");
            var previousGroup = root.GetComponent<LODGroup>();
            if (previousGroup)
                Undo.DestroyObjectImmediate(previousGroup);

            RemoveGeneratedChild(root.transform, "Hut_LOD1");
            RemoveGeneratedChild(root.transform, "Hut_LOD2");

            var lod1 = AddAlignedChild(root.transform, lod1Asset, "Hut_LOD1");
            var lod2 = AddAlignedChild(root.transform, lod2Asset, "Hut_LOD2");
            CopySourceMaterials(root.transform, lod1.transform);
            CopySourceMaterials(root.transform, lod2.transform);

            var baseRenderers = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => !IsGeneratedLod(r.transform, root.transform))
                .ToArray();
            var lod1Renderers = lod1.GetComponentsInChildren<Renderer>(true);
            var lod2Renderers = lod2.GetComponentsInChildren<Renderer>(true);
            var group = Undo.AddComponent<LODGroup>(root);
            group.fadeMode = LODFadeMode.None;
            group.animateCrossFading = false;
            group.SetLODs(new[]
            {
                new LOD(0.25f, baseRenderers),
                new LOD(0.08f, lod1Renderers),
                new LOD(0.02f, lod2Renderers),
                new LOD(0.005f, System.Array.Empty<Renderer>())
            });
            group.RecalculateBounds();
            EditorUtility.SetDirty(root);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Applied three-level hut LODs to {targets.Count} original hut instances. Save the scene to keep the changes.");
    }

    private static GameObject AddAlignedChild(Transform parent, GameObject asset, string childName)
    {
        var child = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        Undo.RegisterCreatedObjectUndo(child, "Add Hut LOD");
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

    private static void CopySourceMaterials(Transform sourceRoot, Transform lodRoot)
    {
        var sourceRenderers = sourceRoot.GetComponentsInChildren<Renderer>(true)
            .Where(r => !IsGeneratedLod(r.transform, sourceRoot))
            .ToDictionary(r => RelativePath(sourceRoot, r.transform));

        foreach (var renderer in lodRoot.GetComponentsInChildren<Renderer>(true))
        {
            var path = RelativePath(lodRoot, renderer.transform);
            if (sourceRenderers.TryGetValue(path, out var sourceRenderer))
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
        }
    }

    private static string RelativePath(Transform root, Transform item)
    {
        var parts = new Stack<string>();
        for (var current = item; current && current != root; current = current.parent)
            parts.Push(current.name);
        return string.Join("/", parts);
    }

    private static bool IsGeneratedLod(Transform item, Transform root)
    {
        for (var current = item; current && current != root; current = current.parent)
            if (current.name == "Hut_LOD1" || current.name == "Hut_LOD2")
                return true;
        return false;
    }
}
