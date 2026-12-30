namespace MingCounty.Core.Population
{
    /// <summary>
    /// 居民年龄段枚举（冻结版 PRD v1.3：Minor / Adult / Elder）。
    /// </summary>
    public enum AgeStage
    {
        Minor = 0,
        Adult = 1,
        Elder = 2
    }

    /// <summary>
    /// 居民职业枚举（冻结版 PRD v1.3：None / Unassigned / Farmer / Artisan / Bailiff）。
    /// </summary>
    public enum ProfessionType
    {
        None = 0,
        Unassigned = 1,
        Farmer = 2,
        Artisan = 3,
        Bailiff = 4
    }

    /// <summary>
    /// 居民减员原因。
    /// </summary>
    public enum ResidentLossReason
    {
        Starvation = 0,
        OldAge = 1
    }

    /// <summary>
    /// 强制指派职业结果码。
    /// </summary>
    public enum ProfessionAssignmentStatus
    {
        Success = 0,
        ResidentNotFound = 1,
        ResidentDead = 2,
        MinorCannotHoldProfession = 3,
        InvalidTargetProfession = 4
    }

    public readonly struct ProfessionAssignmentResult
    {
        public ProfessionAssignmentStatus Status { get; }
        public int ResidentId { get; }
        public ProfessionType OldProfession { get; }
        public ProfessionType NewProfession { get; }
        public string Message { get; }

        public bool IsSuccess => Status == ProfessionAssignmentStatus.Success;

        public ProfessionAssignmentResult(
            ProfessionAssignmentStatus status,
            int residentId,
            ProfessionType oldProfession,
            ProfessionType newProfession,
            string message)
        {
            Status = status;
            ResidentId = residentId;
            OldProfession = oldProfession;
            NewProfession = newProfession;
            Message = message;
        }
    }
}
