using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

[InitializeOnLoad]
internal static class CodexBreakerWallCheck
{
    const string Result = "Temp/CodexBreakerWallCheck.txt";
    static CodexBreakerWallCheck() => EditorApplication.delayCall += Run;

    static void Run()
    {
        if (File.Exists(Result) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Game/Section 2.unity") return;
        try
        {
            var button = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<ElectrocuteMachineButton>(true)).Single();
            var cable = (Renderer)new SerializedObject(button).FindProperty("breakerCable.renderer").objectReferenceValue;
            var extrusion = cable.GetComponent<SplineExtrude>();
            var spline = extrusion.Container.Spline;
            var transform = extrusion.Container.transform;
            Physics.SyncTransforms();
            var result = new StringBuilder($"Cable {cable.name}, radius {extrusion.Radius:F3}, knots {spline.Count}.\n");
            for (int i = 0; i < spline.Count - 1; i++)
            {
                var curve = spline.GetCurve(i);
                var contacts = new Dictionary<Collider, List<(float t, Vector3 point)>>();
                for (int j = 0; j <= 160; j++)
                {
                    float t = j / 160f;
                    var point = transform.TransformPoint((Vector3)CurveUtility.EvaluatePosition(curve, t));
                    foreach (var hit in Physics.OverlapSphere(point, extrusion.Radius + 0.015f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.name.IndexOf("wall", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!contacts.TryGetValue(hit, out var samples))
                            contacts.Add(hit, samples = new List<(float, Vector3)>());
                        samples.Add((t, point));
                    }
                }
                if (contacts.Count == 0) continue;
                result.AppendLine($"curve {i}: {transform.TransformPoint((Vector3)curve.P0):F4} {transform.TransformPoint((Vector3)curve.P1):F4} {transform.TransformPoint((Vector3)curve.P2):F4} {transform.TransformPoint((Vector3)curve.P3):F4}");
                foreach (var pair in contacts)
                {
                    var first = pair.Value.First();
                    var last = pair.Value.Last();
                    result.AppendLine($"  {pair.Key.name} bounds {pair.Key.bounds.min:F4} to {pair.Key.bounds.max:F4}, contact {first.t:F3} {first.point:F4} to {last.t:F3} {last.point:F4}");
                }
            }
            File.WriteAllText(Result, result.ToString());
        }
        catch (Exception error) { File.WriteAllText(Result, error.ToString()); }
    }
}
