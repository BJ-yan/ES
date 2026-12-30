namespace MingCounty.Core.Population
{
    /// <summary>
    /// 供政策择业策略读取的只读世界上下文。
    /// </summary>
    public readonly struct ProfessionDecisionContext
    {
        public int CurrentDay { get; }
        public PopulationSummary PopulationSummary { get; }

        public ProfessionDecisionContext(int currentDay, PopulationSummary populationSummary)
        {
            CurrentDay = currentDay;
            PopulationSummary = populationSummary;
        }
    }

    /// <summary>
    /// 成年无业居民自主择业策略接口（R1 注入空实现，待后续政策系统接入）。
    /// 仅对 Unassigned 成年居民调用，绝不修改已定职居民。
    /// </summary>
    public interface IProfessionDecisionPolicy
    {
        ProfessionType? SelectProfession(
            ResidentState resident,
            HouseholdState household,
            ProfessionDecisionContext context);
    }

    /// <summary>
    /// R1 默认空择业策略：无业成年人保持 Unassigned，等待玩家强制指派或未来政策系统接入。
    /// </summary>
    public sealed class NoOpProfessionDecisionPolicy : IProfessionDecisionPolicy
    {
        public static readonly NoOpProfessionDecisionPolicy Instance = new NoOpProfessionDecisionPolicy();

        public ProfessionType? SelectProfession(
            ResidentState resident,
            HouseholdState household,
            ProfessionDecisionContext context)
        {
            return null;
        }
    }
}
