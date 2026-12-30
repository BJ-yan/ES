namespace MingCounty.Core.Population
{
    public readonly struct ResidentAgedUpEvent
    {
        public int Day { get; }
        public int ResidentId { get; }
        public int HouseholdId { get; }
        public string ResidentName { get; }
        public AgeStage OldStage { get; }
        public AgeStage NewStage { get; }

        public ResidentAgedUpEvent(int day, int residentId, int householdId, string residentName, AgeStage oldStage, AgeStage newStage)
        {
            Day = day;
            ResidentId = residentId;
            HouseholdId = householdId;
            ResidentName = residentName;
            OldStage = oldStage;
            NewStage = newStage;
        }
    }

    public readonly struct ResidentBornEvent
    {
        public int Day { get; }
        public int ResidentId { get; }
        public int HouseholdId { get; }
        public string ResidentName { get; }

        public ResidentBornEvent(int day, int residentId, int householdId, string residentName)
        {
            Day = day;
            ResidentId = residentId;
            HouseholdId = householdId;
            ResidentName = residentName;
        }
    }

    public readonly struct ResidentLostEvent
    {
        public int Day { get; }
        public int ResidentId { get; }
        public int HouseholdId { get; }
        public string ResidentName { get; }
        public AgeStage AgeStage { get; }
        public ProfessionType Profession { get; }
        public ResidentLossReason Reason { get; }

        public ResidentLostEvent(
            int day,
            int residentId,
            int householdId,
            string residentName,
            AgeStage ageStage,
            ProfessionType profession,
            ResidentLossReason reason)
        {
            Day = day;
            ResidentId = residentId;
            HouseholdId = householdId;
            ResidentName = residentName;
            AgeStage = ageStage;
            Profession = profession;
            Reason = reason;
        }
    }

    public readonly struct HouseholdStarvationEvent
    {
        public int Day { get; }
        public int HouseholdId { get; }
        public string HouseholdName { get; }
        public int PreviousStarvationDays { get; }
        public int CurrentStarvationDays { get; }

        public HouseholdStarvationEvent(
            int day,
            int householdId,
            string householdName,
            int previousStarvationDays,
            int currentStarvationDays)
        {
            Day = day;
            HouseholdId = householdId;
            HouseholdName = householdName;
            PreviousStarvationDays = previousStarvationDays;
            CurrentStarvationDays = currentStarvationDays;
        }
    }

    public readonly struct ProfessionChangedEvent
    {
        public int Day { get; }
        public int ResidentId { get; }
        public int HouseholdId { get; }
        public string ResidentName { get; }
        public ProfessionType OldProfession { get; }
        public ProfessionType NewProfession { get; }
        public bool IsForced { get; }

        public ProfessionChangedEvent(
            int day,
            int residentId,
            int householdId,
            string residentName,
            ProfessionType oldProfession,
            ProfessionType newProfession,
            bool isForced)
        {
            Day = day;
            ResidentId = residentId;
            HouseholdId = householdId;
            ResidentName = residentName;
            OldProfession = oldProfession;
            NewProfession = newProfession;
            IsForced = isForced;
        }
    }

    public readonly struct HouseholdLifecycleEvent
    {
        public int Day { get; }
        public int HouseholdId { get; }
        public string HouseholdName { get; }
        public int? HouseId { get; }
        public bool IsRefugee { get; }

        public HouseholdLifecycleEvent(int day, int householdId, string householdName, int? houseId, bool isRefugee)
        {
            Day = day;
            HouseholdId = householdId;
            HouseholdName = householdName;
            HouseId = houseId;
            IsRefugee = isRefugee;
        }
    }
}
