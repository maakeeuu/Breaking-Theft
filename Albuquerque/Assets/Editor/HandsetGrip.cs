using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using ABQ;

// The original rig has one bone per hand. Bake a grip onto the imported
// mesh so that neither CPU-readable actor meshes nor finger IK are needed.
public sealed class HandsetGrip : AssetPostprocessor
{
    const string Shape = "Assets/Editor/HandsetGrip.bytes";
    const string RevolverShape = "Assets/Editor/LcrGrip.bytes";
    public override uint GetVersion() => 3;

    struct Sample
    {
        public Vector3 bind, position, normal;
    }

    void OnPostprocessModel(GameObject model)
    {
        bool jesse = assetPath == "Assets/Actor/Jesse.fbx";
        if (!jesse && assetPath != "Assets/Actor/Walter.fbx") return;
        string shape = jesse ? "Assets/Editor/JesseGrip.bytes" : Shape;
        context.DependsOnSourceAsset(shape);
        string steering = jesse ? "Assets/Editor/JesseWheel.bytes" : "Assets/Editor/WalterWheel.bytes";
        context.DependsOnSourceAsset(steering);
        if (!jesse) context.DependsOnSourceAsset(RevolverShape);
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.name != (jesse ? "JP_Hands" : "Tailoring")) continue;
            AddGrip(renderer.sharedMesh, shape, WalterMotion.GripName);
            if (!jesse) AddGrip(renderer.sharedMesh, RevolverShape, WalterMotion.RevolverGripName);
            AddGrip(renderer.sharedMesh, steering, WalterMotion.SteeringGrip);
            return;
        }
        throw new InvalidDataException($"No hand mesh found in {assetPath}.");
    }

    static void AddGrip(Mesh mesh, string shape, string name)
    {
        // SourceArt/Recipes/handset_grip.py stores three XYZ vectors per vertex.
        using var reader = new BinaryReader(File.OpenRead(shape));
        Vector3 Read() => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        var samples = new Sample[reader.BaseStream.Length / (9 * sizeof(float))];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = new Sample { bind = Read(), position = Read(), normal = Read() };

        // FBX reorders the mesh and splits UV seams. Match by rest position
        // within two micrometres, applying the shape to all copies of a vertex.
        const float epsilon = .000002f;
        Array.Sort(samples, (a, b) => a.bind.x.CompareTo(b.bind.x));
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var delta = new Vector3[vertices.Length];
        var deltaNormal = new Vector3[vertices.Length];
        var seen = new bool[samples.Length];
        int matched = 0;
        for (int i = 0; i < vertices.Length; i++)
        {
            var v = vertices[i];
            if (v.x < samples[0].bind.x - epsilon || v.x > samples[^1].bind.x + epsilon) continue;
            int lo = 0, hi = samples.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (samples[mid].bind.x < v.x - epsilon) lo = mid + 1;
                else hi = mid;
            }
            for (int j = lo; j < samples.Length && samples[j].bind.x <= v.x + epsilon; j++)
            {
                var sample = samples[j];
                if ((v - sample.bind).sqrMagnitude > epsilon * epsilon) continue;
                delta[i] = sample.position - v;
                deltaNormal[i] = sample.normal - normals[i];
                if (!seen[j]) matched++;
                seen[j] = true;
                break;
            }
        }
        if (matched != samples.Length)
            throw new InvalidDataException($"{name} matched {matched}/{samples.Length} vertices. Regenerate it against the current {mesh.name} mesh.");
        mesh.AddBlendShapeFrame(name, 100f, delta, deltaNormal, null);
        if (name == WalterMotion.SteeringGrip)
        {
            // The authored wheel shape curls both hands. The phone shape curls only
            // the right. Reuse the exact left-hand deltas on the imported mesh so
            // we can keep that hand gripping the wheel without stacking right grips.
            // These rigs' left-hand bind positions are x < 0 (over 21 cm from zero).
            for (int i = 0; i < vertices.Length; i++)
                if (vertices[i].x >= 0) delta[i] = deltaNormal[i] = Vector3.zero;
            mesh.AddBlendShapeFrame(WalterMotion.LeftSteeringGrip, 100f, delta, deltaNormal, null);
        }
        string label = name == WalterMotion.GripName ? "handset" : name == WalterMotion.SteeringGrip ? "wheel" : "LCR";
        Debug.Log($"ABQ {label} grip: {matched} source vertices on {mesh.name}.");
    }
}
