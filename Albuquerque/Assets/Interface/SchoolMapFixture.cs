#if UNITY_EDITOR
using System;
using UnityEngine;
namespace ABQ {
    public sealed partial class PauseMenu {
        public static void CheckSchoolMapLocations() {
            var centre=CityBuildings.SchoolCentre;int n=0;
            foreach(var p in new[]{centre+new Vector3(-6,1,-9),centre+new Vector3(19,1,-36),centre+new Vector3(-12,0,-51),centre+new Vector3(0,0,31)}){
                if(MapLocationAt(p)!="Школа Уолтера" || MapLocationSplash(p,true).title!="Школа Уолтера")throw new InvalidOperationException("Map school location labelled "+MapLocationAt(p));n++;}
            foreach(var p in new[]{centre+new Vector3(0,0,40),centre+new Vector3(42,0,28),centre+new Vector3(-34,0,18)}){
                if(MapLocationAt(p)=="Школа Уолтера")throw new InvalidOperationException("School label spilled onto the road or desert");n++;}
            if(Array.FindAll(MapBuildings,b=>b.label=="Школа Уолтера").Length!=1)throw new InvalidOperationException("Atlas needs one school label");
            foreach(var station in new[]{new Vector3(110,-.039f,-.7f),new Vector3(-10730,-.039f,-3830f),new Vector3(-1410,-.039f,-1775f),new Vector3(-12118,-.039f,-11128f)}){
                if(MapLocationAt(station)!="Sol Mesa" || MapLocationSplash(station+new Vector3(0,0,10),true).title!="Sol Mesa")throw new InvalidOperationException("Map fuel station labelled "+MapLocationAt(station));
                if(MapLocationAt(station+new Vector3(23,0,0))=="Sol Mesa")throw new InvalidOperationException("Station parcel spills onto neighbouring desert");n+=2;}
            if(Array.FindAll(MapBuildings,b=>b.label=="Sol Mesa").Length!=4)throw new InvalidOperationException("Atlas needs four station labels");
            Debug.Log("ABQ SCHOOL MAP PASS "+(n+2)+" school and fuel station atlas, room and outside labels");
        }
    }
}
#endif
