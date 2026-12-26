using System;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Measured per-car finish profiles. Only the three exact authored El
    // Camino materials can be changed; shared HDRP and Mesa remain untouched.
    public static class ElCaminoFinish
    {
        public enum Profile { Authored,Balanced,EnvironmentReflection,ClearEnvironmentReflection }
        // Same-camera RTX2060 QA: the warm broken-reflection pixels in the
        // fixed door ROI fell 2146 -> 1 with environment-only paint reflection.
        public const Profile ProductionProfile=Profile.ClearEnvironmentReflection;
        public static bool IsTarget(string name)=>name is "JEC_Body_BlackPaint" or "JEC_Body_RedStripe" or "JEC_Body_Glass";

        public static void Apply(Material mat,Profile profile)
        {
            if(!mat||!IsTarget(mat.name))return;
            bool authored=profile==Profile.Authored,clear=profile==Profile.ClearEnvironmentReflection;
            if(mat.name=="JEC_Body_Glass")
            {
                Require(mat,"_BaseColor");Require(mat,"_EnableBlendModePreserveSpecularLighting");
                // Bright diffuse tint gave milky windows outdoors even when
                // alpha/specular was reduced. Neutral dark tint represents thin
                // low-diffuse car glazing; preserve the real glass mesh/reflection.
                ColorUtility.TryParseHtmlString(clear?"#242F32":"#B3C5C1",out var tint);
                tint.a=authored?.16f:.11f;
                mat.SetColor("_BaseColor",tint);
                mat.SetFloat("_EnableBlendModePreserveSpecularLighting",authored?1:0);
            }
            else
            {
                Require(mat,"_Smoothness");Require(mat,"_CoatMask");Require(mat,"_ReceivesSSR");
                bool black=mat.name=="JEC_Body_BlackPaint";
                // Still glossy lacquer with clear coat and environment/sky
                // reflection; no global quality cut or other vehicle change.
                mat.SetFloat("_Smoothness",authored?(black?.82f:.75f):(black?.76f:.70f));
                mat.SetFloat("_CoatMask",authored?(black?.72f:.58f):(black?.58f:.45f));
                bool environment=profile==Profile.EnvironmentReflection||clear;
                mat.SetFloat("_ReceivesSSR",environment?0:1);
            }
            if(!HDMaterial.ValidateMaterial(mat))throw new InvalidOperationException("HDRP rejected El Camino material "+mat.name);
        }

        static void Require(Material mat,string property)
        {
            if(!mat.HasProperty(property))throw new InvalidOperationException(mat.name+" missing HDRP finish property "+property);
        }
    }
}
