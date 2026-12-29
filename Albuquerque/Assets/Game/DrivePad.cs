using System;
using UnityEngine;

namespace ABQ
{
    // Windows legacy input. Dedicated axes keep W/S from also pitching the car.
    internal static class DrivePad
    {
        static double nextScan;
        static bool sony;

        static bool SonyLayout()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if(now<nextScan)return sony;
            nextScan=now+.5;
            sony=false;
            // Steam Input can expose a virtual Xbox pad alongside the physical one.
            foreach(string name in Input.GetJoystickNames())
            {
                if(string.IsNullOrEmpty(name))continue;
                if(name.IndexOf("Xbox",StringComparison.OrdinalIgnoreCase)>=0 ||
                   name.IndexOf("XInput",StringComparison.OrdinalIgnoreCase)>=0)
                {
                    sony=false;
                    break;
                }
                if(name.EndsWith("Wireless Controller",StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("PS5 Controller",StringComparison.OrdinalIgnoreCase) ||
                   name.IndexOf("DualSense",StringComparison.OrdinalIgnoreCase)>=0 ||
                   name.IndexOf("DualShock",StringComparison.OrdinalIgnoreCase)>=0)
                    sony=true;
            }
            return sony;
        }

        internal static float Stick(float raw)=>
            Mathf.Sign(raw)*Mathf.InverseLerp(.125f,1,Mathf.Abs(raw));

        internal static float Trigger(float raw,bool signed)=>
            Mathf.InverseLerp(.03f,1,signed?(raw+1)*.5f:raw);

        static float SonyTrigger(string axis,KeyCode button)
        {
            float raw=Input.GetAxisRaw(axis);
            // A disconnected or uninitialised axis reads zero. On a connected
            // DualSense that same value means half travel, with its button down.
            if(raw==0 && !Input.GetKey(button))return 0;
            return Trigger(raw,true);
        }

        internal static void Read(out float steer,out float pitch,out float throttle,out float brake,out bool handbrake)
        {
            steer=Stick(Input.GetAxisRaw("DriveSteer"));
            pitch=Stick(Input.GetAxisRaw("DrivePitch"));
            handbrake=Input.GetKey(KeyCode.JoystickButton5);
            if(SonyLayout())
            {
                throttle=SonyTrigger("DriveR2",KeyCode.JoystickButton7);
                brake=SonyTrigger("DriveL2",KeyCode.JoystickButton6);
            }
            else
            {
                throttle=Trigger(Input.GetAxisRaw("DriveRT"),false);
                brake=Trigger(Input.GetAxisRaw("DriveLT"),false);
            }
        }

        // The opposite pedal is the service brake until the wheels stop.
        // Keep its travel if both triggers are held through a braking zone.
        internal static float Pedal(float throttle,float reverse,float speed)
        {
            if(speed>0 && reverse>0)return -reverse;
            if(speed<0 && throttle>0)return throttle;
            return throttle-reverse;
        }

        internal static void Merge(ref Vector2 axes,ref bool hand,ref float pitch,float speed)
        {
            Read(out float stick,out float nose,out float throttle,out float reverse,out bool lockRear);
            if(axes.x==0)axes.x=stick;
            if(axes.y==0)axes.y=Pedal(throttle,reverse,speed);
            if(pitch==0)pitch=nose;
            hand|=lockRear;
        }
    }
}
