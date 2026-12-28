using UnityEngine;

namespace ABQ
{
    internal sealed class SchoolProps : System.IDisposable
    {
        internal readonly Transform Site, Exterior, Entrance, Classroom, Desk, Portfolio, Journal;

        internal SchoolProps()
        {
            var site = GameObject.Find("Walter White school site");
            Site = site ? site.transform : null;
            Exterior = Find(site, "SchoolExterior");
            Entrance = Find(site, "SchoolEntrance");
            Classroom = Find(site, "ChemistryClassroom");
            Desk = Find(site, "TeacherDesk");
            Portfolio = Find(site, "DeskPortfolio");
            Journal = Find(site, "DeskJournal");
        }

        static Transform Find(GameObject site, string name)
            => site ? site.transform.Find(name) : null;

        internal bool Ready => Site && Entrance && Classroom && Desk;

        public void Dispose() { }
    }
}
