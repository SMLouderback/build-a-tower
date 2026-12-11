using UnityEngine;

namespace BuildATower
{
    public static class HealthHudFormat
    {
        public static string FormatBar(float averageIllness, float sickShare, bool quarantined)
        {
            var illness = Mathf.RoundToInt(averageIllness);
            var sickPct = Mathf.RoundToInt(sickShare * 100f);
            var text = $"Illness {illness} · Sick {sickPct}%";
            if (quarantined)
                text += " · Quarantine";
            return text;
        }

        public static string StaffLabel(string roomTypeId, int staffed)
        {
            var max = RoomInstance.MaxStaffForTypeId(roomTypeId);
            var title = roomTypeId switch
            {
                AgentSystem.ClinicId or AgentSystem.MedicalCenterId => "Doctors",
                CrimeSystem.FireStationId => "Firefighters",
                DaycareMarketing.DaycareId => "Caregivers",
                ParkingStalls.MailId => "Clerks",
                ParkingStalls.RecyclingId => "Crew",
                ParkingStalls.LoadingDockId => "Dockhands",
                _ => "Staff"
            };
            return $"{title} ({staffed}/{max})";
        }

        public const string WaitingOnDoctor = "Waiting on a doctor.";
    }
}
