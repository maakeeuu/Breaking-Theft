using System;

namespace ABQ
{
    // Values 0..2 are already stored in existing profiles.
    internal enum UpscalerBackend : byte { NativeFullResolution, DLSS, FSR2, FSR3, FSR4, FSR1 }

    internal static class UpscalerPolicy
    {
        static readonly UpscalerBackend[] Order = { UpscalerBackend.NativeFullResolution, UpscalerBackend.DLSS,
            UpscalerBackend.FSR4, UpscalerBackend.FSR3, UpscalerBackend.FSR2, UpscalerBackend.FSR1 };

        internal static bool IsTemporalFsr(UpscalerBackend choice) =>
            choice == UpscalerBackend.FSR2 || choice == UpscalerBackend.FSR3 || choice == UpscalerBackend.FSR4;

        // Native AMD context transitions crashed on NVIDIA/D3D12 even with a debounce.
        internal static bool RequiresRestart(bool nvidiaDx12, UpscalerBackend active, UpscalerBackend requested) =>
            nvidiaDx12 && active != requested && (IsTemporalFsr(active) || IsTemporalFsr(requested));

        internal static bool NeedsBootGuard(bool nvidiaDx12, UpscalerBackend requested) =>
            nvidiaDx12 && IsTemporalFsr(requested);

        internal static bool RecoverFromBootAttempt(bool nvidiaDx12, UpscalerBackend requested, int attempt) =>
            NeedsBootGuard(nvidiaDx12, requested) && attempt == (int)requested;

        internal static UpscalerBackend Next(UpscalerBackend from, int direction, Func<UpscalerBackend, bool> available)
        {
            int index = Array.IndexOf(Order, from);
            if (index < 0) index = 0;
            for (int n = 1; n <= Order.Length; n++)
            {
                int i = (index + (direction < 0 ? -n : n) + Order.Length) % Order.Length;
                if (available(Order[i])) return Order[i];
            }
            return from;
        }
    }
}
