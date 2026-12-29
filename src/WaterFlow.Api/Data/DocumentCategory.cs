namespace WaterFlow.Api.Data;

public enum DocumentCategory
{
    BoardMeetingMinutes,
    BoardMeetingAgendas,
    AnnualShareholdersMeeting,
    WaterQuality,
    SpecialProjects,
    BylawsAndCompanyInfo,
    Notices
}

public static class DocumentCategories
{
    public static bool TryParse(string? value, out DocumentCategory category)
    {
        category = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        return Enum.TryParse(value.Trim(), ignoreCase: true, out category)
            && Enum.IsDefined(category);
    }
}
