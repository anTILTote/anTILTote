namespace AnTiltOte.Models;

public sealed class DailyStats
{
    public string SessionDate { get; set; } = DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd");
    public int DosesToday { get; set; }
    public int TotalDosesAllTime { get; set; }
    public int PeakBpmSurvived { get; set; } = 82;
    public int PeakBpmToday { get; set; } = 82;
    public int WinsToday { get; set; }
    public int BadBeatsBlockedToday { get; set; }
    public int WinsAllTime { get; set; }
    public int BadBeatsBlockedAllTime { get; set; }

    public void EnsureCurrentDate(DateOnly? todayOverride = null)
    {
        string today = (todayOverride ?? DateOnly.FromDateTime(DateTime.Now)).ToString("yyyy-MM-dd");
        if (!string.Equals(SessionDate, today, StringComparison.Ordinal))
        {
            SessionDate = today;
            DosesToday = 0;
            PeakBpmToday = 82;
            WinsToday = 0;
            BadBeatsBlockedToday = 0;
        }
    }

    public void RecordDose(DateOnly? todayOverride = null)
    {
        EnsureCurrentDate(todayOverride);
        DosesToday++;
        TotalDosesAllTime++;
    }

    public void RecordPeakBpm(int bpm, DateOnly? todayOverride = null)
    {
        EnsureCurrentDate(todayOverride);
        int clamped = Math.Clamp(bpm, 60, 260);
        if (clamped > PeakBpmToday) PeakBpmToday = clamped;
        if (clamped > PeakBpmSurvived) PeakBpmSurvived = clamped;
    }

    public void RecordWin(DateOnly? todayOverride = null)
    {
        EnsureCurrentDate(todayOverride);
        WinsToday++;
        WinsAllTime++;
    }

    public void RecordBadBeat(DateOnly? todayOverride = null)
    {
        EnsureCurrentDate(todayOverride);
        BadBeatsBlockedToday++;
        BadBeatsBlockedAllTime++;
    }

    public void ResetToday(DateOnly? todayOverride = null)
    {
        SessionDate = (todayOverride ?? DateOnly.FromDateTime(DateTime.Now)).ToString("yyyy-MM-dd");
        DosesToday = 0;
        PeakBpmToday = 82;
        WinsToday = 0;
        BadBeatsBlockedToday = 0;
    }

    public void ResetAll(DateOnly? todayOverride = null)
    {
        ResetToday(todayOverride);
        TotalDosesAllTime = 0;
        PeakBpmSurvived = 82;
        WinsAllTime = 0;
        BadBeatsBlockedAllTime = 0;
    }
}
