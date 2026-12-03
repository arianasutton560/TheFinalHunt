using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Applies Blender-decimated LODs to the scene-matched skeleton meshes.</summary>
public static class ApplySceneCustomSkeletonLods
{
    private const string SourceMeshFolder = "Assets/ImportedModels/PerformanceLODs/SceneCustomSkeletons";
    private const string LodAssetFolder = "Assets/ImportedModels/PerformanceLODs/SceneCustomSkeletonsLOD";
    private const string CombinedName = "Skeleton_Combined";

    [MenuItem("Tools/Performance/Apply Simplified Scene Skeleton LODs")]
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogError("Open GameEnvironment before applying the simplified skeleton LODs.");
            return;
        }

        AssetDatabase.Refresh();
        var roots = scene.GetRootGameObjects()
            .SelectMany(go => go.GetComponentsInChildren<Transform>(true))
            .Where(t => t)
            .Select(t => PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject))
            .Where(root => root &&
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == "Assets/ImportedModels/sm_human_skeleton.fbx")
            .Distinct()
            .ToList();

        int updated = 0;
        foreach (var root in roots)
        {
            var original = root.transform.Find(CombinedName);
            var originalFilter = original ? original.GetComponent<MeshFilter>() : null;
            var originalRenderer = original ? original.GetComponent<MeshRenderer>() : null;
            if (!originalFilter || !originalFilter.sharedMesh || !originalRenderer)
                continue;

            string meshPath = AssetDatabase.GetAssetPath(originalFilter.sharedMesh);
            string assetName = Path.GetFileNameWithoutExtension(meshPath);
            if (!meshPath.StartsWith(SourceMeshFolder + "/") || string.IsNullOrEmpty(assetName))
            {
                Debug.LogWarning($"Skipped '{root.name}': its combined mesh is not in {SourceMeshFolder}.");
                continue;
            }

            var lodAssets = new GameObject[3];
            bool missingAsset = false;
            for (int i = 0; i < lodAssets.Length; i++)
            {
                string lodName = "LOD" + i;
                string path = $"{LodAssetFolder}/{assetName}_{lodName}.glb";
                lodAssets[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!lodAssets[i] || !lodAssets[i].GetComponentInChildren<MeshFilter>(true))
                {
                    Debug.LogError($"Missing or unimported simplified skeleton LOD: {path}. Wait for Unity to finish importing the GLB files, then run this command again.");
                    missingAsset = true;
                    break;
                }
            }
            if (missingAsset)
                continue;

            Undo.RegisterFullObjectHierarchyUndo(root, "Apply Simplified Scene Skeleton LODs");
            RemoveChild(root.transform, "Skeleton_LOD0");
            RemoveChild(root.transform, "Skeleton_LOD1");
            RemoveChild(root.transform, "Skeleton_LOD2");
            var oldGroup = root.GetComponent<LODGroup>();
            if (oldGroup)
                Undo.DestroyObjectImmediate(oldGroup);

            var lodRenderers = new Renderer[3][];
            for (int i = 0; i < lodAssets.Length; i++)
            {
                var lodRoot = (GameObject)PrefabUtility.InstantiatePrefab(lodAssets[i], root.transform);
                Undo.RegisterCreatedObjectUndo(lodRoot, "Add Simplified Skeleton LOD");
                lodRoot.name = "Skeleton_LOD" + i;
                lodRoot.transform.localPosition = Vector3.zero;
                lodRoot.transform.localRotation = Quaternion.identity;
                lodRoot.transform.localScale = Vector3.one;

                var filters = lodRoot.GetComponentsInChildren<MeshFilter>(true);
                foreach (var filter in filters)
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(filter.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(filter.gameObject, flags | StaticEditorFlags.BatchingStatic);
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (renderer)
                        renderer.sharedMaterials = originalRenderer.sharedMaterials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter.gameObject);
                }
                lodRenderers[i] = lodRoot.GetComponentsInChildren<Renderer>(true);
            }

            originalRenderer.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(originalRenderer);

            var group = Undo.AddComponent<LODGroup>(root);
            group.fadeMode = LODFadeMode.None;
            group.animateCrossFading = false;
            group.SetLODs(new[]
            {
                new LOD(0.55f, lodRenderers[0]),
                new LOD(0.20f, lodRenderers[1]),
                new LOD(0.06f, lodRenderers[2]),
                new LOD(0.005f, System.Array.Empty<Renderer>())
            });
            group.RecalculateBounds();
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            EditorUtility.SetDirty(root);
            updated++;
        }

        if (updated == 0)
        {
            Debug.LogError("No baked scene-matched skeleton instances were updated. Run the bake command first and confirm the simplified GLB files imported.");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Applied simplified 60%, 22%, and 8% skeleton LODs to {updated} scene instance(s). Save GameEnvironment before building WebGL.");
    }

    private static void RemoveChild(Transform parent, string childName)
    {
        var child = parent.Find(childName);
        if (child)
            Undo.DestroyObjectImmediate(child.gameObject);
    }
}
