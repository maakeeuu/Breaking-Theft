using UnityEngine;

namespace ABQ
{
    // One sensor covers both approaches and the area swept by either sliding leaf.
    public sealed class SportsDoors : MonoBehaviour
    {
        public Transform left, right;
        public Light[] lamps;
        public byte[] types;
        Walk walker;
        float hold, travel, pollAt, lastDay = -1;
        bool lit;

        internal static bool Inside(Vector3 feet)
        {
            Vector3 p = feet - BloodCargoProps.Shop;
            return Mathf.Abs(p.x) < 22.72f && p.z > .04f && p.z < 23.75f &&
                   p.y > -.55f && p.y < 6.46f;
        }

        void OnEnable()
        {
            pollAt = -1;
        }

        void OnDisable()
        {
            if (lamps != null)
                foreach (var light in lamps)
                    if (light) light.enabled = false;
            lit = false;
        }

        void Update()
        {
            if (Time.time < pollAt) return;
            if (!walker)
            {
                walker = FindAnyObjectByType<Walk>();
                if (!walker) { pollAt = Time.time + .5f; return; }
            }

            Vector3 p = transform.InverseTransformPoint(walker.transform.position);
            bool nearby = p.sqrMagnitude < 110 * 110;
            if (!nearby && !lit && travel == 0) { pollAt = Time.time + .25f; return; }

            float dt = Time.deltaTime;
            if (Mathf.Abs(p.z + .115f) < 3.2f && Mathf.Abs(p.x) < 2.24f &&
                p.y > -.65f && p.y < 3f) hold = 1.12f;
            else hold = Mathf.Max(0, hold - dt);

            float progress = nearby
                ? Mathf.MoveTowards(travel, hold > 0 ? 1 : 0, dt * (hold > 0 ? 2.85f : 1.51f))
                : 0;
            if (progress != travel)
            {
                travel = progress;
                right.localPosition = Vector3.right * Mathf.SmoothStep(0, 1.625f, travel);
                left.localPosition = -right.localPosition;
            }

            float day = walker.sun ? Mathf.Clamp01(walker.sun.intensity / 1050f) : 1;
            if (nearby == lit && Mathf.Abs(day - lastDay) < .008f) return;
            lit = nearby;
            lastDay = day;
            for (int i = 0; i < lamps.Length; i++)
            {
                Light lamp = lamps[i];
                byte type = types[i];
                bool enable = nearby && (type == 0 || day < .89f);
                if (lamp.enabled != enable) lamp.enabled = enable;
                if (enable) lamp.intensity = type == 0
                    ? Mathf.Lerp(103, 885, day)
                    : (type == 1 ? 163 : 548) * (1 - day);
            }
        }
    }
}
