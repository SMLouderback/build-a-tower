namespace BuildATower
{
    /// <summary>
    /// Single source of truth for tower economy, service, health, crime, and logistics
    /// balance constants. Individual systems alias these constants so no call sites break
    /// and future rebalance passes only touch one file.
    /// </summary>
    public static class TowerBalance
    {
        // --- Core VPSF payback & condo sale ---
        public const float OccupiedPaybackDays = 60f;
        public const float UpkeepRatioLower = 0.40f;
        public const float UpkeepRatioMid = 0.25f;
        public const float UpkeepRatioUpper = 0.15f;
        public const float BuildCostPerIncomeCell = OccupiedPaybackDays * (1f - UpkeepRatioMid);
        public const float CondoStreetFit = 0.75f;
        public const float CondoMinStreetMargin = 1.08f;
        public const float CondoSaleToRent = BuildCostPerIncomeCell * CondoMinStreetMargin / CondoStreetFit;

        // --- Staff daily wages ---
        public const int MaidWagePerDay = 200;
        public const int HandymanWagePerDay = 300;
        public const int SecurityGuardWagePerDay = 250;
        public const int ResearchWagePerDay = 350;
        public const int DoctorWagePerDay = 400;
        public const int FirefighterWagePerDay = 280;
        public const int DaycareWagePerDay = 180;
        public const int MailClerkWagePerDay = 160;
        public const int RecyclerWagePerDay = 190;
        public const int DockhandWagePerDay = 210;

        // --- Crime & Fire ---
        public const float FireStationBaselineDecayPerMinute = 0.15f;
        public const float FireDecayCapPerMinute = 0.45f;

        // --- Health & Medical ---
        public const float ClinicBaselinePerMinute = 0.04f;
        public const float ClinicProximityPerMinute = 0.20f;
        public const int ClinicProximityFloors = 8;
        public const float MedicalBaselinePerMinute = 0.12f;
        public const float MedicalProximityPerMinute = 0.35f;
        public const int MedicalProximityFloors = 12;
        public const float MedicalExtraDoctorScale = 0.15f;
        public const float MedicalStaffScaleCap = 2.35f;
        public const int MedicalCenterMaxDoctors = 10;
        public const int DefaultServiceMaxStaff = 4;

        // --- Daycare & Logistics ---
        public const float DaycareCondoDemandBonus = 0.04f;
        public const int DaycareOpenMinute = 7 * 60;
        public const int DaycareCloseMinute = 18 * 60;
        public const int DaycareChildrenPerWorker = 6;
        public const int MailPerWorker = 8;
        public const int RecyclingPerWorker = 6;
        public const int FreightPerWorker = 10;
        public const int RecyclingSupplyPerWorker = 4;

        // --- Bulk maintenance ---
        public const int EmergencyRepairCostPerRoom = 2_500;
    }
}
