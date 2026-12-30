using System;

namespace ABQ
{
    // Original dry compressor foley. Generated at install, never streamed or
    // regenerated while driving. The steady loop is spatially pitched at runtime;
    // the one-shot is discrete decaying pressure reversals, not a blow-off hiss.
    internal static class DucatiTurboSignal
    {
        internal const int Rate=48000;
        const double Tau=2*Math.PI;
        static double Sin(double cycles)=>Math.Sin(Tau*cycles);
        static double Noise(ref uint state)
        {
            state^=state<<13;state^=state>>17;state^=state<<5;
            return (state&0xffff)/32767.5-1;
        }
        static double Smooth(double x){x=Math.Max(0,Math.Min(1,x));return x*x*(3-2*x);}
        internal static float[] Whistle()
        {
            const int size=Rate*4;
            var data=new float[size];uint state=7812129;double slow=0,fast=0;
            for(int i=0;i<size;i++)
            {
                double t=(double)i/Rate;
                double n=Noise(ref state);slow+=.06*(n-slow);fast+=.42*(n-fast);
                double wobble=.07*Sin(t*2.75)+.033*Sin(t*8.25);
                double blade=Sin(1692*t+wobble)+.28*Sin(3384*t+wobble*2)+.18*Sin(2171*t+.03*Sin(6.5*t));
                double breath=.88+.065*Sin(t*3.25)+.045*Sin(t*7.75);
                double sample=.185*blade*breath + .19*(fast-slow) + .040*Sin(473*t+.10*Sin(11.25*t));
                // Sub-millisecond matching at wrap keeps periodic playback click-free.
                double seam=Smooth(Math.Min(i,size-1-i)/32.0);
                data[i]=(float)(sample*seam);
            }
            return data;
        }
        internal static float[] Flutter()
        {
            var data=new float[(int)(Rate*.76)];
            double[] start={.010,.071,.151,.244,.359,.494};
            uint state=14817329;double low=0,fast=0;
            for(int i=0;i<data.Length;i++)
            {
                double t=(double)i/Rate,n=Noise(ref state);low+=.07*(n-low);fast+=.52*(n-fast);
                double output=0;
                for(int p=0;p<start.Length;p++)
                {
                    double u=t-start[p];if(u<0||u>.115)continue;
                    double decay=Math.Exp(-u/(.032+.004*p));
                    double env=Smooth(u/.008)*decay*Smooth((.115-u)/.024)*Math.Pow(.78,p);
                    double cycles=(1520-99*p)*u-(3650-190*p)*u*u;
                    double compressed=.43*Sin(cycles+.055*Sin(93*u))+.15*Sin(cycles*1.93)+.13*Sin((276-13*p)*u-940*u*u);
                    // Each surge wave is a short puff with a pitched edge and a pause;
                    // there is no continuous broadband venting sound between the pulses.
                    output+=env*(compressed+.31*(fast-low));
                }
                data[i]=(float)(output*Smooth((data.Length-1-i)/(Rate*.018))*.81);
            }
            return data;
        }
    }
}
