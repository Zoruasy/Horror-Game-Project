using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class ApplyBenchMaterialOnce
{
    const string Folder = "Assets/Props/Prop Prefabs/Bench/";
    const string Report = "C:/Users/britt/Documents/Codex/2026-12-01/hoek-x20/bench-material-result.txt";

    [InitializeOnLoadMethod]
    static void Schedule() => EditorApplication.delayCall += Apply;

    static void Apply()
    {
        if (File.Exists(Report) || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        GameObject root = null;
        try
        {
            string path = Folder + "Prefab_bench.prefab";
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Materials/bench uv unwrap texture.mat");
            if (!material || !material.GetTexture("_BaseMap"))
                throw new InvalidOperationException("Bench material or base map missing.");
            root = PrefabUtility.LoadPrefabContents(path);
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("No bench mesh renderers.");
            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                if (slots.Length == 0)
                    slots = new Material[1];
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = material;
                renderer.sharedMaterials = slots;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved)
                throw new IOException("Could not save bench prefab.");
            File.WriteAllText(Report, $"Applied material to {renderers.Length} bench renderers.");
        }
        catch (Exception exception)
        {
            File.WriteAllText(Report, exception.ToString());
        }
        finally
        {
            if (root)
                PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
