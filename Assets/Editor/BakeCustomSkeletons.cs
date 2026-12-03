using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Combines the surviving meshes in edited skeleton prefab instances. The mesh
/// assets are shared when instances have the same surviving pieces and layout.
/// </summary>
public static class BakeCustomSkeletons
{
    private const string SourcePath = "Assets/ImportedModels/sm_human_skeleton.fbx";
    private const string OutputFolder = "Assets/ImportedModels/PerformanceLODs/SceneCustomSkeletons";
    private const string CombinedName = "Skeleton_Combined";

    [MenuItem("Tools/Performance/Bake Edited Skeleton Pieces into Shared Meshes")]
    public static void Bake()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before baking the edited skeletons.");
            return;
        }

        var roots = scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<Transform>(true))
            .Where(t => t)
            .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
            .Where(root => root && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == SourcePath)
            .Distinct()
            .ToList();

        EnsureOutputFolder();
        var sharedMeshes = new Dictionary<string, Mesh>();
        int bakedInstances = 0;
        int sourceRendererCount = 0;

        foreach (var root in roots)
        {
            Undo.RegisterFullObjectHierarchyUndo(root, "Bake Edited Skeleton Pieces");
            RemoveGeneratedChild(root.transform, "Skeleton_LOD0");
            RemoveGeneratedChild(root.transform, "Skeleton_LOD1");
            RemoveGeneratedChild(root.transform, "Skeleton_LOD2");
            RemoveGeneratedChild(root.transform, CombinedName);

            var oldLodGroup = root.GetComponent<LODGroup>();
            if (oldLodGroup)
                Undo.DestroyObjectImmediate(oldLodGroup);

            // Previous merged LODs disabled all source renderers. The source
            // hierarchy now contains only the parts that remain in this instance.
            var sourceRenderers = root.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => !IsGenerated(r.transform, root.transform))
                .ToArray();
            foreach (var renderer in sourceRenderers)
                renderer.enabled = true;

            var candidates = sourceRenderers
                .Where(r => r.gameObject.activeInHierarchy && r.enabled)
                .Select(r => new SourceMesh(r, r.GetComponent<MeshFilter>()))
                .Where(item => item.filter && item.filter.sharedMesh)
                .ToArray();
            if (candidates.Length == 0)
                continue;

            // A single combined renderer cannot preserve per-piece baked lightmaps
            // or different Unity layers. Leave such an instance untouched.
            if (candidates.Any(item => item.renderer.lightmapIndex >= 0) ||
                candidates.Select(item => item.renderer.gameObject.layer).Distinct().Count() != 1)
            {
                Debug.LogWarning($"Skipped '{root.name}': its pieces use different layers or baked lightmaps.");
                continue;
            }

            string signature = MakeSignature(root.transform, candidates);
            if (!sharedMeshes.TryGetValue(signature, out var combinedMesh))
            {
                string assetPath = $"{OutputFolder}/Skeleton_{signature}.asset";
                combinedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                if (!combinedMesh)
                {
                    combinedMesh = CombineMeshes(root.transform, candidates, root.name);
                    if (!combinedMesh)
                        continue;
                    AssetDatabase.CreateAsset(combinedMesh, assetPath);
                }
                sharedMeshes.Add(signature, combinedMesh);
            }

            var combinedObject = new GameObject(CombinedName);
            Undo.RegisterCreatedObjectUndo(combinedObject, "Create Combined Skeleton Mesh");
            combinedObject.transform.SetParent(root.transform, false);
            combinedObject.layer = candidates[0].renderer.gameObject.layer;
            var combinedFilter = Undo.AddComponent<MeshFilter>(combinedObject);
            combinedFilter.sharedMesh = combinedMesh;
            var combinedRenderer = Undo.AddComponent<MeshRenderer>(combinedObject);
            combinedRenderer.sharedMaterials = GetMaterialsInSignatureOrder(candidates);
            CopyRendererSettings(candidates[0].renderer, combinedRenderer);

            GameObjectUtility.SetStaticEditorFlags(combinedObject, StaticEditorFlags.BatchingStatic);
            foreach (var renderer in candidates.Select(item => item.renderer))
            {
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            EditorUtility.SetDirty(root);
            sourceRendererCount += candidates.Length;
            bakedInstances++;
        }

        if (bakedInstances == 0)
        {
            Debug.LogWarning("No custom skeleton instances were baked. Check the Console for any skipped instances.");
            return;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Baked {bakedInstances} edited skeleton instance(s) from {sourceRendererCount} source renderers into {sharedMeshes.Count} shared mesh asset(s). Save GameEnvironment, then build WebGL again.");
    }

    private sealed class SourceMesh
    {
        public readonly MeshRenderer renderer;
        public readonly MeshFilter filter;

        public SourceMesh(MeshRenderer renderer, MeshFilter filter)
        {
            this.renderer = renderer;
            this.filter = filter;
        }
    }

    private static Mesh CombineMeshes(Transform root, SourceMesh[] sources, string meshName)
    {
        var materials = new List<Material>();
        var combinesByMaterial = new List<List<CombineInstance>>();

        foreach (var source in sources)
        {
            var mesh = source.filter.sharedMesh;
            var sourceMaterials = source.renderer.sharedMaterials;
            var matrix = RelativeMatrix(root, source.filter.transform);
            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
            {
                var material = sourceMaterials.Length == 0
                    ? null
                    : sourceMaterials[Mathf.Min(subMesh, sourceMaterials.Length - 1)];
                int materialIndex = materials.FindIndex(existing => existing == material);
                if (materialIndex < 0)
                {
                    materialIndex = materials.Count;
                    materials.Add(material);
                    combinesByMaterial.Add(new List<CombineInstance>());
                }

                combinesByMaterial[materialIndex].Add(new CombineInstance
                {
                    mesh = mesh,
                    subMeshIndex = subMesh,
                    transform = matrix
                });
            }
        }

        var materialMeshes = new List<Mesh>();
        try
        {
            foreach (var combines in combinesByMaterial)
            {
                var materialMesh = new Mesh
                {
                    name = meshName + "_MaterialPart",
                    indexFormat = IndexFormat.UInt32
                };
                materialMesh.CombineMeshes(combines.ToArray(), true, true, false);
                materialMeshes.Add(materialMesh);
            }

            var finalMesh = new Mesh
            {
                name = meshName + "_SceneEditedCombined",
                indexFormat = IndexFormat.UInt32
            };
            var materialCombines = materialMeshes.Select(mesh => new CombineInstance
            {
                mesh = mesh,
                subMeshIndex = 0,
                transform = Matrix4x4.identity
            }).ToArray();
            finalMesh.CombineMeshes(materialCombines, false, false, false);
            finalMesh.RecalculateBounds();
            return finalMesh;
        }
        finally
        {
            foreach (var mesh in materialMeshes)
                UnityEngine.Object.DestroyImmediate(mesh);
        }
    }

    private static string MakeSignature(Transform root, SourceMesh[] sources)
    {
        var builder = new StringBuilder(8192);
        builder.Append(AssetDatabase.GetAssetDependencyHash(SourcePath)).Append('|');
        foreach (var source in sources.OrderBy(item => RelativePath(root, item.filter.transform), StringComparer.Ordinal))
        {
            builder.Append(RelativePath(root, source.filter.transform)).Append('|');
            builder.Append(GlobalObjectId.GetGlobalObjectIdSlow(source.filter.sharedMesh)).Append('|');
            builder.Append(source.filter.sharedMesh.subMeshCount).Append('|');
            foreach (var material in source.renderer.sharedMaterials)
                builder.Append(material ? GlobalObjectId.GetGlobalObjectIdSlow(material).ToString() : "null").Append('|');

            var matrix = RelativeMatrix(root, source.filter.transform);
            for (int i = 0; i < 16; i++)
                builder.Append(matrix[i].ToString("R", CultureInfo.InvariantCulture)).Append(',');
        }

        using (var sha = SHA256.Create())
        {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()));
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToLowerInvariant();
        }
    }

    private static Material[] GetMaterialsInSignatureOrder(SourceMesh[] sources)
    {
        var materials = new List<Material>();
        foreach (var source in sources)
            for (int subMesh = 0; subMesh < source.filter.sharedMesh.subMeshCount; subMesh++)
            {
                var sourceMaterials = source.renderer.sharedMaterials;
                var material = sourceMaterials.Length == 0
                    ? null
                    : sourceMaterials[Mathf.Min(subMesh, sourceMaterials.Length - 1)];
                if (!materials.Any(existing => existing == material))
                    materials.Add(material);
            }
        return materials.ToArray();
    }

    private static void CopyRendererSettings(MeshRenderer source, MeshRenderer destination)
    {
        destination.shadowCastingMode = source.shadowCastingMode;
        destination.receiveShadows = source.receiveShadows;
        destination.lightProbeUsage = source.lightProbeUsage;
        destination.reflectionProbeUsage = source.reflectionProbeUsage;
        destination.motionVectorGenerationMode = source.motionVectorGenerationMode;
        destination.renderingLayerMask = source.renderingLayerMask;
    }

    private static string RelativePath(Transform root, Transform item)
    {
        var parts = new Stack<string>();
        for (var current = item; current && current != root; current = current.parent)
            parts.Push(current.name);
        return string.Join("/", parts);
    }

    private static Matrix4x4 RelativeMatrix(Transform root, Transform item)
    {
        var path = new Stack<Transform>();
        for (var current = item; current && current != root; current = current.parent)
            path.Push(current);

        var matrix = Matrix4x4.identity;
        while (path.Count > 0)
        {
            var current = path.Pop();
            matrix *= Matrix4x4.TRS(current.localPosition, current.localRotation, current.localScale);
        }
        return matrix;
    }

    private static bool IsGenerated(Transform item, Transform root)
    {
        for (var current = item; current && current != root; current = current.parent)
            if (current.name.EndsWith("_LOD0") || current.name.EndsWith("_LOD1") ||
                current.name.EndsWith("_LOD2") || current.name == CombinedName)
                return true;
        return false;
    }

    private static void RemoveGeneratedChild(Transform root, string name)
    {
        var child = root.Find(name);
        if (child)
            Undo.DestroyObjectImmediate(child.gameObject);
    }

    private static void EnsureOutputFolder()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/ImportedModels/PerformanceLODs", "SceneCustomSkeletons");
    }
}
