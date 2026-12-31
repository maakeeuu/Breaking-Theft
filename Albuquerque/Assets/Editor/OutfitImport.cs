using System;
using UnityEditor;
using UnityEngine;

namespace ABQ
{
    // Match the native torso's deformation frames. Blender's bone roll and
    // Unity's procedural DEF joint rotations use different rest conventions.
    internal sealed class OutfitImport : AssetPostprocessor
    {
        const string Vest="Assets/Game/Resources/StreetLife/FieldVest.fbx";
        [MenuItem("ABQ/Clothing/Refresh vest binding")]
        public static void Refresh()=>AssetDatabase.ImportAsset(Vest,ImportAssetOptions.ForceUpdate);
        void OnPreprocessModel()
        {
            if(assetPath!=Vest)return;
            var model=(ModelImporter)assetImporter;
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.importAnimation=false;
            model.importCameras=false;
            model.importLights=false;
            model.animationType=ModelImporterAnimationType.Generic;
            model.importNormals=ModelImporterNormals.Import;
            model.importTangents=ModelImporterTangents.CalculateMikk;
            model.optimizeGameObjects=false;
        }

        void OnPostprocessModel(GameObject garment)
        {
            if(assetPath!=Vest)return;
            const string source="Assets/Actor/Walter.fbx";
            context.DependsOnArtifact(source);
            var wearer=AssetDatabase.LoadAssetAtPath<GameObject>(source);
            // On a fresh checkout Unity can schedule both FBX files in parallel.
            // DependsOnArtifact reruns the importer when the donor is ready.
            if(!wearer)return;
            var shirt=Array.Find(wearer.GetComponentsInChildren<SkinnedMeshRenderer>(true),s=>s.name=="Shirt body");
            var skin=garment.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(!shirt || !skin)throw new InvalidOperationException("Missing fitted shirt or garment");
            var original=shirt.bones;
            var basis=shirt.sharedMesh.bindposes;
            var world=shirt.transform.worldToLocalMatrix*wearer.transform.localToWorldMatrix*
                garment.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
            var joints=skin.bones;
            var weights=skin.sharedMesh.boneWeights;
            var remap=new int[joints.Length];
            Array.Fill(remap,-1);
            var used=new bool[joints.Length];
            foreach(var w in weights)
            {
                if(w.weight0>0)used[w.boneIndex0]=true;
                if(w.weight1>0)used[w.boneIndex1]=true;
                if(w.weight2>0)used[w.boneIndex2]=true;
                if(w.weight3>0)used[w.boneIndex3]=true;
            }
            int count=0;
            foreach(bool present in used)if(present)count++;
            var rest=new Matrix4x4[count];
            var palette=new Transform[count];
            int slot=0;
            for(int i=0;i<joints.Length;i++)
            {
                if(!used[i])continue;
                string key=joints[i].name;
                int index=Array.FindIndex(original,b=>b && b.name==key);
                if(index<0)throw new InvalidOperationException("Unmatched vest joint "+key);
                remap[i]=slot;palette[slot]=joints[i];
                rest[slot++]=basis[index]*world;
            }
            for(int i=0;i<weights.Length;i++)
            {
                var w=weights[i];
                w.boneIndex0=w.weight0>0?remap[w.boneIndex0]:0;
                w.boneIndex1=w.weight1>0?remap[w.boneIndex1]:0;
                w.boneIndex2=w.weight2>0?remap[w.boneIndex2]:0;
                w.boneIndex3=w.weight3>0?remap[w.boneIndex3]:0;
                weights[i]=w;
            }
            skin.sharedMesh.bindposes=rest;
            skin.sharedMesh.boneWeights=weights;
            skin.bones=palette;
            Debug.Log($"ABQ CLOTH fitted {rest.Length} joints, {skin.sharedMesh.vertexCount} vertices.");
        }
    }
}
