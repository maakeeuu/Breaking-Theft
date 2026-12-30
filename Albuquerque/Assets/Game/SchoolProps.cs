using System;
using UnityEngine;

namespace ABQ
{
    internal sealed class SchoolProps
    {
        internal readonly Transform Site, Exterior, Entrance, Classroom, Desk, Portfolio, Journal;
        internal readonly Transform FoyerZone, ClassZone, PrepStand, BoardStand, BoardFocus;
        internal SchoolProps()
        {
            Site = GameObject.Find("Walter White school site")?.transform;
            Transform T(string name) => Site ? Site.Find(name) : null;
            Exterior = T("SchoolExterior"); Entrance = T("SchoolEntrance");
            Classroom = T("ChemistryClassroom"); Desk = T("TeacherDesk");
            Portfolio = T("DeskPortfolio"); Journal = T("DeskJournal");
            FoyerZone = T("SchoolFoyerZone"); ClassZone = T("SchoolClassZone");
            PrepStand = T("SchoolPrepStand"); BoardStand = T("SchoolBoardStand"); BoardFocus = T("SchoolBoardFocus");
        }

        internal bool Ready => Site && FoyerZone && ClassZone && PrepStand && BoardStand && BoardFocus && Desk && Exterior && Entrance;
        internal bool Inside(Vector3 feet) => Contains(FoyerZone, feet) || Contains(ClassZone, feet);
        internal bool CanReach(Transform stand, Vector3 feet) => Contains(ClassZone, feet) && AtStand(stand, feet);

        // These are oriented, metre-scaled volumes baked relative to the landmark;
        // other floors and the pavement on the other side of a wall do not overlap.
        internal static bool Contains(Transform zone, Vector3 feet)
        {
            if (!zone) return false;
            Vector3 p = zone.InverseTransformPoint(feet);
            return Mathf.Abs(p.x) <= .5f && Mathf.Abs(p.y) <= .5f && Mathf.Abs(p.z) <= .5f;
        }

        static bool AtStand(Transform stand, Vector3 feet)
        {
            if (!stand) return false;
            Vector3 d = feet - stand.position;
            return Mathf.Abs(d.y) < .75f && d.x * d.x + d.z * d.z <= 1.37f * 1.37f;
        }
    }

#if UNITY_EDITOR
    // Derive mission markers from the specific imported artwork AFTER applying its
    // axis correction. This runs only during prefab bake, never a scene-wide mesh
    // scan or a collection of absolute world coordinates in the player.
    public static class SchoolMissionAnchors
    {
        public static void Install(GameObject school)
        {
            Transform root = school.transform;
            var renderers = school.GetComponentsInChildren<MeshRenderer>(true);
            Bounds Source(string name)
            {
                MeshRenderer target = null;
                foreach (var r in renderers)
                    if (r.name == name) { target = r; break; }
                if (!target) throw new InvalidOperationException("School mission source missing: " + name);
                // Renderer.bounds can remain stale while imported axes are being
                // corrected. Project all local bound corners into the site frame.
                Bounds b = target.localBounds, result = default;
                var m = root.worldToLocalMatrix * target.localToWorldMatrix;
                for (int i = 0; i < 8; ++i)
                {
                    Vector3 p = m.MultiplyPoint3x4(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z));
                    if (i == 0) result = new Bounds(p, Vector3.zero);
                    else result.Encapsulate(p);
                }
                return result;
            }

            void Mark(string name, Vector3 p, Vector3 scale)
            {
                var t = root.Find(name);
                if (!t) { t = new GameObject(name).transform; t.SetParent(root, false); }
                t.localPosition = p; t.localRotation = Quaternion.identity; t.localScale = scale;
            }
            void Point(string name, Vector3 p) => Mark(name, p, Vector3.one);
            var hall = Source("INT.Entry hall | speckled flooring");
            var floor = Source("LAB.Hero_finish_blue.01");
            var desk = Source("LAB.Teaching_demonstration_desk.01");
            var grade = Source("LAB.Teacher_side_grading_table.01");
            var bag = Source("LAB.Leather_teachers_briefcase.01");
            var journal = Source("INT.Faculty | field journal");
            var board = Source("LAB.Front_chalkboard_extruded_frame.01");
            var innerDoor = Source("INT.Laboratory west wall | pressed steel jamb");
            var doors = Source("EXT.Entry.Door.L · extrusions");
            doors.Encapsulate(Source("EXT.Entry.Door.R · extrusions"));
            if (floor.size.y > .18f || floor.size.x < 5f || floor.size.z < 5f || hall.size.y > .2f ||
                Mathf.Abs(board.center.y - floor.max.y) < .5f)
                throw new InvalidOperationException("School mission floor or board is not upright / metre-scale");
            bool wideDoor = doors.size.x > doors.size.z;
            var inward = wideDoor ? Vector3.forward * Mathf.Sign(hall.center.z - doors.center.z)
                                  : Vector3.right * Mathf.Sign(hall.center.x - doors.center.x);
            Vector3 Feet(Vector3 p, float y) => new Vector3(p.x, y, p.z);
            var sill = Feet(doors.center, hall.max.y);
            var foe = sill + inward * 2.3f;
            var classInward = innerDoor.size.z > innerDoor.size.x
                ? Vector3.right * Mathf.Sign(floor.center.x - innerDoor.center.x)
                : Vector3.forward * Mathf.Sign(floor.center.z - innerDoor.center.z);
            Point("SchoolClassDoor", Feet(innerDoor.center, floor.max.y));
            Point("SchoolClassDoorInside", Feet(innerDoor.center + classInward * 1.15f, floor.max.y));
            Point("SchoolEntrance", sill);
            Point("SchoolExterior", sill - inward * 1.8f);
            Mark("SchoolFoyerZone", foe + Vector3.up * .12f,
                wideDoor ? new Vector3(5.5f, 1.15f, 3.2f) : new Vector3(3.2f, 1.15f, 5.5f));
            var room = Feet(floor.center, floor.max.y);
            Point("ChemistryClassroom", room);
            Mark("SchoolClassZone", room + Vector3.up * .12f,
                new Vector3(floor.size.x - .55f, 1.15f, floor.size.z - .55f));
            Point("TeacherDesk", desk.center);
            Point("DeskPortfolio", bag.center);
            Point("DeskJournal", journal.center);
            Point("SchoolBoardFocus", board.center);
            // Standing positions are on the floor, not inside a table. One is
            // beside the briefcase, the other at the chalkboard end away from it.
            bool wideBoard = board.size.x > board.size.z;
            var face = wideBoard ? Vector3.forward * Mathf.Sign(desk.center.z - board.center.z)
                                 : Vector3.right * Mathf.Sign(desk.center.x - board.center.x);
            var side = wideBoard ? Vector3.right : Vector3.forward;
            float boardHalf = wideBoard ? board.extents.x : board.extents.z;
            float gradeHalf = wideBoard ? grade.extents.z : grade.extents.x;
            float away = Mathf.Sign(Vector3.Dot(board.center - grade.center, side));
            Point("SchoolPrepStand", Feet(grade.center + face * (gradeHalf + .60f), floor.max.y));
            Point("SchoolBoardStand", Feet(board.center + face * .76f + side * (away * boardHalf * .66f), floor.max.y));
            Debug.Log($"ABQ SCHOOL mission markers: foyer={foe:F2} class={room:F2} prep={root.Find("SchoolPrepStand").localPosition:F2} board={root.Find("SchoolBoardStand").localPosition:F2}");
        }
    }
#endif
}
