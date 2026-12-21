using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The FBX contains the sculpted rest normals. Unity's recalculated blend-shape
// normals can flip at narrow triangles around the brow and mouth. Transport the
// rest frame by the change of the surface instead of mixing smoothing conventions.
public sealed class JesseFaceImport : AssetPostprocessor
{
    void OnPostprocessModel(GameObject model)
    {
        if (assetPath != "Assets/Actor/Jesse.fbx") return;
        foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = renderer.sharedMesh;
            if (mesh.GetBlendShapeIndex("JPFocus") < 0) continue;
            RebuildFrames(mesh, renderer.name.EndsWith("Expression"));
        }
    }

    static Vector3[] Surface(Vector3[] vertices, int[] triangles, Vector3[] offset = null)
    {
        // Work in millimetres. Cross products in square metres are smaller than
        // Vector3.Normalize's epsilon around the eyelid and lip margins.
        var sums = new Vector3[vertices.Length];
        Vector3 Position(int i) => (vertices[i] + (offset == null ? Vector3.zero : offset[i])) * 1000f;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
            var p = Position(a);
            var area = Vector3.Cross(Position(b) - p, Position(c) - p);
            sums[a] += area;
            sums[b] += area;
            sums[c] += area;
        }
        for (int i = 0; i < sums.Length; i++) sums[i].Normalize();
        return sums;
    }

    static void RebuildFrames(Mesh mesh, bool strands)
    {
        var shapes = new List<(string name, float weight, Vector3[] offset)>();
        for (int i = 0; i < mesh.blendShapeCount; ++i)
        {
            if (mesh.GetBlendShapeFrameCount(i) != 1)
                throw new InvalidDataException($"Expected one frame for {mesh.GetBlendShapeName(i)} on {mesh.name}");
            var delta = new Vector3[mesh.vertexCount];
            mesh.GetBlendShapeFrameVertices(i, 0, delta, null, null);
            shapes.Add((mesh.GetBlendShapeName(i), mesh.GetBlendShapeFrameWeight(i, 0), delta));
        }

        var points = mesh.vertices;
        var triangles = mesh.triangles;
        var normals = mesh.normals;
        var tangents = mesh.tangents;
        var rest = strands ? null : Surface(points, triangles);
        mesh.ClearBlendShapes();
        foreach (var shape in shapes)
        {
            // Fibres follow the roots almost rigidly. Their UVs do not define
            // a tangent field, so keep the original frame on these fine tubes.
            if (strands)
            {
                mesh.AddBlendShapeFrame(shape.name, shape.weight, shape.offset, null, null);
                continue;
            }
            var posed = Surface(points, triangles, shape.offset);
            var dn = new Vector3[points.Length];
            var dt = new Vector3[points.Length];
            for (int i = 0; i < points.Length; ++i)
            {
                float dot = Vector3.Dot(rest[i], posed[i]);
                if (dot <= 0f || dot >= .9999999f) continue;
                var rotation = Quaternion.FromToRotation(rest[i], posed[i]);
                dn[i] = rotation * normals[i] - normals[i];
                Vector3 tangent = tangents[i];
                dt[i] = rotation * tangent - tangent;
            }
            mesh.AddBlendShapeFrame(shape.name, shape.weight, shape.offset, dn, dt);
        }
    }
}
